using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace PokechiDesktop
{
    // Uses production WinForms/GDI+ controls without showing a window or using a real save/account.
    internal static class Gen9RenderAudit
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        static object Field(object o, string n) { return o.GetType().GetField(n, Private).GetValue(o); }
        static void Set(object o, string n, object v) { o.GetType().GetField(n, Private).SetValue(o, v); }
        static object Call(object o, string n, params object[] a) { return o.GetType().GetMethod(n, Private).Invoke(o, a); }
        static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }

        [STAThread]
        static int Main()
        {
            try { Run(); return 0; }
            catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        }

        static void Run()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string root = Directory.GetCurrentDirectory();
            string output = Path.Combine(root, "diagnostics", "gen9-render-audit");
            Directory.CreateDirectory(output);
            string save = Path.Combine(output, "isolated-state.txt");
            var catalog = new PokemonCatalog(root);
            var forms = catalog.ForGeneration(9).ToArray();
            var seed = new PetState { ActiveKey = "sprigatito", HatchKey = "sprigatito", ActivePath = catalog.PickPath("sprigatito", null).Id, Stage = 1 };
            seed.DiscoveredKeys.UnionWith(forms.Select(s => s.Key));
            seed.ShinyKeys.UnionWith(forms.Select(s => s.Key));
            seed.Save(save);
            int cases = 0, frames = 0, selections = 0;
            var lines = new List<string> { "key,color,motion,direction,frames,durationMs,uniqueFrames,render,status" };
            using (var theme = Image.FromFile(Path.Combine(root, "assets/generation-themes/gen9-scarlet-violet.png")))
            using (var pet = new PetWindow(root, save, false))
            {
                ((Timer)Field(pet, "walkTimer")).Stop();
                ((Timer)Field(pet, "saveTimer")).Stop();
                Check(Field(pet, "keyboard") == null && (typeof(PetWindow).GetField("cloudAccount", Private) == null || Field(pet, "cloudAccount") == null), "Unsafe QA context");
                foreach (var species in forms)
                foreach (bool shiny in new[] { false, true })
                {
                    string color = shiny ? "shiny" : "normal";
                    using (var card = new PokedexCard(species.Key, species.Number, species.Name, species.Generation,
                        species.Types, theme, catalog.Sprite(species.Key, false), catalog.Sprite(species.Key, false, true),
                        delegate(string key, bool selectedShiny) { Call(pet, "SelectPokemonFromPokedex", key, selectedShiny); }, species.Region))
                    {
                        card.Size = new Size(260, 109);
                        card.SetDiscovered(true, true, false);
                        if (shiny) Call(card, "ToggleShinyPreview");
                        Check(card.HasLoadedSprite && card.IsShowingShiny == shiny, "Card color " + species.Key);
                        Call(card, "OnMouseClick", new MouseEventArgs(MouseButtons.Left, 1, 90, 50, 0));
                        var active = (PetState)Field(pet, "state");
                        var restored = PetState.Load(save, catalog);
                        Check(active.ActiveKey == species.Key && active.ActiveShiny == shiny &&
                            restored.ActiveKey == species.Key && restored.ActiveShiny == shiny, "Select/save " + species.Key);
                        Check((Field(pet, "legendaryParticles") != null) == species.IsRare, "Rare routing " + species.Key);
                        selections++;
                        using (var bitmap = new Bitmap(260, 109))
                        { card.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size)); bitmap.Save(Path.Combine(output, species.Key + "-" + color + "-card.png")); }
                        foreach (string direction in new[] { "front", "right", "left" })
                        {
                            bool walking = direction != "front";
                            int sign = direction == "left" ? -1 : 1;
                            string file = catalog.Sprite(species.Key, walking, shiny, sign);
                            Set(pet, "walkDirection", sign);
                            Call(pet, "ChangeAnimation", walking);
                            var runtime = (PixelPictureBox)Field(pet, "sprite");
                            using (var image = Image.FromFile(file))
                            using (var sprite = new PixelPictureBox { Size = runtime.Size, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.FromArgb(32, 32, 40) })
                            {
                                int count = image.GetFrameCount(FrameDimension.Time);
                                Check(runtime.Image != null && runtime.Image.Size == image.Size && runtime.Image.GetFrameCount(FrameDimension.Time) == count, "Runtime GIF " + file);
                                byte[] delays = image.GetPropertyItem(0x5100).Value;
                                int duration = 0;
                                var unique = new HashSet<string>();
                                using (var strip = new Bitmap(count * 64, 72))
                                using (var graphics = Graphics.FromImage(strip))
                                {
                                    graphics.Clear(Color.FromArgb(32, 32, 40));
                                    for (int index = 0; index < count; index++)
                                    {
                                        int ms = BitConverter.ToInt32(delays, index * 4) * 10;
                                        Check(ms > 0, "Invalid delay " + file);
                                        duration += ms;
                                        image.SelectActiveFrame(FrameDimension.Time, index);
                                        using (var decoded = new Bitmap(image))
                                        using (var rendered = new Bitmap(sprite.Width, sprite.Height))
                                        using (var memory = new MemoryStream())
                                        {
                                            decoded.Save(memory, ImageFormat.Png);
                                            unique.Add(Convert.ToBase64String(memory.ToArray()));
                                            sprite.Image = decoded;
                                            sprite.FlipHorizontal = walking && !catalog.HasNativeLeft(species.Key, shiny) && PetWindow.FlipWalkSpriteForDirection(species.Key, sign);
                                            sprite.DrawToBitmap(rendered, new Rectangle(Point.Empty, rendered.Size));
                                            int ink = 0;
                                            for (int y = 0; y < rendered.Height; y++) for (int x = 0; x < rendered.Width; x++)
                                                if (rendered.GetPixel(x, y).ToArgb() != sprite.BackColor.ToArgb()) ink++;
                                            Check(ink > 10, "Blank frame " + file + " " + index);
                                            graphics.DrawImageUnscaled(rendered, index * 64 + (64 - sprite.Width) / 2, 4);
                                            graphics.DrawString(index + ":" + ms, SystemFonts.DefaultFont, Brushes.White, index * 64, 58);
                                            sprite.Image = null;
                                        }
                                        frames++;
                                    }
                                    string name = species.Key + "-" + color + "-" + direction + ".png";
                                    strip.Save(Path.Combine(output, name));
                                    lines.Add(string.Join(",", species.Key, color, walking ? "walk" : "idle", direction,
                                        count, duration, unique.Count, name, unique.Count > 1 ? "pass" : "static-source"));
                                }
                                Check(count > 0, "Empty motion " + file);
                            }
                            cases++;
                        }
                    }
                }
            }
            Check(forms.Length == 139 && selections == 278 && cases == 834, "Coverage gap");
            File.WriteAllLines(Path.Combine(output, "results.csv"), lines);
            string result = "PASS: 139 forms; 278 card-toggle/click-to-pet/save cases; 834 direction cases; " + frames + " GDI+ frames. Offscreen only; no visible-window/DPI/live-account test.";
            File.WriteAllText(Path.Combine(output, "RESULT.txt"), result);
            Console.WriteLine(result);
        }
    }
}
