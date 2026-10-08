using System;
using System.Linq;

namespace PokechiDesktop
{
    internal static class CloudStateBridge
    {
        private static int SafeXp(EvolutionPath path, int stage, int xp)
        {
            if (stage >= path.Keys.Length) return 0;
            int limit = stage == 0 ? 500 : stage == 1 ? 1000 : 2000;
            return Math.Max(0, Math.Min(limit - 1, xp));
        }

        // Returns whether the active sprite changed. Presentation and save I/O
        // remain the UI caller's responsibility.
        internal static bool Apply(PetState state, CloudProgress cloud, PokemonCatalog catalog)
        {
            state.DiscoveredKeys.UnionWith(cloud.Discovered);
            state.ShinyKeys.UnionWith(cloud.Shiny);
            state.DiscoveredKeys.UnionWith(cloud.Shiny);
            foreach (var path in catalog.Paths)
            {
                // Legacy save format stores one record per path. The encrypted
                // account cache retains all colors and stages without this loss.
                foreach (var key in path.Keys)
                foreach (bool shiny in new[] { false, true })
                {
                    int xp;
                    if (!cloud.Experience.TryGetValue(CloudProgress.ProgressId(path.Id, key, shiny, false), out xp)) continue;
                    int index = path.IndexOf(key);
                    string colorId = PetState.ColorProgressId(path.Id, shiny);
                    PokemonProgress oldColor;
                    if (!state.ColorProgress.TryGetValue(colorId, out oldColor) || path.IndexOf(oldColor.Key) < index ||
                        (oldColor.Key == key && oldColor.Xp < xp))
                        state.ColorProgress[colorId] = new PokemonProgress { Key = key, IsShiny = shiny, Xp = SafeXp(path, index + 1, xp) };
                    PokemonProgress old;
                    if (!state.Progress.TryGetValue(path.Id, out old) || path.IndexOf(old.Key) < index ||
                        (old.Key == key && old.IsShiny == shiny && old.Xp < xp))
                        state.Progress[path.Id] = new PokemonProgress { Key = key, IsShiny = shiny, Xp = SafeXp(path, index + 1, xp) };
                }
            }
            if (state.CanGain == 0) return false;
            var active = catalog.GetPath(state.ActivePath);
            if (active == null) return false;
            string originalKey = state.ActiveKey;
            int originalStage = state.Stage;
            bool color = state.Stage == 0 ? state.HatchShiny : state.ActiveShiny;
            int startIndex = state.Stage == 0 ? active.IndexOf(state.HatchKey) : state.Stage - 1;
            if (startIndex < 0) return false;
            for (int index = active.Keys.Length - 1; index >= startIndex; index--)
            {
                int xp;
                if (!cloud.Experience.TryGetValue(CloudProgress.ProgressId(active.Id, active.Keys[index], color, false), out xp)) continue;
                int stage = index + 1;
                state.Xp = SafeXp(active, stage, stage == state.Stage ? Math.Max(state.Xp, xp) : xp);
                state.Stage = stage; state.ActiveKey = active.Keys[index]; state.ActiveShiny = color;
                state.DiscoveredKeys.Add(state.ActiveKey);
                if (color) state.ShinyKeys.Add(state.ActiveKey);
                return originalStage != state.Stage || originalKey != state.ActiveKey;
            }
            if (state.Stage == 0)
            {
                int xp;
                if (cloud.Experience.TryGetValue(CloudProgress.ProgressId(active.Id, state.HatchKey, color, true), out xp))
                    state.Xp = SafeXp(active, 0, Math.Max(state.Xp, xp));
            }
            return false;
        }

        // Called after a dex selection, using the chosen path and color. It
        // prevents a normal record from replacing shiny progress or vice versa.
        internal static void RestoreSelection(PetState state, CloudProgress cloud, PokemonCatalog catalog)
        {
            var path = catalog.GetPath(state.ActivePath);
            if (path == null || state.Stage == 0) return;
            int xp;
            state.Xp = cloud.Experience.TryGetValue(CloudProgress.ProgressId(path.Id, state.ActiveKey, state.ActiveShiny, false), out xp)
                ? SafeXp(path, state.Stage, xp) : 0;
            state.CanGain = path.Keys.Skip(state.Stage).Any(key => cloud.Experience.ContainsKey(
                CloudProgress.ProgressId(path.Id, key, state.ActiveShiny, false))) ? 0 : 1;
        }
    }
}
