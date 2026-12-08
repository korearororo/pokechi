using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace PokechiDesktop
{
    // Portable progress only: session.bin, tokens and passwords never enter this format.
    internal static class ProgressBackup
    {
        internal const int MaximumBytes = 4 * 1024 * 1024;
        private static JavaScriptSerializer Json() { return new JavaScriptSerializer { MaxJsonLength = MaximumBytes }; }
        private static string Hash(string text)
        { using (var sha = SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(text))); }

        internal static string DirectoryFor(string statePath, string dataRoot)
        {
            string id;
            using (var sha = SHA256.Create())
                id = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(Path.GetFullPath(statePath).ToLowerInvariant()))).Replace("-", "").Substring(0, 16);
            return Path.Combine(Path.GetFullPath(dataRoot), "backups", id);
        }

        internal static void Export(string destination, PetState state, PokemonCatalog catalog)
        {
            string text = string.Join(Environment.NewLine, state.BackupLines()) + Environment.NewLine;
            Validate(text, catalog);
            string data = Json().Serialize(new { format = "pokechi-progress", version = 1,
                appVersion = "1.0.0", createdUtc = DateTime.UtcNow.ToString("o"),
                mode = catalog.Gen5Only ? "gen5-test" : "normal", payload = text, sha256 = Hash(text) });
            if (Encoding.UTF8.GetByteCount(data) > MaximumBytes) throw new InvalidDataException("백업 크기가 너무 큽니다.");
            string target = Path.GetFullPath(destination);
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            string temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, data, new UTF8Encoding(false));
                if (File.Exists(target)) File.Replace(temporary, target, null); else File.Move(temporary, target);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        internal static PetState Read(string source, PokemonCatalog catalog)
        {
            if (new FileInfo(source).Length > MaximumBytes) throw new InvalidDataException("백업 크기가 너무 큽니다.");
            string text = File.ReadAllText(source, new UTF8Encoding(false, true));
            if (Path.GetExtension(source).Equals(".txt", StringComparison.OrdinalIgnoreCase))
            { Validate(text, catalog); return Parse(text, catalog); }
            var data = Json().Deserialize<Dictionary<string, object>>(text);
            object format, version, mode, payload, hash;
            if (data == null || !data.TryGetValue("format", out format) || !Equals(format, "pokechi-progress") ||
                !data.TryGetValue("version", out version) || !(version is int) || (int)version != 1 ||
                !data.TryGetValue("mode", out mode) || !Equals(mode, catalog.Gen5Only ? "gen5-test" : "normal") ||
                !data.TryGetValue("payload", out payload) || !(payload is string) ||
                !data.TryGetValue("sha256", out hash) || !Equals(hash, Hash((string)payload)))
                throw new InvalidDataException("백업이 손상되었거나 지원하지 않는 형식·모드입니다. 기존 기록은 변경되지 않았습니다.");
            Validate((string)payload, catalog);
            return Parse((string)payload, catalog);
        }

        internal static void RestoreLocal(string statePath, string backupDirectory, PetState current,
            PetState incoming, PokemonCatalog catalog)
        {
            string rollback = Path.Combine(backupDirectory, "before-restore-" +
                DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N") + ".pokechi-backup");
            Export(rollback, current, catalog);
            incoming.Left = current.Left;
            incoming.Top = current.Top;
            incoming.UpdateRewardClaimed |= current.UpdateRewardClaimed;
            incoming.Save(statePath);
        }

        private static PetState Parse(string text, PokemonCatalog catalog)
        { return WithTemporaryState(path => { File.WriteAllText(path, text); return PetState.Load(path, catalog); }); }

        private static T WithTemporaryState<T>(Func<string, T> action)
        {
            string folder = Path.Combine(Path.GetTempPath(), "PokechiBackup-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "state.txt");
            try { return action(path); }
            finally
            {
                foreach (string item in new[] { path, path + ".tmp", path + ".legacy.bak" }) if (File.Exists(item)) File.Delete(item);
                Directory.Delete(folder, false);
            }
        }

        private static void Validate(string text, PokemonCatalog catalog)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            string pathId = null, activeKey = null, hatchKey = null;
            int stage = -1;
            string numbers = ",stage,xp,total,canGain,left,top,";
            string flags = ",activeShiny,hatchShiny,autoReroll,autoRerollPending,updateRewardClaimed,";
            foreach (string line in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] pair = line.Split(new[] { '=' }, 2);
                if (pair.Length != 2) throw new InvalidDataException("백업의 저장 항목 형식이 올바르지 않습니다.");
                string key = pair[0], value = pair[1];
                if (key != "progress" && key != "colorProgress" && !seen.Add(key)) throw new InvalidDataException("백업 항목이 중복되었습니다.");
                if (key == "progress" || key == "colorProgress")
                {
                    string[] parts = value.Split(';'); int xp;
                    var path = parts.Length >= 1 ? catalog.GetPath(parts[0]) : null;
                    if (parts.Length != 4 || path == null || path.IndexOf(parts[1]) < 0 ||
                        !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out xp) || xp < 0 ||
                        (parts[3] != "0" && parts[3] != "1")) throw new InvalidDataException("백업의 성장 기록이 올바르지 않습니다.");
                }
                else if (key == "activePath") { pathId = value; if (catalog.GetPath(value) == null) throw new InvalidDataException("지원하지 않는 진화 경로입니다."); }
                else if (key == "activeKey" || key == "hatchKey")
                {
                    if (value.Length > 0 && catalog.Get(value) == null) throw new InvalidDataException("지원하지 않는 포켓몬이 있습니다.");
                    if (key == "activeKey") activeKey = value; else hatchKey = value;
                }
                else if (key == "discoveredKeys" || key == "shinyKeys")
                {
                    if (value.Split(',').Any(k => k.Length > 0 && (catalog.Get(k) == null || (catalog.Gen5Only && catalog.Get(k).Generation != 5))))
                        throw new InvalidDataException("현재 모드에서 지원하지 않는 포켓몬이 있습니다.");
                }
                else if (flags.Contains("," + key + ","))
                { if (value != "0" && value != "1") throw new InvalidDataException("백업 설정 값이 올바르지 않습니다."); }
                else if (numbers.Contains("," + key + ","))
                {
                    long number;
                    if (!long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out number) ||
                        (key != "left" && key != "top" && number < 0) || (key != "total" && (number < int.MinValue || number > int.MaxValue)))
                        throw new InvalidDataException("백업 숫자 값이 올바르지 않습니다.");
                    if (key == "stage") stage = (int)number;
                }
                else throw new InvalidDataException("지원하지 않는 백업 항목입니다.");
            }
            if (stage < 0 || stage > 3 || !seen.Contains("xp") || !seen.Contains("total") ||
                !seen.Contains("discoveredKeys") || !seen.Contains("shinyKeys") || pathId == null || activeKey == null || hatchKey == null)
                throw new InvalidDataException("백업의 필수 항목이 없습니다.");
            var active = catalog.GetPath(pathId);
            if (stage == 0 ? active.IndexOf(hatchKey) < 0 : stage > active.Keys.Length || active.Keys[stage - 1] != activeKey)
                throw new InvalidDataException("백업의 현재 포켓몬과 진화 단계가 일치하지 않습니다.");
        }
    }
}
