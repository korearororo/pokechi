using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace PokechiBuild
{
    internal static class PackageBuilder
    {
        private const string AliasManifestName = "PokechiAssetAliases.tsv";

        private sealed class PackageFile
        {
            internal string FullPath;
            internal string RelativePath;
        }

        private static int Main(string[] args)
        {
            try
            {
                if (args.Length != 2) throw new ArgumentException("Usage: PackageBuilder <dist directory> <setup payload ZIP>");
                Build(Path.GetFullPath(args[0]), Path.GetFullPath(args[1]));
                return 0;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error);
                return 1;
            }
        }

        private static void Build(string distDirectory, string zipPath)
        {
            string root = distDirectory.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var files = new List<PackageFile>();
            AddFile(files, root, Path.Combine(root, "Pokechi.exe"));
            AddFile(files, root, Path.Combine(root, "LICENSE.txt"));
            AddFile(files, root, Path.Combine(root, "README.md"));
            string cloudConfig = Path.Combine(root, "pokechi-cloud.json");
            if (File.Exists(cloudConfig)) AddFile(files, root, cloudConfig);
            foreach (string path in Directory.GetFiles(Path.Combine(root, "assets"), "*", SearchOption.AllDirectories))
                AddFile(files, root, path);
            files.Sort((left, right) => StringComparer.Ordinal.Compare(left.RelativePath, right.RelativePath));

            var originals = new Dictionary<string, List<PackageFile>>(StringComparer.Ordinal);
            var aliases = new List<Tuple<string, string>>();
            foreach (PackageFile file in files)
            {
                if (!file.RelativePath.StartsWith("assets/", StringComparison.Ordinal) || new FileInfo(file.FullPath).Length == 0)
                    continue;
                string hash = HashFile(file.FullPath);
                List<PackageFile> candidates;
                if (!originals.TryGetValue(hash, out candidates))
                {
                    candidates = new List<PackageFile>();
                    originals.Add(hash, candidates);
                }
                PackageFile original = candidates.Find(candidate => SameContents(candidate.FullPath, file.FullPath));
                if (original == null) candidates.Add(file);
                else aliases.Add(Tuple.Create(file.RelativePath, original.RelativePath));
            }

            var aliasPaths = new HashSet<string>(StringComparer.Ordinal);
            foreach (var pair in aliases) aliasPaths.Add(pair.Item1);
            using (var output = new FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var archive = new ZipArchive(output, ZipArchiveMode.Create))
            {
                foreach (PackageFile file in files)
                {
                    if (aliasPaths.Contains(file.RelativePath))
                    {
                        using (archive.CreateEntry(file.RelativePath, CompressionLevel.NoCompression).Open()) { }
                    }
                    else
                    {
                        archive.CreateEntryFromFile(file.FullPath, file.RelativePath, CompressionLevel.Optimal);
                    }
                }
                using (var stream = archive.CreateEntry(AliasManifestName, CompressionLevel.Optimal).Open())
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                {
                    writer.WriteLine("# Pokechi asset aliases v1");
                    foreach (var pair in aliases) writer.WriteLine(pair.Item1 + "\t" + pair.Item2);
                }
            }
            Console.WriteLine("Setup payload: " + files.Count + " files, " + aliases.Count + " byte-identical aliases.");
        }

        private static void AddFile(List<PackageFile> files, string root, string path)
        {
            string full = Path.GetFullPath(path);
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(full))
                throw new InvalidDataException("Invalid package file: " + path);
            string relative = full.Substring(root.Length).Replace('\\', '/');
            if (relative.IndexOfAny(new[] { '\t', '\r', '\n' }) >= 0)
                throw new InvalidDataException("Invalid package file name: " + path);
            files.Add(new PackageFile { FullPath = full, RelativePath = relative });
        }

        private static string HashFile(string path)
        {
            using (var input = File.OpenRead(path))
            using (var sha = SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(input));
        }

        private static bool SameContents(string first, string second)
        {
            using (var left = File.OpenRead(first))
            using (var right = File.OpenRead(second))
            {
                if (left.Length != right.Length) return false;
                var leftBuffer = new byte[81920];
                var rightBuffer = new byte[81920];
                int count;
                while ((count = left.Read(leftBuffer, 0, leftBuffer.Length)) != 0)
                {
                    int read = 0;
                    while (read < count)
                    {
                        int next = right.Read(rightBuffer, read, count - read);
                        if (next == 0) return false;
                        read += next;
                    }
                    for (int i = 0; i < count; i++) if (leftBuffer[i] != rightBuffer[i]) return false;
                }
                return right.Position == right.Length;
            }
        }
    }
}
