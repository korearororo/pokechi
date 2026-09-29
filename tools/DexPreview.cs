using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace PokechiDesktop
{
    internal static class DexPreview
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string root = Directory.GetCurrentDirectory();
            var catalog = new PokemonCatalog(root);
            var state = new PetState();
            foreach (string key in new[] { "pikachu", "bulbasaur", "cyndaquil", "treecko", "piplup" })
                state.DiscoveredKeys.Add(key);
            state.ShinyKeys.Add("pikachu");
            using (var dex = new PokedexWindow(catalog, state, delegate { }))
            {
                dex.Opacity = 0;
                dex.Show();
                foreach (Control control in dex.Controls)
                    if (control is CheckBox) ((CheckBox)control).Checked = true;
                Application.DoEvents();
                using (var image = new Bitmap(dex.ClientSize.Width, dex.ClientSize.Height))
                {
                    dex.DrawToBitmap(image, new Rectangle(Point.Empty, dex.ClientSize));
                    string output = Path.Combine(root, "diagnostics", "dex-type-spacing-final.png");
                    Directory.CreateDirectory(Path.GetDirectoryName(output));
                    image.Save(output, ImageFormat.Png);
                    Console.WriteLine(output);
                }
                dex.Close();
            }
        }
    }
}
