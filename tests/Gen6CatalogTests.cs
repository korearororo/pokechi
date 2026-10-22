using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PokechiDesktop
{
    internal static class Gen6CatalogTests
    {
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        public static void Main(string[] args)
        {
            string root = args.Length > 0 ? args[0] : Directory.GetCurrentDirectory();
            var catalog = new PokemonCatalog(root);
            var gen6 = catalog.Species.Where(species => species.Generation == 6).ToList();
            Check(catalog.HasGen5 && catalog.HasGen6 && catalog.HasGen7, "Generation loader missing");
            Check(catalog.Species.Count == 1379 && gen6.Count == 121, "Catalog form count");
            Check(catalog.Species.Count(species => species.Generation <= 6) == 857, "Existing catalog plus approved battle forms");
            Check(gen6.Select(species => species.Number).Distinct().Count() == 72, "Gen6 species count");
            Check(gen6.Select(species => species.Number).Min() == 650 &&
                  gen6.Select(species => species.Number).Max() == 721, "Gen6 dex span");
            Check(gen6.All(species => species.Tier < int.MaxValue), "Unreachable evolution tier");
            Check(catalog.Get("sylveon").Tier == 1 &&
                  catalog.Paths.Any(path => path.Id == "eevee,sylveon"), "Eevee to Sylveon evolution missing");
            Check(PokemonNameLayout.Split("★ 후파 (굴레를 벗어난 후파)").SequenceEqual(new[] { "후파", "굴레를 벗어난 후파" }), "Name/form/star separation");
            Check(PokemonNameLayout.Split("피카츄").SequenceEqual(new[] { "피카츄", "" }), "Single-line name preservation");
            Check(PokemonNameLayout.SpriteViewport("hoopa") == new System.Drawing.Rectangle(19, 36, 27, 26) &&
                  gen6.Where(species => species.Key != "hoopa").All(species => PokemonNameLayout.SpriteViewport(species.Key).IsEmpty), "Only base Hoopa should use the opaque viewport");
            Check(gen6.Count(species => species.IsRare) == 8, "Legendary/mythical form count");
            Check(gen6.Where(species => species.IsRare).All(species =>
                (species.Number <= 718 && species.Rarity == "legendary") ||
                (species.Number >= 719 && species.Rarity == "mythical")), "Rarity assignment");
            foreach (var species in gen6)
            {
                Check(!string.IsNullOrWhiteSpace(species.Name) && !species.Name.All(c => c < 128),
                      "Untranslated card name: " + species.Key);
                foreach (bool shiny in new[] { false, true })
                    foreach (bool walking in new[] { false, true })
                        Check(File.Exists(catalog.Sprite(species.Key, walking, shiny)),
                              "Missing registered sprite: " + species.Key);
            }
            Check(catalog.Sprite("furfrou_debutante", true, true, -1).EndsWith("shiny_walk_left.gif"),
                  "Native left walking sprite not selected");
            Check(catalog.Sprite("furfrou_debutante", true, false, -1).EndsWith("normal_walk_left.gif"),
                  "Native normal left walking sprite not selected");
            Check(catalog.Sprite("furfrou_diamond", true, true, -1).EndsWith("shiny_walk.gif"),
                  "Other forms should mirror the existing source");
            foreach (var species in gen6)
            {
                System.Drawing.Color body, accent;
                Check(LegendaryFrameRenderer.TryGetColors(species, out body, out accent) == species.IsRare,
                      "Frame color classification: " + species.Key);
            }
            Check(File.Exists(Path.Combine(root, "assets", "generation-themes", "gen6-xy.png")),
                  "Gen6 card theme missing");
            Console.WriteLine("PASS: runtime Gen6 catalog, paths, names, sprites, native left, rarity frame and theme");
        }
    }
}
