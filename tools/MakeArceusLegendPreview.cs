using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

// Preview only. Never edits source sprites or user progress. No UI or network.
internal static class MakeArceusLegendPreview
{
    const int FrameCount = 120, DelayCs = 5;
    static bool warmGold;
    static bool lightGold;
    static bool Rainbow(Color c)
    {
        return c.A > 0 && c.R > 50 && c.G > 45 && c.B < c.R * .65 &&
            c.G >= c.R * .65 && c.GetSaturation() > .4;
    }
    static Color Shift(Color c, int x, int y, int frame)
    {
        double h = (frame / (double)FrameCount + (y - 34) / 30.0 + (x - 32) / 75.0) % 1;
        if (h < 0) h++;
        double v = Math.Max(.18, Math.Max(c.R, c.G) / 255.0), s = warmGold ? .48 : lightGold ? .60 : .80;
        double sector = h * 6, fraction = sector - Math.Floor(sector);
        double p = v * (1 - s), q = v * (1 - s * fraction), t = v * (1 - s * (1 - fraction));
        double r, g, b;
        switch ((int)sector % 6)
        {
            case 0: r = v; g = t; b = p; break;
            case 1: r = q; g = v; b = p; break;
            case 2: r = p; g = v; b = t; break;
            case 3: r = p; g = q; b = v; break;
            case 4: r = t; g = p; b = v; break;
            default: r = v; g = p; b = q; break;
        }
        if (warmGold)
        {
            // Champagne-gold substrate, with a restrained iridescent reflection.
            const double gold = .48;
            r = r * (1 - gold) + v * 1.00 * gold;
            g = g * (1 - gold) + v * .84 * gold;
            b = b * (1 - gold) + v * .48 * gold;
        }
        else if (lightGold)
        {
            // Keep hue in the base material; only its brightest facets pick up
            // pale yellow-gold light. No orange/brown tint in the shadows.
            double highlight = .38 * Math.Pow(v, 3);
            r = r * (1 - highlight) + v * 1.00 * highlight;
            g = g * (1 - highlight) + v * .96 * highlight;
            b = b * (1 - highlight) + v * .73 * highlight;
        }
        return Color.FromArgb((int)Math.Round(r * 255), (int)Math.Round(g * 255), (int)Math.Round(b * 255));
    }
    sealed class GifWriter : IDisposable
    {
        readonly BinaryWriter output;
        readonly int width, height;
        internal GifWriter(string path, int width, int height)
        {
            this.width = width; this.height = height;
            output = new BinaryWriter(File.Create(path));
            output.Write(Encoding.ASCII.GetBytes("GIF89a"));
            output.Write((ushort)width); output.Write((ushort)height);
            output.Write((byte)0x70); output.Write((byte)0); output.Write((byte)0);
            output.Write(new byte[] { 0x21, 0xff, 0x0b });
            output.Write(Encoding.ASCII.GetBytes("NETSCAPE2.0"));
            output.Write(new byte[] { 3, 1, 0, 0, 0 });
        }
        internal void Frame(int[] colors)
        {
            var palette = new List<int> { 0 };
            var lookup = new Dictionary<int, byte>();
            var indexes = new byte[colors.Length];
            for (int i = 0; i < colors.Length; i++)
            {
                if ((colors[i] >> 24 & 255) == 0) continue;
                byte index;
                if (!lookup.TryGetValue(colors[i], out index))
                {
                    if (palette.Count == 256) throw new InvalidDataException("Palette overflow; no automatic lossy quantization");
                    index = (byte)palette.Count; palette.Add(colors[i]); lookup.Add(colors[i], index);
                }
                indexes[i] = index;
            }
            output.Write(new byte[] { 0x21, 0xf9, 4, 9 }); // disposal=background, transparency
            output.Write((ushort)DelayCs); output.Write((byte)0); output.Write((byte)0);
            output.Write((byte)0x2c); output.Write((ushort)0); output.Write((ushort)0);
            output.Write((ushort)width); output.Write((ushort)height); output.Write((byte)0x87);
            for (int i = 0; i < 256; i++)
            {
                int rgb = i < palette.Count ? palette[i] : 0;
                output.Write((byte)(rgb >> 16)); output.Write((byte)(rgb >> 8)); output.Write((byte)rgb);
            }
            output.Write((byte)8);
            // Emit literal LZW codes with a reset before the decoder's table reaches
            // 512 entries. This deliberately favors exact pixels over compression.
            var bytes = new List<byte>(); int bits = 0, buffer = 0;
            Action<int> code = value => {
                buffer |= value << bits; bits += 9;
                while (bits >= 8) { bytes.Add((byte)buffer); buffer >>= 8; bits -= 8; }
            };
            code(256);
            int count = 0;
            foreach (byte index in indexes)
            {
                code(index);
                if (++count == 200) { code(256); count = 0; }
            }
            code(257); if (bits > 0) bytes.Add((byte)buffer);
            for (int start = 0; start < bytes.Count; start += 255)
            {
                int size = Math.Min(255, bytes.Count - start);
                output.Write((byte)size); output.Write(bytes.GetRange(start, size).ToArray());
            }
            output.Write((byte)0);
        }
        public void Dispose() { output.Write((byte)0x3b); output.Dispose(); }
    }
    static string Hash(string path)
    { using (var sha = SHA256.Create()) using (var stream = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""); }
    static int SourceAt(int timeMs, int[] delays)
    {
        int time = timeMs % delays.Sum();
        for (int i = 0; i < delays.Length; i++) { if (time < delays[i]) return i; time -= delays[i]; }
        return delays.Length - 1;
    }
    static int Main(string[] args)
    {
        try
        {
            string source = Path.GetFullPath(args[0]), folder = Path.GetFullPath(args[1]);
            warmGold = args.Length > 2 && args[2] == "--warm-gold";
            lightGold = args.Length > 2 && args[2] == "--light-gold";
            bool production = args.Contains("--production"), flip = args.Contains("--flip");
            string maskArg = args.FirstOrDefault(a => a.StartsWith("--mask="));
            string maskPath = maskArg == null ? source : Path.GetFullPath(maskArg.Substring(7));
            string outputArg = args.FirstOrDefault(a => a.StartsWith("--output="));
            Directory.CreateDirectory(folder); string sourceHash = Hash(source);
            string version = warmGold ? "gold-v2" : lightGold ? "light-gold-v3" : "v1";
            string native = Path.Combine(folder, "arceus-legend-rainbow-native-" + version + ".gif");
            if (outputArg != null)
            {
                string name = outputArg.Substring(9);
                if (Path.GetFileName(name) != name) throw new ArgumentException("Output must be a filename");
                native = Path.Combine(folder, name);
            }
            string enlarged = Path.Combine(folder, "arceus-legend-rainbow-4x-" + version + ".gif");
            if (File.Exists(native) || File.Exists(enlarged)) throw new IOException("Preview already exists; use a new version directory");
            using (var image = Image.FromFile(source))
            using (var maskImage = Image.FromFile(maskPath))
            {
                int count = image.GetFrameCount(FrameDimension.Time), w = image.Width, h = image.Height;
                byte[] rawDelays = image.GetPropertyItem(0x5100).Value;
                int[] delays = Enumerable.Range(0, count).Select(i => Math.Max(1, BitConverter.ToInt32(rawDelays, i * 4)) * 10).ToArray();
                var frames = new List<Bitmap>();
                var masks = new List<Bitmap>();
                if (maskImage.Width != w || maskImage.Height != h || maskImage.GetFrameCount(FrameDimension.Time) != count)
                    throw new Exception("Source and normal-color mask dimensions/frames differ");
                for (int i = 0; i < count; i++) { image.SelectActiveFrame(FrameDimension.Time, i); frames.Add(new Bitmap(image)); }
                for (int i = 0; i < count; i++) { maskImage.SelectActiveFrame(FrameDimension.Time, i); masks.Add(new Bitmap(maskImage)); }
                var snapshot = new List<Bitmap>();
                int maskPixels = 0, checks = 0;
                try
                {
                    using (var gif = new GifWriter(native, w, h))
                    using (var zoom = production ? null : new GifWriter(enlarged, w * 4, h * 4))
                    for (int f = 0; f < FrameCount; f++)
                    {
                        var original = frames[SourceAt(f * DelayCs * 10, delays)];
                        var mask = masks[SourceAt(f * DelayCs * 10, delays)];
                        var pixels = new int[w * h]; var big = new int[w * 4 * h * 4];
                        var still = f % 20 == 0 ? new Bitmap(w * 4, h * 4) : null;
                        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                        {
                            int sx = flip ? w - x - 1 : x;
                            Color old = original.GetPixel(sx, y), maskColor = mask.GetPixel(sx, y);
                            if (old.A != maskColor.A) throw new Exception("Source/mask silhouette mismatch");
                            Color color = Rainbow(maskColor) ? Shift(maskColor, sx, y, f) : old;
                            if (f == 0 && Rainbow(maskColor)) maskPixels++;
                            pixels[y * w + x] = color.ToArgb();
                            for (int dy = 0; dy < 4; dy++) for (int dx = 0; dx < 4; dx++)
                            {
                                int xx = x * 4 + dx, yy = y * 4 + dy;
                                big[yy * w * 4 + xx] = color.ToArgb();
                                if (still != null) still.SetPixel(xx, yy, color);
                            }
                        }
                        gif.Frame(pixels); if (zoom != null) zoom.Frame(big); if (still != null) snapshot.Add(still);
                    }
                    using (var check = Image.FromFile(native))
                    {
                        if (check.GetFrameCount(FrameDimension.Time) != FrameCount) throw new Exception("Frame count mismatch");
                        byte[] time = check.GetPropertyItem(0x5100).Value;
                        for (int f = 0; f < FrameCount; f++)
                        {
                            if (BitConverter.ToInt32(time, f * 4) != DelayCs) throw new Exception("Timing mismatch");
                            check.SelectActiveFrame(FrameDimension.Time, f);
                            using (var decoded = new Bitmap(check))
                            {
                                var original = frames[SourceAt(f * DelayCs * 10, delays)];
                                var mask = masks[SourceAt(f * DelayCs * 10, delays)];
                                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                                {
                                    int sx = flip ? w - x - 1 : x;
                                    Color old = original.GetPixel(sx, y), got = decoded.GetPixel(x, y), maskColor = mask.GetPixel(sx, y);
                                    if (old.A != got.A) throw new Exception("Silhouette/alpha changed");
                                    if (old.A != 0 && !Rainbow(maskColor) && old.ToArgb() != got.ToArgb()) throw new Exception("Non-mask pixel changed");
                                    if (Rainbow(maskColor) && Shift(maskColor, sx, y, f).ToArgb() != got.ToArgb()) throw new Exception("Rainbow palette mismatch");
                                    checks++;
                                }
                            }
                        }
                    }
                    using (var sheet = new Bitmap(w * 4 * 3, h * 4 * 2))
                    using (var g = Graphics.FromImage(sheet))
                    {
                        g.Clear(Color.FromArgb(25, 29, 36));
                        for (int i = 0; i < snapshot.Count; i++) g.DrawImageUnscaled(snapshot[i], i % 3 * w * 4, i / 3 * h * 4);
                        sheet.Save(Path.Combine(folder, production ? Path.GetFileNameWithoutExtension(native) + "-phases.png" : "six-phases.png"), ImageFormat.Png);
                    }
                    if (Hash(source) != sourceHash) throw new Exception("Source file changed");
                    File.WriteAllText(Path.Combine(folder, production ? Path.GetFileNameWithoutExtension(native) + "-provenance.txt" : "provenance.txt"),
                        "Original-pixel palette animation; no new body pixels.\r\nSource file: " + Path.GetFileName(source) + "\r\nNormal mask: " + Path.GetFileName(maskPath) + "; mask SHA256: " + Hash(maskPath) + "; mirrored: " + flip + "\r\nSource SHA256: " + sourceHash +
                        "\r\nSource frames: " + count + "; delays(ms): " + string.Join(",", delays) +
                        "\r\nMask: gold/yellow pixels only, including forehead accent. White body/eyes/outlines unchanged.\r\nPalette profile: " + (warmGold ? "gold-v2: saturation 0.48, champagne-gold blend 0.48" : lightGold ? "light-gold-v3: saturation 0.60; pale-gold highlights 0.38 * brightness^3; no warm substrate" : "v1: saturation 0.80") +
                        "\r\n120 frames x50ms = 6 seconds; infinite GIF loop.\r\nNative SHA256: " + Hash(native) +
                        "\r\nZoom SHA256: " + (production ? "not generated" : Hash(enlarged)) + "\r\nMask pixels at t0: " + maskPixels + "; verified pixel/frame cases: " + checks + "\r\n", new UTF8Encoding(false));
                    Console.WriteLine("PASS: " + checks + " alpha/non-mask pixel cases; " + maskPixels + " gold pixels cycle; original " + count + " frames and timing preserved; source hash unchanged. Preview only.");
                    Console.WriteLine(native); if (!production) Console.WriteLine(enlarged);
                }
                finally { foreach (var frame in frames) frame.Dispose(); foreach (var frame in masks) frame.Dispose(); foreach (var frame in snapshot) frame.Dispose(); }
            }
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
