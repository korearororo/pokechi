using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Drawing;

namespace PokechiDesktop
{
    internal static class Gen7HeadlessTests
    {
        private static void Check(bool condition, string reason)
        {
            if (!condition) throw new Exception(reason);
        }

        private static bool HasVisiblePixel(Bitmap bitmap)
        {
            for (int y = 0; y < bitmap.Height; y++)
            for (int x = 0; x < bitmap.Width; x++)
                if (bitmap.GetPixel(x, y).A != 0) return true;
            return false;
        }

        public static int Main(string[] args)
        {
            string root = Path.GetFullPath(args.Length > 0 ? args[0] : Directory.GetCurrentDirectory());
            string testDirectory = Path.Combine(Path.GetTempPath(), "pokechi-gen7-headless-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(testDirectory);
            try
            {
                var catalog = new PokemonCatalog(root);
                var gen7 = catalog.Species.Where(species => species.Generation == 7).ToList();
                Check(catalog.HasGen5 && catalog.HasGen6 && catalog.HasGen7 && !catalog.Gen5Only,
                    "Full generation catalog missing");
                Check(catalog.Species.Count == 1379 && gen7.Count == 163, "Form count");
                var reviewPages = Enumerable.Range(0, 28)
                    .SelectMany(page => PetUiPreview.ReviewSpecies(catalog, 7, page)).ToList();
                Check(reviewPages.Select(species => species.Key).SequenceEqual(gen7
                    .OrderBy(species => species.Number).ThenBy(species => species.Key)
                    .Select(species => species.Key)), "Gen7 review pages must cover each form exactly once");
                Check(PetUiPreview.ReviewSpecies(catalog, 7, 27).Length == 1,
                    "Gen7 final review page must contain the last form");
                int evolvedPageStarts = 0;
                for (int page = 0; page < 28; page++)
                {
                    string firstKey = PetUiPreview.ReviewSpecies(catalog, 7, page)[0].Key;
                    PetState preview = PetUiPreview.CreatePreviewState(catalog, firstKey);
                    EvolutionPath previewPath = catalog.GetPath(preview.ActivePath);
                    Check(previewPath != null && preview.Stage == previewPath.IndexOf(firstKey) + 1 &&
                          preview.HatchKey == previewPath.Keys[0] && preview.DiscoveredKeys.Contains(firstKey),
                          "Gen7 review page starts at the wrong evolution stage: " + page);
                    if (preview.Stage > 1) evolvedPageStarts++;
                }
                Check(evolvedPageStarts > 0, "Review page stage test did not cover an evolved starter");
                bool outsideReviewPageRejected = false;
                try { PetUiPreview.ReviewSpecies(catalog, 7, 28); }
                catch (ArgumentException) { outsideReviewPageRejected = true; }
                Check(outsideReviewPageRejected, "Out-of-range Gen7 review page accepted");
                Check(catalog.ForGeneration(7).Select(species => species.Key).SequenceEqual(
                    gen7.Select(species => species.Key)), "Gen7 Pokedex filter roster");
                Check(catalog.ForGeneration(0).Count() == 1379, "All-generation Pokedex filter roster");
                Check(catalog.Species.Select(species => species.Name).Distinct().Count() == 1379,
                    "Korean display labels are not unique");
                Check(gen7.Select(species => species.Number).Distinct().Count() == 109, "Gen7 national number count including Ash Greninja");
                Check(gen7.Count(species => species.IsRare) == 39, "Gen7 rare form count");
                Check(gen7.Count(species => species.Number >= 722) == 133 &&
                      gen7.Count(species => species.Number < 722) == 30, "New/older-number Gen7 appearances");
                Check(catalog.Species.Where(species => species.Generation <= 6).Count() == 857,
                    "Existing generations changed");
                var legacyCatalog = new PokemonCatalog(root, false);
                Check(!legacyCatalog.HasGen5 && !legacyCatalog.HasGen7 && legacyCatalog.Species.Count == 554,
                    "Original Gen1-4 catalog changed");
                Check(catalog.Get("rattata_alola").Generation == 7 && catalog.Get("rattata").Generation == 1,
                    "Introduced generation for Alolan forms");
                Check(catalog.Get("raichu_alola").Name == "라이츄 (알로라의 모습)" &&
                      catalog.Get("lycanroc_dusk").Name == "루가루암 (황혼의 모습)", "Korean form labels");
                string[] silvallyTypes = {
                    "normal", "fighting", "flying", "poison", "ground", "rock", "bug", "ghost", "steel",
                    "fire", "water", "grass", "electric", "psychic", "ice", "dragon", "dark", "fairy"
                };
                foreach (string type in silvallyTypes)
                {
                    PokemonSpecies form = catalog.Get("silvally_" + type);
                    Check(form != null && form.Number == 773 && form.Rarity == "legendary" &&
                          form.Types.SequenceEqual(new[] { type }),
                          "Silvally form must display its own single type: " + type);
                }
                using (var normalFrame = new Bitmap(260, 84))
                using (var fireFrame = new Bitmap(260, 84))
                using (var normalGraphics = Graphics.FromImage(normalFrame))
                using (var fireGraphics = Graphics.FromImage(fireFrame))
                {
                    var card = new Rectangle(0, 0, 260, 84);
                    Check(LegendaryFrameRenderer.TryDraw(normalGraphics, card, catalog.Get("silvally_normal")) &&
                          LegendaryFrameRenderer.TryDraw(fireGraphics, card, catalog.Get("silvally_fire")) &&
                          normalFrame.GetPixel(124, 3).ToArgb() != fireFrame.GetPixel(124, 3).ToArgb(),
                          "Silvally legendary frame inlay ignored form type");
                }
                Check(catalog.Paths.Any(path => path.Id == "pikachu,raichu_alola") &&
                      catalog.Paths.Any(path => path.Id == "rockruff,lycanroc_dusk") &&
                      catalog.Paths.Any(path => path.Id == "cosmog,cosmoem,solgaleo") &&
                      catalog.Paths.Any(path => path.Id == "cosmog,cosmoem,lunala") &&
                      catalog.Paths.Any(path => path.Id == "type_null,silvally_fairy"), "Gen7 branch paths");
                Check(catalog.Get("gumshoos_totem").Tier == 0 &&
                      catalog.Get("toucannon").Tier == 2 && catalog.Get("raichu_alola").Tier == 1,
                      "Gen7 evolution tiers");
                var oldFound = new HashSet<string>(catalog.Species.Where(species => species.Generation != 7)
                    .Select(species => species.Key), StringComparer.OrdinalIgnoreCase);
                PokemonSpecies newlyDrawn = catalog.Draw(oldFound);
                Check(newlyDrawn != null && newlyDrawn.Generation == 7 && newlyDrawn.Tier == 0,
                    "Gen7 egg draw after old collection");
                var allFound = new HashSet<string>(catalog.Species.Select(species => species.Key), StringComparer.OrdinalIgnoreCase);
                var allShinyExceptOne = new HashSet<string>(allFound, StringComparer.OrdinalIgnoreCase);
                allShinyExceptOne.Remove("rowlet");
                bool shinyResult;
                Check(catalog.Draw(allFound, allShinyExceptOne, out shinyResult).Key == "rowlet" && shinyResult,
                    "Previously found normal Gen7 form must remain shiny-eligible");
                Check(File.Exists(Path.Combine(root, "assets", "generation-themes", "gen7-sun-moon.png")),
                      "Gen7 card theme");
                using (var theme = Image.FromFile(Path.Combine(root, "assets", "generation-themes", "gen7-sun-moon.png")))
                using (var rendered = new Bitmap(260, 84))
                using (var graphics = Graphics.FromImage(rendered))
                {
                    foreach (PokemonSpecies species in gen7)
                    {
                        Color body, accent;
                        Check(LegendaryFrameRenderer.TryGetColors(species, out body, out accent) == species.IsRare,
                              "Rare material classification: " + species.Key);
                        PetWindow.DrawInfoCard(graphics, theme, species.Name, true, "성장 1단계", 0,
                                               1, "성장 완료", species);
                        using (var frame = new Bitmap(260, 84))
                        using (var frameGraphics = Graphics.FromImage(frame))
                        {
                            Check(LegendaryFrameRenderer.TryDraw(frameGraphics, new Rectangle(0, 0, 260, 84), species) == species.IsRare,
                                  "Rare frame routing: " + species.Key);
                            if (species.IsRare)
                                Check(HasVisiblePixel(frame), "Rare frame rendered no pixels: " + species.Key);
                        }
                        if (species.IsRare)
                        {
                            DateTime started = new DateTime(2026, 10, 16, 0, 0, 0, DateTimeKind.Utc);
                            var particles = new LegendaryEntranceParticles(species, started);
                            Check(particles.IsActive(started.AddMilliseconds(500)) &&
                                  !particles.IsActive(started.AddMilliseconds(1750)),
                                  "Rare particle lifetime: " + species.Key);
                            foreach (bool shiny in new[] { false, true })
                            using (var particleImage = new Bitmap(260, 142))
                            using (var particleGraphics = Graphics.FromImage(particleImage))
                            {
                                particles.Draw(particleGraphics, new Point(130, 110),
                                               started.AddMilliseconds(500), shiny);
                                Check(HasVisiblePixel(particleImage),
                                      "Rare particle rendered no pixels: " + species.Key + " shiny=" + shiny);
                            }
                        }
                    }
                }
                Color dawnBody, dawnAccent, duskBody, duskAccent;
                LegendaryFrameRenderer.TryGetColors(catalog.Get("necrozma_dawn"), out dawnBody, out dawnAccent);
                LegendaryFrameRenderer.TryGetColors(catalog.Get("necrozma_dusk"), out duskBody, out duskAccent);
                Check(dawnBody != duskBody && dawnAccent != duskAccent, "Necrozma form palettes must differ");
                foreach (PokemonSpecies species in gen7)
                {
                    var undiscoveredOne = new HashSet<string>(allFound, StringComparer.OrdinalIgnoreCase);
                    undiscoveredOne.Remove(species.Key);
                    Check(catalog.Draw(undiscoveredOne).Key == species.Key,
                        "Normal form no longer independently drawable: " + species.Key);
                    bool remainingShiny;
                    Check(catalog.Draw(allFound, undiscoveredOne, out remainingShiny).Key == species.Key && remainingShiny,
                        "Shiny form no longer independently drawable: " + species.Key);
                    Check(species.Tier < int.MaxValue && species.Types.Length >= 1 && species.Types.Length <= 2,
                        "Invalid Gen7 record: " + species.Key);
                    Check(!string.IsNullOrWhiteSpace(species.Name) && species.Name.Any(character => character > 127),
                        "Untranslated Gen7 name: " + species.Key);
                    foreach (bool shiny in new[] { false, true })
                    {
                        foreach (bool walking in new[] { false, true })
                        {
                            string path = catalog.Sprite(species.Key, walking, shiny);
                            Check(File.Exists(path), "Missing sprite: " + species.Key);
                        }
                        string right = catalog.Sprite(species.Key, true, shiny, 1);
                        string left = catalog.Sprite(species.Key, true, shiny, -1);
                        Check(File.Exists(left) &&
                              (catalog.HasNativeLeft(species.Key, shiny) == !string.Equals(left, right, StringComparison.OrdinalIgnoreCase)),
                            "Left direction routing: " + species.Key);
                        EvolutionPath selectedPath = catalog.PickPath(species.Key, null);
                        Check(selectedPath != null, "Missing selectable path: " + species.Key);
                        var state = new PetState {
                            ActiveKey = species.Key, ActivePath = selectedPath.Id,
                            Stage = selectedPath.IndexOf(species.Key) + 1, ActiveShiny = shiny,
                            AutoReroll = true, Xp = 17
                        };
                        state.DiscoveredKeys.Add(species.Key);
                        if (shiny) state.ShinyKeys.Add(species.Key);
                        state.ColorProgress[PetState.ColorProgressId(selectedPath.Id, shiny)] =
                            new PokemonProgress { Key = species.Key, Xp = 17, IsShiny = shiny };
                        string statePath = Path.Combine(testDirectory, "state.txt");
                        state.Save(statePath);
                        PetState restored = PetState.Load(statePath, catalog);
                        Check(restored.ActiveKey == species.Key && restored.ActivePath == selectedPath.Id &&
                              restored.ActiveShiny == shiny && restored.DiscoveredKeys.Contains(species.Key) &&
                              restored.ShinyKeys.Contains(species.Key) == shiny && restored.AutoReroll &&
                              restored.ColorProgress.ContainsKey(PetState.ColorProgressId(selectedPath.Id, shiny)),
                            "Selection/save restoration: " + species.Key + " shiny=" + shiny);
                    }
                }
                // The app's 5th-generation-only mode is tested in an isolated
                // built tree so the repository's mode marker and user save stay untouched.
                string builtRoot = Path.Combine(root, "dist");
                string marker = Path.Combine(builtRoot, PokemonCatalog.ModeFile);
                Check(Directory.Exists(Path.Combine(builtRoot, "assets")) && !File.Exists(marker),
                    "Isolated built tree unavailable or has an existing mode marker");
                File.WriteAllText(marker, "gen5-only");
                try
                {
                    var isolated = new PokemonCatalog(builtRoot);
                    Check(isolated.Gen5Only && isolated.Species.Count == 1379 &&
                          isolated.AvailableSpecies.Count() == 178 &&
                          isolated.AvailableSpecies.All(species => species.Generation == 5),
                        "Gen5-only mode escaped its filter");
                    Check(isolated.ForGeneration(7).Count() == 0 && isolated.ForGeneration(0).Count() == 178,
                        "Gen5-only Pokedex filter isolation");
                    Check(PokemonCatalog.SavePath(builtRoot, testDirectory).EndsWith("state.gen5-test.txt"),
                        "Gen5-only save isolation");
                }
                finally { File.Delete(marker); }
                Check(catalog.Get("nihilego").Rarity == "normal" && catalog.Get("poipole").Rarity == "normal" &&
                      catalog.Get("tapu_koko").Rarity == "legendary" &&
                      catalog.Get("magearna").Rarity == "mythical", "Pinned rarity classification");
                var emptyCollection = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var eggBuckets = new int[4];
                for (int draw = 0; draw < 25000; draw++)
                {
                    bool drawnShiny;
                    PokemonSpecies egg = catalog.Draw(emptyCollection, emptyCollection, out drawnShiny);
                    Check(egg != null, "Fresh Gen7 catalog returned no egg");
                    eggBuckets[(drawnShiny ? 2 : 0) + (egg.IsRare ? 1 : 0)]++;
                }
                Check(eggBuckets[0] >= 22000 && eggBuckets[0] <= 23000 &&
                      eggBuckets[1] >= 1100 && eggBuckets[1] <= 1400 &&
                      eggBuckets[2] >= 975 && eggBuckets[2] <= 1275 &&
                      eggBuckets[3] >= 75 && eggBuckets[3] <= 175,
                      "Gen7 catalog changed the 90/5/4.5/0.5 egg distribution");
                int starterShiny = 0;
                for (int roll = 0; roll < 20000; roll++) if (catalog.RollShiny()) starterShiny++;
                Check(starterShiny >= 850 && starterShiny <= 1150,
                      "Gen7 catalog changed the starter's 5 percent shiny roll");
                Console.WriteLine("Gen7 egg buckets / 25000: " + string.Join(",", eggBuckets) +
                                  "; starter shiny / 20000: " + starterShiny);
                string previousSave = Path.Combine(testDirectory, "previous.txt");
                File.WriteAllLines(previousSave, new[] {
                    "stage=2", "activeKey=ivysaur", "hatchKey=bulbasaur",
                    "activePath=bulbasaur,ivysaur,venusaur", "discoveredKeys=bulbasaur,ivysaur",
                    "shinyKeys=", "progress=bulbasaur,ivysaur,venusaur;ivysaur;73;0"
                });
                PetState previous = PetState.Load(previousSave, catalog);
                Check(previous.ActiveKey == "ivysaur" && previous.Stage == 2 &&
                      previous.DiscoveredKeys.Contains("bulbasaur") &&
                      previous.Progress["bulbasaur,ivysaur,venusaur"].Xp == 73,
                    "Prior-format Gen1-6 save compatibility");
                string ancientSave = Path.Combine(testDirectory, "ancient.txt");
                File.WriteAllLines(ancientSave, new[] { "stage=1", "line=0", "xp=12", "discovered=1" });
                PetState ancient = PetState.Load(ancientSave, catalog);
                Check(ancient.ActiveKey == "bulbasaur" && ancient.DiscoveredKeys.Contains("bulbasaur"),
                    "Legacy save migration");
                ancient.Save(ancientSave);
                Check(File.Exists(ancientSave + ".legacy.bak"), "Legacy save backup");
                Console.WriteLine("PASS: 163 Gen7 forms, 326 isolated draws and selection/save restores, 39 rare frames/particles, all sprites/directions, Gen5 isolation");
                return 0;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error.Message);
                return 1;
            }
            finally
            {
                foreach (string file in Directory.GetFiles(testDirectory)) File.Delete(file);
                Directory.Delete(testDirectory);
            }
        }
    }
}
