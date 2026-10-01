using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace PokechiDesktop
{
    // Uses the production GIF control, never a user save or keyboard hook.
    internal sealed class Gen5ReviewGrid : Form
    {
        private readonly string[] folders;
        private readonly Panel rows = new Panel();
        private readonly Label status = new Label();
        private readonly List<PixelPictureBox> pictures = new List<PixelPictureBox>();
        private readonly Timer movement = new Timer();
        private int page;
        private int tick;
        private const int PageSize = 8;

        private Gen5ReviewGrid(string root, string[] names)
        {
            string source = Path.Combine(root, "assets", "pokemon", "gen5");
            folders = names.Length == 0 ? Directory.GetDirectories(source).OrderBy(Path.GetFileName).ToArray()
                : names.Select(name => Path.Combine(source, name)).ToArray();
            if (folders.Length == 0 || folders.Any(folder => !Directory.Exists(folder)))
                throw new ArgumentException("Unknown or empty Gen5 review selection");
            ClientSize = new Size(1030, 810);
            BackColor = Color.FromArgb(25, 35, 45);
            ForeColor = Color.White;
            StartPosition = FormStartPosition.CenterScreen;
            var previous = new Button { Text = "이전 8모습", Bounds = new Rectangle(12, 12, 110, 30) };
            var next = new Button { Text = "다음 8모습", Bounds = new Rectangle(132, 12, 110, 30) };
            previous.Click += delegate { page = (page + (folders.Length - 1) / PageSize) % ((folders.Length + 7) / 8); LoadPage(); };
            next.Click += delegate { page = (page + 1) % ((folders.Length + 7) / 8); LoadPage(); };
            status.Bounds = new Rectangle(260, 16, 760, 25);
            Controls.AddRange(new Control[] { previous, next, status });
            string[] labels = { "일반 대기", "일반 오른쪽", "일반 왼쪽", "이로치 대기", "이로치 오른쪽", "이로치 왼쪽" };
            for (int col = 0; col < labels.Length; col++)
                Controls.Add(new Label { Text = labels[col], Bounds = new Rectangle(180 + col * 140, 54, 135, 25) });
            rows.Bounds = new Rectangle(0, 82, 1030, 720);
            Controls.Add(rows);
            movement.Interval = 45;
            movement.Tick += delegate {
                tick = (tick + 1) % 60;
                foreach (var picture in pictures) {
                    int col = (int)picture.Tag;
                    if (col % 3 == 0) continue;
                    int offset = tick <= 30 ? tick : 60 - tick;
                    picture.Left = 180 + col * 140 + (col % 3 == 1 ? offset : 30 - offset);
                }
            };
            LoadPage();
            movement.Start();
        }

        private void ClearPictures()
        {
            foreach (var picture in pictures) { var image = picture.Image; picture.Image = null; if (image != null) image.Dispose(); }
            pictures.Clear();
            while (rows.Controls.Count > 0) rows.Controls[0].Dispose();
        }

        private void LoadPage()
        {
            rows.SuspendLayout();
            ClearPictures();
            tick = 0;
            for (int row = 0; row < PageSize && page * PageSize + row < folders.Length; row++) {
                string folder = folders[page * PageSize + row];
                rows.Controls.Add(new Label { Text = (page * PageSize + row + 1) + ". " + Path.GetFileName(folder), Bounds = new Rectangle(10, row * 90 + 28, 165, 55) });
                for (int col = 0; col < 6; col++) {
                    string file = (col < 3 ? "normal" : "shiny") + (col % 3 == 0 ? "_idle.gif" : "_walk.gif");
                    var picture = new PixelPictureBox { Bounds = new Rectangle(180 + col * 140, row * 90 + 18, 50, 50),
                        SizeMode = PictureBoxSizeMode.Zoom, FlipHorizontal = col % 3 == 2, Tag = col,
                        Image = Image.FromFile(Path.Combine(folder, file)) };
                    rows.Controls.Add(picture);
                    pictures.Add(picture);
                }
            }
            Text = "Pokechi Gen5 QA " + (page + 1) + "/" + ((folders.Length + 7) / 8);
            status.Text = "실제 50px GIF · 좌우 비교 · 저장/키보드 훅 없음 · 검수 합격은 수동 기록";
            rows.ResumeLayout();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            movement.Stop(); movement.Dispose(); ClearPictures(); base.OnFormClosed(e);
        }

        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string root = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".."));
            Application.Run(new Gen5ReviewGrid(root, args));
        }
    }
}
