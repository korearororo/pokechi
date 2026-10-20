using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace PokechiDesktop
{
    internal static class PetUiPreview
    {
        internal static PokemonSpecies[] ReviewSpecies(PokemonCatalog catalog, int generation, int page)
        {
            if (page < 0) throw new ArgumentException("Review page must be nonnegative");
            var species = catalog.Species.Where(item => item.Generation == generation)
                .OrderBy(item => item.Number).ThenBy(item => item.Key).Skip(page * 6).Take(6).ToArray();
            if (species.Length == 0) throw new ArgumentException("Review page is outside the selected generation catalog");
            return species;
        }

        internal static PetState CreatePreviewState(PokemonCatalog catalog, string key)
        {
            var path = catalog.PickPath(key, null);
            if (path == null || path.IndexOf(key) < 0) throw new ArgumentException("Unknown preview Pokemon: " + key);
            var state = new PetState { Stage = path.IndexOf(key) + 1, ActiveKey = key,
                HatchKey = path.Keys[0], ActivePath = path.Id, Left = 600, Top = 360 };
            state.DiscoveredKeys.Add(key);
            return state;
        }

        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string root = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".."));
            string output = Path.Combine(root, "diagnostics");
            Directory.CreateDirectory(output);
            string save = Path.Combine(output, "ui-preview-state-" + Guid.NewGuid().ToString("N") + ".txt");
            var catalog = new PokemonCatalog(root);
            int reviewGeneration = 5;
            string pagePrefix = "--review-page=";
            if (args.Length > 0 && args[0].StartsWith("--gen6-review-page="))
            {
                reviewGeneration = 6;
                pagePrefix = "--gen6-review-page=";
            }
            else if (args.Length > 0 && args[0].StartsWith("--gen7-review-page="))
            {
                reviewGeneration = 7;
                pagePrefix = "--gen7-review-page=";
            }
            else if (args.Length > 0 && args[0].StartsWith("--gen8-review-page="))
            {
                reviewGeneration = 8;
                pagePrefix = "--gen8-review-page=";
            }
            bool reviewRequested = args.Length > 0 && args[0].StartsWith(pagePrefix);
            int reviewPage = reviewRequested
                ? int.Parse(args[0].Substring(pagePrefix.Length)) : -1;
            var reviewSpecies = reviewRequested ? ReviewSpecies(catalog, reviewGeneration, reviewPage)
                                                : new PokemonSpecies[0];
            string key = reviewPage >= 0 ? reviewSpecies[0].Key
                : args.Length > 0 ? (args[0] == "auto" ? "ditto" : args[0]) : "snivy";
            var state = CreatePreviewState(catalog, key);
            if (args.Contains("--shiny")) { state.ActiveShiny = true; state.ShinyKeys.Add(key); }
            if (reviewPage >= 0)
                foreach (var species in reviewSpecies) { state.DiscoveredKeys.Add(species.Key); state.ShinyKeys.Add(species.Key); }
            state.Save(save);
            try
            {
                using (var window = new PetWindow(root, save, false))
                {
                    window.Text = "Pokechi UI QA";
                    if (reviewPage >= 0)
                    {
                        window.KeyPreview = true;
                        window.KeyDown += delegate(object sender, KeyEventArgs e) {
                            if (e.KeyCode != Keys.F7 && e.KeyCode != Keys.F8) return;
                            bool walking = e.KeyCode == Keys.F8;
                            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                            typeof(PetWindow).GetField("isIdle", flags).SetValue(window, !walking);
                            typeof(PetWindow).GetField(walking ? "nextIdleAt" : "walkAgainAt", flags).SetValue(window, DateTime.MaxValue);
                            if (!walking)
                                ((PixelPictureBox)typeof(PetWindow).GetField("sprite", flags).GetValue(window)).FlipHorizontal = false;
                            typeof(PetWindow).GetMethod("ChangeAnimation", flags).Invoke(window, new object[] { walking });
                            window.Text = "Pokechi UI QA — " + (walking ? "이동 고정 F8" : "대기 고정 F7");
                            e.Handled = true;
                        };
                    }
                    Application.Run(window);
                }
            }
            finally { if (File.Exists(save)) File.Delete(save); }
        }
    }
}
