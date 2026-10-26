using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;

namespace PokechiInstaller
{
    internal static class PackageDedupTests
    {
        private static int Main(string[] args)
        {
            if (args.Length != 2) throw new ArgumentException("Expected setup payload ZIP and dist directory.");
            string dist = Path.GetFullPath(args[1]).TrimEnd('\\') + "\\";
            string testRoot = Path.Combine(Path.GetTempPath(), "PokechiPackageTest-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(testRoot);
            int files = 0;
            int aliases = 0;
            try
            {
                using (var archive = ZipFile.OpenRead(args[0]))
                {
                    string root = Path.GetFullPath(testRoot).TrimEnd('\\') + "\\";
                    foreach (var entry in archive.Entries)
                    {
                        if (string.IsNullOrEmpty(entry.Name)) continue;
                        string extracted = Path.GetFullPath(Path.Combine(root, entry.FullName));
                        if (!extracted.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("Package escaped isolated test directory.");
                        Directory.CreateDirectory(Path.GetDirectoryName(extracted));
                        entry.ExtractToFile(extracted, true);
                    }
                    aliases = Program.RestoreAssetAliases(root, archive);
                    if (aliases < 1) throw new Exception("No duplicate assets were removed from the setup payload.");
                    foreach (var entry in archive.Entries)
                    {
                        if (string.IsNullOrEmpty(entry.Name) || entry.FullName == Program.AliasManifestName) continue;
                        string relative = entry.FullName.Replace('/', '\\');
                        string original = Path.Combine(dist, relative);
                        string restored = Path.Combine(root, relative);
                        if (!File.Exists(original) || !File.Exists(restored) || !SameContents(original, restored))
                            throw new Exception("Installed asset differs from build output: " + entry.FullName);
                        files++;
                    }
                    Program.RemovePackageFiles(root, archive);
                    foreach (var entry in archive.Entries)
                    {
                        if (!string.IsNullOrEmpty(entry.Name) &&
                            File.Exists(Path.Combine(root, entry.FullName.Replace('/', '\\'))))
                            throw new Exception("Uninstall left a packaged file: " + entry.FullName);
                    }
                }
                Console.WriteLine("PASS " + files + " installed files byte-identical; " + aliases + " aliases restored and removed.");
                return 0;
            }
            finally
            {
                if (Directory.Exists(testRoot)) Directory.Delete(testRoot, true);
            }
        }

        private static bool SameContents(string first, string second)
        {
            using (var left = File.OpenRead(first))
            using (var right = File.OpenRead(second))
            {
                if (left.Length != right.Length) return false;
                using (var sha = SHA256.Create())
                {
                    byte[] leftHash = sha.ComputeHash(left);
                    byte[] rightHash = sha.ComputeHash(right);
                    for (int i = 0; i < leftHash.Length; i++) if (leftHash[i] != rightHash[i]) return false;
                }
                return true;
            }
        }
    }
}
