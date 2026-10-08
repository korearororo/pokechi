using System;
using System.Collections.Generic;
using System.Linq;

namespace PokechiDesktop
{
    // Grow-only collection and per-form XP maxima. Retries and arrival order must
    // not erase discoveries or double-count an uploaded snapshot.
    internal sealed class CloudProgress
    {
        internal readonly HashSet<string> Discovered = new HashSet<string>(StringComparer.Ordinal);
        internal readonly HashSet<string> Shiny = new HashSet<string>(StringComparer.Ordinal);
        internal readonly Dictionary<string, int> Experience = new Dictionary<string, int>(StringComparer.Ordinal);

        internal static string ProgressId(string path, string key, bool shiny, bool egg)
        {
            return path + "|" + key + "|" + (shiny ? "shiny" : "normal") + "|" + (egg ? "egg" : "grown");
        }

        internal static CloudProgress Capture(PetState state, PokemonCatalog catalog)
        {
            var result = new CloudProgress();
            result.Discovered.UnionWith(state.DiscoveredKeys.Where(k => catalog.Get(k) != null));
            result.Shiny.UnionWith(state.ShinyKeys.Where(k => catalog.Get(k) != null));
            result.Discovered.UnionWith(result.Shiny);
            foreach (var pair in state.Progress)
            {
                var path = catalog.GetPath(pair.Key);
                if (path != null && path.IndexOf(pair.Value.Key) >= 0)
                    result.Put(ProgressId(pair.Key, pair.Value.Key, pair.Value.IsShiny, false), pair.Value.Xp);
            }
            foreach (var path in catalog.Paths)
            foreach (bool shiny in new[] { false, true })
            {
                PokemonProgress progress;
                if (state.ColorProgress.TryGetValue(PetState.ColorProgressId(path.Id, shiny), out progress) &&
                    progress.IsShiny == shiny && path.IndexOf(progress.Key) >= 0)
                    result.Put(ProgressId(path.Id, progress.Key, shiny, false), progress.Xp);
            }
            var active = catalog.GetPath(state.ActivePath);
            string key = state.Stage == 0 ? state.HatchKey : state.ActiveKey;
            if (active != null && active.IndexOf(key) >= 0 && state.CanGain != 0)
                result.Put(ProgressId(active.Id, key, state.Stage == 0 ? state.HatchShiny : state.ActiveShiny, state.Stage == 0), state.Xp);
            return result;
        }

        internal void Put(string id, int xp)
        {
            if (xp < 0) throw new ArgumentOutOfRangeException("xp");
            int previous;
            if (!Experience.TryGetValue(id, out previous) || xp > previous) Experience[id] = xp;
        }

        internal static CloudProgress Merge(CloudProgress left, CloudProgress right)
        {
            var result = new CloudProgress();
            result.Discovered.UnionWith(left.Discovered);
            result.Discovered.UnionWith(right.Discovered);
            result.Shiny.UnionWith(left.Shiny);
            result.Shiny.UnionWith(right.Shiny);
            result.Discovered.UnionWith(result.Shiny);
            foreach (var item in left.Experience) result.Put(item.Key, item.Value);
            foreach (var item in right.Experience) result.Put(item.Key, item.Value);
            return result;
        }
    }
}
