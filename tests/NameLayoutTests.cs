using System;
using System.Drawing;
using System.IO;
using System.Linq;

namespace PokechiDesktop
{
    internal static class NameLayoutTests
    {
        private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
        public static int Main()
        {
            try { Run(); return 0; }
            catch (Exception error) { Console.Error.WriteLine(error.Message); return 1; }
        }

        private static void Run()
        {
            string root = Directory.GetCurrentDirectory();
            var catalog = new PokemonCatalog(root);
            int forms = 0;
            using (var image = new Bitmap(520, 320))
            using (var graphics = Graphics.FromImage(image))
            using (var format = new StringFormat { FormatFlags = StringFormatFlags.NoWrap })
            {
                foreach (var species in catalog.Species)
                {
                    var lines = PokemonNameLayout.Split(species.Name);
                    bool hasForm = lines[1].Length > 0;
                    Check(!lines[0].Contains("★"), "Star entered base name: " + species.Key);
                    if (hasForm)
                    {
                        forms++;
                        // Form-specific identifiers also cover the one retained form
                        // of species whose temporary battle forms are out of scope.
                        Check(catalog.Species.Count(s => s.Number == species.Number) > 1 || species.Key.Contains("_") || species.Generation == 8, "Unexpected parenthetical label: " + species.Key);
                        Check(lines[0] + " (" + lines[1] + ")" == species.Name, "Name data changed: " + species.Key);
                        string displayForm = PokemonNameLayout.DisplayForm(lines[1]);
                        using (var fitted = new Font("Malgun Gothic", PokemonNameLayout.FittedFontSize(graphics,
                            displayForm, 7.5f, 5.5f, 104), FontStyle.Bold))
                            Check(graphics.MeasureString(displayForm, fitted, 10000, format).Width <= 104,
                                "Form name exceeds pet title width: " + species.Key);
                        using (var dexForm = new Font("Malgun Gothic", 7.5f, FontStyle.Bold))
                            Check(graphics.MeasureString(displayForm, dexForm, 10000, format).Width <= 158,
                                "Form name exceeds Pokedex card width: " + species.Key);
                    }
                    else Check(lines[0] == species.Name, "Single-line name changed: " + species.Key);
                    using (var title = new Font("Malgun Gothic", PokemonNameLayout.FittedFontSize(graphics,
                        lines[0], lines[0].Length > 6 ? 8f : 10.5f, 6f, 91), FontStyle.Bold))
                        Check(graphics.MeasureString(lines[0], title, 10000, format).Width <= 91,
                            "Name exceeds shiny pet title width: " + species.Key);
                }
                string[] keys = { "unown_a", "deoxys_attack", "arceus_fairy", "deerling_summer", "furfrou_debutante", "hoopa_unbound", "pikachu", "rotom_heat" };
                graphics.Clear(Color.FromArgb(32, 32, 40));
                for (int index = 0; index < keys.Length; index++)
                {
                    var species = catalog.Get(keys[index]);
                    Check(species != null, "Missing representative: " + keys[index]);
                    var saved = graphics.Save();
                    graphics.TranslateTransform((index % 2) * 260, (index / 2) * 80);
                    PetWindow.DrawInfoCard(graphics, null, species.Name, true, "성장 1단계", 0, 1, "성장 완료", species);
                    graphics.Restore(saved);
                }
                Directory.CreateDirectory(Path.Combine(root, "diagnostics"));
                image.Save(Path.Combine(root, "diagnostics", "name-layout-cross-generation.png"));
            }
            Console.WriteLine("PASS: " + catalog.Species.Count + " catalog names / " + forms + " explicit form labels; no name/key edits, all form lines fit 104px; cross-generation rendering saved.");
        }
    }
}
