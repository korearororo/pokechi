using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace PokechiDesktop
{
    internal static class ShinyParticlePreview
    {
        [STAThread]
        private static void Main()
        {
            string root = Directory.GetCurrentDirectory();
            string output = Path.Combine(root, "diagnostics", "shiny-particles-preview.png");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            using (var bitmap = new Bitmap(260, 142))
            using (var graphics = Graphics.FromImage(bitmap))
            using (var theme = Image.FromFile(Path.Combine(root, "assets", "generation-themes", "gen1-version-v2.png")))
            using (var sprite = Image.FromFile(Path.Combine(root, "assets", "pokemon", "gen1", "pikachu", "shiny_idle_8fps.gif")))
            {
                graphics.Clear(Color.Fuchsia);
                PetWindow.DrawInfoCard(graphics, theme, "★ 피카츄", true, "성장 1단계", 500, 0.25f, "250 / 1000");
                graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                graphics.PixelOffsetMode = PixelOffsetMode.Half;
                graphics.DrawImage(sprite, new Rectangle(105, 84, 50, 50));
                DateTime start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                var effect = new ShinySparkles(new Random(42), start);
                effect.Draw(graphics, new Point(130, 109), start.AddMilliseconds(550));
                bitmap.MakeTransparent(Color.Fuchsia);
                bitmap.Save(output, ImageFormat.Png);
            }
            Console.WriteLine(output);
        }
    }
}
