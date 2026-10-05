using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace PokechiDesktop
{
    internal static class CloudOAuthTests
    {
        static void Check(bool value, string message) { if (!value) throw new Exception(message); }
        sealed class ExchangeServer : HttpMessageHandler
        {
            internal int Calls;
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation)
            {
                Calls++;
                var body = new JavaScriptSerializer().Deserialize<Dictionary<string, string>>(await request.Content.ReadAsStringAsync());
                Check(body["auth_code"] == "test-code" && body["code_verifier"].Length == 43, "Lost code or verifier");
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"user\":{\"id\":\"11111111-2222-3333-4444-555555555555\"},\"access_token\":\"fake-access\",\"refresh_token\":\"fake-refresh\",\"expires_in\":3600}") };
            }
        }
        static string Callback(string authorization)
        {
            foreach (string part in new Uri(authorization).Query.Substring(1).Split('&'))
                if (part.StartsWith("redirect_to=")) return Uri.UnescapeDataString(part.Substring(12));
            throw new Exception("Missing callback");
        }
        static async Task Run()
        {
            var callback = new Uri("http://127.0.0.1:49999/pokechi-auth/nonce/");
            string good = "GET /pokechi-auth/nonce/?code=test-code HTTP/1.1\r\nHost: 127.0.0.1:49999";
            string code; bool denied;
            Check(CloudOAuth.TryReadCallback(good, callback, out code, out denied) && code == "test-code" && !denied, "Valid callback rejected");
            foreach (string bad in new[] { good.Replace("nonce", "wrong"), good.Replace("GET", "POST"), good.Replace("Host:", "Other:"), good.Replace("127.0.0.1:49999", "evil.example"), good.Replace("test-code HTTP", "test-code&code=other HTTP"), good + "\r\nHost: 127.0.0.1:49999", good.Replace("test-code HTTP", "test-code&error=denied HTTP") })
                Check(!CloudOAuth.TryReadCallback(bad, callback, out code, out denied), "Invalid callback accepted");
            var server = new ExchangeServer();
            using (var api = new CloudApi("https://example.supabase.co", "test-public-key", server))
            using (var http = new HttpClient(new HttpClientHandler { UseProxy = false }))
            using (var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15)))
            {
                Task browser = null;
                var session = await CloudOAuth.SignIn(api, url => {
                    string target = Callback(url);
                    browser = Task.Run(async () => {
                        using (var bad = await http.GetAsync(target.Replace("/pokechi-auth/", "/wrong/") + "?code=wrong"))
                            Check(bad.StatusCode == HttpStatusCode.BadRequest, "Unrelated request consumed login");
                        string reply = await http.GetStringAsync(target + "?code=test-code");
                        Check(reply.Contains("Login complete") && !reply.Contains("fake-access"), "Unsafe browser reply");
                    });
                }, deadline.Token);
                await browser;
                Check(server.Calls == 1 && session.RefreshToken == "fake-refresh", "Wrong exchange count/session");
                using (var cancel = new CancellationTokenSource())
                {
                    try { await CloudOAuth.SignIn(api, url => cancel.Cancel(), cancel.Token); throw new Exception("Cancellation ignored"); }
                    catch (OperationCanceledException) { }
                }
                Task denial = null;
                try
                {
                    await CloudOAuth.SignIn(api, url => { denial = http.GetStringAsync(Callback(url) + "?error=access_denied"); }, deadline.Token);
                    throw new Exception("Denial accepted");
                }
                catch (OperationCanceledException) { }
                await denial;
                Check(server.Calls == 1, "Denied login reached token exchange");
            }
        }
        static int Main()
        {
            try { Run().GetAwaiter().GetResult(); Console.WriteLine("PASS: loopback callback, wrong route/host/duplicate rejection, PKCE exchange, cancellation and denial. Google not contacted."); return 0; }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }
    }
}
