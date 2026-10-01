using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace PokechiDesktop
{
    // Hosts real PetWindow instances, with isolated saves and no keyboard hooks.
    // This checks runtime rendering; it does not stand in for clicking every dex card.
    internal sealed class Gen5PetReview : Form
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        readonly string root;
        readonly string session;
        readonly PokemonSpecies[] species;
        readonly List<PetWindow> pets = new List<PetWindow>();
        readonly Label status = new Label();
        int page;
        bool walking;
        public Gen5PetReview(string assetRoot, int initialPage)
        {
            root = assetRoot;
            session = Path.Combine(root, "diagnostics", "pet-review-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(session);
            var catalog = new PokemonCatalog(root);
            species = catalog.Species.Where(s => s.Generation == 5).OrderBy(s => s.Number).ThenBy(s => s.Key).ToArray();
            page = initialPage;
            ClientSize = new Size(1060, 510);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(30, 36, 45);
            ForeColor = Color.White;
            AddButton("이전 6모습", 8, delegate { if (page > 0) { page--; LoadPage(); } });
            AddButton("다음 6모습", 128, delegate { if ((page + 1) * 6 < species.Length) { page++; LoadPage(); } });
            AddButton("대기 전체", 248, delegate { SetMotion(false); });
            AddButton("이동 전체", 368, delegate { SetMotion(true); });
            status.SetBounds(492, 12, 560, 32);
            Controls.Add(status);
            LoadPage();
        }
        void AddButton(string caption, int x, EventHandler action)
        {
            var button = new Button { Text = caption, Bounds = new Rectangle(x, 8, 114, 32) };
            button.Click += action;
            Controls.Add(button);
        }
        void ClearPets()
        {
            foreach (var pet in pets) { pet.Close(); pet.Dispose(); }
            pets.Clear();
        }
        void LoadPage()
        {
            ClearPets();
            var catalog = new PokemonCatalog(root);
            for (int i = 0; i < 6 && page * 6 + i < species.Length; i++)
            {
                var item = species[page * 6 + i];
                for (int color = 0; color < 2; color++)
                {
                    string path = Path.Combine(session, item.Key + "-" + color + ".txt");
                    var state = new PetState { Stage = 1, ActiveKey = item.Key, HatchKey = item.Key, ActivePath = catalog.PickPath(item.Key, null).Id };
                    state.DiscoveredKeys.Add(item.Key); state.ShinyKeys.Add(item.Key); state.Save(path);
                    var pet = new PetWindow(root, path, false);
                    ((NotifyIcon)typeof(PetWindow).GetField("tray", Private).GetValue(pet)).Visible = false;
                    pet.TopMost = false; pet.TopLevel = false; pet.ShowInTaskbar = false;
                    pet.TransparencyKey = Color.Empty;
                    pet.BackColor = BackColor;
                    Controls.Add(pet);
                    pet.Show();
                    // Same selection callback used by the production PokedexWindow.
                    typeof(PetWindow).GetMethod("SelectPokemonFromPokedex", Private).Invoke(pet, new object[] { item.Key, color == 1 });
                    pet.Location = new Point(4 + (i % 2 * 2 + color) * 264, 56 + (i / 2) * 150);
                    pets.Add(pet);
                }
            }
            SetMotion(walking);
        }
        void SetMotion(bool value)
        {
            walking = value;
            foreach (var pet in pets)
            {
                typeof(PetWindow).GetField("isIdle", Private).SetValue(pet, !walking);
                typeof(PetWindow).GetField(walking ? "nextIdleAt" : "walkAgainAt", Private).SetValue(pet, DateTime.MaxValue);
                if (!walking) ((PixelPictureBox)typeof(PetWindow).GetField("sprite", Private).GetValue(pet)).FlipHorizontal = false;
                typeof(PetWindow).GetMethod("ChangeAnimation", Private).Invoke(pet, new object[] { walking });
            }
            Text = "Pokechi 실제 펫 검수 " + (page + 1) + "/" + ((species.Length + 5) / 6) + (walking ? " 이동" : " 대기");
            status.Text = "각 쌍: 일반 / 이로치 · " + (page * 6 + 1) + "–" + Math.Min((page + 1) * 6, species.Length) + "/" + species.Length + " · 격리 저장";
        }
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            ClearPets();
            foreach (string file in Directory.GetFiles(session, "*.txt")) File.Delete(file);
            Directory.Delete(session);
            base.OnFormClosed(e);
        }
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string root = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".."));
            Application.Run(new Gen5PetReview(root, args.Length == 0 ? 0 : int.Parse(args[0])));
        }
    }
}
