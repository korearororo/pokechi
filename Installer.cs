using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Pokechi Desktop Setup")]
[assembly: AssemblyDescription("Installer for Pokechi Desktop")]
[assembly: AssemblyCompany("Pokechi Desktop")]
[assembly: AssemblyProduct("Pokechi Desktop")]
[assembly: AssemblyVersion("3.0.0.0")]
[assembly: AssemblyFileVersion("3.0.0.0")]

namespace PokechiInstaller
{
    internal static class Program
    {
        internal static readonly string InstallDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Pokechi");
        internal static readonly string AppPath = Path.Combine(InstallDir, "Pokechi.exe");
        internal static readonly string StartShortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Pokechi.lnk");
        internal static readonly string DesktopShortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Pokechi.lnk");

        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "/verify")
                return Assembly.GetExecutingAssembly().GetManifestResourceStream("PokechiPayload.zip") == null ? 1 : 0;
            if (args.Length > 0 && args[0] == "/install-current-user")
            {
                Install(File.Exists(DesktopShortcut));
                return 0;
            }
            if (args.Length > 0 && args[0] == "/uninstall-clean")
            {
                int parentId;
                if (args.Length < 2 || !int.TryParse(args[1], out parentId)) return 2;
                UninstallClean(parentId);
                return 0;
            }
            if (args.Length > 0 && args[0] == "/uninstall") { BeginUninstall(); return 0; }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new InstallerWindow());
            return 0;
        }

        internal static void StopApp()
        {
            foreach (var process in Process.GetProcessesByName("Pokechi"))
            {
                try
                {
                    if (process.HasExited) continue;
                    if (!string.Equals(process.MainModule.FileName, AppPath, StringComparison.OrdinalIgnoreCase)) continue;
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

        internal static void Install(bool desktopShortcut)
        {
            StopApp();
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
            }
            string installedSetup = Path.Combine(InstallDir, "PokechiSetup.exe");
            File.Copy(Application.ExecutablePath, installedSetup, true);
            CreateShortcut(StartShortcut, AppPath);
            if (desktopShortcut) CreateShortcut(DesktopShortcut, AppPath);
            else if (File.Exists(DesktopShortcut)) File.Delete(DesktopShortcut);
            SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
            using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\PokechiDesktop"))
            {
                key.SetValue("DisplayName", "Pokechi Desktop");
                key.SetValue("DisplayVersion", "3.0.0");
                key.SetValue("Publisher", "Pokechi Desktop");
                key.SetValue("DisplayIcon", AppPath);
                key.SetValue("InstallLocation", InstallDir);
                key.SetValue("UninstallString", "\"" + installedSetup + "\" /uninstall");
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
        }

        private static void CreateShortcut(string shortcutPath, string targetPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(shortcutPath));
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(shellType);
            object shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { shortcutPath });
            Type shortcutType = shortcut.GetType();
            shortcutType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath });
            shortcutType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { InstallDir });
            shortcutType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut,
                new object[] { Path.Combine(InstallDir, "assets", "pokechi.ico") + ",0" });
            shortcutType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { "Pokechi Desktop" });
            shortcutType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
            Marshal.FinalReleaseComObject(shortcut);
            Marshal.FinalReleaseComObject(shell);
        }

        private static void BeginUninstall()
        {
            if (MessageBox.Show("Pokechi Desktop을 제거할까요?\n도감과 성장 기록은 보존됩니다.", "Pokechi 제거", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            string temp = Path.Combine(Path.GetTempPath(), "PokechiUninstall-" + Guid.NewGuid().ToString("N") + ".exe");
            File.Copy(Application.ExecutablePath, temp, true);
            Process.Start(new ProcessStartInfo { FileName = temp, Arguments = "/uninstall-clean " + Process.GetCurrentProcess().Id, UseShellExecute = true });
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
            try { if (Directory.Exists(InstallDir)) Directory.Delete(InstallDir, true); }
            catch (Exception ex)
            {
                MessageBox.Show("설치 폴더를 지우지 못했습니다.\n" + ex.Message, "Pokechi 제거 오류", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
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
            MessageBox.Show("Pokechi Desktop을 제거했습니다.\n성장 기록은 %APPDATA%\\Pokechi에 남아 있습니다.", "Pokechi 제거", MessageBoxButtons.OK, MessageBoxIcon.Information);
            MoveFileEx(Application.ExecutablePath, null, 4);
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool MoveFileEx(string existing, string destination, int flags);

        [DllImport("shell32.dll")]
        private static extern void SHChangeNotify(uint eventId, uint flags, IntPtr item1, IntPtr item2);
    }

    internal sealed class InstallerWindow : Form
    {
        private readonly CheckBox desktop = new CheckBox();
        private readonly CheckBox launch = new CheckBox();
        private readonly Button install = new Button();
        private readonly Label status = new Label();

        public InstallerWindow()
        {
            Text = "Pokechi Desktop 설치";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            ClientSize = new Size(500, 330);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(18, 23, 36);
            ForeColor = Color.White;

            var title = new Label { Text = "POKECHI DESKTOP", Font = new Font("Malgun Gothic", 20, FontStyle.Bold), ForeColor = Color.FromArgb(255, 220, 63), Location = new Point(32, 30), AutoSize = true };
            var intro = new Label { Text = "모든 앱의 타이핑과 함께 성장하는 데스크톱 포켓몬", Font = new Font("Malgun Gothic", 10), ForeColor = Color.FromArgb(185, 198, 220), Location = new Point(35, 82), AutoSize = true };
            var path = new Label { Text = "설치 위치\n" + Program.InstallDir, Font = new Font("Malgun Gothic", 9), ForeColor = Color.FromArgb(145, 161, 188), Location = new Point(35, 125), Size = new Size(430, 44) };
            desktop.Text = "바탕화면 바로가기 만들기"; desktop.Checked = true; desktop.Location = new Point(35, 185); desktop.AutoSize = true; desktop.ForeColor = Color.White;
            launch.Text = "설치 후 Pokechi 실행"; launch.Checked = true; launch.Location = new Point(35, 216); launch.AutoSize = true; launch.ForeColor = Color.White;
            install.Text = "설치"; install.Location = new Point(350, 267); install.Size = new Size(115, 38); install.BackColor = Color.FromArgb(255, 211, 54); install.FlatStyle = FlatStyle.Flat; install.Font = new Font("Malgun Gothic", 10, FontStyle.Bold); install.Click += InstallClick;
            status.Location = new Point(35, 275); status.Size = new Size(295, 25); status.ForeColor = Color.FromArgb(170, 187, 213);
            Controls.AddRange(new Control[] { title, intro, path, desktop, launch, install, status });
        }

        private void InstallClick(object sender, EventArgs e)
        {
            install.Enabled = false;
            status.Text = "설치 중...";
            Refresh();
            try
            {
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
