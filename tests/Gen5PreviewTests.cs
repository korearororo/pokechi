using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace PokechiDesktop
{
    internal static class Gen5PreviewTests
    {
        private static void Check(bool value, string message) { if (!value) { Console.WriteLine("FAIL: " + message); throw new Exception(message); } }

        [STAThread]
        private static int Main()
        {
            string root = Directory.GetCurrentDirectory();
            var oldCatalog = new PokemonCatalog(root, false);
            var catalog = new PokemonCatalog(root);
            string builtRoot = Path.Combine(root, "dist");
            if (Directory.Exists(Path.Combine(builtRoot, "assets")))
                Check(new PokemonCatalog(builtRoot).Species.Count == 730, "Built app cannot locate Gen5 sprites");
            Check(!oldCatalog.HasGen5 && oldCatalog.Species.Count == 554, "Legacy catalog changed");
            Check(catalog.HasGen5 && catalog.Species.Count == 730, "Gen5 forms are missing");
            Check(catalog.Species.Select(item => item.Number).Distinct().Count() == 649, "Gen5 National Dex count");
            Check(catalog.Species.Count(item => item.Generation == 5) == 176, "Gen5 form count");
            Check(catalog.Species.Select(item => item.Name).Distinct().Count() == 730, "Korean form names must be unique");
            Check(catalog.Get("snivy").Name == "주리비얀" && catalog.Get("tornadus_therian").Name.Contains("영물폼"),
                "Representative Korean names");
            Check(catalog.Get("kyurem_black").IsRare && catalog.Get("genesect_chill").IsRare, "Rare form classification");
            foreach (var item in catalog.Species.Where(item => item.Generation == 5))
            {
                Check(item.Tier >= 0 && item.Tier <= 2, "Missing evolution tier: " + item.Key);
                foreach (bool shiny in new[] { false, true })
                    foreach (bool walking in new[] { false, true })
                    {
                        string sprite = catalog.Sprite(item.Key, walking, shiny);
                        Check(File.Exists(sprite), "Missing sprite: " + item.Key);
                        using (var image = Image.FromFile(sprite))
                            Check(image.Width > 0 && image.Height > 0, "Unreadable sprite: " + item.Key);
                    }
            }
            Check(catalog.PickPath("deerling_summer", null).Keys.Contains("sawsbuck_summer"), "Seasonal evolution mismatch");
            Check(catalog.PickPath("frillish_female", null).Keys.Contains("jellicent_female"), "Female evolution mismatch");
            var discovered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int lastTier = 0;
            for (int i = 0; i < 730; i++)
            {
                var drawn = catalog.Draw(discovered);
                Check(drawn != null && drawn.Tier >= lastTier && discovered.Add(drawn.Key), "Draw order or duplicate");
                lastTier = drawn.Tier;
            }
            Check(catalog.Draw(discovered) == null, "Complete dex should stop drawing");
            string statePath = Path.Combine(Path.GetTempPath(), "pokechi-gen5-preview-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                var state = new PetState { ActiveKey = "snivy", HatchKey = "snivy", ActivePath = catalog.PickPath("snivy", null).Id };
                state.DiscoveredKeys.Add("snivy");
                state.ShinyKeys.Add("snivy");
                state.Save(statePath);
                var restored = PetState.Load(statePath, catalog);
                Check(restored.ActiveKey == "snivy" && restored.DiscoveredKeys.Contains("snivy") &&
                    restored.ShinyKeys.Contains("snivy"), "Gen5 save roundtrip");
                using (var dex = new PokedexWindow(catalog, restored, null))
                {
                    Check(dex.Controls.OfType<PokedexRegionButton>().Count() == 6, "Gen5 region filter missing");
                    Check(dex.Controls.OfType<PokedexRegionButton>().Max(button => button.Bottom) <
                          dex.Controls.OfType<CheckBox>().Single().Top, "Gen5 sidebar controls overlap");
                    var grid = dex.Controls.OfType<PokedexGrid>().Single();
                    Check(grid.Controls.Count == 730, "Gen5 dex cards missing");
                    typeof(PokedexWindow).GetMethod("SelectGeneration", BindingFlags.NonPublic | BindingFlags.Instance)
                        .Invoke(dex, new object[] { 5 });
                    Check(dex.Controls.OfType<PokedexRegionButton>().Single(button => button.GenerationIndex == 5).Selected &&
                          grid.Controls.OfType<PokedexCard>().Count(card => catalog.Get(card.Key).Generation == 5) == 176,
                          "Gen5 filter selection or card count");
                }
                restored.ActiveKey = "pikachu";
                restored.ActivePath = catalog.PickPath("pikachu", null).Id;
                restored.Save(statePath);
                Check(PetState.Load(statePath, catalog).DiscoveredKeys.Contains("snivy"), "Gen5 discovery must survive saving another Pokemon");
                var lateState = new PetState();
                foreach (var item in catalog.Species.Where(item => item.Generation == 5))
                { lateState.DiscoveredKeys.Add(item.Key); lateState.ShinyKeys.Add(item.Key); }
                using (var dex = new PokedexWindow(catalog, lateState, null))
                {
                    dex.StartPosition = FormStartPosition.Manual;
                    dex.Location = new Point(10000, 100);
                    dex.Show();
                    Application.DoEvents();
                    var grid = dex.Controls.OfType<PokedexGrid>().Single();
                    var cards = grid.Controls.OfType<PokedexCard>().ToArray();
                    for (int i = 0; i < cards.Length; i++)
                    {
                        if (catalog.Get(cards[i].Key).Generation != 5) continue;
                        grid.AutoScrollPosition = new Point(0, (i / 2) * 121);
                        Application.DoEvents();
                        var card = cards[i];
                        var star = card.Controls.OfType<Button>().Single();
                        Check(card.Visible && card.Bottom > 0 && card.Top < grid.ClientSize.Height,
                            "Late catalog card unreachable: " + card.Key);
                        Check(star.Visible && card.ClientRectangle.Contains(star.Bounds) &&
                            star.PointToScreen(Point.Empty).Y - card.PointToScreen(Point.Empty).Y == 6,
                            "Shiny toggle escaped late card: " + card.Key);
                    }
                    dex.Controls.OfType<CheckBox>().Single().Checked = true;
                    Application.DoEvents();
                    Check(grid.FilteredCount == 176 && cards.Single(c => c.Key == "victini").Visible,
                        "Filtering after scrolling must return to first Gen5 card");
                    Check(cards.Where(c => c.Visible).All(c => c.Controls.OfType<Button>().Single().Top == 6),
                        "Filtering must not corrupt child button coordinates");
                    dex.Close();
                }
                var oldState = new PetState { ActiveKey = "pikachu", HatchKey = "pikachu", ActivePath = oldCatalog.PickPath("pikachu", null).Id };
                oldState.DiscoveredKeys.Add("bulbasaur");
                oldState.Save(statePath);
                Check(PetState.Load(statePath, catalog).DiscoveredKeys.Contains("bulbasaur"), "Old save must load in Gen5 preview");
            }
            finally { if (File.Exists(statePath)) File.Delete(statePath); }
            Console.WriteLine("Gen5 app catalog, sprites, draw, dex, and save: OK");
            return 0;
        }
    }
}
