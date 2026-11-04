using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace PokechiDesktop
{
    internal sealed class CloudSession
    {
        internal string AccessToken;
        internal string RefreshToken;
        internal string UserId;
        internal DateTime ExpiresAt;
    }

    // Transport only: never writes saves, logs passwords, or contains an admin key.
    internal sealed class CloudApi : IDisposable
    {
        private readonly HttpClient http;
        private readonly Uri endpoint;
        private readonly string publicKey;
        private readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 2 * 1024 * 1024 };

        internal CloudApi(string url, string key, HttpMessageHandler handler = null)
        {
            // Framework csc targets older compatibility defaults (SSL3/TLS1).
            // Preserve OS-selected protocols when available; otherwise require
            // TLS 1.2 in this process. Certificate validation stays enabled.
            if (ServicePointManager.SecurityProtocol != (SecurityProtocolType)0)
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri) || uri.Scheme != "https" ||
                !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
                throw new ArgumentException("동기화 서버는 HTTPS 주소여야 합니다.");
            if (string.IsNullOrWhiteSpace(key) || key.StartsWith("sb_secret_", StringComparison.Ordinal))
                throw new ArgumentException("서버의 공개용 키가 필요합니다.");
            if (!(handler != null && key == "test-public-key")) ValidatePublicKey(key);
            endpoint = new Uri(uri.AbsoluteUri.TrimEnd('/') + "/"); publicKey = key;
            http = handler == null ? new HttpClient() : new HttpClient(handler);
            http.Timeout = TimeSpan.FromSeconds(20);
        }

        internal static void ValidatePublicKey(string key)
        {
            if (!string.IsNullOrWhiteSpace(key) && key.StartsWith("sb_publishable_", StringComparison.Ordinal) && key.Length > 15) return;
            try
            {
                var parts = key == null ? new string[0] : key.Split('.');
                if (parts.Length != 3) throw new FormatException();
                string payload = parts[1].Replace('-', '+').Replace('_', '/');
                payload = payload.PadRight((payload.Length + 3) / 4 * 4, '=');
                var data = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(Convert.FromBase64String(payload)));
                object role;
                if (data != null && data.TryGetValue("role", out role) && Convert.ToString(role) == "anon") return;
            }
            catch (Exception ex)
            {
                if (!(ex is FormatException || ex is ArgumentException || ex is InvalidOperationException)) throw;
            }
            throw new ArgumentException("앱에는 공개용 publishable 또는 anon 키만 사용할 수 있습니다.");
        }

        internal static Dictionary<string, string> ReadConfiguration(string path)
        {
            var config = new JavaScriptSerializer().Deserialize<Dictionary<string, string>>(System.IO.File.ReadAllText(path));
            if (config == null || config.Count != 2 || !config.ContainsKey("url") || !config.ContainsKey("publicKey"))
                throw new ArgumentException("앱 서버 설정에는 url과 publicKey만 넣어야 합니다.");
            using (var validate = new CloudApi(config["url"], config["publicKey"])) { }
            return config;
        }

        internal async Task<CloudSession> SignIn(string email, string password, CancellationToken cancellation)
        {
            return ReadSession(await Send("auth/v1/token?grant_type=password", HttpMethod.Post,
                new { email = email, password = password }, null, cancellation));
        }

        internal static string CreateCodeVerifier()
        {
            var bytes = new byte[32];
            using (var random = System.Security.Cryptography.RandomNumberGenerator.Create()) random.GetBytes(bytes);
            return Base64Url(bytes);
        }

        private static string Base64Url(byte[] bytes)
        {
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        private static void ValidateCodeVerifier(string verifier)
        {
            if (verifier == null || verifier.Length < 43 || verifier.Length > 128)
                throw new ArgumentException("Invalid PKCE verifier");
            foreach (char c in verifier)
                if (!(c >= 'a' && c <= 'z') && !(c >= 'A' && c <= 'Z') &&
                    !(c >= '0' && c <= '9') && c != '-' && c != '.' && c != '_' && c != '~')
                    throw new ArgumentException("Invalid PKCE verifier");
        }

        internal string GoogleAuthorizeUrl(Uri callback, string verifier)
        {
            ValidateCodeVerifier(verifier);
            // The desktop callback must stay on this computer. No tokens or
            // client secret belong in the browser authorization URL.
            if (callback == null || !callback.IsAbsoluteUri || callback.Scheme != "http" ||
                callback.Host != "127.0.0.1" || callback.IsDefaultPort ||
                callback.AbsolutePath == "/" || callback.UserInfo.Length != 0 ||
                callback.Query.Length != 0 || callback.Fragment.Length != 0)
                throw new ArgumentException("Invalid desktop callback");
            string challenge;
            using (var sha = System.Security.Cryptography.SHA256.Create())
                challenge = Base64Url(sha.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
            return new Uri(endpoint, "auth/v1/authorize").AbsoluteUri + "?provider=google&redirect_to=" +
                Uri.EscapeDataString(callback.AbsoluteUri) + "&code_challenge=" + challenge +
                "&code_challenge_method=s256&prompt=select_account";
        }

        internal async Task<CloudSession> ExchangeCode(string code, string verifier, CancellationToken cancellation)
        {
            ValidateCodeVerifier(verifier);
            if (string.IsNullOrWhiteSpace(code) || code.Length > 4096)
                throw new ArgumentException("Invalid authorization code");
            return ReadSession(await Send("auth/v1/token?grant_type=pkce", HttpMethod.Post,
                new { auth_code = code, code_verifier = verifier }, null, cancellation));
        }

        internal async Task<CloudSession> Refresh(string refreshToken, CancellationToken cancellation)
        {
            return ReadSession(await Send("auth/v1/token?grant_type=refresh_token", HttpMethod.Post,
                new { refresh_token = refreshToken }, null, cancellation));
        }

        internal Task<string> SignUp(string email, string password, CancellationToken cancellation)
        {
            return Send("auth/v1/signup", HttpMethod.Post, new { email = email, password = password }, null, cancellation);
        }

        internal Task<string> RecoverPassword(string email, CancellationToken cancellation)
        {
            return Send("auth/v1/recover", HttpMethod.Post, new { email = email }, null, cancellation);
        }

        internal Task<string> Fetch(string mode, CloudSession session, CancellationToken cancellation)
        {
            ValidateMode(mode);
            ValidateSession(session);
            return Send("rest/v1/pokechi_progress?mode=eq." + mode + "&select=revision,snapshot", HttpMethod.Get, null, session, cancellation);
        }

        internal Task<string> CompareAndSet(string mode, long revision, object snapshot, CloudSession session, CancellationToken cancellation)
        {
            ValidateMode(mode);
            ValidateSession(session);
            if (revision < 0) throw new ArgumentOutOfRangeException("revision");
            return Send("rest/v1/rpc/pokechi_sync", HttpMethod.Post,
                new { p_mode = mode, p_expected_revision = revision, p_snapshot = snapshot }, session, cancellation);
        }

        internal Task<string> SynchronizeV2(string mode, long revision, object snapshot, CloudSession session, CancellationToken cancellation)
        {
            ValidateMode(mode);
            ValidateSession(session);
            if (revision < -1 || (revision < 0 && snapshot != null)) throw new ArgumentOutOfRangeException("revision");
            return Send("rest/v1/rpc/pokechi_sync_v2", HttpMethod.Post,
                new { p_mode = mode, p_expected_revision = revision, p_snapshot = snapshot }, session, cancellation);
        }

        internal Task<string> ClaimReward(string[] keys, CloudSession session, CancellationToken cancellation)
        {
            ValidateSession(session);
            if (keys == null || keys.Length != 3) throw new ArgumentException("Three reward Pokemon are required");
            return Send("rest/v1/rpc/pokechi_claim_reward", HttpMethod.Post, new { p_keys = keys }, session, cancellation);
        }

        internal Task<string> FinishReward(CloudSession session, CancellationToken cancellation)
        {
            ValidateSession(session);
            return Send("rest/v1/rpc/pokechi_finish_reward", HttpMethod.Post, new Dictionary<string, object>(), session, cancellation);
        }

        internal async Task DeleteAccount(CloudSession session, CancellationToken cancellation)
        {
            ValidateSession(session);
            string response = await Send("functions/v1/pokechi-delete-account", HttpMethod.Post,
                new { confirmation = "delete-my-account" }, session, cancellation).ConfigureAwait(false);
            var data = json.Deserialize<Dictionary<string, object>>(response);
            object deleted, user;
            if (data == null || !data.TryGetValue("deleted", out deleted) || !(deleted is bool) || !(bool)deleted ||
                !data.TryGetValue("userId", out user) || !Equals(user, session.UserId))
                throw new InvalidOperationException("서버의 계정 삭제 완료를 확인하지 못했습니다.");
        }

        private static void ValidateMode(string mode)
        {
            if (mode != "normal" && mode != "gen5-test") throw new ArgumentException("Unknown sync mode");
        }

        private static void ValidateSession(CloudSession session)
        {
            Guid id;
            if (session == null || !Guid.TryParse(session.UserId, out id) || string.IsNullOrWhiteSpace(session.AccessToken))
                throw new InvalidOperationException("로그인이 필요합니다.");
        }

        private CloudSession ReadSession(string response)
        {
            var data = json.Deserialize<Dictionary<string, object>>(response);
            var user = data["user"] as Dictionary<string, object>;
            Guid id;
            string userId = user == null ? null : Convert.ToString(user["id"]);
            if (!Guid.TryParse(userId, out id)) throw new InvalidOperationException("로그인 응답의 계정 정보를 확인하지 못했습니다.");
            string access = Convert.ToString(data["access_token"]), refresh = Convert.ToString(data["refresh_token"]);
            if (string.IsNullOrEmpty(access) || string.IsNullOrEmpty(refresh)) throw new InvalidOperationException("로그인 토큰이 없습니다.");
            return new CloudSession { UserId = id.ToString(), AccessToken = access, RefreshToken = refresh,
                ExpiresAt = DateTime.UtcNow.AddSeconds(Convert.ToDouble(data["expires_in"])) };
        }

        private async Task<string> Send(string path, HttpMethod method, object body, CloudSession session, CancellationToken cancellation)
        {
            using (var request = new HttpRequestMessage(method, new Uri(endpoint, path)))
            {
                request.Headers.Add("apikey", publicKey);
                if (session != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
                if (body != null) request.Content = new StringContent(json.Serialize(body), Encoding.UTF8, "application/json");
                using (var response = await http.SendAsync(request, cancellation).ConfigureAwait(false))
                {
                    string content = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if (!response.IsSuccessStatusCode)
                    {
                        // Do not expose a response body that could contain session data.
                        string code = null;
                        try
                        {
                            var error = json.Deserialize<Dictionary<string, object>>(content);
                            object value;
                            if (error != null && (error.TryGetValue("error_code", out value) || error.TryGetValue("code", out value)))
                                code = Convert.ToString(value);
                        }
                        catch (ArgumentException) { }
                        catch (InvalidOperationException) { }
                        throw new CloudRequestException((int)response.StatusCode, code);
                    }
                    return content;
                }
            }
        }

        public void Dispose() { http.Dispose(); }
    }

    internal sealed class CloudRequestException : Exception
    {
        internal readonly int StatusCode;
        internal readonly string Code;
        internal CloudRequestException(int status, string code = null) : base(MessageFor(status, code)) { StatusCode = status; Code = code; }
        private static string MessageFor(int status, string code)
        {
            switch (code)
            {
                case "recent_login_required": return "계정 보호를 위해 다시 로그인한 뒤 탈퇴해 주세요.";
                case "deletion_unavailable": return "계정 삭제 서버가 아직 준비되지 않았습니다. 계정은 삭제되지 않았습니다.";
                case "invalid_credentials": return "이메일 또는 비밀번호가 올바르지 않습니다.";
                case "email_not_confirmed": return "메일함의 인증 링크를 먼저 확인해 주세요.";
                case "over_email_send_rate_limit": return "인증 메일 요청이 너무 많습니다. 잠시 후 다시 시도해 주세요.";
                case "over_request_rate_limit": return "요청이 너무 많습니다. 잠시 후 다시 시도해 주세요.";
                case "weak_password": return "더 긴 비밀번호를 사용해 주세요.";
                default: return "동기화 서버 요청 실패 (HTTP " + status + ")";
            }
        }
    }
}
