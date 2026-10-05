using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace PokechiDesktop
{
    // A short-lived, loopback-only receiver. PKCE binds the returned code to
    // this login attempt; the random path also rejects unrelated local calls.
    internal static class CloudOAuth
    {
        internal static async Task<CloudSession> SignIn(CloudApi api, Action<string> openBrowser, CancellationToken cancellation)
        {
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
            {
                timeout.CancelAfter(TimeSpan.FromMinutes(3));
                var listener = new TcpListener(IPAddress.Loopback, 0);
                listener.Start();
                try
                {
                    using (timeout.Token.Register(() => listener.Stop()))
                    {
                        timeout.Token.ThrowIfCancellationRequested();
                        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
                        string path = "/pokechi-auth/" + CloudApi.CreateCodeVerifier() + "/";
                        var callback = new Uri("http://127.0.0.1:" + port + path);
                        string verifier = CloudApi.CreateCodeVerifier();
                        openBrowser(api.GoogleAuthorizeUrl(callback, verifier));
                        while (true)
                        {
                            timeout.Token.ThrowIfCancellationRequested();
                            using (var client = await listener.AcceptTcpClientAsync().ConfigureAwait(false))
                            using (var requestTimeout = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token))
                            {
                                requestTimeout.CancelAfter(TimeSpan.FromSeconds(5));
                                using (requestTimeout.Token.Register(() => client.Close()))
                                {
                                    try
                                    {
                                        var stream = client.GetStream();
                                        string header = await ReadHeader(stream, requestTimeout.Token).ConfigureAwait(false);
                                        string code;
                                        bool denied;
                                        if (!TryReadCallback(header, callback, out code, out denied))
                                        {
                                            await Reply(stream, "400 Bad Request", "Invalid login callback.", requestTimeout.Token).ConfigureAwait(false);
                                            continue;
                                        }
                                        if (denied)
                                        {
                                            await Reply(stream, "200 OK", "Login was cancelled. Return to Pokechi.", requestTimeout.Token).ConfigureAwait(false);
                                            throw new OperationCanceledException("Google 로그인이 취소됐습니다.", timeout.Token);
                                        }
                                        // Use the attempt deadline for the remote exchange, not
                                        // the shorter HTTP-header deadline.
                                        requestTimeout.CancelAfter(TimeSpan.FromSeconds(30));
                                        var session = await api.ExchangeCode(code, verifier, timeout.Token).ConfigureAwait(false);
                                        try { await Reply(stream, "200 OK", "Login complete. You can close this tab and return to Pokechi.", requestTimeout.Token).ConfigureAwait(false); }
                                        catch (IOException) { } // Browser closing does not undo authenticated login.
                                        return session;
                                    }
                                    catch (IOException) { if (timeout.IsCancellationRequested) timeout.Token.ThrowIfCancellationRequested(); }
                                    catch (ObjectDisposedException) { if (timeout.IsCancellationRequested) timeout.Token.ThrowIfCancellationRequested(); }
                                    catch (OperationCanceledException)
                                    {
                                        if (!requestTimeout.IsCancellationRequested || timeout.IsCancellationRequested) throw;
                                    }
                                }
                            }
                        }
                    }
                }
                catch (ObjectDisposedException) { timeout.Token.ThrowIfCancellationRequested(); throw; }
                catch (SocketException) { timeout.Token.ThrowIfCancellationRequested(); throw; }
                catch (InvalidOperationException) { timeout.Token.ThrowIfCancellationRequested(); throw; }
                finally { listener.Stop(); }
            }
        }

        private static async Task<string> ReadHeader(NetworkStream stream, CancellationToken cancellation)
        {
            var bytes = new byte[8192];
            int count = 0;
            while (count < bytes.Length)
            {
                int read = await stream.ReadAsync(bytes, count, bytes.Length - count, cancellation).ConfigureAwait(false);
                if (read == 0) return "";
                count += read;
                string text = Encoding.ASCII.GetString(bytes, 0, count);
                int end = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                if (end >= 0) return text.Substring(0, end);
            }
            return "";
        }

        internal static bool TryReadCallback(string header, Uri callback, out string code, out bool denied)
        {
            code = null; denied = false;
            string[] lines = header.Split(new[] { "\r\n" }, StringSplitOptions.None);
            string[] first = lines[0].Split(' ');
            if (first.Length != 3 || first[0] != "GET" || first[2] != "HTTP/1.1") return false;
            string expected = callback.AbsolutePath + "?";
            if (!first[1].StartsWith(expected, StringComparison.Ordinal) || first[1].Contains("#")) return false;
            int hosts = 0;
            for (int i = 1; i < lines.Length; i++)
            {
                int colon = lines[i].IndexOf(':');
                if (colon <= 0) return false;
                string name = lines[i].Substring(0, colon);
                if (name.Equals("Host", StringComparison.OrdinalIgnoreCase))
                {
                    if (lines[i].Substring(colon + 1).Trim() != callback.Authority) return false;
                    hosts++;
                }
            }
            if (hosts != 1) return false;
            var parameters = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string part in first[1].Substring(expected.Length).Split('&'))
            {
                int equals = part.IndexOf('=');
                if (equals < 1) return false;
                string key = Uri.UnescapeDataString(part.Substring(0, equals));
                string value = Uri.UnescapeDataString(part.Substring(equals + 1).Replace('+', ' '));
                if (parameters.ContainsKey(key)) return false;
                parameters.Add(key, value);
            }
            denied = parameters.ContainsKey("error");
            if (denied) return !parameters.ContainsKey("code");
            return parameters.TryGetValue("code", out code) && !string.IsNullOrWhiteSpace(code) && code.Length <= 4096;
        }

        private static async Task Reply(NetworkStream stream, string status, string message, CancellationToken cancellation)
        {
            byte[] body = Encoding.UTF8.GetBytes(message);
            byte[] headers = Encoding.ASCII.GetBytes("HTTP/1.1 " + status + "\r\nContent-Type: text/plain; charset=utf-8\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nContent-Security-Policy: default-src 'none'\r\nConnection: close\r\nContent-Length: " + body.Length + "\r\n\r\n");
            await stream.WriteAsync(headers, 0, headers.Length, cancellation).ConfigureAwait(false);
            await stream.WriteAsync(body, 0, body.Length, cancellation).ConfigureAwait(false);
        }
    }
}
