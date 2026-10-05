using System;
using System.Collections.Generic;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace PokechiDesktop
{
    internal static class CloudRealtime
    {
        // Notifications only invalidate the local view. Actual progress always
        // comes through the authenticated compare-and-set merge, never this event.
        internal static async Task Listen(string url, string publicKey, CloudSession session, string mode,
            Action changed, CancellationToken cancellation, Action subscribed = null)
        {
            Guid id;
            if (session == null || !Guid.TryParse(session.UserId, out id) || string.IsNullOrWhiteSpace(session.AccessToken))
                throw new ArgumentException("A signed-in session is required");
            if (mode != "normal" && mode != "gen5-test") throw new ArgumentException("Invalid sync mode");
            var endpoint = new Uri(url);
            if (endpoint.Scheme != "https" || !string.IsNullOrEmpty(endpoint.UserInfo) || !string.IsNullOrEmpty(endpoint.Query) || !string.IsNullOrEmpty(endpoint.Fragment))
                throw new ArgumentException("Invalid realtime endpoint");
            var socketUri = new UriBuilder(endpoint) { Scheme = "wss", Path = endpoint.AbsolutePath.TrimEnd('/') + "/realtime/v1/websocket",
                Query = "apikey=" + Uri.EscapeDataString(publicKey) + "&vsn=1.0.0" }.Uri;
            string topic = "realtime:pokechi:" + id.ToString("D") + ":" + mode;
            using (var socket = new ClientWebSocket())
            using (var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
            {
                Task<string> receive = null;
                try
                {
                    using (var connect = CancellationTokenSource.CreateLinkedTokenSource(stop.Token))
                    {
                        connect.CancelAfter(TimeSpan.FromSeconds(20));
                        await socket.ConnectAsync(socketUri, connect.Token).ConfigureAwait(false);
                    }
                    var json = new JavaScriptSerializer { MaxJsonLength = CloudSyncProtocol.MaxBytes + 16384, RecursionLimit = 20 };
                    await Send(socket, json.Serialize(new { topic = topic, @event = "phx_join", @ref = "1", join_ref = "1",
                        payload = new { access_token = session.AccessToken, config = new { @private = false,
                            broadcast = new { ack = false, self = false }, presence = new { enabled = false },
                            postgres_changes = new[] { new { @event = "*", schema = "public", table = "pokechi_progress", filter = "user_id=eq." + id.ToString("D") } } } } }), stop.Token).ConfigureAwait(false);
                    int reference = 1;
                    DateTime lastMessage = DateTime.UtcNow;
                    Task heartbeat = Task.Delay(TimeSpan.FromSeconds(20), stop.Token);
                    receive = Receive(socket, stop.Token);
                    while (true)
                    {
                        stop.Token.ThrowIfCancellationRequested();
                        Task completed = await Task.WhenAny(receive, heartbeat).ConfigureAwait(false);
                        if (completed == heartbeat)
                        {
                            if (DateTime.UtcNow - lastMessage > TimeSpan.FromSeconds(45)) throw new IOException("실시간 연결 응답이 없습니다.");
                            await Send(socket, json.Serialize(new { topic = "phoenix", @event = "heartbeat", payload = new { }, @ref = (++reference).ToString() }), stop.Token).ConfigureAwait(false);
                            heartbeat = Task.Delay(TimeSpan.FromSeconds(20), stop.Token);
                        }
                        else
                        {
                            string message = await receive.ConfigureAwait(false);
                            lastMessage = DateTime.UtcNow;
                            var data = json.Deserialize<Dictionary<string, object>>(message);
                            object evt, receivedTopic, payload, replyRef;
                            if (data == null || !data.TryGetValue("event", out evt) || !data.TryGetValue("topic", out receivedTopic)) throw new InvalidDataException("실시간 응답 형식 오류");
                            if (Convert.ToString(receivedTopic) == topic)
                            {
                                string eventName = Convert.ToString(evt);
                                if (eventName == "phx_error" || eventName == "phx_close") throw new IOException("실시간 구독이 종료됐습니다.");
                                if (eventName == "postgres_changes") changed();
                                if (eventName == "phx_reply" && data.TryGetValue("ref", out replyRef) && Convert.ToString(replyRef) == "1")
                                {
                                    object status;
                                    var reply = data.TryGetValue("payload", out payload) ? payload as Dictionary<string, object> : null;
                                    if (reply == null || !reply.TryGetValue("status", out status) || Convert.ToString(status) != "ok") throw new IOException("실시간 구독에 실패했습니다.");
                                    changed(); // Catch changes between initial sync and successful subscription.
                                }
                                if (eventName == "system" && data.TryGetValue("payload", out payload))
                                {
                                    var system = payload as Dictionary<string, object>; object status, extension;
                                    if (system != null && system.TryGetValue("status", out status) && Convert.ToString(status) == "error") throw new IOException("실시간 데이터 구독 오류");
                                    if (system != null && system.TryGetValue("status", out status) && Convert.ToString(status) == "ok" &&
                                        system.TryGetValue("extension", out extension) && Convert.ToString(extension) == "postgres_changes" && subscribed != null)
                                        subscribed();
                                }
                            }
                            receive = Receive(socket, stop.Token);
                        }
                    }
                }
                finally
                {
                    stop.Cancel(); socket.Abort();
                    if (receive != null) ObserveFailure(receive);
                }
            }
        }

        private static void ObserveFailure(Task task)
        {
            task.ContinueWith(completed => { var ignored = completed.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
        }

        private static async Task Send(WebSocket socket, string text, CancellationToken token)
        {
            byte[] data = Encoding.UTF8.GetBytes(text);
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(15));
                await socket.SendAsync(new ArraySegment<byte>(data), WebSocketMessageType.Text, true, timeout.Token).ConfigureAwait(false);
            }
        }
        private static async Task<string> Receive(WebSocket socket, CancellationToken token)
        {
            var buffer = new byte[8192];
            using (var output = new MemoryStream())
            {
                while (true)
                {
                    var received = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), token).ConfigureAwait(false);
                    if (received.MessageType != WebSocketMessageType.Text) throw new IOException("실시간 연결이 종료됐거나 잘못된 데이터를 받았습니다.");
                    if (output.Length + received.Count > CloudSyncProtocol.MaxBytes + 16384) throw new InvalidDataException("실시간 응답 크기 초과");
                    output.Write(buffer, 0, received.Count);
                    if (received.EndOfMessage) return Encoding.UTF8.GetString(output.ToArray());
                }
            }
        }
    }
}
