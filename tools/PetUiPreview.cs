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
            bool gen6Review = args.Length > 0 && args[0].StartsWith("--gen6-review-page=");
            string pagePrefix = gen6Review ? "--gen6-review-page=" : "--review-page=";
            int reviewPage = args.Length > 0 && args[0].StartsWith(pagePrefix)
                ? int.Parse(args[0].Substring(pagePrefix.Length)) : -1;
            var reviewSpecies = catalog.Species.Where(item => item.Generation == (gen6Review ? 6 : 5))
                .OrderBy(item => item.Number).ThenBy(item => item.Key).Skip(Math.Max(0, reviewPage) * 6).Take(6).ToArray();
            if (reviewPage >= 0 && reviewSpecies.Length == 0) throw new ArgumentException("Review page is outside the selected generation catalog");
            string key = reviewPage >= 0 ? reviewSpecies[0].Key
                : args.Length > 0 ? (args[0] == "auto" ? "ditto" : args[0]) : "snivy";
            if (catalog.Get(key) == null) throw new ArgumentException("Unknown preview Pokemon: " + key);
            var state = new PetState { Stage = 1, ActiveKey = key, HatchKey = key, ActivePath = catalog.PickPath(key, null).Id, Left = 600, Top = 360 };
            state.DiscoveredKeys.Add(key);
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
