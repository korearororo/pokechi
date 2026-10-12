using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace PokechiDesktop
{
    internal static class Gen6WindowsTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static object Field(object instance, string name) { return instance.GetType().GetField(name, Private).GetValue(instance); }
        private static void Set(object instance, string name, object value) { instance.GetType().GetField(name, Private).SetValue(instance, value); }
        private static object Call(object instance, string name, params object[] args) { return instance.GetType().GetMethod(name, Private).Invoke(instance, args); }
        private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
        [STAThread]
        public static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string root = Directory.GetCurrentDirectory();
            string output = Path.Combine(root, "diagnostics", "gen6-windows-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(output);
            string save = Path.Combine(output, "state.txt");
            var catalog = new PokemonCatalog(root);
            var forms = catalog.Species.Where(s => s.Generation == 6).OrderBy(s => s.Number).ThenBy(s => s.Key).ToArray();
            var seed = new PetState { ActiveKey = "chespin", HatchKey = "chespin", ActivePath = catalog.PickPath("chespin", null).Id, Stage = 1, Left = 600, Top = 360 };
            seed.DiscoveredKeys.UnionWith(forms.Select(s => s.Key));
            seed.ShinyKeys.UnionWith(forms.Select(s => s.Key));
            seed.Save(save);
            int selections = 0, motions = 0;
            using (var pet = new PetWindow(root, save, false))
            using (var dex = new PokedexWindow(catalog, seed, delegate(string key, bool shiny) { Call(pet, "SelectPokemonFromPokedex", key, shiny); }))
            {
                pet.Text = "Pokechi Gen6 isolated Windows regression";
                pet.TopMost = false;
                pet.Show();
                ((Timer)Field(pet, "walkTimer")).Stop();
                ((Timer)Field(pet, "saveTimer")).Stop();
                Check(Field(pet, "keyboard") == null && Field(pet, "cloudAccount") == null, "QA must disable hook and account");
                dex.Show();
                var buttons = dex.Controls.OfType<PokedexRegionButton>().OrderBy(b => b.GenerationIndex).ToArray();
                Check(buttons.Length == 7, "Expected All plus six region buttons");
                buttons[6].PerformClick();
                var grid = dex.Controls.OfType<PokedexGrid>().Single();
                Check(grid.FilteredCount == 119, "Kalos filter must contain 119 forms");
                Application.DoEvents();
                using (var bitmap = new Bitmap(dex.ClientSize.Width, dex.ClientSize.Height))
                { dex.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size)); bitmap.Save(Path.Combine(output, "kalos-dex.png")); }
                foreach (bool shiny in new[] { false, true })
                for (int page = 0; page * 12 < forms.Length; page++)
                using (var sheet = new Bitmap(780, 4 * 145))
                using (var graphics = Graphics.FromImage(sheet))
                {
                    graphics.Clear(Color.FromArgb(32, 32, 40));
                    for (int slot = 0; slot < 12 && page * 12 + slot < forms.Length; slot++)
                    {
                        var species = forms[page * 12 + slot];
                        var card = grid.Controls.OfType<PokedexCard>().Single(c => c.Key == species.Key);
                        // A standalone host makes virtualization-independent card rendering possible.
                        grid.Controls.Remove(card);
                        using (var host = new Form { ClientSize = new Size(260, 109), ShowInTaskbar = false, Location = new Point(-1000, -1000), StartPosition = FormStartPosition.Manual })
                        {
                            host.Controls.Add(card); card.Location = Point.Empty; card.Visible = true; host.Show();
                            if (card.IsShowingShiny != shiny) card.Controls.OfType<Button>().Single().PerformClick();
                            Check(card.IsDiscovered && card.HasLoadedSprite && card.IsShowingShiny == shiny, "Card sprite/color: " + species.Key);
                            Call(card, "OnMouseClick", new MouseEventArgs(MouseButtons.Left, 1, 90, 50, 0));
                            var active = (PetState)Field(pet, "state");
                            Check(active.ActiveKey == species.Key && active.ActiveShiny == shiny, "Card to pet selection: " + species.Key);
                            selections++;
                            Check((Field(pet, "legendaryParticles") != null) == species.IsRare, "Rare pet particles: " + species.Key);
                            Set(pet, "shinySparkles", null); Set(pet, "legendaryParticles", null);
                            using (var image = new Bitmap(260, 109)) { card.DrawToBitmap(image, new Rectangle(Point.Empty, image.Size)); graphics.DrawImageUnscaled(image, (slot % 3) * 260, (slot / 3) * 145); }
                            var sprite = (PixelPictureBox)Field(pet, "sprite");
                            foreach (bool walking in new[] { false, true })
                            foreach (int direction in new[] { 1, -1 })
                            {
                                Set(pet, "walkDirection", direction); Call(pet, "ChangeAnimation", walking);
                                if (walking)
                                {
                                    Set(pet, "isIdle", false); Set(pet, "nextIdleAt", DateTime.MaxValue);
                                    Set(pet, "walkDirection", -direction);
                                    sprite.Left = direction > 0 ? 14 : pet.ClientSize.Width - sprite.Width - 14;
                                    Call(pet, "WalkStep");
                                    Check((int)Field(pet, "walkDirection") == direction, "Walk boundary direction: " + species.Key);
                                    Check(sprite.FlipHorizontal == (direction < 0 && species.Key != "furfrou_debutante"), "Walk mirror/native-left: " + species.Key);
                                }
                                else sprite.FlipHorizontal = false;
                                using (var expected = Image.FromFile(catalog.Sprite(species.Key, walking, shiny, direction)))
                                { Check(sprite.Image != null && sprite.Image.Size == expected.Size, "Runtime animation: " + species.Key); }
                                motions++;
                            }
                            sprite.FlipHorizontal = false; Call(pet, "ChangeAnimation", false);
                            if (new[] { "vivillon_garden", "pyroar_male", "hoopa", "hoopa_unbound", "furfrou_debutante", "xerneas", "yveltal", "zygarde", "diancie", "volcanion" }.Contains(species.Key))
                            using (var image = new Bitmap(pet.ClientSize.Width, pet.ClientSize.Height))
                            { pet.DrawToBitmap(image, new Rectangle(Point.Empty, image.Size)); image.Save(Path.Combine(output, species.Key + (shiny ? "-shiny" : "-normal") + ".png")); }
                            Check(PetState.Load(save, catalog).ActiveKey == species.Key, "Selection save roundtrip");
                            host.Controls.Remove(card); host.Close();
                        }
                        grid.Controls.Add(card); card.Visible = false;
                    }
                    sheet.Save(Path.Combine(output, (shiny ? "shiny" : "normal") + "-cards-" + page.ToString("00") + ".png"));
                }
                dex.Close(); pet.Close();
            }
            Check(selections == 238 && motions == 952, "Coverage counts");
            File.WriteAllText(Path.Combine(output, "RESULT.txt"), "PASS: 119 Kalos cards, 238 card-to-pet color selections/save roundtrips, 952 runtime animation loads, rare particles. Hook/cloud disabled.\r\nDrawToBitmap evidence is not a live desktop screenshot or human full-artwork approval.\r\n");
            Console.WriteLine("PASS: 238 selections / 952 runtime animation loads; evidence: " + output);
        }
    }
}
