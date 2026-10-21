using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace PokechiDesktop
{
    // Only the Windows account that wrote these files can decrypt them. Scope
    // also separates backend projects; UUID and mode separate player records.
    internal sealed class CloudLocalStore
    {
        private readonly string root;
        private readonly string scope;
        private readonly byte[] entropy;
        private const string RewardId = "2026-10-shiny-3";
        internal CloudLocalStore(string dataDirectory, string serverUrl)
        {
            Uri uri;
            if (!Uri.TryCreate(serverUrl, UriKind.Absolute, out uri) || uri.Scheme != "https" ||
                !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
                throw new ArgumentException("Invalid server URL");
            using (var sha = SHA256.Create()) entropy = sha.ComputeHash(Encoding.UTF8.GetBytes(uri.AbsoluteUri.TrimEnd('/')));
            scope = BitConverter.ToString(entropy).Replace("-", "").ToLowerInvariant();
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

        private string RewardPath(string userId)
        {
            return Path.Combine(root, User(userId), "reward-" + RewardId + ".bin");
        }

        private T WithRewardLock<T>(Func<T> action)
        {
            using (var mutex = new Mutex(false, @"Local\PokechiReward-" + scope))
            {
                bool acquired = false;
                try
                {
                    try { acquired = mutex.WaitOne(TimeSpan.FromSeconds(10)); }
                    catch (AbandonedMutexException) { acquired = true; }
                    if (!acquired) throw new IOException("선물 저장소가 사용 중입니다. 잠시 후 다시 시도해 주세요.");
                    return action();
                }
                finally { if (acquired) mutex.ReleaseMutex(); }
            }
        }

        private static void ValidateReward(UpdateRewardReceipt receipt, PokemonCatalog catalog)
        {
            if (receipt == null || receipt.Keys == null || receipt.Keys.Length != 3 ||
                receipt.Keys.Any(key => key == null || catalog.Get(key) == null || catalog.Get(key).Key != key) ||
                receipt.Keys.Select(key => catalog.Get(key).Number).Distinct().Count() != 3)
                throw new ArgumentException("선물 포켓몬 3종의 기록이 올바르지 않습니다.");
        }

        internal UpdateRewardReceipt LoadReward(string userId, PokemonCatalog catalog)
        {
            return ReadWithBackup(RewardPath(userId), value => {
                var data = new JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string, object>>(value);
                object id, keysValue, revealed;
                if (data == null || !data.TryGetValue("id", out id) || id as string != RewardId ||
                    !data.TryGetValue("keys", out keysValue) || !(keysValue is IList) ||
                    !data.TryGetValue("revealed", out revealed) || !(revealed is bool))
                    throw new ArgumentException("선물 수령 기록 형식이 올바르지 않습니다.");
                var receipt = new UpdateRewardReceipt {
                    Keys = ((IList)keysValue).Cast<object>().Select(item => item as string).ToArray(),
                    Revealed = (bool)revealed
                };
                ValidateReward(receipt, catalog);
                return receipt;
            });
        }

        private void SaveReward(string userId, UpdateRewardReceipt receipt)
        {
            Write(RewardPath(userId), new JavaScriptSerializer().Serialize(
                new { id = RewardId, keys = receipt.Keys, revealed = receipt.Revealed }));
        }

        internal UpdateRewardReceipt ClaimReward(string userId, string[] proposedKeys,
            UpdateRewardReceipt legacy, PokemonCatalog catalog)
        {
            return WithRewardLock(() => {
                var existing = LoadReward(userId, catalog);
                if (existing != null) return existing;
                var receipt = new UpdateRewardReceipt { Keys = proposedKeys, Revealed = false };
                ValidateReward(receipt, catalog);
                if (legacy != null)
                {
                    ValidateReward(legacy, catalog);
                    string ownerPath = Path.Combine(root, "reward-" + RewardId + "-legacy-owner.bin");
                    string owner = ReadWithBackup(ownerPath, value => {
                        Guid parsed;
                        if (!Guid.TryParse(value, out parsed)) throw new ArgumentException("이전 선물 연결 기록이 올바르지 않습니다.");
                        return parsed.ToString("D");
                    });
                    if (owner == null)
                    {
                        owner = User(userId);
                        Write(ownerPath, owner);
                    }
                    if (owner == User(userId)) receipt = legacy;
                }
                SaveReward(userId, receipt);
                return LoadReward(userId, catalog);
            });
        }

        internal UpdateRewardReceipt FinishReward(string userId, PokemonCatalog catalog)
        {
            return WithRewardLock(() => {
                var receipt = LoadReward(userId, catalog);
                if (receipt == null) throw new InvalidOperationException("수령하지 않은 선물입니다.");
                if (!receipt.Revealed)
                {
                    receipt.Revealed = true;
                    SaveReward(userId, receipt);
                }
                return receipt;
            });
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

        internal void ForgetAccount(string userId)
        {
            string directory = Path.Combine(root, User(userId));
            if (!Directory.Exists(directory)) return;
            // Called only after verified server-side deletion. Other accounts/backups are untouched.
            foreach (string file in Directory.GetFiles(directory, "*", SearchOption.TopDirectoryOnly)) File.Delete(file);
            Directory.Delete(directory, false);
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
