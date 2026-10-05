using System;
using System.IO;
using System.Linq;
using System.Text;

namespace PokechiDesktop
{
    internal static class CloudStoreTests
    {
        static void Check(bool value, string message) { if (!value) throw new Exception(message); }
        static int Main(string[] args)
        {
            try
            {
                string folder = Path.Combine(args[0], "diagnostics", "cloud-store-" + Guid.NewGuid().ToString("N"), "한글 사용자");
                const string url = "https://example.supabase.co";
                const string user = "11111111-2222-3333-4444-555555555555";
                const string other = "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee";
                var catalog = new PokemonCatalog(args[0]);
                var store = new CloudLocalStore(folder, url);
                Check(store.LoadSession() == null && store.LoadProgress(user, "normal", catalog) == null, "Missing state not empty");
                store.SaveSession(new CloudSession { UserId = user, RefreshToken = "fake-refresh-secret", AccessToken = "fake-access-secret" });
                var progress = new CloudProgress(); progress.Discovered.Add("snivy");
                store.SaveProgress(user, "normal", progress);
                var restarted = new CloudLocalStore(folder, url + "/");
                Check(restarted.LoadSession().RefreshToken == "fake-refresh-secret" && restarted.LoadSession().AccessToken == null, "Session persistence incorrect");
                Check(restarted.LoadProgress(user, "normal", catalog).Discovered.Contains("snivy"), "Progress not restored");
                Check(restarted.LoadProgress(other, "normal", catalog) == null, "Account leak");
                Check(restarted.LoadProgress(user, "gen5-test", catalog) == null, "Mode leak");
                Check(new CloudLocalStore(folder, "https://another.supabase.co").LoadSession() == null, "Backend session leak");
                foreach (string file in Directory.GetFiles(folder, "*.bin", SearchOption.AllDirectories))
                {
                    string bytes = Encoding.UTF8.GetString(File.ReadAllBytes(file));
                    Check(!bytes.Contains("fake-refresh-secret") && !bytes.Contains("fake-access-secret") && !bytes.Contains("snivy"), "Plaintext data persisted");
                }
                progress.Discovered.Add("servine"); store.SaveProgress(user, "normal", progress);
                string primary = Directory.GetFiles(folder, "normal.bin", SearchOption.AllDirectories).Single();
                File.WriteAllText(primary, "simulated-corruption");
                Check(store.LoadProgress(user, "normal", catalog).Discovered.SetEquals(new[] { "snivy" }), "Backup recovery failed");
                File.WriteAllText(primary + ".bak", "simulated-backup-corruption");
                try { store.LoadProgress(user, "normal", catalog); throw new Exception("Corruption silently reset state"); }
                catch (InvalidDataException) { }
                Check(File.ReadAllText(primary) == "simulated-corruption", "Damaged save overwritten");
                store.ClearSession();
                Check(store.LoadSession() == null && File.Exists(primary), "Logout erased progress or retained session");
                Check(Directory.GetFiles(folder, "*.tmp", SearchOption.AllDirectories).Length == 0, "Temporary files remain");
                Console.WriteLine("PASS: DPAPI store restart, account/mode/backend isolation, no plaintext token, backup recovery, corrupt-save preservation, logout. Isolated test directory only.");
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }
    }
}
