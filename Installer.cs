using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Pokechi Desktop Setup")]
[assembly: AssemblyDescription("Installer for Pokechi Desktop")]
[assembly: AssemblyCompany("Pokechi Desktop")]
[assembly: AssemblyProduct("Pokechi Desktop")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace PokechiInstaller
{
    internal static class Program
    {
        internal const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\PokechiDesktop";
        internal const string AliasManifestName = "PokechiAssetAliases.tsv";
        internal static string InstallDir = GetDefaultInstallDir();
        internal static string AppPath { get { return Path.Combine(InstallDir, "Pokechi.exe"); } }

        internal static string GetDefaultInstallDir()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(UninstallKey))
            {
                string previous = key == null ? null : key.GetValue("InstallLocation") as string;
                if (!string.IsNullOrEmpty(previous) && Directory.Exists(previous)) return previous;
            }
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Pokechi");
        }

        internal static string ValidateInstallDir(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path) ||
                (!path.StartsWith(@"\\") && (path.Length < 3 || path[1] != ':' || path[2] != '\\')))
                throw new ArgumentException(@"전체 설치 경로를 입력해 주세요. 예: C:\Pokechi");
            string full = Path.GetFullPath(path).TrimEnd('\\');
            if (full == Path.GetPathRoot(full).TrimEnd('\\'))
                throw new ArgumentException("드라이브 최상위 대신 전용 폴더를 선택해 주세요.");
            if (File.Exists(full)) throw new ArgumentException("선택한 경로에 파일이 있습니다.");
            if (Directory.Exists(full) && Directory.GetFileSystemEntries(full).Length > 0 &&
                !(File.Exists(Path.Combine(full, "Pokechi.exe")) && File.Exists(Path.Combine(full, "PokechiSetup.exe"))))
                throw new ArgumentException("빈 폴더 또는 기존 포켓치 설치 폴더를 선택해 주세요.");
            return full;
        }
        internal static readonly string StartShortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Pokechi.lnk");
        internal static readonly string DesktopShortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Pokechi.lnk");

        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "/verify")
            {
                try
                {
                    using (var payload = Assembly.GetExecutingAssembly().GetManifestResourceStream("PokechiPayload.zip"))
                    {
                        if (payload == null) return 1;
                        using (var archive = new ZipArchive(payload, ZipArchiveMode.Read)) ReadAssetAliases(archive);
                    }
                    return 0;
                }
                catch { return 1; }
            }
            if (args.Length > 0 && args[0] == "/install-current-user")
            {
                Install(File.Exists(DesktopShortcut));
                return 0;
            }
            if (args.Length > 0 && args[0] == "/uninstall-clean")
            {
                int parentId;
                if (args.Length < 3 || !int.TryParse(args[1], out parentId)) return 2;
                InstallDir = ValidateInstallDir(args[2]);
                UninstallClean(parentId);
                return 0;
            }
            if (args.Length > 0 && args[0] == "/uninstall") { InstallDir = ValidateInstallDir(Path.GetDirectoryName(Application.ExecutablePath)); BeginUninstall(); return 0; }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new InstallerWindow());
            return 0;
        }

        internal static void StopApp(string appPath = null)
        {
            appPath = appPath ?? AppPath;
            foreach (var process in Process.GetProcessesByName("Pokechi"))
            {
                try
                {
                    if (process.HasExited) continue;
                    if (!string.Equals(process.MainModule.FileName, appPath, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!process.CloseMainWindow() || !process.WaitForExit(5000))
                        throw new InvalidOperationException("포켓치가 실행 중입니다. 트레이 아이콘에서 종료한 뒤 다시 설치해 주세요. 진행 기록을 보호하기 위해 강제로 종료하지 않습니다.");
                }
                catch (InvalidOperationException)
                {
                    if (!process.HasExited) throw;
                }
                catch (System.ComponentModel.Win32Exception ex)
                {
                    throw new InvalidOperationException("실행 중인 포켓치를 확인하지 못했습니다. 직접 종료한 뒤 다시 설치해 주세요.", ex);
                }
                finally { process.Dispose(); }
            }
        }

        internal static bool ReadGen5Mode(string directory)
        {
            string path = Path.Combine(directory, "pokechi-mode.txt");
            return File.Exists(path) && File.ReadAllText(path).Trim() == "gen5-only";
        }

        internal static void WriteGen5Mode(string directory, bool enabled)
        {
            File.WriteAllText(Path.Combine(directory, "pokechi-mode.txt"), enabled ? "gen5-only" : "all");
        }

        internal static string BackupBeforeUpdate(string dataRoot = null)
        {
            dataRoot = Path.GetFullPath(dataRoot ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Pokechi"));
            if (!Directory.Exists(dataRoot)) return null;
            var files = new System.Collections.Generic.List<string>(Directory.GetFiles(dataRoot, "*.txt", SearchOption.TopDirectoryOnly));
            string cloud = Path.Combine(dataRoot, "cloud");
            if (Directory.Exists(cloud)) files.AddRange(Directory.GetFiles(cloud, "*.state.txt", SearchOption.AllDirectories));
            if (files.Count == 0) return null;
            string target = Path.Combine(dataRoot, "backups", "updates", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N"));
            foreach (string file in files)
            {
                string destination = Path.Combine(target, file.Substring(dataRoot.TrimEnd(Path.DirectorySeparatorChar).Length + 1));
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                File.Copy(file, destination, false);
            }
            return target;
        }

        internal static void Install(bool desktopShortcut, bool? gen5Only = null)
        {
            InstallDir = ValidateInstallDir(InstallDir);
            bool mode = gen5Only ?? false;
            string previousApp = Path.Combine(GetDefaultInstallDir(), "Pokechi.exe");
            if (!string.Equals(previousApp, AppPath, StringComparison.OrdinalIgnoreCase)) StopApp(previousApp);
            StopApp();
            BackupBeforeUpdate();
            Directory.CreateDirectory(InstallDir);
            using (var payload = Assembly.GetExecutingAssembly().GetManifestResourceStream("PokechiPayload.zip"))
            using (var archive = new ZipArchive(payload, ZipArchiveMode.Read))
            {
                string root = Path.GetFullPath(InstallDir + Path.DirectorySeparatorChar);
                foreach (var entry in archive.Entries)
                {
                    string destination = Path.GetFullPath(Path.Combine(root, entry.FullName));
                    if (!destination.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Invalid package path.");
                    if (string.IsNullOrEmpty(entry.Name)) { Directory.CreateDirectory(destination); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(destination));
                    entry.ExtractToFile(destination, true);
                }
                RestoreAssetAliases(root, archive);
            }
            string installedSetup = Path.Combine(InstallDir, "PokechiSetup.exe");
            WriteGen5Mode(InstallDir, mode);
            if (!string.Equals(Path.GetFullPath(Application.ExecutablePath), installedSetup, StringComparison.OrdinalIgnoreCase))
                File.Copy(Application.ExecutablePath, installedSetup, true);
            CreateShortcut(StartShortcut, AppPath);
            if (desktopShortcut) CreateShortcut(DesktopShortcut, AppPath);
            else if (File.Exists(DesktopShortcut)) File.Delete(DesktopShortcut);
            SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
            using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\PokechiDesktop"))
            {
                key.SetValue("DisplayName", "Pokechi Desktop");
                key.SetValue("DisplayVersion", "1.0.0");
                key.SetValue("Publisher", "Pokechi Desktop");
                key.SetValue("DisplayIcon", AppPath);
                key.SetValue("InstallLocation", InstallDir);
                key.SetValue("UninstallString", "\"" + installedSetup + "\" /uninstall");
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
            {
                string startup = key == null ? null : key.GetValue("PokechiDesktop") as string;
                if (startup != null && string.Equals(startup.Trim('"'), previousApp, StringComparison.OrdinalIgnoreCase))
                    key.SetValue("PokechiDesktop", "\"" + AppPath + "\"");
            }
        }

        internal static void CreateShortcut(string shortcutPath, string targetPath)
        {
            object shortcut = null;
            try
            {
                string target = Path.GetFullPath(targetPath);
                string directory = Path.GetDirectoryName(target);
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(shortcutPath)));
                // Use the Unicode Shell Link interface without Windows Script Host.
                shortcut = new ShellLink();
                var link = (IShellLinkW)shortcut;
                link.SetPath(target);
                link.SetWorkingDirectory(directory);
                link.SetIconLocation(Path.Combine(directory, "assets", "pokechi.ico"), 0);
                link.SetDescription("Pokechi Desktop");
                ((IPersistFile)shortcut).Save(Path.GetFullPath(shortcutPath), true);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("바로가기를 만들지 못했습니다.\n경로: " + shortcutPath +
                    "\n원인: " + ex.GetBaseException().Message, ex);
            }
            finally
            {
                if (shortcut != null) Marshal.FinalReleaseComObject(shortcut);
            }
        }

        private static void BeginUninstall()
        {
            if (MessageBox.Show("Pokechi Desktop을 제거할까요?\n도감과 성장 기록은 보존됩니다.", "Pokechi 제거", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            string temp = Path.Combine(Path.GetTempPath(), "PokechiUninstall-" + Guid.NewGuid().ToString("N") + ".exe");
            File.Copy(Application.ExecutablePath, temp, true);
            Process.Start(new ProcessStartInfo { FileName = temp, Arguments = "/uninstall-clean " + Process.GetCurrentProcess().Id + " \"" + InstallDir + "\"", UseShellExecute = true });
        }

        private static void UninstallClean(int parentId)
        {
            try { Process.GetProcessById(parentId).WaitForExit(5000); } catch { }
            try { StopApp(); }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(ex.Message, "Pokechi 제거 오류", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                using (var payload = Assembly.GetExecutingAssembly().GetManifestResourceStream("PokechiPayload.zip"))
                using (var archive = new ZipArchive(payload, ZipArchiveMode.Read))
                    RemovePackageFiles(InstallDir, archive);
            }
            catch (Exception ex)
            {
                MessageBox.Show("설치 폴더를 지우지 못했습니다.\n" + ex.Message, "Pokechi 제거 오류", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            bool registeredHere;
            using (var key = Registry.CurrentUser.OpenSubKey(UninstallKey))
                registeredHere = key != null && string.Equals(key.GetValue("InstallLocation") as string, InstallDir, StringComparison.OrdinalIgnoreCase);
            if (registeredHere)
            {
            try { if (File.Exists(StartShortcut)) File.Delete(StartShortcut); } catch { }
            try { if (File.Exists(DesktopShortcut)) File.Delete(DesktopShortcut); } catch { }
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    string startup = key == null ? null : key.GetValue("PokechiDesktop") as string;
                    if (startup != null && string.Equals(startup.Trim('"'), AppPath, StringComparison.OrdinalIgnoreCase))
                        key.DeleteValue("PokechiDesktop", false);
                }
            }
            catch { }
            try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\PokechiDesktop", false); } catch { }
            }
            MessageBox.Show("Pokechi Desktop을 제거했습니다.\n성장 기록은 %APPDATA%\\Pokechi에 남아 있습니다.", "Pokechi 제거", MessageBoxButtons.OK, MessageBoxIcon.Information);
            MoveFileEx(Application.ExecutablePath, null, 4);
        }

        internal static void RemovePackageFiles(string directory, ZipArchive archive)
        {
            string root = Path.GetFullPath(directory).TrimEnd('\\') + "\\";
            var files = new System.Collections.Generic.List<string>();
            foreach (var entry in archive.Entries)
                if (!string.IsNullOrEmpty(entry.Name)) files.Add(Path.GetFullPath(Path.Combine(root, entry.FullName)));
            files.Add(Path.Combine(root, "PokechiSetup.exe"));
            files.Add(Path.Combine(root, "pokechi-mode.txt"));
            foreach (string file in files)
            {
                if (!file.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Invalid package path.");
                for (string parent = Path.GetDirectoryName(file); parent != null; parent = Path.GetDirectoryName(parent))
                {
                    if (Directory.Exists(parent) && (File.GetAttributes(parent) & FileAttributes.ReparsePoint) != 0)
                        throw new IOException("연결된 폴더는 자동으로 제거하지 않습니다: " + parent);
                }
            }
            foreach (string file in files)
            {
                if (File.Exists(file)) File.Delete(file);
                string parent = Path.GetDirectoryName(file);
                while (parent != null && (parent + "\\").StartsWith(root, StringComparison.OrdinalIgnoreCase) && Directory.Exists(parent) && Directory.GetFileSystemEntries(parent).Length == 0)
                {
                    Directory.Delete(parent, false);
                    parent = Path.GetDirectoryName(parent);
                }
            }
        }

        internal static int RestoreAssetAliases(string root, ZipArchive archive)
        {
            var aliases = ReadAssetAliases(archive);
            foreach (var pair in aliases)
            {
                string source = ResolveAliasPath(root, pair.Item2);
                string destination = ResolveAliasPath(root, pair.Item1);
                if (!File.Exists(source)) throw new InvalidDataException("Missing packaged asset: " + pair.Item2);
                File.Copy(source, destination, true);
            }
            return aliases.Count;
        }

        internal static List<Tuple<string, string>> ReadAssetAliases(ZipArchive archive)
        {
            var aliases = new List<Tuple<string, string>>();
            var manifest = archive.GetEntry(AliasManifestName);
            if (manifest == null) return aliases; // Older installers contain complete files and no alias map.
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var reader = new StreamReader(manifest.Open(), Encoding.UTF8))
            {
                if (reader.ReadLine() != "# Pokechi asset aliases v1")
                    throw new InvalidDataException("Invalid asset alias manifest.");
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string[] fields = line.Split('\t');
                    if (fields.Length != 2 || !ValidAliasName(fields[0]) || !ValidAliasName(fields[1]) ||
                        string.Equals(fields[0], fields[1], StringComparison.OrdinalIgnoreCase) || !seen.Add(fields[0]))
                        throw new InvalidDataException("Invalid asset alias entry.");
                    var aliasEntry = archive.GetEntry(fields[0]);
                    var sourceEntry = archive.GetEntry(fields[1]);
                    if (aliasEntry == null || aliasEntry.Length != 0 || sourceEntry == null || sourceEntry.Length == 0)
                        throw new InvalidDataException("Asset alias points to a missing package entry.");
                    aliases.Add(Tuple.Create(fields[0], fields[1]));
                }
            }
            foreach (var pair in aliases)
                if (seen.Contains(pair.Item2)) throw new InvalidDataException("Asset aliases cannot form a chain.");
            return aliases;
        }

        private static bool ValidAliasName(string name)
        {
            if (string.IsNullOrEmpty(name) || !name.StartsWith("assets/", StringComparison.Ordinal) ||
                name.IndexOfAny(new[] { '\\', ':', '\r', '\n' }) >= 0 || name.EndsWith("/", StringComparison.Ordinal))
                return false;
            foreach (string part in name.Split('/'))
                if (part.Length == 0 || part == "." || part == "..") return false;
            return true;
        }

        private static string ResolveAliasPath(string root, string relative)
        {
            string fullRoot = Path.GetFullPath(root).TrimEnd('\\') + "\\";
            string path = Path.GetFullPath(Path.Combine(fullRoot, relative.Replace('/', '\\')));
            if (!path.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Invalid asset alias path.");
            return path;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool MoveFileEx(string existing, string destination, int flags);

        [DllImport("shell32.dll")]
        private static extern void SHChangeNotify(uint eventId, uint flags, IntPtr item1, IntPtr item2);
    }

    // Method order must match shobjidl_core.h IShellLinkW's COM vtable.
    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    internal class ShellLink { }

    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size, IntPtr findData, uint flags);
        void GetIDList(out IntPtr idList);
        void SetIDList(IntPtr idList);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder description, int size);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string description);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder directory, int size);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string directory);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder arguments, int size);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string arguments);
        void GetHotkey(out short hotkey);
        void SetHotkey(short hotkey);
        void GetShowCmd(out int command);
        void SetShowCmd(int command);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size, out int index);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
        void Resolve(IntPtr window, uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
    }

    internal sealed class InstallerWindow : Form
    {
        private readonly CheckBox desktop = new CheckBox();
        private readonly CheckBox launch = new CheckBox();
        private readonly Button install = new Button();
        private readonly Label status = new Label();
        private readonly TextBox installPath = new TextBox();

        public InstallerWindow()
        {
            Text = "Pokechi Desktop 설치";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            ClientSize = new Size(500, 400);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(18, 23, 36);
            ForeColor = Color.White;

            var title = new Label { Text = "POKECHI 1.0.0", Font = new Font("Malgun Gothic", 20, FontStyle.Bold), ForeColor = Color.FromArgb(255, 220, 63), Location = new Point(32, 30), AutoSize = true };
            var intro = new Label { Text = "모든 앱의 타이핑과 함께 성장하는 데스크톱 포켓몬", Font = new Font("Malgun Gothic", 10), ForeColor = Color.FromArgb(185, 198, 220), Location = new Point(35, 82), AutoSize = true };
            var path = new Label { Text = "설치 폴더", Location = new Point(35, 120), AutoSize = true };
            installPath.Text = Program.InstallDir;
            installPath.SetBounds(35, 144, 330, 26);
            installPath.AccessibleName = "설치 폴더";
            var browse = new Button { Text = "찾아보기...", Bounds = new Rectangle(375, 142, 90, 28) };
            browse.Click += delegate {
                using (var dialog = new FolderBrowserDialog { Description = "빈 폴더 또는 기존 포켓치 설치 폴더를 선택하세요.", SelectedPath = installPath.Text, ShowNewFolderButton = true })
                    if (dialog.ShowDialog(this) == DialogResult.OK) installPath.Text = dialog.SelectedPath;
            };
            var hint = new Label { Text = @"예: C:\Pokechi 또는 D:\Games\Pokechi", Location = new Point(35, 176), AutoSize = true, ForeColor = Color.FromArgb(145, 161, 188) };
            desktop.Text = "바탕화면 바로가기 만들기"; desktop.Checked = true; desktop.Location = new Point(35, 205); desktop.AutoSize = true; desktop.ForeColor = Color.White;
            launch.Text = "설치 후 Pokechi 실행"; launch.Checked = true; launch.Location = new Point(35, 236); launch.AutoSize = true; launch.ForeColor = Color.White;
            install.Text = "설치"; install.Location = new Point(350, 291); install.Size = new Size(115, 38); install.BackColor = Color.FromArgb(255, 211, 54); install.FlatStyle = FlatStyle.Flat; install.Font = new Font("Malgun Gothic", 10, FontStyle.Bold); install.Click += InstallClick;
            status.Location = new Point(35, 299); status.Size = new Size(295, 25); status.ForeColor = Color.FromArgb(170, 187, 213);
            Controls.AddRange(new Control[] { title, intro, path, installPath, browse, hint, desktop, launch, install, status });
        }

        private void InstallClick(object sender, EventArgs e)
        {
            install.Enabled = false;
            status.Text = "설치 중...";
            Refresh();
            try
            {
                Program.InstallDir = Program.ValidateInstallDir(installPath.Text.Trim());
                Program.Install(desktop.Checked);
                status.Text = "설치가 완료되었습니다.";
                install.Text = "완료";
                if (launch.Checked) Process.Start(Program.AppPath);
                MessageBox.Show("Pokechi Desktop 설치가 완료되었습니다.", "Pokechi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Close();
            }
            catch (Exception ex)
            {
                status.Text = "설치하지 못했습니다.";
                install.Enabled = true;
                MessageBox.Show(ex.Message, "Pokechi 설치 오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
