using System;
using System.Drawing;
using System.Drawing.Imaging;

// Removes the uniformly dark screenshot backdrop without repainting the supplied icon.
internal static class IconCutout
{
    private static int Main(string[] args)
    {
        if (args.Length != 2) return 2;
        using (var source = new Bitmap(args[0]))
        {
            var left = new int[source.Height];
            var right = new int[source.Height];
            int minX = source.Width, minY = source.Height, maxX = -1, maxY = -1;
            for (int y = 0; y < source.Height; y++)
            {
                left[y] = source.Width;
                right[y] = -1;
                for (int x = 0; x < source.Width; x++)
                {
                    Color pixel = source.GetPixel(x, y);
                    if (pixel.A < 128 || pixel.R < 40 || pixel.B < 55) continue;
                    left[y] = Math.Min(left[y], x);
                    right[y] = x;
                }
                if (right[y] < 0) continue;
                minX = Math.Min(minX, left[y]);
                maxX = Math.Max(maxX, right[y]);
                minY = Math.Min(minY, y);
                maxY = y;
            }
            if (maxX < 0) return 3;
            int side = Math.Max(maxX - minX + 1, maxY - minY + 1) + 8;
            int offsetX = (side - (maxX - minX + 1)) / 2 - minX;
            int offsetY = (side - (maxY - minY + 1)) / 2 - minY;
            using (var cutout = new Bitmap(side, side, PixelFormat.Format32bppArgb))
            {
                for (int y = minY; y <= maxY; y++)
                    for (int x = left[y]; x <= right[y]; x++)
                        cutout.SetPixel(x + offsetX, y + offsetY, source.GetPixel(x, y));
                cutout.Save(args[1], ImageFormat.Png);
            }
        }
        return 0;
    }
}
