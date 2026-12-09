using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PokechiDesktop
{
    internal sealed partial class PetWindow
    {
        private string backupProblem;
#if POKECHI_LOCAL
        private string ProgressBackupDirectory { get { return ProgressBackup.DirectoryFor(statePath, Path.GetDirectoryName(statePath)); } }
#else
        private const string SupportUrl = "https://korearororo.github.io/pokechi-info/";
        private string ProgressBackupDirectory { get { return ProgressBackup.DirectoryFor(statePath, Path.GetDirectoryName(guestStatePath)); } }
#endif

        private void InitializeReleaseMenus()
        {
            var records = new ToolStripMenuItem("기록 · 백업");
            records.DropDownItems.Add("백업 내보내기...", null, delegate { ExportProgress(); });
#if POKECHI_LOCAL
            records.DropDownItems.Add("백업 가져오기...", null, delegate { RestoreProgress(false); });
            records.DropDownItems.Add("자동 백업에서 복원...", null, delegate { RestoreProgress(true); });
#else
            records.DropDownItems.Add("백업 가져오기...", null, async delegate { await RestoreProgress(false); });
            records.DropDownItems.Add("자동 백업에서 복원...", null, async delegate { await RestoreProgress(true); });
#endif
            records.DropDownItems.Add("자동 백업 폴더 열기", null, delegate {
                string folder = ProgressBackupDirectory; Directory.CreateDirectory(folder);
                OpenSupport(folder);
            });
            ContextMenuStrip.Items.Insert(ContextMenuStrip.Items.Count - 1, records);
            var help = new ToolStripMenuItem("Pokechi 1.0.0 · 도움말");
#if !POKECHI_LOCAL
            help.DropDownItems.Add("문의 · 개인정보 · 이용 안내", null, delegate { OpenSupport(SupportUrl); });
#endif
            help.DropDownItems.Add("앱 정보", null, delegate {
                MessageBox.Show(this, "Pokechi 1.0.0\n\n1~9세대 · 히스이\n입력 내용과 키 이름은 기록하거나 전송하지 않습니다.\n\n" +
                    (backupProblem == null ? "자동 백업이 준비되어 있습니다." : "자동 백업 확인 필요: " + backupProblem), "Pokechi 정보");
            });
            ContextMenuStrip.Items.Insert(ContextMenuStrip.Items.Count - 1, help);
            MakeAutomaticBackup();
        }

        private void OpenSupport(string address)
        {
            try { Process.Start(new ProcessStartInfo(address) { UseShellExecute = true }); }
            catch (Exception) { MessageBox.Show(this, "다음 주소를 직접 열어 주세요.\n" + address, "Pokechi 안내"); }
        }

        private void MakeAutomaticBackup()
        {
            if (!File.Exists(statePath)) return;
            try
            {
                string folder = ProgressBackupDirectory;
                string path = Path.Combine(folder, "auto-" + DateTime.Now.ToString("yyyyMMdd") + "-1.0.0.pokechi-backup");
                if (!File.Exists(path)) ProgressBackup.Export(path, state, catalog);
                backupProblem = null;
            }
            catch (Exception) { backupProblem = "백업 폴더의 여유 공간과 쓰기 권한을 확인해 주세요."; }
        }

        private void ExportProgress()
        {
#if !POKECHI_LOCAL
            if (cloudDialogOpen) return;
#endif
            using (var dialog = new SaveFileDialog { Title = "진행 기록 백업 내보내기", Filter = "포켓치 백업|*.pokechi-backup",
                FileName = "Pokechi-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".pokechi-backup", OverwritePrompt = true })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    if (!TrySaveState()) throw new IOException("현재 진행을 먼저 저장하지 못했습니다.");
                    ProgressBackup.Export(dialog.FileName, state, catalog);
                    MessageBox.Show(this, "진행 기록을 내보냈습니다.\n로그인 토큰과 비밀번호는 포함되지 않습니다.", "백업 완료");
                }
                catch (Exception ex) { MessageBox.Show(this, "백업하지 못했습니다.\n" + ex.Message, "Pokechi 백업"); }
            }
        }

        private OpenFileDialog CreateBackupDialog(bool automatic)
        {
            return new OpenFileDialog
            {
                Title = automatic ? "자동 백업 선택" : "진행 기록 백업 가져오기",
                Filter = "포켓치 백업|*.pokechi-backup;*.state.txt;state*.txt|모든 파일|*.*",
                InitialDirectory = automatic ? ProgressBackupDirectory : "",
                CheckFileExists = true
            };
        }

#if POKECHI_LOCAL
        private void RestoreProgress(bool automatic)
        {
            using (var dialog = CreateBackupDialog(automatic))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                bool applied = false;
                try
                {
                    var incoming = ProgressBackup.Read(dialog.FileName, catalog);
                    if (MessageBox.Show(this, "선택한 백업의 도감과 성장 기록으로 복원합니다. 현재 기록은 복원 직전에 백업합니다.",
                        "기록 복원", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                        return;
                    if (!TrySaveState()) throw new IOException("현재 진행을 저장하지 못해 복원을 중단했습니다.");
                    ProgressBackup.RestoreLocal(statePath, ProgressBackupDirectory, state, incoming, catalog);
                    state = incoming;
                    applied = true;
                    dirty = false;
                    if (pokedex != null && !pokedex.IsDisposed) pokedex.Close();
                    pokedex = null;
                    autoRerollAt = null;
                    if (state.AutoRerollPending) ScheduleAutoReroll(DateTime.UtcNow);
                    UpdateAutoRerollButton();
                    UpdateSprite();
                    MessageBox.Show(this, "진행 기록을 복원했습니다.", "복원 완료");
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, (applied ? "기록은 복원됐습니다. 앱을 다시 열어 확인해 주세요.\n" :
                        "기록을 복원하지 못했습니다.\n") + ex.Message, "Pokechi 백업");
                }
            }
        }
#else
        private async Task WaitForCloudIdle()
        { while (cloudBusy && !IsDisposed) await Task.Delay(30, cloudLifetime.Token); }

        private async Task RestoreProgress(bool automatic)
        {
            if (cloudDialogOpen) return;
            using (var dialog = CreateBackupDialog(automatic))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                cloudDialogOpen = true;
                bool applied = false;
                try
                {
                    PetState incoming = ProgressBackup.Read(dialog.FileName, catalog);
                    string explanation = displayedAccount == null ? "현재 로컬 진행을 백업 시점으로 복원합니다." :
                        "백업을 현재 계정 기록과 합칩니다. 이미 수집한 포켓몬과 더 높은 경험치는 유지됩니다.";
                    if (MessageBox.Show(this, explanation + "\n복원 직전 기록도 자동으로 백업합니다. 계속할까요?",
                        "기록 복원", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                    await WaitForCloudIdle();
                    if (IsDisposed) return;
                    if (!TrySaveState()) throw new IOException("현재 진행을 저장하지 못해 복원을 중단했습니다.");
                    ProgressBackup.Export(Path.Combine(ProgressBackupDirectory, "before-restore-" +
                        DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N") + ".pokechi-backup"), state, catalog);
                    incoming.Left = state.Left; incoming.Top = state.Top;
                    incoming.UpdateRewardClaimed |= state.UpdateRewardClaimed;
                    if (displayedAccount != null)
                    {
                        CloudStateBridge.Apply(incoming, CloudProgress.Merge(CloudProgress.Capture(state, catalog),
                            CloudProgress.Capture(incoming, catalog)), catalog);
                        incoming.Total = Math.Max(incoming.Total, state.Total);
                    }
                    incoming.Save(statePath);
                    state = incoming; dirty = true;
                    applied = true;
                    SaveCloudProgress();
                    if (pokedex != null && !pokedex.IsDisposed) pokedex.Close(); pokedex = null;
                    autoRerollAt = null;
                    if (state.AutoRerollPending) ScheduleAutoReroll(DateTime.UtcNow);
                    UpdateAutoRerollButton(); UpdateSprite();
                    MessageBox.Show(this, "진행 기록을 복원했습니다." + (displayedAccount == null ? "" : "\n연결되면 계정에도 동기화됩니다."), "복원 완료");
                }
                catch (OperationCanceledException) { }
                catch (Exception ex) { MessageBox.Show(this, (applied ? "로컬 기록 복원은 완료됐지만 후속 처리에 실패했습니다. 앱을 다시 열고 동기화 상태를 확인해 주세요.\n" : "기록을 복원하지 못했습니다.\n") + ex.Message, "Pokechi 백업"); }
                finally { cloudDialogOpen = false; }
            }
        }
#endif
    }
}
