using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace PokechiDesktop
{
    internal static class LegendaryFramePreview
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string root = Directory.GetCurrentDirectory();
            string key = args.Length > 0 ? args[0] : "articuno";
            var catalog = new PokemonCatalog(root);
            var species = catalog.Get(key);
            if (species == null) throw new ArgumentException("Unknown Pokemon: " + key);
            bool reward = args.Length > 1 && args[1] == "reward";
            bool particles = Array.IndexOf(args, "particles") >= 0;
            if (reward && species.Number != 493) throw new ArgumentException("Reward preview requires an Arceus form.");
            string statePath = Path.Combine(Path.GetTempPath(), "pokechi-frame-preview-" + Guid.NewGuid().ToString("N") + ".txt");
            var path = catalog.PickPath(key, null);
            var state = new PetState {
                Stage = path.IndexOf(key) + 1,
                ActiveKey = key,
                HatchKey = key,
                ActivePath = path.Id,
                Total = 500,
                Xp = 250,
                Left = 600,
                Top = 360
            };
            state.DiscoveredKeys.Add(key);
            if (reward)
                foreach (var form in catalog.Species)
                    if (form.Number == 493) state.DiscoveredKeys.Add(form.Key);
            state.Save(statePath);
            try
            {
                using (var window = new PetWindow(root, statePath, false))
                {
                    window.Show();
                    Application.DoEvents();
                    if (particles)
                    {
                        System.Threading.Thread.Sleep(600);
                        Application.DoEvents();
                    }
                    using (var bitmap = new Bitmap(window.Width, window.Height))
                    {
                        window.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
                        for (int y = 0; y < bitmap.Height; y++)
                            for (int x = 0; x < bitmap.Width; x++)
                                if (bitmap.GetPixel(x, y).ToArgb() == Color.Fuchsia.ToArgb())
                                    bitmap.SetPixel(x, y, Color.Transparent);
                        string output = Path.Combine(root, "diagnostics", "legendary-frame-" + key + (reward ? "-reward" : "") + (particles ? "-particles" : "") + ".png");
                        Directory.CreateDirectory(Path.GetDirectoryName(output));
                        bitmap.Save(output, ImageFormat.Png);
                        Console.WriteLine(output);
                    }
                    window.Close();
                }
            }
            finally { if (File.Exists(statePath)) File.Delete(statePath); }
        }
    }
}
