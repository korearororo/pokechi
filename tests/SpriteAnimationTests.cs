using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;

namespace PokechiDesktop
{
    internal static class SpriteAnimationTests
    {
        [STAThread]
        private static int Main()
        {
            try
            {
                foreach (string relative in new[] { "gen5/zebstrika/normal_walk.gif", "gen6/hoopa/normal_idle.gif", "gen6/hoopa/normal_walk.gif", "gen6/hoopa/shiny_idle.gif", "gen6/hoopa/shiny_walk.gif" })
                {
                string path = Path.Combine(Directory.GetCurrentDirectory(), "assets", "pokemon", relative.Replace('/', Path.DirectorySeparatorChar));
                using (var form = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual,
                                             Location = new Point(-1000, -1000), ClientSize = new Size(60, 60) })
                using (var image = Image.FromFile(path))
                using (var sprite = new PixelPictureBox { Location = new Point(5, 5), Size = new Size(50, 50),
                                                          SizeMode = PictureBoxSizeMode.Zoom, Image = image })
                {
                    sprite.SourceViewport = relative.StartsWith("gen6/hoopa/", StringComparison.Ordinal) ? PokemonNameLayout.SpriteViewport("hoopa") : Rectangle.Empty;
                    form.Controls.Add(sprite);
                    form.Show();
                    Application.DoEvents();
                    foreach (bool flip in new[] { false, true })
                    {
                        sprite.FlipHorizontal = flip;
                        var hashes = new HashSet<string>();
                        for (int i = 0; i < 12; i++)
                        {
                            Thread.Sleep(130);
                            Application.DoEvents();
                            using (var bitmap = new Bitmap(50, 50))
                            {
                                sprite.DrawToBitmap(bitmap, new Rectangle(0, 0, 50, 50));
                                using (var stream = new MemoryStream())
                                using (var sha = SHA256.Create())
                                {
                                    bitmap.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
                                    hashes.Add(BitConverter.ToString(sha.ComputeHash(stream.ToArray())));
                                }
                            }
                        }
                        Console.WriteLine(relative + " " + (flip ? "left" : "right") + " distinct rendered frames: " + hashes.Count);
                        if (hashes.Count < 3) return 1;
                    }
                }
                }
                return 0;
            }
            catch (Exception error)
            {
                Console.WriteLine(error.GetType().Name + ": " + error.Message);
                return 2;
            }
        }
    }
}
