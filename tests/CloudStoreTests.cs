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
                string folder = Path.Combine(args[0], "diagnostics", "r" + Guid.NewGuid().ToString("N").Substring(0, 8), "한글 사용자");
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
                string[] firstKeys = { "bulbasaur", "charmander", "squirtle" };
                var gift = store.ClaimReward(user, firstKeys, null, catalog);
                Check(!gift.Revealed && gift.Keys.SequenceEqual(firstKeys), "First local account reward was not saved");
                var resumed = restarted.ClaimReward(user, new[] { "snivy", "tepig", "oshawott" }, null, catalog);
                Check(resumed.Keys.SequenceEqual(firstKeys), "Reinstall changed the account reward selection");
                string accountStatePath = store.PetStatePath(user, "normal");
                var accountState = PetState.Load(accountStatePath, catalog);
                Check(UpdateRewardManager.ApplyReceipt(accountState, gift, accountStatePath, catalog), "Reward did not discover shiny Pokemon");
                var restoredState = PetState.Load(accountStatePath, catalog);
                Check(restoredState.UpdateRewardClaimed && firstKeys.All(key => restoredState.ShinyKeys.Contains(key)),
                    "Account reward did not survive restart");
                Check(!UpdateRewardManager.ApplyReceipt(restoredState, resumed, accountStatePath, catalog),
                    "Replayed claim added a duplicate reward");
                store.FinishReward(user, catalog);
                Check(restarted.LoadReward(user, catalog).Revealed, "Completed boxes reopened after restart");
                var secondGift = store.ClaimReward(other, new[] { "snivy", "tepig", "oshawott" }, null, catalog);
                Check(!secondGift.Revealed && secondGift.Keys[0] == "snivy", "Other account reused the first account reward");
                Check(new CloudLocalStore(folder, "https://another.supabase.co").LoadReward(user, catalog) == null,
                    "Reward leaked to another backend");
                string legacyFolder = Path.Combine(folder, "legacy");
                Directory.CreateDirectory(legacyFolder);
                File.WriteAllLines(Path.Combine(legacyFolder, "update-reward-shiny-2026-10.claim"),
                    new[] { "2026-10", "shown=1", Path.Combine(legacyFolder, "state.txt"), "bulbasaur", "charmander", "squirtle" });
                var legacy = UpdateRewardManager.LegacyReceipt(legacyFolder, catalog);
                var legacyStore = new CloudLocalStore(legacyFolder, url);
                var migrated = legacyStore.ClaimReward(user, new[] { "snivy", "tepig", "oshawott" }, legacy, catalog);
                Check(migrated.Revealed && migrated.Keys.SequenceEqual(firstKeys), "Earlier gift was not linked to the first account");
                var independent = legacyStore.ClaimReward(other, new[] { "snivy", "tepig", "oshawott" }, legacy, catalog);
                Check(!independent.Revealed && independent.Keys[0] == "snivy", "Earlier device gift leaked into another account");
                foreach (string file in Directory.GetFiles(folder, "*.bin", SearchOption.AllDirectories))
                {
                    string bytes = Encoding.UTF8.GetString(File.ReadAllBytes(file));
                    Check(!bytes.Contains("fake-refresh-secret") && !bytes.Contains("fake-access-secret") &&
                        !bytes.Contains("snivy") && !bytes.Contains("bulbasaur"), "Plaintext data persisted");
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
                Console.WriteLine("PASS: DPAPI store, account-scoped local reward, interrupted/repeated claim, legacy migration, encrypted persistence, backup recovery, logout. Isolated test directory only.");
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }
    }
}
