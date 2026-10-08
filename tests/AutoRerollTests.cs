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
            using (var off = new Bitmap(40, 20))
            using (var on = new Bitmap(40, 20))
            using (var offGraphics = Graphics.FromImage(off))
            using (var onGraphics = Graphics.FromImage(on))
            {
                PetActionButton.Draw(offGraphics, new Rectangle(0, 0, 40, 20), "AUTO_OFF", false, false, true, false);
                PetActionButton.Draw(onGraphics, new Rectangle(0, 0, 40, 20), "AUTO_ON", false, false, true, false);
                Check(on.GetPixel(33, 8).G > off.GetPixel(33, 8).G + 100, "AUTO indicator must visibly light up when enabled");
            }
            var later = DateTime.UtcNow.AddMinutes(1);
            WithWindow(Seed("venusaur", false), (window, file) => {
                var buttons = window.Controls.OfType<PetActionButton>().ToArray();
                Check(buttons.Length == 4, "All four accessible buttons must exist");
                var auto = buttons.Single(button => button.AccessibleName.StartsWith("자동 리롤"));
                var add = buttons.Single(button => button.AccessibleName == "새 포켓몬");
                var dex = buttons.Single(button => button.AccessibleName == "도감 열기");
                var minimize = buttons.Single(button => button.AccessibleName == "최소화");
                Check(auto.Glyph == "AUTO_OFF" && minimize.Glyph == "chevron-down", "Compact AUTO and down-chevron controls must be present");
                Check(auto.Right < add.Left && add.Right < dex.Left && dex.Right < minimize.Left, "Controls must have separate hit areas in the requested order");
                Check(buttons.All(button => button.Top == add.Top && button.Height == 20) && add.Width == 20 && minimize.Width == 20, "Controls must keep their 20px boxes aligned on one row");
                Check(buttons.All(button => button.Bottom < 38) && minimize.Right <= 243, "Controls must clear the second text row and leave right card padding");
                window.ProcessAutoReroll(later);
                Check(State(window).ActiveKey == "venusaur", "OFF retains completed Pokemon");
                Call(window, "ToggleAutoReroll");
                var state = State(window);
                Check(auto.Glyph == "AUTO_ON" && auto.AccessibleName == "자동 리롤 켜짐", "AUTO light and accessible state must update together");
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
                var saved = PetState.Load(file, catalog);
                Check(saved.DiscoveredKeys.Contains("ditto") && saved.ShinyKeys.Contains("ditto"),
                    "A shiny-first hatch must persist both the normal and shiny discoveries");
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
            foreach (var species in catalog.Species)
            {
                complete.DiscoveredKeys.Add(species.Key);
                complete.ShinyKeys.Add(species.Key);
            }
            WithWindow(complete, (window, file) => {
                window.ProcessAutoReroll(later);
                Check(State(window).ActiveKey == "ditto" && !State(window).AutoRerollPending, "Both color collections complete: retain current Pokemon and stop countdown");
                window.ProcessAutoReroll(later.AddDays(1));
                Check(State(window).Stage > 0, "Full catalog cannot loop");
            });
            var shinyOnly = Seed("ditto", true); shinyOnly.AutoRerollPending = true;
            foreach (var species in catalog.Species)
            {
                shinyOnly.DiscoveredKeys.Add(species.Key);
                if (species.Key != "ditto") shinyOnly.ShinyKeys.Add(species.Key);
            }
            WithWindow(shinyOnly, (window, file) => {
                window.ProcessAutoReroll(later);
                Check(State(window).Stage == 0 && State(window).HatchKey == "ditto" && State(window).HatchShiny,
                    "Auto reroll must choose the remaining shiny even after all normal forms are discovered");
            });
            var twoColors = Seed("bulbasaur", false); twoColors.Xp = 123; twoColors.ShinyKeys.Add("bulbasaur");
            WithWindow(twoColors, (window, file) => {
                Call(window, "SelectPokemonFromPokedex", "bulbasaur", true);
                Check(State(window).ActiveShiny && State(window).Xp == 0, "First shiny selection must not inherit normal XP");
                State(window).Xp = 456;
                Call(window, "SelectPokemonFromPokedex", "bulbasaur", false);
                Check(!State(window).ActiveShiny && State(window).Xp == 123, "Normal progress must survive shiny selection");
                Call(window, "SelectPokemonFromPokedex", "bulbasaur", true);
                Check(State(window).ActiveShiny && State(window).Xp == 456, "Shiny progress must survive normal selection");
                var saved = PetState.Load(file, catalog);
                Check(saved.ColorProgress[PetState.ColorProgressId(saved.ActivePath, false)].Xp == 123 &&
                      saved.ColorProgress[PetState.ColorProgressId(saved.ActivePath, true)].Xp == 456,
                      "Both color progress records must survive saving and loading");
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
