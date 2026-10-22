using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Threading;
using PokechiDesktop;

internal static class LegendArceusTests
{
    static int checks;
    static void Check(bool ok, string message) { checks++; if (!ok) throw new Exception(message); }
    [STAThread] static int Main()
    {
        try
        {
            string root = Directory.GetCurrentDirectory(); var catalog = new PokemonCatalog(root);
            var species = catalog.Get("arceus_legend");
            Check(catalog.Species.Count == 1379 && catalog.Species.Select(s => s.Number).Distinct().Count() == 1025, "Catalog scope");
            Check(species.Name == "아르세우스 (레전드폼)" && species.Generation == 8 && species.Region == "hisui" && species.ThemeIndex == 9, "Hisui metadata");
            Check(species.Number == 493 && species.Rarity == "mythical" && species.Types.SequenceEqual(new[] { "normal" }), "Preserve base species mechanics");
            Check(catalog.PickPath(species.Key, null).Id == species.Key && species.Tier == 0, "Standalone collection path");
            Check(catalog.ForGeneration(4).Count(s => s.Number == 493) == 18 && catalog.ForGeneration(8).Count(s => s.Region == "hisui") == 30, "Base types and regional filter");
            var originalTypes = new HashSet<string>(catalog.Species.Where(s => s.Number == 493 && s.Generation == 4).Select(s => s.Key));
            Check(LegendaryFrameRenderer.HasArceusReward(originalTypes), "Old 18-type reward changed");
            originalTypes.Remove("arceus_fairy"); originalTypes.Add(species.Key);
            Check(!LegendaryFrameRenderer.HasArceusReward(originalTypes), "Legend form substituted for a missing type");
            string folder = Path.Combine(root, "diagnostics", "legend-arceus-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
            var all = new HashSet<string>(catalog.Species.Select(s => s.Key)); var missing = new HashSet<string>(all); missing.Remove(species.Key);
            bool shiny;
            Check(catalog.Draw(missing).Key == species.Key, "Normal collection candidate");
            Check(catalog.Draw(all, missing, out shiny).Key == species.Key && shiny, "Shiny independent candidate");
            var empty = new HashSet<string>();
            var types = new HashSet<string>(catalog.Species.Where(s => s.Number == 493 && s.Key != species.Key).Select(s => s.Key));
            Check(!catalog.IsLegendFormUnlocked(empty, empty, false) && !catalog.IsLegendFormUnlocked(empty, empty, true), "Empty save unlocked reward");
            Check(catalog.IsLegendFormUnlocked(types, empty, false) && !catalog.IsLegendFormUnlocked(types, empty, true), "18-type normal-only gate");
            Check(catalog.IsLegendFormUnlocked(missing, missing, true), "Reward self-dependency");
            Check(!catalog.IsLegendFormUnlocked(missing, empty, true), "Normal dex alone unlocked shiny reward");
            foreach (string key in types)
            {
                var incomplete = new HashSet<string>(missing); incomplete.Remove(key); incomplete.Add("unknown-form");
                Check(!catalog.IsLegendFormUnlocked(incomplete, missing, false), "Missing Arceus type unlocked normal: " + key);
                Check(catalog.Draw(incomplete).Key == key, "Legacy draw bypassed normal gate: " + key);
            }
            foreach (string key in missing)
            {
                var incomplete = new HashSet<string>(missing); incomplete.Remove(key); incomplete.Add("unknown-form");
                Check(!catalog.IsLegendFormUnlocked(missing, incomplete, true), "Missing shiny form unlocked reward: " + key);
                Check(!catalog.IsLegendFormUnlocked(incomplete, missing, true), "Missing normal form unlocked reward: " + key);
                var drawn = catalog.Draw(all, incomplete, out shiny);
                Check(drawn != null && drawn.Key == key && shiny, "Draw bypassed shiny completion gate: " + key);
            }
            foreach (bool color in new[] { false, true })
            {
                var collected = new HashSet<string>();
                for (int i = 0; i < all.Count; i++)
                {
                    var drawn = color ? catalog.Draw(all, collected, out shiny) : catalog.Draw(collected);
                    Check(drawn != null && !collected.Contains(drawn.Key), "Collection gate deadlocked or repeated");
                    if (drawn.Key == species.Key)
                        Check(color ? collected.Count == all.Count - 1 : types.All(collected.Contains), "Reward drawn prematurely");
                    collected.Add(drawn.Key);
                }
                Check(collected.SetEquals(all), "Gated collection did not exhaust");
            }
            int current, next; float blend;
            for (int index = 0; index < 10; index++)
            {
                LegendArceusThemeCycle.Sample(index * 8, out current, out next, out blend);
                Check(current == index + 1 && next == (index + 1) % 10 + 1 && blend == 0, "Theme order/hold");
                LegendArceusThemeCycle.Sample(index * 8 + 6.5, out current, out next, out blend);
                Check(Math.Abs(blend - .5f) < .0001, "Smooth theme midpoint");
                LegendArceusThemeCycle.Sample(index * 8 + 7.9999, out current, out next, out blend);
                Check(blend > .9999f, "Theme boundary pop");
            }
            LegendArceusThemeCycle.Sample(80, out current, out next, out blend);
            Check(current == 1 && next == 2 && blend == 0, "Theme cycle did not wrap");
            LegendArceusThemeCycle.Sample(-1, out current, out next, out blend);
            Check(current == 1 && blend == 0, "Clock adjustment broke theme");
            using (var first = new Bitmap(248, 74)) using (var second = new Bitmap(248, 74))
            using (var firstGraphics = Graphics.FromImage(first)) using (var secondGraphics = Graphics.FromImage(second))
            {
                firstGraphics.Clear(Color.Red); secondGraphics.Clear(Color.Blue);
                var colors = new List<Color>();
                foreach (float alpha in new[] { 0f, .5f, 1f })
                using (var card = new Bitmap(260, 142)) using (var graphics = Graphics.FromImage(card))
                {
                    graphics.Clear(Color.Fuchsia);
                    PetWindow.DrawInfoCard(graphics, first, species.Name, false, "성장 1단계", 0, 1, "성장 완료", species, false, second, alpha);
                    colors.Add(card.GetPixel(180, 35));
                    Check(card.GetPixel(130, 81).ToArgb() == Color.Fuchsia.ToArgb(), "Theme blend leaked outside card");
                }
                Check(colors[0].R > colors[1].R && colors[1].R > colors[2].R && colors[0].B < colors[1].B && colors[1].B < colors[2].B, "Background did not crossfade");
                Check(Math.Abs(colors[1].R * 2 - colors[0].R - colors[2].R) <= 3 && Math.Abs(colors[1].B * 2 - colors[0].B - colors[2].B) <= 3, "Background blend not proportional");
            }
            int frames = 0;
            foreach (bool color in new[] { false, true })
            {
                foreach (string motion in new[] { "idle", "walk", "walk_left" })
                {
                    string file = catalog.Sprite(species.Key, motion != "idle", color, motion == "walk_left" ? -1 : 1);
                    Check(File.Exists(file) && Path.GetFileName(file) == (color ? "shiny" : "normal") + "_" + motion + ".gif", "Sprite routing");
                    using (var image = Image.FromFile(file))
                    {
                        Check(image.Width == 64 && image.Height == 64 && image.GetFrameCount(FrameDimension.Time) == 120, "GIF shape/frame count");
                        byte[] delays = image.GetPropertyItem(0x5100).Value;
                        for (int f = 0; f < 120; f++) { Check(BitConverter.ToInt32(delays, f * 4) == 5, "GIF timing"); image.SelectActiveFrame(FrameDimension.Time, f); frames++; }
                        using (var box = new PixelPictureBox { Size = new Size(64, 64), Image = image, UseLegendPaletteClock = true })
                        using (var capture = new Bitmap(64, 64))
                        {
                            var paints = new HashSet<long>();
                            for (int sample = 0; sample < 8; sample++)
                            {
                                box.DrawToBitmap(capture, new Rectangle(0, 0, 64, 64));
                                long hash = 17;
                                for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) hash = unchecked(hash * 31 + capture.GetPixel(x, y).ToArgb());
                                paints.Add(hash); Thread.Sleep(80);
                            }
                            Check(paints.Count > 2, "Actual offscreen time-based palette painting stalled: " + motion);
                        }
                    }
                }
                Check(catalog.HasNativeLeft(species.Key, color), "Dedicated mirrored left missing");
                string fileState = Path.Combine(folder, color ? "shiny.state.txt" : "normal.state.txt");
                var state = new PetState { ActiveKey = species.Key, HatchKey = species.Key, ActivePath = species.Key, ActiveShiny = color, Stage = 1, Xp = 0 };
                state.DiscoveredKeys.Add(species.Key); if (color) state.ShinyKeys.Add(species.Key); state.Save(fileState);
                var restored = PetState.Load(fileState, catalog);
                Check(restored.ActiveKey == species.Key && restored.ActiveShiny == color, "Local save roundtrip");
                var cloud = CloudSyncProtocol.Parse(CloudSyncProtocol.Serialize(CloudProgress.Capture(state, catalog)), catalog, "normal");
                Check(cloud.Discovered.Contains(species.Key) && cloud.Shiny.Contains(species.Key) == color, "Cloud protocol roundtrip");
                using (var pet = new PetWindow(root, fileState, false))
                {
                    var flags = BindingFlags.NonPublic | BindingFlags.Instance;
                    typeof(PetWindow).GetMethod("SelectPokemonFromPokedex", flags).Invoke(pet, new object[] { species.Key, color });
                    Check(PetState.Load(fileState, catalog).ActiveKey == species.Key, "Pet selection save");
                    var sprite = (PixelPictureBox)typeof(PetWindow).GetField("sprite", flags).GetValue(pet);
                    Check(sprite.UseLegendPaletteClock, "Global palette phase not enabled");
                    Check(typeof(PetWindow).GetField("legendAura", flags).GetValue(pet) != null, "Legend-only aura not connected");
                    var themeStart = (DateTime?)typeof(PetWindow).GetField("legendThemeStartedAt", flags).GetValue(pet);
                    Check(themeStart.HasValue, "Theme clock not connected");
                    var themes = (Image[])typeof(PetWindow).GetField("cardThemes", flags).GetValue(pet);
                    Check(themes.Skip(1).All(image => image != null), "Missing cycle background");
                    foreach (int seconds in new[] { 0, 6, 8, 24, 48, 64, 72, 78 })
                    using (var capture = new Bitmap(pet.Width, pet.Height))
                    {
                        typeof(PetWindow).GetField("legendThemeStartedAt", flags).SetValue(pet, DateTime.UtcNow.AddSeconds(-seconds));
                        pet.DrawToBitmap(capture, new Rectangle(Point.Empty, capture.Size));
                        capture.Save(Path.Combine(folder, (color ? "shiny" : "normal") + "-theme-" + seconds + ".png"), ImageFormat.Png);
                    }
                    var beforeUpdate = (DateTime?)typeof(PetWindow).GetField("legendThemeStartedAt", flags).GetValue(pet);
                    typeof(PetWindow).GetMethod("UpdateSprite", flags).Invoke(pet, null);
                    Check((DateTime?)typeof(PetWindow).GetField("legendThemeStartedAt", flags).GetValue(pet) == beforeUpdate, "Theme clock restarted on sprite update");
                    Check(typeof(PetWindow).GetField("legendaryParticles", flags).GetValue(pet) == null, "Generic entrance doubled with Legend aura");
                    using (var capture = new Bitmap(pet.Width, pet.Height))
                    {
                        pet.DrawToBitmap(capture, new Rectangle(Point.Empty, capture.Size));
                        foreach (System.Windows.Forms.Control child in pet.Controls)
                            child.DrawToBitmap(capture, child.Bounds);
                        capture.Save(Path.Combine(folder, color ? "legend-aura-shiny.png" : "legend-aura-normal.png"), ImageFormat.Png);
                    }
                    var live = (PetState)typeof(PetWindow).GetField("state", flags).GetValue(pet);
                    live.DiscoveredKeys.Add("arceus");
                    typeof(PetWindow).GetMethod("SelectPokemonFromPokedex", flags).Invoke(pet, new object[] { "arceus", false });
                    Check(typeof(PetWindow).GetField("legendAura", flags).GetValue(pet) == null, "Legend aura remained after selecting ordinary Arceus");
                    Check(typeof(PetWindow).GetField("legendaryParticles", flags).GetValue(pet) != null, "Original Arceus entrance effect removed");
                    Check(!sprite.UseLegendPaletteClock, "Legend palette clock remained on ordinary Arceus");
                    Check(typeof(PetWindow).GetField("legendThemeStartedAt", flags).GetValue(pet) == null, "Cycling background leaked to ordinary Arceus");
                }
            }
            Check(!LegendArceusAura.Supports(catalog.Get("arceus")) && !LegendArceusAura.Supports(catalog.Get("mew")) && !LegendArceusAura.Supports(null), "Aura leaked to another form");
            DateTime start = new DateTime(2026, 10, 22, 0, 0, 0, DateTimeKind.Utc);
            var aura = new LegendArceusAura(start); var effectFrames = new HashSet<long>();
            foreach (int milliseconds in new[] { 0, 600, 4000, 100000 })
            foreach (int centerX in new[] { 39, 130, 221 })
            foreach (bool shinyBurst in new[] { false, true })
            using (var bitmap = new Bitmap(260, 142))
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.Clear(Color.Fuchsia); aura.Draw(graphics, new Point(centerX, 109), start.AddMilliseconds(milliseconds), shinyBurst);
                int painted = 0; long hash = 17;
                for (int y = 0; y < 142; y++) for (int x = 0; x < 260; x++)
                {
                    Color pixel = bitmap.GetPixel(x, y); hash = unchecked(hash * 31 + pixel.ToArgb());
                    if (pixel.ToArgb() == Color.Fuchsia.ToArgb()) continue;
                    Check(y >= 82 && y < 140, "Aura touched the card or outside effect region");
                    Check(!(pixel.R > 200 && pixel.B > 200 && pixel.G < 80), "Magenta key fringe in aura");
                    Check(pixel.ToArgb() != Color.FromArgb(218, 202, 139).ToArgb() && pixel.ToArgb() != Color.FromArgb(255, 243, 192).ToArgb(), "Removed halo stroke returned");
                    painted++;
                }
                Check(painted > 20 && painted < 100, "Orbiting dots missing or continuous halo returned"); effectFrames.Add(hash);
            }
            Check(effectFrames.Count > 12, "Aura orbit/entrance/time output did not vary");
            Check(PixelPictureBox.LegendPaletteFrame(12345 * TimeSpan.TicksPerMillisecond) == PixelPictureBox.LegendPaletteFrame(18345 * TimeSpan.TicksPerMillisecond), "Global cycle discontinuity");
            string legacy = Path.Combine(folder, "old-full.state.txt");
            var oldState = new PetState { ActiveKey = "arceus", HatchKey = "arceus", ActivePath = "arceus", Stage = 1 };
            oldState.DiscoveredKeys.UnionWith(missing); oldState.ShinyKeys.UnionWith(missing); oldState.Save(legacy);
            var oldLoaded = PetState.Load(legacy, catalog);
            Check(!oldLoaded.DiscoveredKeys.Contains(species.Key) && oldLoaded.DiscoveredKeys.Count == all.Count - 1, "Old save silently unlocked new form");
            Console.WriteLine("PASS Legend Arceus: " + checks + " checks, " + frames + " decoded frames, 6 assets; Hisui/selection/save/protocol/reward/phase. Offscreen only; actual user save/network untouched.");
            Console.WriteLine("Isolated render evidence: " + folder);
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
