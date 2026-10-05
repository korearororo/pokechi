using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace PokechiDesktop
{
    // Only the Windows account that wrote these files can decrypt them. Scope
    // also separates backend projects; UUID and mode separate player records.
    internal sealed class CloudLocalStore
    {
        private readonly string root;
        private readonly byte[] entropy;
        internal CloudLocalStore(string dataDirectory, string serverUrl)
        {
            Uri uri;
            if (!Uri.TryCreate(serverUrl, UriKind.Absolute, out uri) || uri.Scheme != "https" ||
                !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
                throw new ArgumentException("Invalid server URL");
            using (var sha = SHA256.Create()) entropy = sha.ComputeHash(Encoding.UTF8.GetBytes(uri.AbsoluteUri.TrimEnd('/')));
            string scope = BitConverter.ToString(entropy).Replace("-", "").ToLowerInvariant();
            root = Path.Combine(dataDirectory, "cloud", scope);
        }

        private static string User(string userId)
        {
            Guid id;
            if (!Guid.TryParse(userId, out id)) throw new ArgumentException("Invalid account ID");
            return id.ToString("D");
        }
        private string ProgressPath(string userId, string mode)
        {
            if (mode != "normal" && mode != "gen5-test") throw new ArgumentException("Invalid sync mode");
            return Path.Combine(root, User(userId), mode + ".bin");
        }

        internal void SaveProgress(string userId, string mode, CloudProgress progress)
        {
            Write(ProgressPath(userId, mode), CloudSyncProtocol.Serialize(progress));
        }
        internal string PetStatePath(string userId, string mode)
        {
            return ProgressPath(userId, mode) + ".state.txt";
        }
        internal CloudProgress LoadProgress(string userId, string mode, PokemonCatalog catalog)
        {
            string path = ProgressPath(userId, mode);
            return ReadWithBackup(path, value => CloudSyncProtocol.Parse(value, catalog, mode));
        }

        internal void SaveSession(CloudSession session)
        {
            if (session == null || string.IsNullOrWhiteSpace(session.RefreshToken)) throw new ArgumentException("Missing session");
            string id = User(session.UserId);
            // Access tokens are short-lived and stay in memory. Passwords never enter this store.
            Write(Path.Combine(root, "session.bin"), new JavaScriptSerializer().Serialize(new { userId = id, refreshToken = session.RefreshToken }));
        }
        internal CloudSession LoadSession()
        {
            return ReadWithBackup(Path.Combine(root, "session.bin"), value => {
                var data = new JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string, string>>(value);
                string userId, token;
                if (data == null || !data.TryGetValue("userId", out userId) || !data.TryGetValue("refreshToken", out token) || string.IsNullOrWhiteSpace(token))
                    throw new InvalidDataException("로그인 저장 정보를 읽을 수 없습니다.");
                return new CloudSession { UserId = User(userId), RefreshToken = token };
            });
        }
        internal void ClearSession()
        {
            string path = Path.Combine(root, "session.bin");
            File.Delete(path); File.Delete(path + ".bak");
        }

        private T ReadWithBackup<T>(string path, Func<string, T> decode) where T : class
        {
            Exception failure = null;
            foreach (string candidate in new[] { path, path + ".bak" })
            {
                if (!File.Exists(candidate)) continue;
                try
                {
                    if (new FileInfo(candidate).Length > CloudSyncProtocol.MaxBytes + 16384) throw new InvalidDataException("저장 데이터 크기 오류");
                    byte[] encrypted = File.ReadAllBytes(candidate);
                    byte[] plain = ProtectedData.Unprotect(encrypted, entropy, DataProtectionScope.CurrentUser);
                    try { return decode(Encoding.UTF8.GetString(plain)); }
                    finally { Array.Clear(plain, 0, plain.Length); }
                }
                catch (Exception ex)
                {
                    if (!(ex is IOException || ex is CryptographicException || ex is ArgumentException || ex is InvalidOperationException)) throw;
                    failure = ex;
                }
            }
            if (failure != null) throw new InvalidDataException("계정 저장을 복원하지 못했습니다. 원본 파일은 보존했습니다.", failure);
            return null;
        }

        private void Write(string path, string value)
        {
            byte[] plain = Encoding.UTF8.GetBytes(value);
            if (plain.Length > CloudSyncProtocol.MaxBytes) throw new InvalidDataException("저장 데이터 크기 오류");
            byte[] encrypted;
            try { encrypted = ProtectedData.Protect(plain, entropy, DataProtectionScope.CurrentUser); }
            finally { Array.Clear(plain, 0, plain.Length); }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(encrypted, 0, encrypted.Length); stream.Flush(true);
                }
                if (File.Exists(path)) File.Replace(temporary, path, path + ".bak");
                else File.Move(temporary, path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
