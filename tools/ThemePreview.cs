using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace PokechiDesktop
{
    internal static class ThemePreview
    {
        [STAThread]
        private static void Main(string[] args)
        {
            string root = Directory.GetCurrentDirectory();
            string output = Path.Combine(root, "diagnostics");
            Directory.CreateDirectory(output);
            bool future = args.Length > 0 && args[0] == "future";
            string[] files = future ? new[] {
                "gen5-black-white.png",
                "gen6-xy.png",
                "gen7-sun-moon.png",
                "gen8-sword-shield.png",
                "gen9-scarlet-violet.png",
                "legends-arceus.png",
                "legends-za.png"
            } : new[] {
                "egg-center-v2.png",
                "gen1-version-v2.png",
                "gen2-version-v2.png",
                "gen3-oras-v3.png",
                "gen4-version-v2.png"
            };
            string[] labels = future
                ? new[] { "5세대 · 블랙/화이트", "6세대 · X/Y", "7세대 · 썬/문", "8세대 · 소드/실드", "9세대 · 스칼렛/바이올렛", "레전드 · 아르세우스", "레전드 · Z-A" }
                : new[] { "몬스터볼 · 포켓몬센터", "1세대 · 적/녹/청", "2세대 · 금/은 · 성도", "3세대 · 오메가루비/알파사파이어", "4세대 · 다이아몬드/펄/플라티나" };
            string[] names = future
                ? new[] { "주리비얀", "개구마르", "나몰빼미", "흥나숭", "나오하", "히스이 가디", "메가루카리오" }
                : new[] { "알이 부화하는 중", "피카츄", "브케인", "나무지기", "팽도리" };
            using (var sheet = new Bitmap(640, files.Length * 215 + 30))
            using (var graphics = Graphics.FromImage(sheet))
            {
                graphics.Clear(Color.FromArgb(21, 26, 35));
                using (var labelFont = new Font("Malgun Gothic", 13f, FontStyle.Bold))
                using (var labelBrush = new SolidBrush(Color.FromArgb(225, 234, 246)))
                {
                    for (int i = 0; i < files.Length; i++)
                    {
                        string path = Path.Combine(root, "assets", "generation-themes", files[i]);
                        using (var theme = Image.FromFile(path))
                        using (var card = new Bitmap(260, 84))
                        using (var cardGraphics = Graphics.FromImage(card))
                        {
                            cardGraphics.Clear(Color.FromArgb(21, 26, 35));
                            bool egg = !future && i == 0;
                            PetWindow.DrawInfoCard(cardGraphics, theme, names[i], false,
                                egg ? "알" : "성장 1단계", 12840 + i * 123,
                                egg ? 0.42f : 0.63f, egg ? "210 / 500" : "630 / 1000");
                            card.Save(Path.Combine(output, (future ? "future-theme-ui-" : "theme-ui-") + i + ".png"), ImageFormat.Png);
                            int y = 18 + i * 215;
                            graphics.DrawString(labels[i], labelFont, labelBrush, 49, y);
                            graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                            graphics.PixelOffsetMode = PixelOffsetMode.Half;
                            graphics.DrawImage(card, new Rectangle(49, y + 29, 520, 168));
                        }
                    }
                }
                sheet.Save(Path.Combine(output, future ? "future-theme-ui-preview.png" : "theme-ui-preview.png"), ImageFormat.Png);
            }
            Console.WriteLine(Path.Combine(output, future ? "future-theme-ui-preview.png" : "theme-ui-preview.png"));
        }
    }
}
