using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace PokechiDesktop
{
    internal sealed class PokemonSpecies
    {
        public string Key;
        public string Name;
        public int Number;
        public string[] Types = new string[0];
        public string Rarity = "normal";
        public bool IsRare { get { return Rarity == "sub-legendary" || Rarity == "legendary" || Rarity == "mythical"; } }
        public int IntroducedGeneration;
        public string Region = "";
        public string ThemeKey = "";
        public int ThemeIndex { get { return Generation == 9 ? 10 : Generation == 8 && Region == "hisui" ? 9 : Generation; } }
        public int Generation { get { return IntroducedGeneration != 0 ? IntroducedGeneration : Number <= 151 ? 1 : Number <= 251 ? 2 : Number <= 386 ? 3 : Number <= 493 ? 4 : Number <= 649 ? 5 : 6; } }
        public string Folder;
        public bool UsesModernSprites;
        public int Tier = int.MaxValue;
    }

    internal sealed class EvolutionPath
    {
        public string[] Keys;
        public string Id { get { return string.Join(",", Keys); } }
        public int IndexOf(string key) { return Array.IndexOf(Keys, key); }
    }

    internal sealed class PokemonCatalog
    {
        public const int ShinyOdds = 20;
        public const int RarePercent = 5;
        private static readonly int[] EggWeights = { 900, 50, 45, 5 };
        public bool HasGen5 { get; private set; }
        public bool HasGen6 { get; private set; }
        public bool HasGen7 { get; private set; }
        public bool HasGen8 { get; private set; }
        public bool HasGen9 { get; private set; }
        public bool Gen5Only { get; private set; }
        public const string ModeFile = "pokechi-mode.txt";
        public static bool IsGen5Only(string basePath)
        {
            string path = Path.Combine(basePath, ModeFile);
            return File.Exists(path) && File.ReadAllText(path).Trim() == "gen5-only";
        }
        public IEnumerable<PokemonSpecies> AvailableSpecies { get { return Species.Where(s => !Gen5Only || s.Generation == 5); } }
        public IEnumerable<PokemonSpecies> ForGeneration(int generation)
        { return AvailableSpecies.Where(species => generation == 0 || species.Generation == generation); }
        public static string SavePath(string basePath, string dataDirectory)
        {
            return Path.Combine(dataDirectory, IsGen5Only(basePath) ? "state.gen5-test.txt" : "state.txt");
        }
        public readonly List<PokemonSpecies> Species = new List<PokemonSpecies>();
        public readonly List<EvolutionPath> Paths = new List<EvolutionPath>();
        private readonly Dictionary<string, PokemonSpecies> byKey = new Dictionary<string, PokemonSpecies>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, EvolutionPath> byPath = new Dictionary<string, EvolutionPath>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, HashSet<string>> alternateFinalsByFinal =
            new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        private readonly Random random = new Random();
        private readonly string root;

        public PokemonCatalog(string basePath) : this(basePath, true) { }

        internal PokemonCatalog(string basePath, bool includeGen5)
        {
            root = Path.Combine(basePath, "assets", "pokemon");
            string data = File.ReadAllText(Path.Combine(basePath, "assets", "pokemon-data.js"));
            foreach (Match match in Regex.Matches(data, @"(?ms)^    ([A-Za-z0-9_]+):\s*\{\s*\r?\n\s*id:\s*(\d+),\s*\r?\n\s*name:\s*'([^']+)'(?<body>.*?)^    \},?"))
            {
                var species = new PokemonSpecies { Key = match.Groups[1].Value, Number = int.Parse(match.Groups[2].Value), Name = match.Groups[3].Value };
                Match rarity = Regex.Match(match.Groups["body"].Value, "rarity:\\s*\"([^\"]+)\"");
                if (rarity.Success) species.Rarity = rarity.Groups[1].Value;
                Match types = Regex.Match(match.Groups["body"].Value, @"types:\s*\[([^\]]*)\]");
                if (!types.Success) throw new InvalidDataException("Missing types: " + species.Key);
                species.Types = Regex.Matches(types.Groups[1].Value, "\"([a-z]+)\"")
                    .Cast<Match>().Select(type => type.Groups[1].Value).ToArray();
                ApplyCurrentTypes(species);
                if (species.Types.Length < 1 || species.Types.Length > 2 || species.Types.Any(type => !KnownTypes.Contains(type)))
                    throw new InvalidDataException("Invalid types: " + species.Key);
                Species.Add(species);
                byKey.Add(species.Key, species);
            }
            var koreanNames = new Dictionary<int, string>();
            foreach (string line in File.ReadAllLines(Path.Combine(basePath, "assets", "pokemon-names-ko.csv")).Skip(1))
            {
                int comma = line.IndexOf(',');
                int number;
                if (comma < 1 || !int.TryParse(line.Substring(0, comma), out number) || koreanNames.ContainsKey(number))
                    throw new InvalidDataException("Invalid Korean name entry: " + line);
                koreanNames.Add(number, line.Substring(comma + 1).Trim());
            }
            if (koreanNames.Count != 493 || koreanNames.Values.Any(string.IsNullOrWhiteSpace))
                throw new InvalidDataException("Incomplete Korean name catalog.");
            foreach (PokemonSpecies species in Species)
            {
                string baseName;
                if (!koreanNames.TryGetValue(species.Number, out baseName)) throw new InvalidDataException("Missing Korean name: " + species.Number);
                species.Name = LocalizedName(species, baseName);
            }
            var folders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string file in Directory.GetFiles(root, "default_idle_8fps.gif", SearchOption.AllDirectories))
            {
                string folder = Path.GetDirectoryName(file);
                string key = Normalize(Path.GetFileName(folder));
                if (!folders.ContainsKey(key)) folders.Add(key, folder);
            }
            foreach (PokemonSpecies species in Species)
            {
                string folder;
                if (!folders.TryGetValue(Normalize(species.Key), out folder)) throw new InvalidDataException("Missing sprite: " + species.Key);
                species.Folder = folder;
            }
            string evolutions = File.ReadAllText(Path.Combine(basePath, "assets", "pokemon-evolutions.js"));
            foreach (Match match in Regex.Matches(evolutions, @"\{ base: '([^']+)', evolutions: \[([^\]]*)\] \}"))
            {
                var keys = new List<string> { match.Groups[1].Value };
                foreach (Match stage in Regex.Matches(match.Groups[2].Value, @"'([^']+)'")) keys.Add(stage.Groups[1].Value);
                var path = new EvolutionPath { Keys = keys.ToArray() };
                Paths.Add(path);
                byPath[path.Id] = path;
                for (int i = 0; i < path.Keys.Length; i++)
                {
                    PokemonSpecies species;
                    if (!byKey.TryGetValue(path.Keys[i], out species)) throw new InvalidDataException("Unknown species: " + path.Keys[i]);
                    species.Tier = Math.Min(species.Tier, i);
                }
            }
            if (Species.Count != 554 || Species.Exists(species => species.Tier == int.MaxValue))
                throw new InvalidDataException("Incomplete Pokechi catalog.");
            if (includeGen5)
            {
                LoadGen5Assets(basePath);
                LoadGen6Assets(basePath);
                LoadGen7Assets(basePath);
                LoadGen8Assets(basePath);
                LoadGen9Assets(basePath);
                LoadBattleForms(basePath);
                LoadSpecialForms(basePath);
            }
            Gen5Only = includeGen5 && IsGen5Only(basePath);
            IndexAlternateFinals();
        }

        private void IndexAlternateFinals()
        {
            foreach (var family in Paths.Where(path => path.Keys.Length > 1)
                .GroupBy(path => path.Keys[0], StringComparer.OrdinalIgnoreCase))
            {
                var paths = family.ToList();
                // Some source lists include both a partial route and its longer
                // continuation. Only terminal routes count as separate branches.
                var finals = paths.Where(path => !paths.Any(other => other.Keys.Length > path.Keys.Length &&
                    path.Keys.SequenceEqual(other.Keys.Take(path.Keys.Length), StringComparer.OrdinalIgnoreCase)))
                    .Select(path => path.Keys[path.Keys.Length - 1])
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                if (finals.Count < 2) continue;
                foreach (string final in finals)
                {
                    HashSet<string> siblings;
                    if (!alternateFinalsByFinal.TryGetValue(final, out siblings))
                    {
                        siblings = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        alternateFinalsByFinal.Add(final, siblings);
                    }
                    siblings.UnionWith(finals.Where(other => !string.Equals(other, final, StringComparison.OrdinalIgnoreCase)));
                }
            }
        }

        private void LoadGen5Assets(string basePath)
        {
            string spriteRoot = Path.Combine(basePath, "assets", "pokemon", "gen5");
            string dataPath = Path.Combine(basePath, "assets", "pokemon-gen5-data.csv");
            string pathPath = Path.Combine(basePath, "assets", "pokemon-gen5-paths.csv");
            if (!File.Exists(dataPath) || !File.Exists(pathPath))
                throw new InvalidDataException("Gen5 app data not found in assets/. Run tools/PromoteGen5Assets.py.");
            int added = 0;
            foreach (string line in File.ReadAllLines(dataPath).Skip(1))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] fields = line.Split(',');
                if (fields.Length != 7) throw new InvalidDataException("Invalid Gen5 app row: " + line);
                var species = new PokemonSpecies
                {
                    Key = fields[0], Number = int.Parse(fields[1]), Name = fields[2],
                    Types = string.IsNullOrEmpty(fields[4]) ? new[] { fields[3] } : new[] { fields[3], fields[4] },
                    Rarity = fields[5], Folder = Path.Combine(spriteRoot, fields[6])
                };
                if (species.Number < 494 || species.Number > 649 || species.Types.Any(type => !KnownTypes.Contains(type)) ||
                    !Directory.Exists(species.Folder)) throw new InvalidDataException("Invalid Gen5 app species: " + species.Key);
                foreach (string color in new[] { "normal", "shiny" })
                    foreach (string motion in new[] { "idle", "walk" })
                        if (!File.Exists(Path.Combine(species.Folder, color + "_" + motion + ".gif")))
                            throw new InvalidDataException("Missing Gen5 app sprite: " + species.Key + " " + color + " " + motion);
                Species.Add(species);
                byKey.Add(species.Key, species);
                added++;
            }
            foreach (string line in File.ReadAllLines(pathPath).Skip(1))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] keys = line.Split(',').Where(key => !string.IsNullOrEmpty(key)).ToArray();
                if (keys.Length < 1 || keys.Length > 3 || keys.Any(key => !byKey.ContainsKey(key)))
                    throw new InvalidDataException("Invalid Gen5 app evolution: " + line);
                var path = new EvolutionPath { Keys = keys };
                Paths.Add(path);
                byPath[path.Id] = path;
                for (int i = 0; i < keys.Length; i++) byKey[keys[i]].Tier = Math.Min(byKey[keys[i]].Tier, i);
            }
            if (added != 176 || Species.Count != 730 || Species.Any(species => species.Tier == int.MaxValue) ||
                Species.Select(species => species.Number).Distinct().Count() != 649)
                throw new InvalidDataException("Incomplete Gen5 app catalog.");
            HasGen5 = true;
        }

        private void LoadGen6Assets(string basePath)
        {
            string spriteRoot = Path.Combine(basePath, "assets", "pokemon", "gen6");
            string dataPath = Path.Combine(basePath, "assets", "pokemon-gen6-data.csv");
            string pathPath = Path.Combine(basePath, "assets", "pokemon-gen6-paths.csv");
            if (!File.Exists(dataPath) || !File.Exists(pathPath))
                throw new InvalidDataException("Gen6 app data not found in assets/. Run tools/PromoteGen6Assets.py.");
            int added = 0;
            foreach (string line in File.ReadAllLines(dataPath).Skip(1))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] fields = line.Split(',');
                if (fields.Length != 7) throw new InvalidDataException("Invalid Gen6 app row: " + line);
                var species = new PokemonSpecies
                {
                    Key = fields[0], Number = int.Parse(fields[1]), Name = fields[2],
                    Types = string.IsNullOrEmpty(fields[4]) ? new[] { fields[3] } : new[] { fields[3], fields[4] },
                    Rarity = fields[5], Folder = Path.Combine(spriteRoot, fields[6])
                };
                if (species.Number < 650 || species.Number > 721 || species.Types.Any(type => !KnownTypes.Contains(type)) ||
                    !Directory.Exists(species.Folder) || byKey.ContainsKey(species.Key))
                    throw new InvalidDataException("Invalid Gen6 app species: " + species.Key);
                foreach (string color in new[] { "normal", "shiny" })
                    foreach (string motion in new[] { "idle", "walk" })
                        if (!File.Exists(Path.Combine(species.Folder, color + "_" + motion + ".gif")))
                            throw new InvalidDataException("Missing Gen6 app sprite: " + species.Key + " " + color + " " + motion);
                Species.Add(species);
                byKey.Add(species.Key, species);
                added++;
            }
            foreach (string line in File.ReadAllLines(pathPath).Skip(1))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] keys = line.Split(',').Where(key => !string.IsNullOrEmpty(key)).ToArray();
                if (keys.Length < 1 || keys.Length > 3 || keys.Any(key => !byKey.ContainsKey(key)))
                    throw new InvalidDataException("Invalid Gen6 app evolution: " + line);
                var path = new EvolutionPath { Keys = keys };
                Paths.Add(path);
                byPath[path.Id] = path;
                for (int i = 0; i < keys.Length; i++) byKey[keys[i]].Tier = Math.Min(byKey[keys[i]].Tier, i);
            }
            if (added != 119 || Species.Count != 849 || Species.Any(species => species.Tier == int.MaxValue) ||
                Species.Select(species => species.Number).Distinct().Count() != 721)
                throw new InvalidDataException("Incomplete Gen6 app catalog.");
            HasGen6 = true;
        }

        private void LoadGen7Assets(string basePath)
        {
            string spriteRoot = Path.Combine(basePath, "assets", "pokemon", "gen7");
            string dataPath = Path.Combine(basePath, "assets", "pokemon-gen7-data.csv");
            string pathPath = Path.Combine(basePath, "assets", "pokemon-gen7-paths.csv");
            if (!File.Exists(dataPath) || !File.Exists(pathPath))
                throw new InvalidDataException("Gen7 app data not found in assets/. Run tools/PromoteGen7Assets.py.");
            int added = 0;
            foreach (string line in File.ReadAllLines(dataPath).Skip(1))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] fields = line.Split(',');
                if (fields.Length != 7) throw new InvalidDataException("Invalid Gen7 app row: " + line);
                var species = new PokemonSpecies
                {
                    Key = fields[0], Number = int.Parse(fields[1]), Name = fields[2],
                    Types = string.IsNullOrEmpty(fields[4]) ? new[] { fields[3] } : new[] { fields[3], fields[4] },
                    Rarity = fields[5], Folder = Path.Combine(spriteRoot, fields[6]), IntroducedGeneration = 7
                };
                if (species.Number < 1 || species.Number > 809 || species.Types.Any(type => !KnownTypes.Contains(type)) ||
                    !Directory.Exists(species.Folder) || byKey.ContainsKey(species.Key) ||
                    (species.Rarity != "normal" && species.Rarity != "legendary" && species.Rarity != "mythical"))
                    throw new InvalidDataException("Invalid Gen7 app species: " + species.Key);
                foreach (string color in new[] { "normal", "shiny" })
                    foreach (string motion in new[] { "idle", "walk" })
                        if (!File.Exists(Path.Combine(species.Folder, color + "_" + motion + ".gif")))
                            throw new InvalidDataException("Missing Gen7 app sprite: " + species.Key + " " + color + " " + motion);
                Species.Add(species);
                byKey.Add(species.Key, species);
                added++;
            }
            foreach (string line in File.ReadAllLines(pathPath).Skip(1))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] keys = line.Split(',').Where(key => !string.IsNullOrEmpty(key)).ToArray();
                if (keys.Length < 1 || keys.Length > 3 || keys.Any(key => !byKey.ContainsKey(key)))
                    throw new InvalidDataException("Invalid Gen7 app evolution: " + line);
                var path = new EvolutionPath { Keys = keys };
                if (byPath.ContainsKey(path.Id)) throw new InvalidDataException("Duplicate Gen7 evolution: " + line);
                Paths.Add(path);
                byPath[path.Id] = path;
                for (int i = 0; i < keys.Length; i++) byKey[keys[i]].Tier = Math.Min(byKey[keys[i]].Tier, i);
            }
            if (added != 157 || Species.Count != 1006 || Species.Any(species => species.Tier == int.MaxValue) ||
                Species.Select(species => species.Number).Distinct().Count() != 809)
                throw new InvalidDataException("Incomplete Gen7 app catalog.");
            HasGen7 = true;
        }

        private void LoadGen8Assets(string basePath)
        {
            string spriteRoot = Path.Combine(basePath, "assets", "pokemon", "gen8");
            string dataPath = Path.Combine(basePath, "assets", "pokemon-gen8-data.csv");
            string pathPath = Path.Combine(basePath, "assets", "pokemon-gen8-paths.csv");
            if (!File.Exists(dataPath) || !File.Exists(pathPath))
                throw new InvalidDataException("Gen8 app data not found in assets/. Run tools/PromoteGen8Assets.py.");
            int added = 0;
            foreach (string line in File.ReadAllLines(dataPath).Skip(1))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] fields = line.Split(',');
                if (fields.Length != 9) throw new InvalidDataException("Invalid Gen8 app row: " + line);
                var species = new PokemonSpecies
                {
                    Key = fields[0], Number = int.Parse(fields[1]), Name = fields[2],
                    Types = string.IsNullOrEmpty(fields[4]) ? new[] { fields[3] } : new[] { fields[3], fields[4] },
                    Rarity = fields[5], Folder = Path.Combine(spriteRoot, fields[6]), IntroducedGeneration = 8,
                    Region = fields[7], ThemeKey = fields[8]
                };
                if ((species.Region != "galar" && species.Region != "hisui") ||
                    species.ThemeKey != (species.Region == "hisui" ? "legends-arceus" : "sword-shield") || species.Number < 1 || species.Number > 905 || species.Types.Any(type => !KnownTypes.Contains(type)) ||
                    !Directory.Exists(species.Folder) || byKey.ContainsKey(species.Key) ||
                    (species.Rarity != "normal" && species.Rarity != "legendary" && species.Rarity != "sub-legendary" && species.Rarity != "mythical"))
                    throw new InvalidDataException("Invalid Gen8 app species: " + species.Key);
                foreach (string color in new[] { "normal", "shiny" })
                    foreach (string motion in new[] { "idle", "walk", "walk_left" })
                        if (!File.Exists(Path.Combine(species.Folder, color + "_" + motion + ".gif")))
                            throw new InvalidDataException("Missing Gen8 app sprite: " + species.Key + " " + color + " " + motion);
                Species.Add(species);
                byKey.Add(species.Key, species);
                added++;
            }
            foreach (string line in File.ReadAllLines(pathPath).Skip(1))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] keys = line.Split(',').Where(key => !string.IsNullOrEmpty(key)).ToArray();
                if (keys.Length < 1 || keys.Length > 3 || keys.Any(key => !byKey.ContainsKey(key)))
                    throw new InvalidDataException("Invalid Gen8 app evolution: " + line);
                var path = new EvolutionPath { Keys = keys };
                if (byPath.ContainsKey(path.Id)) throw new InvalidDataException("Duplicate Gen8 evolution: " + line);
                Paths.Add(path);
                byPath[path.Id] = path;
                for (int i = 0; i < keys.Length; i++) byKey[keys[i]].Tier = Math.Min(byKey[keys[i]].Tier, i);
            }
            if (added != 208 || Species.Count != 1214 || Species.Any(species => species.Tier == int.MaxValue) ||
                Species.Select(species => species.Number).Distinct().Count() != 905)
                throw new InvalidDataException("Incomplete Gen8 app catalog.");
            HasGen8 = true;
        }

        private void LoadGen9Assets(string basePath)
        {
            string spriteRoot = Path.Combine(basePath, "assets", "pokemon", "gen9");
            string dataPath = Path.Combine(basePath, "assets", "pokemon-gen9-data.csv");
            string pathPath = Path.Combine(basePath, "assets", "pokemon-gen9-paths.csv");
            if (!File.Exists(dataPath) || !File.Exists(pathPath))
                throw new InvalidDataException("Gen9 app data not found in assets/. Run tools/PromoteGen9Assets.py.");
            int added = 0;
            foreach (string line in File.ReadAllLines(dataPath).Skip(1))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] fields = line.Split(',');
                if (fields.Length != 9) throw new InvalidDataException("Invalid Gen9 app row: " + line);
                var species = new PokemonSpecies
                {
                    Key = fields[0], Number = int.Parse(fields[1]), Name = fields[2],
                    Types = string.IsNullOrEmpty(fields[4]) ? new[] { fields[3] } : new[] { fields[3], fields[4] },
                    Rarity = fields[5], Folder = Path.Combine(spriteRoot, fields[6]), IntroducedGeneration = 9,
                    Region = fields[7], ThemeKey = fields[8]
                };
                if (species.Region != "paldea" ||
                    species.ThemeKey != "scarlet-violet" || species.Number < 1 || species.Number > 1025 || species.Types.Any(type => !KnownTypes.Contains(type)) ||
                    !Directory.Exists(species.Folder) || byKey.ContainsKey(species.Key) ||
                    (species.Rarity != "normal" && species.Rarity != "legendary" && species.Rarity != "sub-legendary" && species.Rarity != "mythical"))
                    throw new InvalidDataException("Invalid Gen9 app species: " + species.Key);
                foreach (string color in new[] { "normal", "shiny" })
                    foreach (string motion in new[] { "idle", "walk", "walk_left" })
                        if (!File.Exists(Path.Combine(species.Folder, color + "_" + motion + ".gif")))
                            throw new InvalidDataException("Missing Gen9 app sprite: " + species.Key + " " + color + " " + motion);
                Species.Add(species);
                byKey.Add(species.Key, species);
                added++;
            }
            foreach (string line in File.ReadAllLines(pathPath).Skip(1))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] keys = line.Split(',').Where(key => !string.IsNullOrEmpty(key)).ToArray();
                if (keys.Length < 1 || keys.Length > 3 || keys.Any(key => !byKey.ContainsKey(key)))
                    throw new InvalidDataException("Invalid Gen9 app evolution: " + line);
                var path = new EvolutionPath { Keys = keys };
                if (byPath.ContainsKey(path.Id)) throw new InvalidDataException("Duplicate Gen9 evolution: " + line);
                Paths.Add(path);
                byPath[path.Id] = path;
                for (int i = 0; i < keys.Length; i++) byKey[keys[i]].Tier = Math.Min(byKey[keys[i]].Tier, i);
            }
            if (added != 139 || Species.Count != 1353 || Species.Any(species => species.Tier == int.MaxValue) ||
                Species.Select(species => species.Number).Distinct().Count() != 1025)
                throw new InvalidDataException("Incomplete Gen9 app catalog.");
            HasGen9 = true;
        }

        // Explicit user-approved battle forms stay outside the original generation
        // manifests, preserving the earlier source/audit corpus byte-for-byte.
        private void LoadBattleForms(string basePath)
        {
            string[] rows = File.ReadAllLines(Path.Combine(basePath, "assets", "pokemon-battle-forms.csv"));
            if (rows.Length != 26 || rows[0] != "key,number,name,type1,type2,rarity,sprite,region,generation,base_key")
                throw new InvalidDataException("Invalid extra battle form manifest.");
            foreach (string row in rows.Skip(1))
            {
                string[] fields = row.Split(',');
                int number, generation;
                if (fields.Length != 10 || !int.TryParse(fields[1], out number) || !int.TryParse(fields[8], out generation) ||
                    generation < 3 || generation > 9 || !Regex.IsMatch(fields[0], "^[a-z0-9_]+$") || fields[6] != fields[0] ||
                    byKey.ContainsKey(fields[0]) || !byKey.ContainsKey(fields[9]) || byKey[fields[9]].Number != number ||
                    string.IsNullOrWhiteSpace(fields[2]) || (fields[5] != "normal" && fields[5] != "legendary" && fields[5] != "mythical"))
                    throw new InvalidDataException("Invalid extra battle form: " + row);
                var species = new PokemonSpecies { Key = fields[0], Number = number, Name = fields[2],
                    Types = string.IsNullOrEmpty(fields[4]) ? new[] { fields[3] } : new[] { fields[3], fields[4] },
                    Rarity = fields[5], Folder = Path.Combine(root, "battle-forms", fields[6]),
                    IntroducedGeneration = generation, Region = fields[7], UsesModernSprites = true,
                    Tier = byKey[fields[9]].Tier };
                if (species.Types.Any(type => !KnownTypes.Contains(type))) throw new InvalidDataException("Unknown battle form type");
                foreach (string color in new[] { "normal", "shiny" })
                    foreach (string motion in new[] { "idle", "walk", "walk_left" })
                        if (!File.Exists(Path.Combine(species.Folder, color + "_" + motion + ".gif")))
                            throw new InvalidDataException("Missing extra battle form sprite: " + species.Key + " " + color + " " + motion);
                Species.Add(species); byKey.Add(species.Key, species);
                var path = new EvolutionPath { Keys = new[] { species.Key } };
                Paths.Add(path); byPath.Add(path.Id, path);
            }
        }

        // App-specific cosmetic forms stay separate from official-generation
        // source manifests, so re-promoting Gen8 cannot silently remove them.
        private void LoadSpecialForms(string basePath)
        {
            string[] rows = File.ReadAllLines(Path.Combine(basePath, "assets", "pokemon-special-forms.csv"));
            if (rows.Length != 2 || rows[0] != "key,number,name,type1,rarity,sprite,region,theme,generation")
                throw new InvalidDataException("Invalid app-specific form manifest.");
            string[] fields = rows[1].Split(',');
            if (fields.Length != 9 || fields[0] != "arceus_legend" || fields[1] != "493" ||
                fields[2] != "아르세우스 (레전드폼)" || fields[3] != "normal" || fields[4] != "mythical" ||
                fields[5] != fields[0] || fields[6] != "hisui" || fields[7] != "legends-arceus" || fields[8] != "8")
                throw new InvalidDataException("Invalid Legend Arceus metadata.");
            var species = new PokemonSpecies { Key = fields[0], Number = 493, Name = fields[2], Types = new[] { "normal" },
                Rarity = "mythical", IntroducedGeneration = 8, Region = "hisui", ThemeKey = fields[7],
                Folder = Path.Combine(root, "special", fields[5]), Tier = 0 };
            foreach (string color in new[] { "normal", "shiny" })
                foreach (string motion in new[] { "idle", "walk", "walk_left" })
                    if (!File.Exists(Path.Combine(species.Folder, color + "_" + motion + ".gif")))
                        throw new InvalidDataException("Missing Legend Arceus asset: " + color + "_" + motion);
            Species.Add(species); byKey.Add(species.Key, species);
            var path = new EvolutionPath { Keys = new[] { species.Key } }; Paths.Add(path); byPath.Add(path.Id, path);
        }

        private static readonly HashSet<string> KnownTypes = new HashSet<string>(StringComparer.Ordinal)
        {
            "normal", "fighting", "flying", "poison", "ground", "rock", "bug", "ghost", "steel",
            "fire", "water", "grass", "electric", "psychic", "ice", "dragon", "dark", "fairy"
        };

        private static void ApplyCurrentTypes(PokemonSpecies species)
        {
            switch (species.Number)
            {
                case 35: case 36: case 173: case 175: case 209: case 210:
                    species.Types = new[] { "fairy" }; break;
                case 39: case 40: case 174: case 298:
                    species.Types = new[] { "normal", "fairy" }; break;
                case 122: case 280: case 281: case 282: case 439:
                    species.Types = new[] { "psychic", "fairy" }; break;
                case 176: case 468:
                    species.Types = new[] { "fairy", "flying" }; break;
                case 183: case 184:
                    species.Types = new[] { "water", "fairy" }; break;
                case 303:
                    species.Types = new[] { "steel", "fairy" }; break;
            }
            switch (species.Key)
            {
                case "rotom_fan": species.Types = new[] { "electric", "flying" }; break;
                case "rotom_frost": species.Types = new[] { "electric", "ice" }; break;
                case "rotom_heat": species.Types = new[] { "electric", "fire" }; break;
                case "rotom_mow": species.Types = new[] { "electric", "grass" }; break;
                case "rotom_wash": species.Types = new[] { "electric", "water" }; break;
            }
        }

        public PokemonSpecies Get(string key)
        {
            PokemonSpecies value;
            return key != null && byKey.TryGetValue(key, out value) ? value : null;
        }

        public EvolutionPath GetPath(string id)
        {
            EvolutionPath value;
            return id != null && byPath.TryGetValue(id, out value) ? value : null;
        }

        public EvolutionPath PickPath(string key, string preferredPath)
        {
            var preferred = GetPath(preferredPath);
            if (preferred != null && preferred.IndexOf(key) >= 0) return preferred;
            var candidates = Paths.Where(path => path.IndexOf(key) >= 0).ToList();
            return candidates.Count == 0 ? null : candidates[random.Next(candidates.Count)];
        }

        // Normal-only inventory draw retained for catalog audits and older callers.
        public PokemonSpecies Draw(HashSet<string> discovered)
        {
            bool legendUnlocked = IsLegendFormUnlocked(discovered, null, false);
            return DrawCandidates(AvailableSpecies.Where(species => !discovered.Contains(species.Key) &&
                (species.Key != "arceus_legend" || legendUnlocked)).ToList(), discovered);
        }

        // Collection gates affect new acquisitions, never revoke saved discoveries.
        // Exclude the reward form itself so completing the dex cannot deadlock.
        internal bool IsLegendFormUnlocked(ISet<string> discovered, ISet<string> discoveredShiny, bool shiny)
        {
            if (discovered == null) return false;
            if (shiny)
                return discoveredShiny != null && Species.Where(s => s.Key != "arceus_legend")
                    .All(s => discovered.Contains(s.Key) && discoveredShiny.Contains(s.Key));
            var forms = Species.Where(s => s.Number == 493 && s.Key != "arceus_legend").ToList();
            return forms.Count == 18 && forms.All(s => discovered.Contains(s.Key));
        }

        public PokemonSpecies Draw(HashSet<string> discovered, HashSet<string> discoveredShiny, out bool shiny)
        {
            // Normal and shiny are separate collection targets. A shiny discovery
            // also unlocks its normal form, but a normal discovery leaves shiny
            // eligible for a later egg. The four mutually exclusive outcome
            // weights are normal/common, normal/rare, shiny/common, shiny/rare.
            var available = AvailableSpecies.ToList();
            bool normalLegendUnlocked = IsLegendFormUnlocked(discovered, discoveredShiny, false);
            bool shinyLegendUnlocked = IsLegendFormUnlocked(discovered, discoveredShiny, true);
            var normalRemaining = available.Where(species => !discovered.Contains(species.Key) && !discoveredShiny.Contains(species.Key) &&
                (species.Key != "arceus_legend" || normalLegendUnlocked)).ToList();
            var shinyRemaining = available.Where(species => !discoveredShiny.Contains(species.Key) &&
                (species.Key != "arceus_legend" || shinyLegendUnlocked)).ToList();
            var normalTier = EggTierCandidates(normalRemaining, discovered);
            var shinyTier = EggTierCandidates(shinyRemaining, discoveredShiny);
            var groups = new[]
            {
                normalTier.Where(species => !species.IsRare).ToList(),
                normalTier.Where(species => species.IsRare).ToList(),
                shinyTier.Where(species => !species.IsRare).ToList(),
                shinyTier.Where(species => species.IsRare).ToList()
            };
            int totalWeight = 0;
            for (int i = 0; i < groups.Length; i++) if (groups[i].Count > 0) totalWeight += EggWeights[i];
            shiny = false;
            if (totalWeight == 0) return null;
            int roll = random.Next(totalWeight);
            for (int i = 0; i < groups.Length; i++)
            {
                if (groups[i].Count == 0) continue;
                if (roll < EggWeights[i])
                {
                    shiny = i >= 2;
                    return PickSpecies(groups[i], i == 1 || i == 3);
                }
                roll -= EggWeights[i];
            }
            throw new InvalidOperationException("No eligible egg group was selected");
        }

        private static List<PokemonSpecies> FirstTier(List<PokemonSpecies> remaining)
        {
            if (remaining.Count == 0) return remaining;
            int tier = remaining.Min(species => species.Tier);
            return remaining.Where(species => species.Tier == tier).ToList();
        }

        // An obtained final form opens the other terminal branches of that
        // family in the same color pool, even while other Tier-0 eggs remain.
        internal List<PokemonSpecies> EggTierCandidates(List<PokemonSpecies> remaining, ISet<string> collected)
        {
            var candidates = FirstTier(remaining);
            if (collected == null || alternateFinalsByFinal.Count == 0) return candidates;
            var eligible = new HashSet<string>(candidates.Select(species => species.Key), StringComparer.OrdinalIgnoreCase);
            foreach (string key in collected)
            {
                HashSet<string> siblings;
                if (alternateFinalsByFinal.TryGetValue(key, out siblings)) eligible.UnionWith(siblings);
            }
            return remaining.Where(species => eligible.Contains(species.Key)).ToList();
        }

        private PokemonSpecies PickSpecies(List<PokemonSpecies> candidates, bool rare)
        {
            if (!rare) return candidates[random.Next(candidates.Count)];
            var speciesGroups = candidates.GroupBy(species => species.Number).ToList();
            var group = speciesGroups[random.Next(speciesGroups.Count)].ToList();
            return group[random.Next(group.Count)];
        }

        private PokemonSpecies DrawCandidates(List<PokemonSpecies> remaining, ISet<string> collected)
        {
            if (remaining.Count == 0) return null;
            var candidates = EggTierCandidates(remaining, collected);
            var common = candidates.Where(species => !species.IsRare).ToList();
            var rare = candidates.Where(species => species.IsRare).ToList();
            if (rare.Count == 0) return PickSpecies(common, false);
            if (common.Count > 0 && random.Next(100) >= RarePercent) return PickSpecies(common, false);
            return PickSpecies(rare, true);
        }

        public bool RollShiny() { return random.Next(ShinyOdds) == 0; }

        public string Sprite(string key, bool walking, bool shiny = false)
        {
            PokemonSpecies species = Get(key);
            if (species == null) return null;
            if (species.UsesModernSprites || (HasGen5 && species.Generation == 5) || (HasGen6 && species.Generation == 6) ||
                (HasGen7 && species.Generation == 7) || (HasGen8 && species.Generation == 8) || (HasGen9 && species.Generation == 9))
            {
                string previewColor = shiny ? "shiny" : "normal";
                return Path.Combine(species.Folder, previewColor + (walking ? "_walk.gif" : "_idle.gif"));
            }
            string color = shiny ? "shiny" : "default";
            string path = Path.Combine(species.Folder, color + (walking ? "_walk_8fps.gif" : "_idle_8fps.gif"));
            return File.Exists(path) ? path : Path.Combine(species.Folder, color + "_idle_8fps.gif");
        }

        public string Sprite(string key, bool walking, bool shiny, int direction)
        {
            string ordinary = Sprite(key, walking, shiny);
            if (ordinary == null || !walking || direction >= 0) return ordinary;
            string nativeLeft = Path.Combine(Get(key).Folder, (shiny ? "shiny" : "normal") + "_walk_left.gif");
            return File.Exists(nativeLeft) ? nativeLeft : ordinary;
        }

        public bool HasNativeLeft(string key, bool shiny)
        {
            PokemonSpecies species = Get(key);
            return species != null && File.Exists(Path.Combine(species.Folder,
                (shiny ? "shiny" : "normal") + "_walk_left.gif"));
        }

        private static string Normalize(string value) { return value.Replace("_", "").Replace("-", "").ToLowerInvariant(); }

        private static string LocalizedName(PokemonSpecies species, string baseName)
        {
            Match variantMatch = Regex.Match(species.Name, @"\(([^)]+)\)$");
            if (!variantMatch.Success) return baseName;
            string variant = variantMatch.Groups[1].Value;
            if (species.Number == 201) return baseName + " (" + variant + ")";
            if (species.Number == 386) return baseName + " (" + Form(variant, "Attack", "어택폼", "Defense", "디펜스폼", "Speed", "스피드폼") + ")";
            if (species.Number == 412 || species.Number == 413) return baseName + " (" + Form(variant, "Plant", "초목도롱", "Sandy", "모래땅도롱", "Trash", "슈레도롱") + ")";
            if (species.Number == 415) return baseName + " (" + Form(variant, "Female", "암컷", "Male", "수컷") + ")";
            if (species.Number == 422 || species.Number == 423) return baseName + " (" + Form(variant, "East", "동쪽바다", "West", "서쪽바다") + ")";
            if (species.Number == 479) return Form(variant, "Fan", "스핀로토무", "Frost", "프로스트로토무", "Heat", "히트로토무", "Mow", "커트로토무", "Wash", "워시로토무");
            if (species.Number == 487) return baseName + " (" + Form(variant, "Origin", "오리진폼") + ")";
            if (species.Number == 492) return baseName + " (" + Form(variant, "Sky", "스카이폼") + ")";
            if (species.Number == 493) return baseName + " (" + Form(variant,
                "Bug", "벌레 타입", "Dark", "악 타입", "Dragon", "드래곤 타입", "Electric", "전기 타입",
                "Fairy", "페어리 타입", "Fighting", "격투 타입", "Fire", "불꽃 타입", "Flying", "비행 타입", "Ghost", "고스트 타입",
                "Grass", "풀 타입", "Ground", "땅 타입", "Ice", "얼음 타입", "Poison", "독 타입",
                "Psychic", "에스퍼 타입", "Rock", "바위 타입", "Steel", "강철 타입", "Water", "물 타입") + ")";
            throw new InvalidDataException("Unknown Korean form name: " + species.Key);
        }

        private static string Form(string variant, params string[] pairs)
        {
            for (int i = 0; i < pairs.Length; i += 2) if (variant == pairs[i]) return pairs[i + 1];
            throw new InvalidDataException("Unknown Korean form: " + variant);
        }
    }
}
