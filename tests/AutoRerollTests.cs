using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace PokechiDesktop
{
    internal static class AutoRerollTests
    {
        private static int checks;
        private static void Check(bool ok, string message) { checks++; if (!ok) throw new Exception(message); }
        private static object Call(PetWindow window, string method, params object[] args)
        { return typeof(PetWindow).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, args); }
        private static PetState State(PetWindow window)
        { return (PetState)typeof(PetWindow).GetField("state", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window); }
        private static string root;
        private static string folder;
        private static PokemonCatalog catalog;
        private static void WithWindow(PetState seed, Action<PetWindow, string> check)
        {
            string path = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".txt");
            seed.Save(path);
            using (var window = new PetWindow(root, path, false))
            {
                window.Show();
                try { check(window, path); }
                finally { window.Close(); }
            }
        }
        private static PetState Seed(string key, bool enabled)
        {
            var path = catalog.PickPath(key, null);
            var state = new PetState { Stage = path.IndexOf(key) + 1, ActiveKey = key, HatchKey = key, ActivePath = path.Id, AutoReroll = enabled };
            state.DiscoveredKeys.Add(key);
            return state;
        }
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            root = Directory.GetCurrentDirectory();
            folder = Path.Combine(Path.GetTempPath(), "pokechi-auto-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            catalog = new PokemonCatalog(root);
            var later = DateTime.UtcNow.AddMinutes(1);
            WithWindow(Seed("venusaur", false), (window, file) => {
                Check(window.Controls.OfType<PetActionButton>().Count() == 4, "All four accessible buttons must exist");
                window.ProcessAutoReroll(later);
                Check(State(window).ActiveKey == "venusaur", "OFF retains completed Pokemon");
                Call(window, "ToggleAutoReroll");
                var state = State(window);
                Check(state.AutoReroll && state.AutoRerollPending, "Turning ON schedules completed growth");
                window.ProcessAutoReroll(DateTime.UtcNow);
                Check(state.Stage > 0, "Wait the full display interval");
                window.ProcessAutoReroll(later);
                Check(state.Stage == 0 && !state.AutoRerollPending, "Completion advances to one egg");
                string egg = state.HatchKey;
                window.ProcessAutoReroll(later.AddDays(1));
                Check(state.HatchKey == egg, "No repeated reroll for an egg");
                var saved = PetState.Load(file, catalog);
                Check(saved.AutoReroll && saved.Stage == 0 && saved.Progress.Values.Any(p=>p.Key == "venusaur"), "Save preserves setting, completed growth and new egg");
            });
            var single = Seed("ditto", true);
            single.Stage = 0; single.ActiveKey = ""; single.Xp = 499; single.HatchShiny = true; single.DiscoveredKeys.Clear();
            WithWindow(single, (window, file) => {
                Call(window, "OnTyped");
                var state = State(window);
                Check(state.ActiveKey == "ditto" && state.AutoRerollPending, "Single-stage hatch schedules reroll");
                window.ProcessAutoReroll(later);
                Check(state.Stage == 0 && state.DiscoveredKeys.Contains("ditto") && state.ShinyKeys.Contains("ditto"), "Shiny discovery survives automatic reroll");
            });
            var final = Seed("ivysaur", true); final.Xp = 1999;
            WithWindow(final, (window, file) => {
                Call(window, "OnTyped");
                Check(State(window).ActiveKey == "venusaur" && State(window).AutoRerollPending, "Final evolution schedules reroll");
                Call(window, "ToggleAutoReroll");
                window.ProcessAutoReroll(later);
                Check(State(window).ActiveKey == "venusaur" && !State(window).AutoRerollPending, "Turning OFF cancels countdown");
            });
            var pending = Seed("ditto", true); pending.AutoRerollPending = true;
            WithWindow(pending, (window, file) => {
                window.ProcessAutoReroll(DateTime.UtcNow);
                Check(State(window).ActiveKey == "ditto", "Restart gives a fresh viewing interval");
                Call(window, "SelectPokemonFromPokedex", "ditto", false);
                window.ProcessAutoReroll(later);
                Check(State(window).ActiveKey == "ditto" && !State(window).AutoRerollPending, "Dex selection cancels pending reroll");
                var saved = PetState.Load(file, catalog);
                Check(saved.AutoReroll && !saved.AutoRerollPending, "Dex selection cancellation survives restart");
            });
            WithWindow(pending, (window, file) => {
                window.ProcessAutoReroll(later);
                Check(State(window).Stage == 0, "Restart resumes pending natural completion");
            });
            var complete = Seed("ditto", true); complete.AutoRerollPending = true;
            foreach (var species in catalog.Species) complete.DiscoveredKeys.Add(species.Key);
            WithWindow(complete, (window, file) => {
                window.ProcessAutoReroll(later);
                Check(State(window).ActiveKey == "ditto" && !State(window).AutoRerollPending, "Full catalog retains current Pokemon and stops countdown");
                window.ProcessAutoReroll(later.AddDays(1));
                Check(State(window).Stage > 0, "Full catalog cannot loop");
            });
            WithWindow(pending, (window, file) => {
                using (var locked = new FileStream(file + ".tmp", FileMode.Create, FileAccess.ReadWrite, FileShare.None))
                {
                    window.ProcessAutoReroll(later);
                    Check(State(window).ActiveKey == "ditto", "Save failure must not discard current Pokemon");
                }
                window.ProcessAutoReroll(later);
                Check(State(window).Stage == 0, "Save retry advances once after failure clears");
            });
            Console.WriteLine("Automatic reroll and isolated UI: " + checks + " checks OK; test saves: " + folder);
        }
    }
}
