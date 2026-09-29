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
            string root = Directory.GetCurrentDirectory();
            string output = Path.Combine(root, "diagnostics");
            Directory.CreateDirectory(output);
            string save = Path.Combine(output, "ui-preview-state.txt");
            var catalog = new PokemonCatalog(root);
            string key = args.Length > 0 && args[0] == "auto" ? "ditto" : "pikachu";
            var state = new PetState { Stage = 1, ActiveKey = key, HatchKey = key, ActivePath = catalog.PickPath(key, null).Id, Left = 600, Top = 360 };
            state.DiscoveredKeys.Add(key);
            state.Save(save);
            using (var window = new PetWindow(root, save, false))
            {
                window.Text = "Pokechi UI QA";
                Application.Run(window);
            }
        }
    }
}
