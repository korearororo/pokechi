using System;
using System.Drawing;
using System.IO;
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
            string key = args.Length > 0 ? (args[0] == "auto" ? "ditto" : args[0]) : "snivy";
            if (catalog.Get(key) == null) throw new ArgumentException("Unknown preview Pokemon: " + key);
            var state = new PetState { Stage = 1, ActiveKey = key, HatchKey = key, ActivePath = catalog.PickPath(key, null).Id, Left = 600, Top = 360 };
            state.DiscoveredKeys.Add(key);
            state.Save(save);
            try
            {
                using (var window = new PetWindow(root, save, false))
                {
                    window.Text = "Pokechi UI QA";
                    Application.Run(window);
                }
            }
            finally { if (File.Exists(save)) File.Delete(save); }
        }
    }
}
