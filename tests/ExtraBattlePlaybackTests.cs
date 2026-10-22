using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using PokechiDesktop;

internal static class ExtraBattlePlaybackTests
{
    sealed class Case : IDisposable
    {
        internal string Key, Motion;
        internal Image Image;
        internal PixelPictureBox Box;
        internal EventHandler Changed = delegate { };
        internal HashSet<long> Frames = new HashSet<long>();
        public void Dispose() { ImageAnimator.StopAnimate(Image, Changed); Box.Image = null; Box.Dispose(); Image.Dispose(); }
    }
    [STAThread] static int Main()
    {
        var cases = new List<Case>();
        try
        {
            var catalog = new PokemonCatalog(Directory.GetCurrentDirectory());
            foreach (string row in File.ReadAllLines("assets/pokemon-battle-forms.csv"))
            {
                if (row.StartsWith("key,")) continue;
                string key = row.Split(',')[0];
                foreach (string motion in new[] { "normal_idle", "normal_walk", "normal_walk_left", "shiny_idle", "shiny_walk", "shiny_walk_left" })
                {
                    var item = new Case { Key = key, Motion = motion, Image = Image.FromFile(Path.Combine("assets/pokemon/battle-forms", key, motion + ".gif")) };
                    item.Box = new PixelPictureBox { Size = new Size(50, 50), BackColor = Color.FromArgb(18, 24, 36), SizeMode = System.Windows.Forms.PictureBoxSizeMode.Zoom, Image = item.Image };
                    ImageAnimator.Animate(item.Image, item.Changed);
                    cases.Add(item);
                }
            }
            int samples = 0;
            var clock = Stopwatch.StartNew();
            while (clock.ElapsedMilliseconds < 6000)
            {
                foreach (var item in cases)
                using (var bitmap = new Bitmap(50, 50, PixelFormat.Format32bppArgb))
                {
                    lock (item.Image) { ImageAnimator.UpdateFrames(item.Image); item.Box.DrawToBitmap(bitmap, new Rectangle(0, 0, 50, 50)); }
                    var data = bitmap.LockBits(new Rectangle(0, 0, 50, 50), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                    byte[] pixels = new byte[Math.Abs(data.Stride) * 50]; Marshal.Copy(data.Scan0, pixels, 0, pixels.Length); bitmap.UnlockBits(data);
                    long hash = 17; foreach (byte value in pixels) hash = unchecked(hash * 31 + value);
                    item.Frames.Add(hash);
                }
                samples++; Thread.Sleep(60);
            }
            int moving = 0, stationary = 0; var lines = new List<string> { "key,motion,displayed_frames,time_samples" };
            foreach (var item in cases)
            {
                if (item.Frames.Count > 1) moving++; else stationary++;
                lines.Add(item.Key + "," + item.Motion + "," + item.Frames.Count + "," + samples);
            }
            string output = "diagnostics/extra-battle-playback-" + Guid.NewGuid().ToString("N") + ".csv";
            File.WriteAllLines(output, lines);
            if (cases.Count != 150 || moving != 134 || stationary != 16) throw new Exception("Unexpected time-based playback: moving=" + moving + ", stationary=" + stationary + "; " + output);
            Console.WriteLine("PASS: 150 offscreen real-time playback cases, 134 moving/16 original static, " + samples + " samples. No visible windows/input/user save. Evidence: " + output);
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
        finally { foreach (var item in cases) item.Dispose(); }
    }
}
