using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;

namespace PokechiDesktop
{
    internal static class PokedexAnimationFallbackTests
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        [STAThread]
        private static int Main()
        {
            try
            {
                var catalog = new PokemonCatalog(Directory.GetCurrentDirectory());
                var sprite = typeof(PokedexCard).GetField("sprite", PrivateInstance);
                var toggle = typeof(PokedexCard).GetMethod("ToggleShinyPreview", PrivateInstance);
                var fallback = new HashSet<string>(StringComparer.Ordinal);
                var stationary = new HashSet<string>(StringComparer.Ordinal);
                int combinations = 0;
                foreach (PokemonSpecies species in catalog.AvailableSpecies)
                {
                    string key = species.Key;
                    string idle = catalog.Sprite(key, false), shinyIdle = catalog.Sprite(key, false, true);
                    string walk = catalog.Sprite(key, true), shinyWalk = catalog.Sprite(key, true, true);
                    using (var card = new PokedexCard(key, species.Number, species.Name, species.Generation,
                        species.Types, null, idle, shinyIdle, null, species.Region, walk, shinyWalk))
                    {
                        card.SetDiscovered(true, true, false);
                        foreach (bool shiny in new[] { false, true })
                        {
                            if (shiny) toggle.Invoke(card, null);
                            int idleCount = Frames(shiny ? shinyIdle : idle);
                            int walkCount = Frames(shiny ? shinyWalk : walk);
                            int expected = idleCount > 1 ? idleCount : walkCount;
                            var actual = (Image)sprite.GetValue(card);
                            if (actual == null || actual.GetFrameCount(FrameDimension.Time) != expected ||
                                card.IsAnimating != (expected > 1) || card.IsShowingShiny != shiny)
                                throw new Exception("Unexpected card animation: " + key + " shiny=" + shiny);
                            if (idleCount == 1 && walkCount > 1) { fallback.Add(key); combinations++; }
                            if (idleCount == 1 && walkCount == 1) stationary.Add(key);
                        }
                    }
                }
                if (fallback.Count != 92 || combinations != 184 ||
                    !stationary.SetEquals(new[] { "pikachu_world_cap", "darmanitan_zen" }))
                    throw new Exception("Unexpected walking fallback or stationary-asset scope");
                Console.WriteLine("PASS: 92 forms / 184 color combinations use walking in the dex; two stationary forms kept.");
                return 0;
            }
            catch (Exception error) { Console.Error.WriteLine(error); return 1; }
        }

        private static int Frames(string path)
        {
            using (var image = Image.FromFile(path)) return image.GetFrameCount(FrameDimension.Time);
        }
    }
}
