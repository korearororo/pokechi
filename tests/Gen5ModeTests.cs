using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;

namespace PokechiDesktop
{
    internal static class Gen5ModeTests
    {
        static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
        [STAThread] static int Main(string[] args)
        {
            try
            {
                string root = Path.GetFullPath(args[0]);
                string data = Path.Combine(root, "save");
                string config = Path.Combine(root, PokemonCatalog.ModeFile);
                var normal = new PokemonCatalog(root);
                Check(!normal.Gen5Only && normal.AvailableSpecies.Count() == 1353, "Default catalog changed");
                string normalSave = PokemonCatalog.SavePath(root, data);
                var original = new PetState { ActiveKey = "pikachu", HatchKey = "pikachu", Stage = 1, ActivePath = normal.PickPath("pikachu", null).Id };
                original.DiscoveredKeys.Add("pikachu"); original.ShinyKeys.Add("pikachu"); original.Save(normalSave);
                byte[] before = File.ReadAllBytes(normalSave);
                File.WriteAllText(config, "gen5-only");
                var catalog = new PokemonCatalog(root);
                Check(catalog.Gen5Only && catalog.Species.Count == 1353 && catalog.AvailableSpecies.Count() == 176, "Gen5 filter/data preservation failed");
                string testSave = PokemonCatalog.SavePath(root, data);
                Check(testSave != normalSave, "Test save must be separate");
                for (int i = 0; i < 20; i++)
                    Check(catalog.Get(PetState.Load(testSave, catalog).HatchKey).Generation == 5, "Non-Gen5 starter");
                var discovered = new HashSet<string>();
                for (int i = 0; i < 176; i++)
                {
                    var next = catalog.Draw(discovered);
                    Check(next != null && next.Generation == 5 && discovered.Add(next.Key), "Draw escaped Gen5 or duplicated");
                }
                Check(catalog.Draw(discovered) == null, "Completed Gen5 must not draw older generations");
                var state = PetState.Load(testSave, catalog); state.Save(testSave);
                Application.EnableVisualStyles();
                using (var pet = new PetWindow(root, testSave, false))
                    Check(pet.Text.Contains("5세대"), "Test mode window label missing");
                using (var dex = new PokedexWindow(catalog, state, null))
                {
                    var grid = dex.Controls.OfType<PokedexGrid>().Single();
                    Check(grid.Controls.Count == 176 && grid.FilteredCount == 176, "Dex must show only Gen5");
                    Check(dex.Controls.OfType<PokedexRegionButton>().All(b => b.GenerationIndex == 5), "Old region filter visible");
                }
                File.WriteAllText(config, "all");
                Check(PokemonCatalog.SavePath(root, data) == normalSave, "Turning off must restore normal save");
                Check(File.ReadAllBytes(normalSave).SequenceEqual(before), "Normal save was modified");
                Check(PetState.Load(normalSave, new PokemonCatalog(root)).ShinyKeys.Contains("pikachu"), "Original collection lost");
                File.WriteAllText(config, "gen5-only");
                Check(PetState.Load(testSave, new PokemonCatalog(root)).HatchKey == state.HatchKey, "Test progress not retained");
                Console.WriteLine("PASS: Gen5-only starter/draw exhaustion/dex, separate save, mode OFF restoration and test-save reload.");
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }
    }
}
