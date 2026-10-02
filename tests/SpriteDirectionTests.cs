using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace PokechiDesktop
{
    internal static class SpriteDirectionTests
    {
        private static void Check(bool value, string message)
        {
            if (!value) throw new Exception(message);
        }

        [STAThread]
        private static int Main()
        {
            try { return Run(); }
            catch (Exception error)
            {
                Console.WriteLine(error.GetType().Name + ": " + error.Message);
                return 1;
            }
        }

        private static int Run()
        {
            string root = Path.Combine(Directory.GetCurrentDirectory(), "assets", "pokemon", "gen5");
            string[] folders = Directory.GetDirectories(root);
            Check(folders.Length == 176, "Expected all 176 Gen 5 forms");
            Check(PetWindow.FlipWalkSpriteForDirection("snivy", 1) == false &&
                  PetWindow.FlipWalkSpriteForDirection("snivy", -1) == true &&
                  PetWindow.FlipWalkSpriteForDirection("amoonguss", 1) == true &&
                  PetWindow.FlipWalkSpriteForDirection("amoonguss", -1) == false,
                  "Walking sprite must face its travel direction");
            int framesChecked = 0;
            foreach (string folder in folders)
            {
                foreach (string color in new[] { "normal", "shiny" })
                using (var image = Image.FromFile(Path.Combine(folder, color + "_walk.gif")))
                using (var sprite = new PixelPictureBox { Width = 50, Height = 50, SizeMode = PictureBoxSizeMode.Zoom })
                using (var normal = new Bitmap(50, 50))
                using (var flipped = new Bitmap(50, 50))
                {
                    sprite.CreateControl();
                    int count = image.GetFrameCount(FrameDimension.Time);
                    Check(count > 1, "Walking GIF has no animation: " + folder);
                    for (int frame = 0; frame < count; frame++)
                    {
                        image.SelectActiveFrame(FrameDimension.Time, frame);
                        using (var frameImage = new Bitmap(image))
                        {
                            sprite.Image = frameImage;
                            sprite.FlipHorizontal = false;
                            sprite.DrawToBitmap(normal, new Rectangle(0, 0, 50, 50));
                            sprite.FlipHorizontal = true;
                            sprite.DrawToBitmap(flipped, new Rectangle(0, 0, 50, 50));
                            sprite.Image = null;
                        }
                        int visible = 0;
                        int mismatch = 0;
                        for (int y = 0; y < 50; y++)
                            for (int x = 0; x < 50; x++)
                            {
                                Color expected = normal.GetPixel(49 - x, y);
                                Color actual = flipped.GetPixel(x, y);
                                if (expected.A > 0) visible++;
                                if (expected.ToArgb() != actual.ToArgb()) mismatch++;
                            }
                        Check(visible > 10, "Blank walking frame: " + folder + " " + color + " " + frame);
                        // GDI+ Zoom can round a few edge pixels differently after a transform.
                        Check(mismatch <= Math.Max(40, visible / 10), "Mirror mismatch: " + folder + " " + color + " " + frame + " (" + mismatch + " pixels)");
                        framesChecked++;
                    }
                }
            }
            Console.WriteLine("Sprite direction render PASS: " + folders.Length + " forms, " + framesChecked + " walking frames mirrored");
            return 0;
        }
    }
}
