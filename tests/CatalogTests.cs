using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace PokechiDesktop
{
    internal static class Tests
    {
        private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }

        [STAThread]
        private static int Main()
        {
            var catalog = new PokemonCatalog(Directory.GetCurrentDirectory());
            Check(catalog.Species.Count == 553, "Expected 553 species");
            Check(catalog.Species.Select(species => species.Number).Distinct().Count() == 493, "Expected all 493 National Dex numbers");
            Check(catalog.Species.All(species => species.Name.Any(ch => ch >= '가' && ch <= '힣')), "Every display name needs Korean text");
            Check(catalog.Species.Select(species => species.Name).Distinct().Count() == 553, "Every form needs a distinct Korean name");
            Check(catalog.Get("bulbasaur").Name == "이상해씨" && catalog.Get("pikachu").Name == "피카츄", "Representative names must match Korean sources");
            Check(catalog.Get("deoxys_attack").Name == "테오키스 (어택폼)" && catalog.Get("rotom_heat").Name == "히트로토무", "Form names must be localized");
            Check(catalog.Get("arceus_bug").Name == "아르세우스 (벌레 타입)", "Type forms must be distinguishable");
            Check(catalog.Species.All(species => species.Tier >= 0 && species.Tier <= 2), "Every species needs a valid tier");
            Check(catalog.Species.All(species => File.Exists(catalog.Sprite(species.Key, false))), "Every species needs a sprite");
            Check(catalog.Species.All(species => File.Exists(catalog.Sprite(species.Key, false, true)) && File.Exists(catalog.Sprite(species.Key, true, true))), "Every species needs shiny sprites");
            Check(catalog.Paths.All(path => path.Keys.All(key => catalog.Get(key) != null)), "Every evolution path must resolve");
            Check(catalog.Species.Count(species => species.Tier == 0 && species.IsRare) == 56, "Rare source data must include all 56 initial forms");

            var sparkleStart = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var sparkles = new ShinySparkles(new Random(42), sparkleStart);
            Check(sparkles.IsActive(sparkleStart.AddMilliseconds(600)) && !sparkles.IsActive(sparkleStart.AddMilliseconds(1400)),
                "Shiny particles should expire after their short entrance effect");
            using (var preview = new Bitmap(260, 142))
            using (var graphics = Graphics.FromImage(preview))
            {
                graphics.Clear(Color.Black);
                sparkles.Draw(graphics, new Point(130, 109), sparkleStart.AddMilliseconds(600));
                bool drewParticle = false;
                for (int y = 80; y < preview.Height && !drewParticle; y++)
                    for (int x = 65; x < 195 && !drewParticle; x++)
                        drewParticle = preview.GetPixel(x, y).ToArgb() != Color.Black.ToArgb();
                Check(drewParticle, "Shiny entrance effect should draw visible particles around the sprite");
            }

            var noDiscoveries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int rareDraws = 0;
            int arceusDraws = 0;
            int mewDraws = 0;
            for (int i = 0; i < 200000; i++)
            {
                PokemonSpecies sample = catalog.Draw(noDiscoveries);
                if (sample.IsRare) rareDraws++;
                if (sample.Number == 493) arceusDraws++;
                if (sample.Number == 151) mewDraws++;
            }
            Check(rareDraws > 3500 && rareDraws < 4500, "Rare draws should be about 2 percent");
            Check(arceusDraws > 0 && mewDraws > 0 && arceusDraws < mewDraws * 3 && mewDraws < arceusDraws * 3,
                "Arceus forms should not inflate its species odds");
            int shinyRolls = 0;
            for (int i = 0; i < 100000; i++) if (catalog.RollShiny()) shinyRolls++;
            Check(shinyRolls > 600 && shinyRolls < 1000, "Shiny rolls should be about 1 in 128");

            var discovered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int lastTier = 0;
            for (int i = 0; i < 553; i++)
            {
                PokemonSpecies drawn = catalog.Draw(discovered);
                Check(drawn != null && !discovered.Contains(drawn.Key), "Draw must not repeat");
                Check(drawn.Tier >= lastTier, "Draw order must advance by tier");
                lastTier = drawn.Tier;
                discovered.Add(drawn.Key);
            }
            Check(catalog.Draw(discovered) == null, "Complete dex must stop drawing");

            Check(catalog.Species.All(species => species.Types.Length >= 1 && species.Types.Length <= 2), "Every dex entry needs one or two types");
            Check(string.Join("/", catalog.Get("bulbasaur").Types) == "grass/poison", "Bulbasaur must have both source types");
            Check(string.Join("/", catalog.Get("clefairy").Types) == "fairy", "Clefairy must use its current Fairy type");
            Check(string.Join("/", catalog.Get("jigglypuff").Types) == "normal/fairy", "Jigglypuff must have Normal/Fairy types");
            Check(string.Join("/", catalog.Get("togetic").Types) == "fairy/flying", "Togetic must have Fairy/Flying types");
            Check(string.Join("/", catalog.Get("mawile").Types) == "steel/fairy", "Mawile must have Steel/Fairy types");
            Check(string.Join("/", catalog.Get("rotom").Types) == "electric/ghost", "Base Rotom must retain Electric/Ghost types");
            Check(string.Join("/", catalog.Get("rotom_wash").Types) == "electric/water", "Wash Rotom must use its form types");
            Check(PokemonTypeDisplay.Name("grass") == "풀" && PokemonTypeDisplay.Name("fairy") == "페어리", "Type badges must use Korean names");

            var filterState = new PetState();
            filterState.DiscoveredKeys.Add("bulbasaur");
            filterState.DiscoveredKeys.Add("chikorita");
            filterState.ShinyKeys.Add("bulbasaur");
            string selectedKey = null;
            bool selectedShiny = false;
            using (var dex = new PokedexWindow(catalog, filterState, delegate(string key, bool shiny) { selectedKey = key; selectedShiny = shiny; }))
            {
                var grid = dex.Controls.OfType<FlowLayoutPanel>().Single();
                Check(grid.Controls.Count == 553 && grid.AutoScroll, "Dex must contain 553 scrollable cards");
                Check(dex.Icon != null, "Dex window needs the app icon");
                var generations = dex.Controls.OfType<PokedexRegionButton>().OrderBy(button => button.GenerationIndex).ToArray();
                Check(generations.Length == 5 && generations[0].Selected, "Dex should show five generation buttons with all selected");
                var discoveredOnly = dex.Controls.OfType<CheckBox>().Single();
                dex.Show();
                Check(grid.Controls.Cast<Control>().Count(card => card.Visible) == 553, "All generations should be visible by default");
                var shinyCard = grid.Controls.OfType<PokedexCard>().Single(card => card.Key == "bulbasaur");
                var normalCard = grid.Controls.OfType<PokedexCard>().Single(card => card.Key == "chikorita");
                var hiddenCard = grid.Controls.OfType<PokedexCard>().Single(card => card.Key == "clefairy");
                Check(shinyCard.AccessibleName.Contains("풀") && shinyCard.AccessibleName.Contains("독"), "Discovered card must announce its types");
                Check(!hiddenCard.AccessibleName.Contains("페어리"), "Undiscovered card must not reveal its type");
                var star = shinyCard.Controls.OfType<Button>().Single();
                Check(shinyCard.IsShiny && star.Visible && !shinyCard.IsShowingShiny, "Only unlocked shiny cards should have an inactive star by default");
                Check(!normalCard.Controls.OfType<Button>().Single().Visible, "Normal-only cards must not show a star");
                star.PerformClick();
                Check(shinyCard.IsShowingShiny && selectedKey == null, "Star click must preview shiny without selecting the Pokemon");
                dex.RefreshDiscoveries();
                Check(shinyCard.IsShowingShiny, "Refreshing the dex must preserve the preview choice");
                var cardClick = typeof(PokedexCard).GetMethod("OnMouseClick", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                cardClick.Invoke(shinyCard, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 90, 50, 0) });
                Check(selectedKey == "bulbasaur" && selectedShiny, "Selecting the card must use the previewed shiny color");
                selectedKey = null;
                star.PerformClick();
                Check(!shinyCard.IsShowingShiny && selectedKey == null, "Second star click must restore normal preview without selection");
                cardClick.Invoke(shinyCard, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 90, 50, 0) });
                Check(selectedKey == "bulbasaur" && !selectedShiny, "Selecting after toggling off must use normal color");
                discoveredOnly.Checked = true;
                Check(grid.Controls.Cast<Control>().Count(card => card.Visible) == 2, "Discovered-only filter should show two entries");
                generations[1].PerformClick();
                Check(generations[1].Selected && !generations[0].Selected, "First generation button should become selected");
                Check(grid.Controls.Cast<Control>().Count(card => card.Visible) == 1, "First generation discovered filter should show one entry");
                generations[2].PerformClick();
                Check(grid.Controls.Cast<Control>().Count(card => card.Visible) == 1, "Second generation discovered filter should show one entry");
                discoveredOnly.Checked = false;
                Check(grid.Controls.Cast<Control>().Count(card => card.Visible) == catalog.Species.Count(species => species.Generation == 2), "Second generation should include every form");
                dex.Close();
            }

            string savePath = Path.Combine(Path.GetTempPath(), "pokechi-test-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                File.WriteAllLines(savePath, new[] {
                    "stage=2", "xp=123", "total=456", "line=0", "discovered=3", "canGain=1",
                    "line0stage=2", "line0xp=123", "left=25", "top=30"
                });
                PetState state = PetState.Load(savePath, catalog);
                Check(state.ActiveKey == "ivysaur" && state.DiscoveredKeys.Contains("bulbasaur"), "Legacy migration must preserve evolution and dex");
                Check(state.Progress[state.ActivePath].Xp == 123, "Legacy migration must preserve XP");
                Check(!state.ActiveShiny && !state.HatchShiny && state.ShinyKeys.Count == 0, "Legacy saves must default to normal color");
                state.ActiveShiny = true;
                state.HatchShiny = true;
                state.ShinyKeys.Add("ivysaur");
                state.Progress[state.ActivePath].IsShiny = true;
                state.Save(savePath);
                Check(File.Exists(savePath + ".legacy.bak"), "Migration must back up legacy save");
                PetState reloaded = PetState.Load(savePath, catalog);
                Check(reloaded.ActiveKey == state.ActiveKey && reloaded.Progress[reloaded.ActivePath].Xp == 123, "New save must round trip");
                Check(reloaded.ActiveShiny && reloaded.HatchShiny && reloaded.ShinyKeys.Contains("ivysaur") && reloaded.Progress[reloaded.ActivePath].IsShiny,
                    "Shiny state must survive a save round trip");
                File.WriteAllLines(savePath, new[] { "stage=2", "activeKey=ivysaur", "activePath=bulbasaur,ivysaur,venusaur",
                    "discoveredKeys=bulbasaur,ivysaur", "progress=bulbasaur,ivysaur,venusaur;ivysaur;123" });
                PetState previousVersion = PetState.Load(savePath, catalog);
                Check(!previousVersion.AutoReroll && !previousVersion.AutoRerollPending, "Older saves must default automatic reroll OFF");
                Check(!previousVersion.ActiveShiny && !previousVersion.HatchShiny && !previousVersion.Progress[previousVersion.ActivePath].IsShiny,
                    "Previous version saves must remain readable");
            }
            finally
            {
                if (File.Exists(savePath)) File.Delete(savePath);
                if (File.Exists(savePath + ".legacy.bak")) File.Delete(savePath + ".legacy.bak");
            }
            Console.WriteLine("Rare odds, form grouping, shiny odds/assets/dex/save, previous saves, and existing catalog tests: OK");
            return 0;
        }
    }
}
