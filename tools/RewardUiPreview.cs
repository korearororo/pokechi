using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace PokechiDesktop
{
    // Uses synthetic gift keys only. Never reads or changes the user's reward receipt.
    internal static class RewardUiPreview
    {
        [STAThread]
        private static void Main(string[] args)
        {
            string root = args.Length > 0 ? args[0] : Directory.GetCurrentDirectory();
            string output = args.Length > 1 ? args[1] : Path.Combine(root, "diagnostics");
            bool interactive = Array.IndexOf(args, "--interactive") >= 0;
            if (!interactive) Directory.CreateDirectory(output);
            Application.EnableVisualStyles();
            var catalog = new PokemonCatalog(root);
            using (var window = new UpdateRewardWindow(catalog,
                new UpdateRewardReceipt { Keys = new[] { "bulbasaur", "charmander", "squirtle" } }))
            {
                if (interactive)
                {
                    window.Text = "선물 연출 체험 · 보상/도감 기록 변경 없음";
                    foreach (Control child in window.Controls)
                        if (child is Label && child.Text.StartsWith("이로치 포켓몬 세 마리"))
                            child.Text = "체험용 포켓몬입니다. 실제 보상과 도감은 변경되지 않습니다.";
                    window.StartPosition = FormStartPosition.CenterScreen;
                    window.ShowDialog();
                    return;
                }
                window.StartPosition = FormStartPosition.Manual;
                window.Location = new Point(-32000, -32000);
                window.ShowInTaskbar = false;
                window.Show(); // Offscreen only; DrawToBitmap omits child controls before a handle exists.
                Save(window, Path.Combine(output, "reward-closed.png"));
                window.RevealNext();
                window.RevealNext();
                window.RevealNext();
                for (int i = 0; i < 20; i++) { Application.DoEvents(); Thread.Sleep(20); }
                Save(window, Path.Combine(output, "reward-open.png"));
                if (!window.AllRevealed) throw new InvalidOperationException("Three cards were not revealed.");
            }
        }

        private static void Save(Form window, string path)
        {
            using (var image = new Bitmap(window.Width, window.Height))
            {
                window.DrawToBitmap(image, new Rectangle(Point.Empty, image.Size));
                image.Save(path, ImageFormat.Png);
            }
        }
    }
}
