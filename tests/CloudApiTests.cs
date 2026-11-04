using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace PokechiDesktop
{
    internal static class CloudApiTests
    {
        sealed class FakeServer : HttpMessageHandler
        {
            internal Func<HttpRequestMessage, Task<HttpResponseMessage>> Handle;
            internal int Calls;
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation)
            {
                cancellation.ThrowIfCancellationRequested();
                Calls++;
                return Handle(request);
            }
        }
        static void Check(bool value, string message) { if (!value) throw new Exception(message); }
        static HttpResponseMessage Reply(string body) { return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) }; }
        static async Task Run()
        {
            CloudApi.ValidatePublicKey("sb_publishable_test");
            string anon = "header." + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("{\"role\":\"anon\"}")).TrimEnd('=') + ".signature";
            string admin = "header." + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("{\"role\":\"service_role\"}")).TrimEnd('=') + ".signature";
            CloudApi.ValidatePublicKey(anon);
            foreach (string invalid in new[] { admin, "sb_secret_example", "test-public-key", "", "bad.jwt.content" })
            {
                try { CloudApi.ValidatePublicKey(invalid); throw new Exception("Non-public configuration key accepted"); }
                catch (ArgumentException) { }
            }
            var json = new JavaScriptSerializer();
            var server = new FakeServer();
            const string uid = "11111111-2222-3333-4444-555555555555";
            using (var api = new CloudApi("https://example.supabase.co", "test-public-key", server))
            {
                Check(ServicePointManager.SecurityProtocol == (SecurityProtocolType)0 || ServicePointManager.SecurityProtocol == SecurityProtocolType.Tls12, "Legacy TLS remains enabled");
                server.Handle = async request => {
                    Check(request.RequestUri.AbsolutePath == "/auth/v1/token" && request.RequestUri.Query == "?grant_type=password", "Wrong login endpoint");
                    Check(request.Headers.Authorization == null && request.Headers.Contains("apikey"), "Wrong login headers");
                    var body = json.Deserialize<Dictionary<string, object>>(await request.Content.ReadAsStringAsync());
                    Check((string)body["email"] == "test@example.invalid" && (string)body["password"] == "fake-password", "Login body changed");
                    return Reply("{\"user\":{\"id\":\"" + uid + "\"},\"access_token\":\"fake-access\",\"refresh_token\":\"fake-refresh\",\"expires_in\":3600}");
                };
                var session = await api.SignIn("test@example.invalid", "fake-password", CancellationToken.None);
                Check(session.UserId == uid && session.ExpiresAt > DateTime.UtcNow.AddMinutes(59), "Invalid session");
                const string verifier = "dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk";
                var callback = new Uri("http://127.0.0.1:49152/pokechi-auth/test-nonce/");
                string authorization = api.GoogleAuthorizeUrl(callback, verifier);
                Check(authorization.StartsWith("https://example.supabase.co/auth/v1/authorize?provider=google&"), "Wrong OAuth destination");
                Check(authorization.Contains("code_challenge=E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM"), "RFC7636 S256 vector failed");
                Check(authorization.Contains("redirect_to=" + Uri.EscapeDataString(callback.AbsoluteUri)) &&
                    !authorization.Contains(verifier) && !authorization.Contains("test-public-key"), "Authorization URL leaked secret or lost redirect");
                string randomVerifier = CloudApi.CreateCodeVerifier();
                Check(randomVerifier.Length == 43 && randomVerifier != CloudApi.CreateCodeVerifier(), "PKCE entropy generation failed");
                api.GoogleAuthorizeUrl(callback, randomVerifier);
                foreach (string invalidCallback in new[] { "http://evil.example:49152/callback/", "http://127.0.0.1/callback/", "http://127.0.0.1:49152/", "http://127.0.0.1:49152/callback/?next=evil", "http://user@127.0.0.1:49152/callback/" })
                {
                    try { api.GoogleAuthorizeUrl(new Uri(invalidCallback), verifier); throw new Exception("Unsafe callback accepted"); }
                    catch (ArgumentException) { }
                }
                server.Handle = async request => {
                    Check(request.RequestUri.Query == "?grant_type=pkce" && request.Method == HttpMethod.Post, "Wrong PKCE exchange");
                    Check(request.Headers.Authorization == null && request.Headers.Contains("apikey"), "Wrong PKCE headers");
                    var body = json.Deserialize<Dictionary<string, object>>(await request.Content.ReadAsStringAsync());
                    Check(body.Count == 2 && (string)body["auth_code"] == "one-use-code" && (string)body["code_verifier"] == verifier, "Wrong code exchange body");
                    return Reply("{\"user\":{\"id\":\"" + uid + "\"},\"access_token\":\"fake-access\",\"refresh_token\":\"fake-refresh\",\"expires_in\":3600}");
                };
                Check((await api.ExchangeCode("one-use-code", verifier, CancellationToken.None)).UserId == uid, "OAuth session lost account");
                int beforeOAuthInvalid = server.Calls;
                try { await api.ExchangeCode("", verifier, CancellationToken.None); throw new Exception("Empty code accepted"); } catch (ArgumentException) { }
                try { await api.ExchangeCode("code", "bad", CancellationToken.None); throw new Exception("Short verifier accepted"); } catch (ArgumentException) { }
                Check(server.Calls == beforeOAuthInvalid, "Invalid OAuth reached network");
                server.Handle = async request => {
                    Check(request.RequestUri.AbsolutePath == "/rest/v1/rpc/pokechi_sync", "Wrong RPC endpoint");
                    Check(request.Headers.Authorization.Parameter == "fake-access", "Missing account token");
                    var body = json.Deserialize<Dictionary<string, object>>(await request.Content.ReadAsStringAsync());
                    Check((string)body["p_mode"] == "gen5-test" && Convert.ToInt64(body["p_expected_revision"]) == 7, "Mode/revision lost");
                    Check(!body.ContainsKey("user_id"), "Client must not choose server row owner");
                    return Reply("{\"accepted\":false,\"revision\":8,\"snapshot\":{}}");
                };
                var result = await api.CompareAndSet("gen5-test", 7, new { version = 1 }, session, CancellationToken.None);
                Check(result.Contains("false"), "Conflict response lost");
                server.Handle = async request => {
                    Check(request.RequestUri.AbsolutePath == "/rest/v1/rpc/pokechi_sync_v2", "Wrong V2 RPC endpoint");
                    var body = json.Deserialize<Dictionary<string, object>>(await request.Content.ReadAsStringAsync());
                    Check((string)body["p_mode"] == "normal" && Convert.ToInt64(body["p_expected_revision"]) == -1 &&
                        body["p_snapshot"] == null, "Initial V2 check must not upload progress");
                    return Reply("{\"accepted\":false,\"revision\":2,\"snapshot\":{}}");
                };
                Check((await api.SynchronizeV2("normal", -1, null, session, CancellationToken.None)).Contains("snapshot"),
                    "V2 revision check response lost");
                server.Handle = async request => {
                    Check(request.RequestUri.AbsolutePath == "/rest/v1/rpc/pokechi_claim_reward" &&
                        request.Headers.Authorization.Parameter == "fake-access", "Reward claim must use authenticated RPC");
                    var body = json.Deserialize<Dictionary<string, object>>(await request.Content.ReadAsStringAsync());
                    Check(body.Count == 1 && ((System.Collections.IList)body["p_keys"]).Count == 3 && !body.ContainsKey("user_id"),
                        "Reward claim must not choose the account owner");
                    return Reply("{\"keys\":[\"snivy\",\"tepig\",\"oshawott\"],\"revealed\":false}");
                };
                Check((await api.ClaimReward(new[] { "snivy", "tepig", "oshawott" }, session, CancellationToken.None)).Contains("oshawott"),
                    "Reward claim response lost");
                server.Handle = request => {
                    Check(request.RequestUri.AbsolutePath == "/rest/v1/rpc/pokechi_finish_reward" &&
                        request.Headers.Authorization.Parameter == "fake-access", "Reward completion must use authenticated RPC");
                    return Task.FromResult(Reply("{\"revealed\":true}"));
                };
                Check((await api.FinishReward(session, CancellationToken.None)).Contains("true"), "Reward completion response lost");
                int before = server.Calls;
                try { await api.Fetch("invalid", session, CancellationToken.None); throw new Exception("Accepted bad mode"); }
                catch (ArgumentException) { }
                try { await api.Fetch("normal", null, CancellationToken.None); throw new Exception("Accepted missing account"); }
                catch (InvalidOperationException) { }
                Check(server.Calls == before, "Invalid request reached server");
                server.Handle = request => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized) { Content = new StringContent("private-token-response") });
                try { await api.Fetch("normal", session, CancellationToken.None); throw new Exception("Accepted 401"); }
                catch (CloudRequestException ex) { Check(ex.StatusCode == 401 && !ex.ToString().Contains("private-token-response"), "Sensitive error leaked"); }
                server.Handle = request => Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent("{\"code\":\"email_not_confirmed\",\"message\":\"private-token-response\"}") });
                try { await api.Fetch("normal", session, CancellationToken.None); throw new Exception("Accepted auth error"); }
                catch (CloudRequestException ex) { Check(ex.Message.Contains("인증 링크") && !ex.ToString().Contains("private-token-response"), "Auth explanation leaked response or lost reason"); }
                var cancelled = new CancellationTokenSource(); cancelled.Cancel();
                try { await api.Fetch("normal", session, cancelled.Token); throw new Exception("Cancellation ignored"); }
                catch (OperationCanceledException) { }
            }
        }
        static int Main()
        {
            try { Run().GetAwaiter().GetResult(); Console.WriteLine("PASS: mocked login, account headers, CAS conflict, mode/session validation, error redaction and cancellation. Live server not tested."); return 0; }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }
    }
}
