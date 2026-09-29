using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace PokechiDesktop
{
    internal sealed class SpriteReview : Form
    {
        private readonly ComboBox selection = new ComboBox();
        private readonly PixelPictureBox[] images = new PixelPictureBox[8];
        private readonly string[] folders;
        private readonly Timer animation = new Timer();
        private Image authored;
        private int frame;
        private bool paused;

        private SpriteReview(string root, string authoredReview)
        {
            Text = "Pokechi 5세대 자산 검수 — 미출시";
            ClientSize = new Size(900, 620);
            BackColor = Color.FromArgb(25, 35, 45);
            ForeColor = Color.White;
            DoubleBuffered = true;
            folders = Directory.GetDirectories(Path.Combine(root, "research", "gen5-9-sprites", "prepared", "gen5")).OrderBy(x => Path.GetFileName(x)).ToArray();
            if (!string.IsNullOrEmpty(authoredReview) && Directory.Exists(Path.Combine(root, "research", "gen5-9-sprites", "authored", "gen5", authoredReview, "native-review")))
                folders = new[] { Path.Combine(root, "research", "gen5-9-sprites", "authored", "gen5", authoredReview, "native-review") }.Concat(folders).ToArray();
            selection.DropDownStyle = ComboBoxStyle.DropDownList;
            selection.Bounds = new Rectangle(20, 15, 300, 28);
            selection.Items.AddRange(folders.Select(x => Path.GetFileName(x) == "native-review" ? authoredReview + " (제작본)" : Path.GetFileName(x)).ToArray());
            selection.AccessibleName = "검수할 포켓몬";
            selection.SelectedIndexChanged += delegate { LoadSelected(); };
            Controls.Add(selection);
            var next = new Button { Text = "다음 모습", Bounds = new Rectangle(335, 14, 100, 28), AccessibleName = "다음 모습" };
            next.Click += delegate { selection.SelectedIndex = (selection.SelectedIndex + 1) % folders.Length; };
            Controls.Add(next);
            var pause = new Button { Text = "제작본 일시정지", Bounds = new Rectangle(450, 14, 130, 28) };
            pause.Click += delegate { paused = !paused; pause.Text = paused ? "제작본 재생" : "제작본 일시정지"; };
            Controls.Add(pause);
            var step = new Button { Text = "제작본 다음 프레임", Bounds = new Rectangle(595, 14, 155, 28) };
            step.Click += delegate { frame = (frame + 1) % 4; Invalidate(); };
            Controls.Add(step);
            var mirror = new Button { Text = "걷기 좌우 반전", Bounds = new Rectangle(760, 14, 125, 28), AccessibleName = "걷기 좌우 반전" };
            mirror.Click += delegate {
                for (int i = 0; i < images.Length; i++)
                    if (i % 4 == 1 || i % 4 == 3) { images[i].FlipHorizontal = !images[i].FlipHorizontal; images[i].Invalidate(); }
            };
            Controls.Add(mirror);
            string[] labels = { "일반 대기", "일반 오른쪽 걷기", "이로치 대기", "이로치 오른쪽 걷기" };
            for (int i = 0; i < 4; i++)
            {
                Controls.Add(new Label { Text = labels[i], Bounds = new Rectangle(20 + i * 220, 65, 205, 25) });
                images[i] = new PixelPictureBox { Bounds = new Rectangle(20 + i * 220, 100, 50, 50), SizeMode = PictureBoxSizeMode.Zoom };
                images[i + 4] = new PixelPictureBox { Bounds = new Rectangle(20 + i * 220, 170, 150, 150), SizeMode = PictureBoxSizeMode.Zoom };
                Controls.Add(images[i]);
                Controls.Add(images[i + 4]);
            }
            Controls.Add(new Label { Text = "위: 앱 표시 크기 50px / 확대 150px. 아래: 줄뮤마 신규 시트 v2 (미검수, 50px / 150px)", Bounds = new Rectangle(20, 340, 860, 25) });
            authored = Image.FromFile(Path.Combine(root, "research", "gen5-9-sprites", "authored", "gen5", "blitzle", "sheet-v2.png"));
            animation.Interval = 125;
            animation.Tick += delegate { if (!paused) { frame = (frame + 1) % 4; Invalidate(); } };
            animation.Start();
            if (folders.Length > 0) {
                int requested = Array.FindIndex(folders, x => Path.GetFileName(x) == authoredReview);
                selection.SelectedIndex = requested >= 0 ? requested : 0;
            }
        }

        private void LoadSelected()
        {
            string[] names = { "normal_idle.gif", "normal_walk.gif", "shiny_idle.gif", "shiny_walk.gif" };
            for (int i = 0; i < images.Length; i++)
            {
                var old = images[i].Image;
                images[i].Image = Image.FromFile(Path.Combine(folders[selection.SelectedIndex], names[i % 4]));
                if (old != null) old.Dispose();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
            for (int row = 0; row < 4; row++)
            {
                var source = new RectangleF(frame * authored.Width / 4f, row * authored.Height / 4f, authored.Width / 4f, authored.Height / 4f);
                e.Graphics.DrawImage(authored, new Rectangle(20 + row * 220, 380, 50, 50), source, GraphicsUnit.Pixel);
                e.Graphics.DrawImage(authored, new Rectangle(20 + row * 220, 450, 150, 150), source, GraphicsUnit.Pixel);
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            animation.Dispose();
            foreach (var image in images) if (image.Image != null) image.Image.Dispose();
            authored.Dispose();
            base.OnFormClosed(e);
        }

        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SpriteReview(Directory.GetCurrentDirectory(), args.Length > 0 ? args[0] : null));
        }
    }
}
