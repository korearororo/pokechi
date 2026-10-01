using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

internal static class IconBuilder
{
    private static readonly int[] Sizes = { 16, 24, 32, 48, 64, 128, 256 };

    private static int Main(string[] args)
    {
        if (args.Length != 2 || !File.Exists(args[0])) return 2;
        using (var source = new Bitmap(args[0]))
        using (var output = new FileStream(args[1], FileMode.Create, FileAccess.Write))
        using (var writer = new BinaryWriter(output))
        {
            var images = new byte[Sizes.Length][];
            for (int i = 0; i < Sizes.Length; i++) images[i] = RenderPng(source, Sizes[i]);
            writer.Write((short)0);
            writer.Write((short)1);
            writer.Write((short)Sizes.Length);
            int offset = 6 + 16 * Sizes.Length;
            for (int i = 0; i < Sizes.Length; i++)
            {
                int size = Sizes[i];
                writer.Write((byte)(size == 256 ? 0 : size));
                writer.Write((byte)(size == 256 ? 0 : size));
                writer.Write((byte)0);
                writer.Write((byte)0);
                writer.Write((short)1);
                writer.Write((short)32);
                writer.Write(images[i].Length);
                writer.Write(offset);
                offset += images[i].Length;
            }
            foreach (byte[] image in images) writer.Write(image);
        }
        return 0;
    }

    private static byte[] RenderPng(Bitmap source, int size)
    {
        using (var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb))
        using (var graphics = Graphics.FromImage(bitmap))
        using (var memory = new MemoryStream())
        {
            graphics.Clear(Color.Transparent);
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            int width = Math.Max(1, (int)Math.Round(source.Width * size / (double)Math.Max(source.Width, source.Height)));
            int height = Math.Max(1, (int)Math.Round(source.Height * size / (double)Math.Max(source.Width, source.Height)));
            graphics.DrawImage(source, new Rectangle((size - width) / 2, (size - height) / 2, width, height),
                0, 0, source.Width, source.Height, GraphicsUnit.Pixel);
            bitmap.Save(memory, ImageFormat.Png);
            return memory.ToArray();
        }
    }
}
