using System;
using System.Linq;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
namespace PokechiDesktop
{
    internal static class CloudProgressTests
    {
        static bool Equal(CloudProgress a, CloudProgress b)
        {
            return a.Discovered.SetEquals(b.Discovered) && a.Shiny.SetEquals(b.Shiny) &&
                a.Experience.Count == b.Experience.Count && a.Experience.All(x => b.Experience.ContainsKey(x.Key) && b.Experience[x.Key] == x.Value);
        }
        static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
        static int Main(string[] args)
        {
            try
            {
                var catalog = new PokemonCatalog(args[0]);
                string path = catalog.PickPath("snivy", null).Id;
                var paired = new PetState { ActivePath = path, ActiveKey = "snivy", Stage = 1, Xp = 100 };
                paired.DiscoveredKeys.Add("snivy"); paired.ShinyKeys.Add("snivy");
                paired.ColorProgress[PetState.ColorProgressId(path, false)] = new PokemonProgress { Key = "snivy", Xp = 100 };
                paired.ColorProgress[PetState.ColorProgressId(path, true)] = new PokemonProgress { Key = "snivy", Xp = 300, IsShiny = true };
                var pairedSnapshot = CloudProgress.Capture(paired, catalog);
                Check(pairedSnapshot.Experience[CloudProgress.ProgressId(path, "snivy", false, false)] == 100 &&
                      pairedSnapshot.Experience[CloudProgress.ProgressId(path, "snivy", true, false)] == 300,
                      "Both local color progress records must upload independently");
                var pairedRestored = new PetState { ActivePath = path, ActiveKey = "snivy", Stage = 1 };
                CloudStateBridge.Apply(pairedRestored, pairedSnapshot, catalog);
                Check(pairedRestored.ColorProgress[PetState.ColorProgressId(path, false)].Xp == 100 &&
                      pairedRestored.ColorProgress[PetState.ColorProgressId(path, true)].Xp == 300,
                      "Cloud merge must restore both color progress records");
                var alolaPath = catalog.PickPath("raichu_alola", null);
                Check(alolaPath != null && alolaPath.IndexOf("raichu_alola") == 1,
                      "Gen7 Alolan branch is unavailable to cloud progress");
                var alola = new PetState { ActivePath = alolaPath.Id, ActiveKey = "raichu_alola",
                    Stage = 2, ActiveShiny = true, Xp = 27 };
                alola.ShinyKeys.Add("raichu_alola");
                alola.ColorProgress[PetState.ColorProgressId(alolaPath.Id, false)] =
                    new PokemonProgress { Key = "raichu_alola", Xp = 13 };
                alola.ColorProgress[PetState.ColorProgressId(alolaPath.Id, true)] =
                    new PokemonProgress { Key = "raichu_alola", Xp = 27, IsShiny = true };
                var alolaSnapshot = CloudProgress.Capture(alola, catalog);
                var alolaParsed = CloudSyncProtocol.Parse(CloudSyncProtocol.Serialize(alolaSnapshot), catalog, "normal");
                Check(alolaParsed.Discovered.Contains("raichu_alola") && alolaParsed.Shiny.Contains("raichu_alola") &&
                      alolaParsed.Experience[CloudProgress.ProgressId(alolaPath.Id, "raichu_alola", false, false)] == 13 &&
                      alolaParsed.Experience[CloudProgress.ProgressId(alolaPath.Id, "raichu_alola", true, false)] == 27,
                      "Gen7 Alolan form/color progress was lost in account snapshot");
                var alolaRestored = new PetState { ActivePath = alolaPath.Id, ActiveKey = "raichu_alola",
                    Stage = 2, ActiveShiny = true };
                CloudStateBridge.Apply(alolaRestored, alolaParsed, catalog);
                CloudStateBridge.RestoreSelection(alolaRestored, alolaParsed, catalog);
                Check(alolaRestored.ActiveKey == "raichu_alola" && alolaRestored.ActiveShiny &&
                      alolaRestored.Xp == 0 && alolaRestored.DiscoveredKeys.Contains("raichu_alola") &&
                      alolaRestored.ShinyKeys.Contains("raichu_alola") &&
                      alolaRestored.ColorProgress[PetState.ColorProgressId(alolaPath.Id, false)].Xp == 0,
                      "Gen7 final Alolan form/color selection was not restored or XP was not capped");
                try { CloudSyncProtocol.Parse(CloudSyncProtocol.Serialize(alolaSnapshot), catalog, "gen5-test");
                    throw new Exception("Gen7 progress entered Gen5-only mode"); }
                catch (InvalidDataException) { }
                var rowletPath = catalog.PickPath("rowlet", null);
                var rowlet = new PetState { ActivePath = rowletPath.Id, ActiveKey = "rowlet",
                    Stage = 1, ActiveShiny = true, Xp = 27 };
                rowlet.ShinyKeys.Add("rowlet");
                rowlet.ColorProgress[PetState.ColorProgressId(rowletPath.Id, false)] =
                    new PokemonProgress { Key = "rowlet", Xp = 13 };
                rowlet.ColorProgress[PetState.ColorProgressId(rowletPath.Id, true)] =
                    new PokemonProgress { Key = "rowlet", Xp = 27, IsShiny = true };
                var rowletParsed = CloudSyncProtocol.Parse(
                    CloudSyncProtocol.Serialize(CloudProgress.Capture(rowlet, catalog)), catalog, "normal");
                var rowletRestored = new PetState { ActivePath = rowletPath.Id, ActiveKey = "rowlet",
                    Stage = 1, ActiveShiny = true };
                CloudStateBridge.Apply(rowletRestored, rowletParsed, catalog);
                CloudStateBridge.RestoreSelection(rowletRestored, rowletParsed, catalog);
                Check(rowletRestored.ActiveKey == "rowlet" && rowletRestored.ActiveShiny &&
                      rowletRestored.Xp == 27 && rowletRestored.DiscoveredKeys.Contains("rowlet") &&
                      rowletRestored.ShinyKeys.Contains("rowlet") &&
                      rowletRestored.ColorProgress[PetState.ColorProgressId(rowletPath.Id, false)].Xp == 13,
                      "Gen7 evolving form/color XP was not restored");
                var aState = new PetState { ActivePath = path, ActiveKey = "snivy", Stage = 1, Xp = 80 };
                aState.DiscoveredKeys.Add("snivy");
                var bState = new PetState { ActivePath = path, ActiveKey = "servine", Stage = 2, Xp = 20, ActiveShiny = true };
                bState.DiscoveredKeys.Add("servine"); bState.ShinyKeys.Add("servine");
                var a = CloudProgress.Capture(aState, catalog);
                var b = CloudProgress.Capture(bState, catalog);
                var merged = CloudProgress.Merge(a, b);
                Check(merged.Discovered.SetEquals(new[] { "snivy", "servine" }), "Discoveries lost");
                Check(merged.Shiny.Contains("servine") && merged.Experience.Count == 2, "Color/stage progress lost");
                Check(Equal(merged, CloudProgress.Merge(b, a)), "Order-dependent merge");
                Check(Equal(merged, CloudProgress.Merge(merged, a)), "Retry changed progress");
                var egg = CloudProgress.Capture(new PetState { ActivePath = path, HatchKey = "snivy", Xp = 400 }, catalog);
                Check(Equal(CloudProgress.Merge(merged, egg), CloudProgress.Merge(a, CloudProgress.Merge(b, egg))), "Associativity failed");
                Check(aState.Xp == 80 && aState.DiscoveredKeys.Count == 1, "Capture mutated local state");
                string id = CloudProgress.ProgressId(path, "snivy", false, false);
                var stale = new CloudProgress(); stale.Put(id, 1);
                Check(CloudProgress.Merge(a, stale).Experience[id] == 80, "Stale device regressed XP");
                Check(CloudProgress.Merge(merged, egg).Experience.Count == 3, "Egg progress lost");
                var display = new PetState { ActivePath = path, ActiveKey = "snivy", Stage = 1, Xp = 90, Left = 123, Top = 456, Total = 789, AutoReroll = true };
                CloudStateBridge.Apply(display, merged, catalog);
                Check(display.ActiveKey == "snivy" && display.Xp == 90, "Shiny remote overwrote normal active progress");
                Check(display.DiscoveredKeys.Contains("servine") && display.ShinyKeys.Contains("servine"), "Remote discovery missing from app state");
                var evolved = new CloudProgress(); evolved.Put(CloudProgress.ProgressId(path, "servine", false, false), 210);
                Check(CloudStateBridge.Apply(display, evolved, catalog), "Evolution did not request sprite refresh");
                Check(display.Stage == 2 && display.ActiveKey == "servine" && display.Xp == 210, "Remote evolution not applied");
                CloudStateBridge.Apply(display, a, catalog);
                Check(display.Stage == 2 && display.Xp == 210, "Stale upload reversed evolution");
                Check(display.Left == 123 && display.Top == 456 && display.Total == 789 && display.AutoReroll, "Local presentation/settings changed");
                var growingEgg = new PetState { ActivePath = path, HatchKey = "snivy", Stage = 0, Xp = 20 };
                CloudStateBridge.Apply(growingEgg, egg, catalog);
                Check(growingEgg.Stage == 0 && growingEgg.Xp == 400, "Egg XP not applied");
                CloudStateBridge.Apply(growingEgg, evolved, catalog);
                Check(growingEgg.Stage == 2 && growingEgg.Xp == 210, "Remote hatch/evolution not applied");
                var viewOnly = new PetState { ActivePath = path, ActiveKey = "snivy", Stage = 1, CanGain = 0 };
                CloudStateBridge.Apply(viewOnly, evolved, catalog);
                Check(viewOnly.ActiveKey == "snivy", "Dex selection forced to evolve");
                display.ActiveShiny = true;
                CloudStateBridge.RestoreSelection(display, merged, catalog);
                Check(display.Xp == 20, "Shiny selection did not restore its own XP");
                display.ActiveShiny = false;
                CloudStateBridge.RestoreSelection(display, evolved, catalog);
                Check(display.Xp == 210, "Normal selection did not restore its own XP");
                Check(Equal(merged, CloudSyncProtocol.Parse(CloudSyncProtocol.Serialize(merged), catalog, "normal")), "JSON round-trip lost progress");
                Check(CloudSyncProtocol.Parse("{}", catalog, "normal").Discovered.Count == 0, "Initial snapshot rejected");
                foreach (string invalid in new[] { "null", "[]", "{\"version\":2}", "{\"version\":1,\"discovered\":[\"unknown\"],\"shiny\":[],\"experience\":{}}" })
                {
                    try { CloudSyncProtocol.Parse(invalid, catalog, "normal"); throw new Exception("Invalid JSON accepted"); }
                    catch (InvalidDataException) { }
                }
                var oldGeneration = new CloudProgress(); oldGeneration.Discovered.Add("bulbasaur");
                try { CloudSyncProtocol.Parse(CloudSyncProtocol.Serialize(oldGeneration), catalog, "gen5-test"); throw new Exception("Normal progress entered test mode"); }
                catch (InvalidDataException) { }
                int requests = 0;
                var json = new JavaScriptSerializer();
                var synced = CloudSyncProtocol.Synchronize(a, catalog, "normal", (revision, snapshot, token) => {
                    requests++;
                    if (requests == 1) {
                        Check(revision == 0, "Initial CAS revision");
                        return Task.FromResult(json.Serialize(new { accepted = false, revision = 3, snapshot = CloudSyncProtocol.Encode(b) }));
                    }
                    Check(revision == 3, "Did not retry current revision");
                    Check(Equal(CloudSyncProtocol.Parse(json.Serialize(snapshot), catalog, "normal"), merged), "Retry overwrote other PC progress");
                    return Task.FromResult(json.Serialize(new { accepted = true, revision = 4, snapshot = snapshot }));
                }, CancellationToken.None).GetAwaiter().GetResult();
                Check(requests == 2 && Equal(synced, merged), "Concurrent sync lost progress");
                Check(a.Experience[id] == 80 && a.Discovered.Count == 1, "Sync mutated caller snapshot");
                requests = 0;
                try {
                    CloudSyncProtocol.Synchronize(a, catalog, "normal", (revision, snapshot, token) => {
                        requests++; return Task.FromResult(json.Serialize(new { accepted = false, revision = revision + 1, snapshot = CloudSyncProtocol.Encode(b) }));
                    }, CancellationToken.None).GetAwaiter().GetResult();
                    throw new Exception("Unbounded contention accepted");
                } catch (IOException) { Check(requests == 8, "Retry limit failed"); }
                Console.WriteLine("PASS: offline snapshot merge, Gen7 Alolan form/shiny and Rowlet XP, Gen5 isolation, stale-device replay, commutativity, idempotence and associativity. Network sync not tested.");
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }
    }
}
