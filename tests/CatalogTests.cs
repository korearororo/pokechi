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
    internal static class Tests
    {
        private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }

        [STAThread]
        private static int Main()
        {
            var catalog = new PokemonCatalog(Directory.GetCurrentDirectory(), false);
            Check(catalog.Species.Count == 554, "Expected 554 forms");
            Check(catalog.Species.Select(species => species.Number).Distinct().Count() == 493, "Expected all 493 National Dex numbers");
            Check(catalog.Species.All(species => species.Name.Any(ch => ch >= '가' && ch <= '힣')), "Every display name needs Korean text");
            Check(catalog.Species.Select(species => species.Name).Distinct().Count() == 554, "Every form needs a distinct Korean name");
            Check(catalog.Get("bulbasaur").Name == "이상해씨" && catalog.Get("pikachu").Name == "피카츄", "Representative names must match Korean sources");
            Check(catalog.Get("deoxys_attack").Name == "테오키스 (어택폼)" && catalog.Get("rotom_heat").Name == "히트로토무", "Form names must be localized");
            Check(catalog.Get("arceus_bug").Name == "아르세우스 (벌레 타입)", "Type forms must be distinguishable");
            Check(catalog.Get("arceus_fairy").Name == "아르세우스 (페어리 타입)" && string.Join("/", catalog.Get("arceus_fairy").Types) == "fairy",
                "Fairy Arceus must be localized and typed correctly");
            Check(catalog.Species.All(species => species.Tier >= 0 && species.Tier <= 2), "Every species needs a valid tier");
            Check(catalog.Species.All(species => File.Exists(catalog.Sprite(species.Key, false))), "Every species needs a sprite");
            Check(catalog.Species.All(species => File.Exists(catalog.Sprite(species.Key, false, true)) && File.Exists(catalog.Sprite(species.Key, true, true))), "Every species needs shiny sprites");
            foreach (string color in new[] { "default", "shiny" })
                foreach (string motion in new[] { "idle", "walk" })
                    using (var image = Image.FromFile(Path.Combine(Directory.GetCurrentDirectory(), "assets", "pokemon", "gen4", "arceus_fairy", color + "_" + motion + "_8fps.gif")))
                        Check(image.Width == 64 && image.Height == 64 && image.GetFrameCount(FrameDimension.Time) == (motion == "idle" ? 6 : 8),
                            "Fairy Arceus must have complete 64px animations");
            Check(catalog.Paths.All(path => path.Keys.All(key => catalog.Get(key) != null)), "Every evolution path must resolve");
            Check(catalog.Species.Count(species => species.Tier == 0 && species.IsRare) == 57, "Rare source data must include all 57 initial forms");

            using (var ordinary = new Bitmap(260, 84))
            using (var framed = new Bitmap(260, 84))
            using (var reward = new Bitmap(260, 84))
            using (var ordinaryGraphics = Graphics.FromImage(ordinary))
            using (var framedGraphics = Graphics.FromImage(framed))
            using (var rewardGraphics = Graphics.FromImage(reward))
            {
                ordinaryGraphics.Clear(Color.Black);
                framedGraphics.Clear(Color.Black);
                rewardGraphics.Clear(Color.Black);
                PetWindow.DrawInfoCard(ordinaryGraphics, null, "프리져", false, "성장 1단계", 500, .5f, "250 / 500");
                PetWindow.DrawInfoCard(framedGraphics, null, "프리져", false, "성장 1단계", 500, .5f, "250 / 500", catalog.Get("articuno"));
                Check(ordinary.GetPixel(6, 40).ToArgb() != framed.GetPixel(6, 40).ToArgb(), "Articuno must receive a distinct metal frame");
                Check(ordinary.GetPixel(80, 42).ToArgb() == framed.GetPixel(80, 42).ToArgb(), "The frame must preserve the card interior");
                Check(LegendaryFrameRenderer.TryDraw(framedGraphics, new Rectangle(5, 5, 248, 74), catalog.Get("mewtwo")),
                    "Mewtwo must receive its own frame");
                var arceusForms = new HashSet<string>(catalog.Species.Where(species => species.Number == 493).Select(species => species.Key), StringComparer.OrdinalIgnoreCase);
                Check(arceusForms.Count == 18 && LegendaryFrameRenderer.HasArceusReward(arceusForms),
                    "All 18 Arceus types must unlock the reward");
                arceusForms.Remove("arceus_fairy");
                Check(!LegendaryFrameRenderer.HasArceusReward(arceusForms), "The reward must stay locked at 17 types");
                Check(LegendaryFrameRenderer.TryDraw(rewardGraphics, new Rectangle(5, 5, 248, 74), catalog.Get("arceus_water"), true),
                    "The reward frame must apply to every Arceus form");
                Check(reward.GetPixel(6, 40).ToArgb() != Color.Black.ToArgb(), "The reward must draw a visible frame");
                Check(LegendaryFrameRenderer.TryDraw(rewardGraphics, new Rectangle(5, 5, 248, 74), catalog.Get("arceus"), false),
                    "Arceus must show its regular jeweled frame before the reward unlocks");
                Check(LegendaryFrameRenderer.TryDraw(rewardGraphics, new Rectangle(5, 5, 248, 74), catalog.Get("mewtwo"), true),
                    "Other Pokemon must keep their own frames when the Arceus reward is unlocked");
                Check(!LegendaryFrameRenderer.TryDraw(rewardGraphics, new Rectangle(5, 5, 248, 74), catalog.Get("pikachu")),
                    "Ordinary Pokemon must not receive a legendary frame");
            }
            var rareForms = catalog.Species.Where(species => species.IsRare).ToArray();
            Check(rareForms.Length == 57 && rareForms.Select(species => species.Number).Distinct().Count() == 35,
                "The current catalog must contain 35 rare species across 57 forms");
            foreach (var species in rareForms)
                using (var frame = new Bitmap(260, 84))
                using (var graphics = Graphics.FromImage(frame))
                {
                    Check(LegendaryFrameRenderer.TryDraw(graphics, new Rectangle(5, 5, 248, 74), species),
                        "Missing frame: " + species.Key);
                    Check(frame.GetPixel(6, 40).A > 0, "Frame must be visible: " + species.Key);
                    Check(frame.GetPixel(80, 42).A == 0, "Frame must preserve the card interior: " + species.Key);
                }
            var particleStart = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            foreach (var species in rareForms)
                using (var effect = new Bitmap(260, 142))
                using (var graphics = Graphics.FromImage(effect))
                {
                    graphics.Clear(Color.Fuchsia);
                    var particles = new LegendaryEntranceParticles(species, particleStart);
                    Check(particles.IsActive(particleStart.AddMilliseconds(600)) &&
                          !particles.IsActive(particleStart.AddMilliseconds(1800)),
                        "Legendary particles must be a brief entrance effect: " + species.Key);
                    particles.Draw(graphics, new Point(130, 109), particleStart.AddMilliseconds(600), false);
                    int pixels = 0;
                    for (int y = 82; y < 140; y++)
                        for (int x = 0; x < 260; x++)
                            if (effect.GetPixel(x, y).ToArgb() != Color.Fuchsia.ToArgb()) pixels++;
                    Check(pixels > 0, "Missing legendary particles: " + species.Key);
                    graphics.Clear(Color.Fuchsia);
                    particles.Draw(graphics, new Point(130, 109), particleStart.AddMilliseconds(600), true);
                    bool shinyCombinationVisible = false;
                    for (int y = 82; y < 140 && !shinyCombinationVisible; y++)
                        for (int x = 0; x < 260 && !shinyCombinationVisible; x++)
                            shinyCombinationVisible = effect.GetPixel(x, y).ToArgb() != Color.Fuchsia.ToArgb();
                    Check(shinyCombinationVisible, "Rare shiny Pokemon must retain a reduced legendary effect: " + species.Key);
                }
            Color ordinaryBody, ordinarySignature;
            Check(!LegendaryFrameRenderer.TryGetColors(catalog.Get("pikachu"), out ordinaryBody, out ordinarySignature),
                "Ordinary Pokemon must not receive a legendary particle palette");

            string rewardSavePath = Path.Combine(Path.GetTempPath(), "pokechi-arceus-reward-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                var rewardState = new PetState {
                    Stage = 1, ActiveKey = "arceus", HatchKey = "arceus",
                    ActivePath = catalog.PickPath("arceus", null).Id
                };
                foreach (var form in catalog.Species.Where(species => species.Number == 493)) rewardState.DiscoveredKeys.Add(form.Key);
                rewardState.Save(rewardSavePath);
                var restored = PetState.Load(rewardSavePath, catalog);
                Check(restored.DiscoveredKeys.Count(key => catalog.Get(key).Number == 493) == 18 &&
                      LegendaryFrameRenderer.HasArceusReward(restored.DiscoveredKeys),
                    "The reward must survive saving and restarting");
                restored.ActiveKey = "arceus_water";
                restored.ActivePath = catalog.PickPath(restored.ActiveKey, null).Id;
                restored.Save(rewardSavePath);
                Check(LegendaryFrameRenderer.HasArceusReward(PetState.Load(rewardSavePath, catalog).DiscoveredKeys),
                    "Selecting another discovered Arceus form must preserve the reward");
            }
            finally { if (File.Exists(rewardSavePath)) File.Delete(rewardSavePath); }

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
            Check(rareDraws > 9000 && rareDraws < 11000, "Rare draws should be about 5 percent");
            Check(arceusDraws > 0 && mewDraws > 0 && arceusDraws < mewDraws * 3 && mewDraws < arceusDraws * 3,
                "Arceus forms should not inflate its species odds");
            int shinyRolls = 0;
            for (int i = 0; i < 100000; i++) if (catalog.RollShiny()) shinyRolls++;
            Check(shinyRolls > 4400 && shinyRolls < 5600, "Starter shiny rolls should be about 5 percent");
            var eggBuckets = new int[4];
            for (int i = 0; i < 40000; i++)
            {
                bool eggShiny;
                PokemonSpecies egg = catalog.Draw(noDiscoveries, noDiscoveries, out eggShiny);
                Check(egg != null, "An uncollected egg must have a candidate");
                eggBuckets[(eggShiny ? 2 : 0) + (egg.IsRare ? 1 : 0)]++;
            }
            Check(eggBuckets[0] > 35200 && eggBuckets[0] < 36800, "Normal common eggs should be about 90 percent");
            Check(eggBuckets[1] > 1700 && eggBuckets[1] < 2300, "Normal rare eggs should be about 5 percent");
            Check(eggBuckets[2] > 1500 && eggBuckets[2] < 2100, "Shiny common eggs should be about 4.5 percent");
            Check(eggBuckets[3] > 130 && eggBuckets[3] < 270, "Shiny rare eggs should be about 0.5 percent");
            var everyNormal = new HashSet<string>(catalog.Species.Select(species => species.Key));
            var everyShiny = new HashSet<string>(everyNormal);
            everyShiny.Remove("bulbasaur");
            bool drawnShiny;
            PokemonSpecies shinyAfterNormal = catalog.Draw(everyNormal, everyShiny, out drawnShiny);
            Check(shinyAfterNormal != null && shinyAfterNormal.Key == "bulbasaur" && drawnShiny,
                "A normal discovery must leave the same Pokemon's shiny form obtainable");
            everyShiny.Add("bulbasaur");
            Check(catalog.Draw(everyNormal, everyShiny, out drawnShiny) == null,
                "A Pokemon must not repeat after both colors are collected");
            everyNormal.Remove("bulbasaur");
            Check(catalog.Draw(everyNormal, everyShiny, out drawnShiny) == null,
                "A shiny discovery must also count as the normal form, even if a caller omitted that normal key");

            var discovered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int lastTier = 0;
            for (int i = 0; i < 554; i++)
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

            var drawDexButton = typeof(PokedexWindow).GetMethod("DrawDexButton", BindingFlags.NonPublic | BindingFlags.Static);
            using (var minus = new Bitmap(27, 27))
            using (var close = new Bitmap(27, 27))
            using (var minusGraphics = Graphics.FromImage(minus))
            using (var closeGraphics = Graphics.FromImage(close))
            {
                drawDexButton.Invoke(null, new object[] { minusGraphics, new Rectangle(0, 0, 27, 27), "−", false });
                drawDexButton.Invoke(null, new object[] { closeGraphics, new Rectangle(0, 0, 27, 27), "×", true });
                Check(minus.GetPixel(13, 13).R > 230 && close.GetPixel(13, 13).R > 230,
                    "Dex minimize and close glyphs must share the button center");
            }
            var iconCache = (Dictionary<string, Image>)typeof(PokemonTypeDisplay)
                .GetField("icons", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            using (var typeIcon = new Bitmap(Path.Combine(Directory.GetCurrentDirectory(), "assets", "type-icons", "grass.png")))
            using (var badge = new Bitmap(80, 35))
            using (var badgeGraphics = Graphics.FromImage(badge))
            {
                iconCache["grass"] = typeIcon;
                try
                {
                    PokemonTypeDisplay.DrawBadge(badgeGraphics, "grass", 0, 0);
                    Check(badge.GetPixel(21, 11).A > 0 && badge.GetPixel(24, 11).A == 0,
                        "Type orb should fit the smaller 22px footprint");
                }
                finally { iconCache.Remove("grass"); }
            }

            var filterState = new PetState();
            filterState.DiscoveredKeys.Add("bulbasaur");
            filterState.DiscoveredKeys.Add("chikorita");
            filterState.ShinyKeys.Add("bulbasaur");
            string selectedKey = null;
            bool selectedShiny = false;
            using (var dex = new PokedexWindow(catalog, filterState, delegate(string key, bool shiny) { selectedKey = key; selectedShiny = shiny; }))
            {
                var grid = dex.Controls.OfType<PokedexGrid>().Single();
                Check(grid.Controls.Count == 554 && grid.AutoScroll, "Dex must contain 554 scrollable cards");
                Check(dex.Icon != null, "Dex window needs the app icon");
                var generations = dex.Controls.OfType<PokedexRegionButton>().OrderBy(button => button.GenerationIndex).ToArray();
                Check(generations.Length == 5 && generations[0].Selected, "Dex should show five generation buttons with all selected");
                var discoveredOnly = dex.Controls.OfType<CheckBox>().Single();
                dex.Show();
                Check(grid.FilteredCount == 554, "All generations should be visible by default");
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
                Check(grid.FilteredCount == 2, "Discovered-only filter should show two entries");
                generations[1].PerformClick();
                Check(generations[1].Selected && !generations[0].Selected, "First generation button should become selected");
                Check(grid.FilteredCount == 1, "First generation discovered filter should show one entry");
                generations[2].PerformClick();
                Check(grid.FilteredCount == 1, "Second generation discovered filter should show one entry");
                discoveredOnly.Checked = false;
                Check(grid.FilteredCount == catalog.Species.Count(species => species.Generation == 2), "Second generation should include every form");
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
                File.WriteAllLines(savePath, new[] { "stage=0", "hatchKey=bulbasaur", "activePath=bulbasaur,ivysaur,venusaur",
                    "discoveredKeys=", "shinyKeys=bulbasaur" });
                PetState shinyOnlySave = PetState.Load(savePath, catalog);
                Check(shinyOnlySave.ShinyKeys.Contains("bulbasaur") && shinyOnlySave.DiscoveredKeys.Contains("bulbasaur"),
                    "A shiny-only older save must also unlock the normal form");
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
