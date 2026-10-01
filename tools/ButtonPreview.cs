using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace PokechiDesktop
{
    internal static class ButtonPreview
    {
        private static void Main()
        {
            string output = Path.Combine(Directory.GetCurrentDirectory(), "diagnostics", "button-states.png");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            using (var bitmap = new Bitmap(960, 430))
            using (var graphics = Graphics.FromImage(bitmap))
            using (var font = new Font("Segoe UI", 10))
            using (var ink = new SolidBrush(Color.White))
            {
                graphics.Clear(Color.FromArgb(21, 26, 35));
                string[] names = { "Normal", "Hover", "Pressed", "Disabled", "Keyboard focus" };
                float[] scales = { 1f, 1.25f, 1.5f, 2f };
                for (int state = 0; state < names.Length; state++) graphics.DrawString(names[state], font, ink, 95 + state * 170, 10);
                for (int row = 0; row < scales.Length; row++)
                {
                    int size = (int)(20 * scales[row]);
                    graphics.DrawString((scales[row] * 100) + "%", font, ink, 10, 56 + row * 80);
                    for (int state = 0; state < 5; state++)
                        for (int icon = 0; icon < 3; icon++)
                            PetActionButton.Draw(graphics, new Rectangle(95 + state * 170 + icon * (size + 2), 45 + row * 80, size, size), new[] { "+", "ball", "chevron-down" }[icon], state == 1 || state == 2, state == 2, state != 3, state == 4);
                }
                graphics.DrawString("AUTO off / on", font, ink, 95, 355);
                PetActionButton.Draw(graphics, new Rectangle(95, 379, 40, 20), "AUTO_OFF", false, false, true, false);
                PetActionButton.Draw(graphics, new Rectangle(145, 379, 40, 20), "AUTO_ON", false, false, true, false);
                bitmap.Save(output, ImageFormat.Png);
            }
            Console.WriteLine(output);
        }
    }
}

