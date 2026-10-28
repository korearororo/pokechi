using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PokechiDesktop
{
    internal static class BranchEvolutionTests
    {
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        private static HashSet<string> Keys(PokemonCatalog catalog, ISet<string> collected)
        {
            return new HashSet<string>(catalog.EggTierCandidates(catalog.AvailableSpecies
                .Where(species => !collected.Contains(species.Key) && species.Key != "arceus_legend").ToList(), collected)
                .Select(species => species.Key), StringComparer.OrdinalIgnoreCase);
        }

        private static void Opens(PokemonCatalog catalog, string obtainedFinal, params string[] otherFinals)
        {
            var collected = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { obtainedFinal };
            var candidates = Keys(catalog, collected);
            foreach (string key in otherFinals)
                Check(candidates.Contains(key), obtainedFinal + " must open " + key);
            Check(candidates.Contains("bulbasaur"), "Other Tier-0 eggs must remain available");
        }

        private static int Main()
        {
            var catalog = new PokemonCatalog(Directory.GetCurrentDirectory());
            Check(catalog.PickPath("cyndaquil", "cyndaquil,quilava,typhlosion_hisui").Keys.Last() == "typhlosion_hisui",
                "A selected evolution route must remain fixed");

            var none = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Check(!Keys(catalog, none).Contains("typhlosion_hisui"), "Other final must start locked");
            var middle = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "cyndaquil", "quilava" };
            Check(!Keys(catalog, middle).Contains("typhlosion_hisui"), "A middle stage must not open final branches");

            Opens(catalog, "typhlosion", "typhlosion_hisui");
            Opens(catalog, "typhlosion_hisui", "typhlosion");
            Opens(catalog, "decidueye", "decidueye_hisui");
            Opens(catalog, "samurott", "samurott_hisui");
            Opens(catalog, "vaporeon", "jolteon", "leafeon");
            Opens(catalog, "alcremie_vanilla_cream_strawberry_sweet",
                "alcremie_ruby_cream_strawberry_sweet", "alcremie_mint_cream_berry_sweet");
            Opens(catalog, "flapple", "appletun", "hydrapple");
            Opens(catalog, "goodra", "goodra_hisui");

            var normalOnly = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "typhlosion" };
            Check(Keys(catalog, none).Contains("bulbasaur") && !Keys(catalog, none).Contains("typhlosion_hisui"),
                "Normal discovery must not open the shiny branch pool");
            Check(Keys(catalog, normalOnly).Contains("typhlosion_hisui"), "Normal branch must open its normal sibling");
            Check(!Keys(catalog, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "braixen" }).Contains("delphox"),
                "A prefix route must not count as a separate final branch");
            Check(!Keys(catalog, normalOnly).Contains("decidueye_hisui"), "Unrelated families must stay locked");
            Check(!catalog.IsLegendFormUnlocked(normalOnly, none, false) &&
                !catalog.IsLegendFormUnlocked(normalOnly, none, true), "Legend Arceus gates must stay locked");

            var almostComplete = new HashSet<string>(catalog.AvailableSpecies.Select(species => species.Key),
                StringComparer.OrdinalIgnoreCase);
            almostComplete.Remove("bulbasaur");
            almostComplete.Remove("typhlosion_hisui");
            bool drewAlternate = false;
            for (int i = 0; i < 100 && !drewAlternate; i++)
                drewAlternate = catalog.Draw(almostComplete).Key == "typhlosion_hisui";
            Check(drewAlternate, "The actual egg draw must include an alternate final while Tier-0 remains");
            almostComplete.Remove("typhlosion");
            for (int i = 0; i < 30; i++)
                Check(catalog.Draw(almostComplete).Key == "bulbasaur",
                    "Without either collected final, the alternate final must not bypass Tier-0");
            Console.WriteLine("Branch evolution candidate checks passed.");
            return 0;
        }
    }
}
