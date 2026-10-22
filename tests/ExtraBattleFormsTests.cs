using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;
using PokechiDesktop;

internal static class ExtraBattleFormsTests
{
    static int checks, frames;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static object Field(object instance, string name) { return instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(instance); }
    static object Call(object instance, string name, params object[] args) { return instance.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(instance, args); }
    [STAThread] static int Main()
    {
        try
        {
            string root = Directory.GetCurrentDirectory(); var catalog = new PokemonCatalog(root);
            string output = Path.Combine(root, "diagnostics", "extra-battle-forms-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(output);
            var rows = File.ReadAllLines(Path.Combine(root, "assets/pokemon-battle-forms.csv")).Skip(1).Select(r => r.Split(',')).ToArray();
            Check(rows.Length == 25 && catalog.Species.Count == 1379, "25 new forms + existing 1354");
            Check(catalog.Species.Select(s => s.Number).Distinct().Count() == 1025, "No new national species");
            Check(catalog.Species.Select(s => s.Name).Distinct().Count() == 1379, "Unique Korean names");
            Check(catalog.Species.Count(s => s.UsesModernSprites) == 25, "Extra modern naming route scope");
            Check(!catalog.Species.Any(s => s.Key.Contains("_mega") || s.Key.Contains("_gmax") || s.Key.EndsWith("_primal")), "Deferred families entered product");
            Check(catalog.Get("koraidon_limited_build") == null && catalog.Get("miraidon_low_power_mode") == null, "Previously excluded rides added");
            var all = new HashSet<string>(catalog.Species.Select(s => s.Key));
            var official = new HashSet<string>(all); official.Remove("arceus_legend");
            Check(catalog.IsLegendFormUnlocked(official, official, true), "New full dex cannot unlock reward");
            var seed = new PetState { ActiveKey = "arceus", ActivePath = "arceus", HatchKey = "arceus", Stage = 1 };
            seed.DiscoveredKeys.UnionWith(all); seed.ShinyKeys.UnionWith(all);
            string stateFile = Path.Combine(output, "isolated.state.txt"); seed.Save(stateFile);
            using (var pet = new PetWindow(root, stateFile, false))
            foreach (string[] row in rows)
            {
                string key = row[0]; var species = catalog.Get(key); var baseSpecies = catalog.Get(row[9]);
                Check(species.Number == int.Parse(row[1]) && species.Name == row[2] && species.Region == row[7] && species.Generation == int.Parse(row[8]), "Metadata " + key);
                Check(species.Types.SequenceEqual(row[4] == "" ? new[] { row[3] } : new[] { row[3], row[4] }), "Types " + key);
                Check(species.Tier == baseSpecies.Tier && catalog.PickPath(key, null).Id == key, "Independent form keeps species evolution tier " + key);
                Check(catalog.Get(baseSpecies.Key) == baseSpecies && catalog.PickPath(baseSpecies.Key, null) != null, "Base form lost " + key);
                Check(catalog.ForGeneration(species.Generation).Any(s => s.Key == key), "Regional generation filter " + key);
                var missing = new HashSet<string>(all); missing.Remove(key); bool shiny;
                Check(catalog.Draw(missing).Key == key, "Independent normal egg " + key);
                Check(catalog.Draw(all, missing, out shiny).Key == key && shiny, "Independent shiny egg " + key);
                var incomplete = new HashSet<string>(official); incomplete.Remove(key);
                Check(!catalog.IsLegendFormUnlocked(official, incomplete, true), "New shiny form omitted from Legend gate " + key);
                Check(!catalog.IsLegendFormUnlocked(incomplete, official, true), "New normal form omitted from Legend gate " + key);
                foreach (bool color in new[] { false, true })
                {
                    foreach (string motion in new[] { "idle", "walk", "walk_left" })
                    {
                        string path = catalog.Sprite(key, motion != "idle", color, motion == "walk_left" ? -1 : 1);
                        Check(Path.GetFileName(path) == (color ? "shiny" : "normal") + "_" + motion + ".gif", "Modern routing even Gen3/4 " + key);
                        using (var image = Image.FromFile(path))
                        {
                            int count = image.GetFrameCount(FrameDimension.Time); frames += count;
                            Check(count > 0 && image.Width == image.Height, "GIF shape " + key);
                            for (int frame = 0; frame < count; frame++) image.SelectActiveFrame(FrameDimension.Time, frame);
                            Check(count == 1 || image.GetPropertyItem(0x5100).Value.Length >= count * 4, "GIF delay metadata " + key);
                        }
                    }
                    Check(catalog.HasNativeLeft(key, color), "Explicit left asset " + key);
                    Call(pet, "SelectPokemonFromPokedex", key, color);
                    var live = (PetState)Field(pet, "state"); var sprite = (PixelPictureBox)Field(pet, "sprite");
                    Check(live.ActiveKey == key && live.ActiveShiny == color && live.Stage == 1 && live.ActivePath == key && !live.AutoRerollPending, "Discovered color selection " + key);
                    Check(Field(pet, "legendAura") == null && Field(pet, "legendThemeStartedAt") == null, "Legend-only effects leaked " + key);
                    Check((Field(pet, "legendaryParticles") != null) == species.IsRare, "Rare particles not connected " + key);
                    using (var card = new Bitmap(260, 142))
                    {
                        pet.DrawToBitmap(card, new Rectangle(Point.Empty, card.Size));
                        foreach (Control child in pet.Controls) child.DrawToBitmap(card, child.Bounds);
                        card.Save(Path.Combine(output, key + (color ? "-shiny" : "-normal") + ".png"));
                    }
                    foreach (int direction in new[] { -1, 1 })
                    {
                        typeof(PetWindow).GetField("walkDirection", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(pet, direction);
                        Call(pet, "ChangeAnimation", true);
                        Check(sprite.Image != null && !sprite.UseLegendPaletteClock, "Actual runtime animation " + key);
                    }
                    var saved = PetState.Load(stateFile, catalog);
                    Check(saved.ActiveKey == key && saved.ActiveShiny == color && saved.DiscoveredKeys.Contains(key), "Saved selection " + key);
                    var cloud = CloudSyncProtocol.Parse(CloudSyncProtocol.Serialize(CloudProgress.Capture(saved, catalog)), catalog, "normal");
                    Check(cloud.Discovered.Contains(key) && cloud.Shiny.Contains(key), "Cloud form identity " + key);
                }
                using (var bitmap = new Bitmap(260, 90)) using (var graphics = Graphics.FromImage(bitmap))
                    Check(LegendaryFrameRenderer.TryDraw(graphics, new Rectangle(5, 5, 248, 74), species) == species.IsRare, "Rare frame " + key);
            }
            using (var dex = new PokedexWindow(catalog, seed, (key, color) => { }))
            {
                var grid = (PokedexGrid)Field(dex, "grid");
                Check(grid.FilteredCount == 1379, "Full dex count");
                foreach (int generation in rows.Select(r => int.Parse(r[8])).Distinct())
                {
                    Call(dex, "SelectRegion", generation, generation == 8 ? "galar" : null);
                    Check(grid.FilteredCount == catalog.ForGeneration(generation).Count(s => generation != 8 || s.Region == "galar"), "Dex region intersection");
                }
            }
            var legacy = new PetState { ActiveKey = "pikachu", ActivePath = "pichu,pikachu,raichu", HatchKey = "pichu", Stage = 2 };
            legacy.DiscoveredKeys.Add("pikachu"); legacy.Save(Path.Combine(output, "legacy.txt"));
            var restored = PetState.Load(Path.Combine(output, "legacy.txt"), catalog);
            Check(restored.ActiveKey == "pikachu" && !rows.Any(r => restored.DiscoveredKeys.Contains(r[0])), "No automatic new form grants");
            Console.WriteLine("PASS Extra battle forms: " + checks + " checks, 25 forms/150 GIFs/" + frames + " GDI decoded frames; 50 offscreen pet selections and mock save/protocol. Evidence: " + output);
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
}
