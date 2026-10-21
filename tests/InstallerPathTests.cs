using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Linq;
using System.Windows.Forms;

namespace PokechiInstaller
{
    internal static class InstallerPathTests
    {
        [STAThread]
        private static int Main()
        {
            string root = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                "..", "diagnostics", "installer-paths-" + Guid.NewGuid().ToString("N")));
            try
            {
                string custom = Path.Combine(root, "사용자 지정", "Pokechi");
                using (var ui = new InstallerWindow())
                {
                    ui.CreateControl(); ui.PerformLayout();
                    if (ui.Controls.OfType<CheckBox>().Count() != 2 || ui.Controls.OfType<CheckBox>().Any(item => item.Text.Contains("5세대")))
                        throw new Exception("Release installer retained test mode checkbox");
                    if (!ui.Controls.OfType<Label>().Any(item => item.Text == "POKECHI 1.0.0")) throw new Exception("Installer release title incorrect");
                    foreach (Control control in ui.Controls)
                        if (!ui.ClientRectangle.Contains(control.Bounds)) throw new Exception("Installer control clipped: " + control.Text);
                }
                if (Program.ValidateInstallDir(custom + "\\") != custom) throw new Exception("Custom path normalization failed");
                foreach (string invalid in new[] { "", "relative", "C:", @"C:\", @"\Pokechi" })
                {
                    bool rejected = false;
                    try { Program.ValidateInstallDir(invalid); } catch (ArgumentException) { rejected = true; }
                    if (!rejected) throw new Exception("Unsafe install path accepted: " + invalid);
                }
                Directory.CreateDirectory(custom);
                string dataRoot = Path.Combine(root, "user-data");
                Directory.CreateDirectory(Path.Combine(dataRoot, "cloud", "account"));
                File.WriteAllText(Path.Combine(dataRoot, "state.txt"), "original progress");
                File.WriteAllText(Path.Combine(dataRoot, "cloud", "account", "normal.state.txt"), "account progress");
                File.WriteAllText(Path.Combine(dataRoot, "cloud", "session.bin"), "secret-token");
                string backup = Program.BackupBeforeUpdate(dataRoot);
                if (Directory.GetFiles(backup, "*", SearchOption.AllDirectories).Length != 2 ||
                    File.ReadAllText(Path.Combine(backup, "state.txt")) != "original progress" ||
                    File.ReadAllText(Path.Combine(dataRoot, "state.txt")) != "original progress") throw new Exception("Pre-update backup incorrect");
                string nextBackup = Program.BackupBeforeUpdate(dataRoot);
                if (nextBackup == backup || Directory.GetFiles(nextBackup, "*", SearchOption.AllDirectories).Length != 2)
                    throw new Exception("Backup recursively copied previous backups or tokens");
                Program.WriteGen5Mode(custom, true);
                if (!Program.ReadGen5Mode(custom)) throw new Exception("Installer mode ON failed");
                Program.WriteGen5Mode(custom, false);
                if (Program.ReadGen5Mode(custom)) throw new Exception("Installer mode OFF failed");
                File.WriteAllText(Path.Combine(custom, "my-note.txt"), "keep");
                bool occupiedRejected = false;
                try { Program.ValidateInstallDir(custom); } catch (ArgumentException) { occupiedRejected = true; }
                if (!occupiedRejected) throw new Exception("Unrelated nonempty folder accepted");
                File.WriteAllText(Path.Combine(custom, "Pokechi.exe"), "app");
                File.WriteAllText(Path.Combine(custom, "PokechiSetup.exe"), "setup");
                if (Program.ValidateInstallDir(custom) != custom) throw new Exception("Update folder rejected");
                using (var bytes = new MemoryStream())
                {
                    using (var zip = new ZipArchive(bytes, ZipArchiveMode.Create, true)) zip.CreateEntry("Pokechi.exe");
                    bytes.Position = 0;
                    using (var zip = new ZipArchive(bytes, ZipArchiveMode.Read)) Program.RemovePackageFiles(custom, zip);
                }
                if (!File.Exists(Path.Combine(custom, "my-note.txt")) || File.Exists(Path.Combine(custom, "Pokechi.exe")) || File.Exists(Path.Combine(custom, "PokechiSetup.exe")))
                    throw new Exception("Uninstall must remove only package files and preserve unrelated files");
                using (var bytes = new MemoryStream())
                {
                    using (var zip = new ZipArchive(bytes, ZipArchiveMode.Create, true)) zip.CreateEntry("../outside.txt");
                    bytes.Position = 0; bool rejected = false;
                    using (var zip = new ZipArchive(bytes, ZipArchiveMode.Read))
                        try { Program.RemovePackageFiles(custom, zip); } catch (InvalidDataException) { rejected = true; }
                    if (!rejected) throw new Exception("Escaping package entry accepted");
                }
                foreach (string user in new[] { "English User", "한글 사용자" })
                {
                    string profile = Path.Combine(root, "Users", user);
                    string app = Path.Combine(profile, "AppData", "Local", "Pokechi", "Pokechi.exe");
                    Directory.CreateDirectory(Path.GetDirectoryName(app));
                    File.Copy(Assembly.GetExecutingAssembly().Location, app);
                    foreach (string folder in new[] { "시작 메뉴", "OneDrive\\바탕 화면" })
                    {
                        string shortcut = Path.Combine(profile, folder, "포켓치.lnk");
                        Program.CreateShortcut(shortcut, app);
                        VerifyShortcut(shortcut, app);
                        // An update must replace an existing link as well.
                        string updated = Path.Combine(Path.GetDirectoryName(app), "포켓치 업데이트.exe");
                        File.Copy(app, updated, true);
                        Program.CreateShortcut(shortcut, updated);
                        VerifyShortcut(shortcut, updated);
                    }
                }
                string blocked = Path.Combine(root, "폴더 대신 파일");
                File.WriteAllText(blocked, "test");
                string failedShortcut = Path.Combine(blocked, "포켓치.lnk");
                bool informativeFailure = false;
                try { Program.CreateShortcut(failedShortcut, Assembly.GetExecutingAssembly().Location); }
                catch (InvalidOperationException ex)
                {
                    informativeFailure = ex.Message.Contains(failedShortcut) && ex.InnerException != null
                        && ex.Message.Contains(ex.GetBaseException().Message);
                }
                if (!informativeFailure) throw new Exception("Shortcut failure must include path and underlying error");
                Console.WriteLine("PASS: custom install path validation, update directory, scoped uninstall and traversal rejection; 8 shortcut create/update round trips; failure diagnostics. Isolated files: " + root);
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }

        private static void VerifyShortcut(string file, string target)
        {
            object instance = new ShellLink();
            try
            {
                ((IPersistFile)instance).Load(file, 0);
                var link = (IShellLinkW)instance;
                var text = new StringBuilder(2048);
                link.GetPath(text, text.Capacity, IntPtr.Zero, 4);
                if (!string.Equals(text.ToString(), target, StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Target corrupted: " + text);
                text.Clear();
                link.GetWorkingDirectory(text, text.Capacity);
                if (!string.Equals(text.ToString(), Path.GetDirectoryName(target), StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Working directory corrupted: " + text);
                text.Clear(); int index;
                link.GetIconLocation(text, text.Capacity, out index);
                if (text.ToString() != Path.Combine(Path.GetDirectoryName(target), "assets", "pokechi.ico") || index != 0)
                    throw new Exception("Icon path corrupted: " + text);
            }
            finally { Marshal.FinalReleaseComObject(instance); }
        }
    }
}
