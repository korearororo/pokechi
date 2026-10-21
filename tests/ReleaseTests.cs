using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PokechiDesktop
{
    internal static class ReleaseTests
    {
        private static int checks;
        private static void Check(bool ok, string message) { checks++; if (!ok) throw new Exception(message); }
        private static void Reject(Action read, string message)
        { bool rejected = false; try { read(); } catch (Exception) { rejected = true; } Check(rejected, message); }
        [STAThread] private static int Main(string[] args)
        {
            try
            {
                string root = args[0];
                var catalog = new PokemonCatalog(root);
                string folder = Path.Combine(root, "diagnostics", "release-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(folder);
                string original = Path.Combine(folder, "state.txt"), backup = Path.Combine(folder, "progress.pokechi-backup");
                var state = PetState.Load(original, catalog);
                state.Stage = 1; state.ActiveKey = "sprigatito"; state.HatchKey = "sprigatito";
                state.ActivePath = catalog.PickPath(state.ActiveKey, null).Id;
                state.ActiveShiny = true; state.Xp = 341; state.Total = 9876543210L;
                state.AutoReroll = true; state.UpdateRewardClaimed = true; state.Left = -320; state.Top = 20;
                state.DiscoveredKeys.UnionWith(new[] { "bulbasaur", "snivy", "sprigatito" });
                state.ShinyKeys.Add("sprigatito");
                var progress = new PokemonProgress { Key = "sprigatito", Xp = 341, IsShiny = true };
                state.Progress[state.ActivePath] = progress;
                state.ColorProgress[PetState.ColorProgressId(state.ActivePath, true)] = progress;
                state.Save(original); string before = File.ReadAllText(original);
                ProgressBackup.Export(backup, state, catalog);
                Check(File.ReadAllText(original) == before, "Export changed original save");
                var restored = ProgressBackup.Read(backup, catalog);
                Check(restored.Total == state.Total && restored.Xp == 341 && restored.ActiveKey == "sprigatito" && restored.ActiveShiny, "Roundtrip lost active progress");
                Check(restored.DiscoveredKeys.SetEquals(state.DiscoveredKeys) && restored.ShinyKeys.SetEquals(state.ShinyKeys), "Roundtrip lost collections");
                Check(restored.ColorProgress[PetState.ColorProgressId(state.ActivePath, true)].Xp == 341 && restored.UpdateRewardClaimed && restored.AutoReroll, "Roundtrip lost color progress/settings");
                Check(restored.Left == -320 && restored.Top == 20, "Roundtrip lost position");
                Check(ProgressBackup.Read(original, catalog).ActiveKey == "sprigatito", "Raw state import failed");
                string good = File.ReadAllText(backup);
                Check(!good.Contains("AccessToken") && !good.Contains("RefreshToken") && !good.Contains("session.bin"), "Backup contains credentials");
                var json = new JavaScriptSerializer();
                foreach (string key in new[] { "version", "sha256", "mode", "payload" })
                {
                    var data = json.Deserialize<Dictionary<string, object>>(good);
                    data[key] = key == "version" ? (object)99 : "corrupt";
                    File.WriteAllText(backup, json.Serialize(data));
                    Reject(() => ProgressBackup.Read(backup, catalog), "Corrupt " + key + " accepted");
                }
                File.WriteAllText(backup, "{"); Reject(() => ProgressBackup.Read(backup, catalog), "Truncated JSON accepted");
                File.WriteAllText(backup, good);
                string raw = Path.Combine(folder, "bad.txt");
                foreach (string bad in new[] { before + "\nxp=10", before.Replace("activeKey=sprigatito", "activeKey=not-a-pokemon"), before.Replace("stage=1", "stage=3"), "stage=0", before + "\npassword=bad" })
                { File.WriteAllText(raw, bad); Reject(() => ProgressBackup.Read(raw, catalog), "Invalid state accepted"); }
                Check(File.ReadAllText(original) == before, "Rejected input changed original");
                Check(Assembly.GetExecutingAssembly().GetName().Version.ToString() == "1.0.0.0", "Wrong app version");
                Check(Assembly.GetExecutingAssembly().GetType("PokechiDesktop.UpdateNoticeWindow") == null, "Old startup notice still compiled");
                string legacy = Path.Combine(folder, "legacy.txt");
                File.WriteAllText(legacy, "stage=0\nxp=0\ntotal=0\nline=0\nhatchStage=1\n");
                var oldState = PetState.Load(legacy, catalog);
                ProgressBackup.Export(backup, oldState, catalog); oldState.Save(legacy);
                Check(File.Exists(legacy + ".legacy.bak"), "Backup export disabled legacy save preservation");
                using (var window = new PetWindow(root, original, false))
                {
                    var flags = BindingFlags.NonPublic | BindingFlags.Instance;
                    typeof(PetWindow).GetField("guestStatePath", flags).SetValue(window, original);
                    typeof(PetWindow).GetMethod("InitializeReleaseMenus", flags).Invoke(window, null);
                    Check(window.ContextMenuStrip.Items.Cast<ToolStripItem>().Any(item => item.Text == "기록 · 백업"), "Backup menu missing");
                    Check(Directory.GetFiles(ProgressBackup.DirectoryFor(original, folder), "*.pokechi-backup").Length == 1, "Automatic backup not isolated/created");
                    typeof(PetWindow).GetMethod("MakeAutomaticBackup", flags).Invoke(window, null);
                    Check(Directory.GetFiles(ProgressBackup.DirectoryFor(original, folder), "*.pokechi-backup").Length == 1, "Repeated startup duplicated daily backup");
                    Check(typeof(PetWindow).GetMethod("TryAccountReward", flags) == null, "Real automatic gift flow retained");
                }
                foreach (bool expired in new[] { false, true })
                using (var dialog = new CloudAccountWindow(expired ? "로그인 만료 · 다시 로그인" : "오프라인 · 로컬 보관 · 재시도 중", "2026-10-21 15:00:00", expired, () => { }))
                {
                    Check(dialog.Controls.OfType<Button>().Single(button => button.Text == "지금 동기화").Enabled == !expired, "Expired account sync allowed");
                    Render(dialog, folder, expired ? "expired.png" : "offline.png");
                }
                using (var dialog = new DeleteAccountConfirmation())
                {
                    var confirm = dialog.Controls.OfType<Button>().Single(button => button.DialogResult == DialogResult.OK);
                    Check(!confirm.Enabled, "Deletion initially enabled");
                    dialog.Controls.OfType<TextBox>().Single().Text = "탈퇴";
                    Check(confirm.Enabled, "Exact confirmation rejected");
                    dialog.Controls.OfType<TextBox>().Single().Text = "탈퇴 ";
                    Check(!confirm.Enabled, "Ambiguous confirmation accepted");
                    Render(dialog, folder, "delete-confirm.png");
                }
                Console.WriteLine("PASS: " + checks + " release backup/version checks. Isolated data: " + folder);
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }
        private static void Render(Form form, string folder, string name)
        {
            form.CreateControl(); form.PerformLayout();
            foreach (Control child in form.Controls) Check(form.ClientRectangle.Contains(child.Bounds), "Dialog control clipped: " + child.Text);
            using (var bitmap = new Bitmap(form.Width, form.Height))
            {
                form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
                // Hidden forms do not paint child windows in WM_PRINT. Composite
                // native child renders without displaying or focusing a window.
                Point offset = form.PointToScreen(Point.Empty) - new Size(form.Left, form.Top);
                foreach (Control child in form.Controls)
                    child.DrawToBitmap(bitmap, new Rectangle(child.Left + offset.X, child.Top + offset.Y, child.Width, child.Height));
                bitmap.Save(Path.Combine(folder, name));
            }
        }
    }
}
