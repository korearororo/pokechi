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
        private DateTime? lastCloudSuccess;
        private bool cloudNeedsLogin;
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

#if POKECHI_LOCAL
        private void RestoreProgress(bool automatic)
        {
            using (var dialog = new OpenFileDialog {
                Title = automatic ? "자동 백업 선택" : "진행 기록 백업 가져오기",
                Filter = "포켓치 백업|*.pokechi-backup;*.state.txt;state*.txt|모든 파일|*.*",
                InitialDirectory = automatic ? ProgressBackupDirectory : "", CheckFileExists = true
            })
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
    }
#else
        private async Task WaitForCloudIdle()
        { while (cloudBusy && !IsDisposed) await Task.Delay(30, cloudLifetime.Token); }

        private async Task RestoreProgress(bool automatic)
        {
            if (cloudDialogOpen) return;
            using (var dialog = new OpenFileDialog { Title = automatic ? "자동 백업 선택" : "진행 기록 백업 가져오기",
                Filter = "포켓치 백업|*.pokechi-backup;*.state.txt;state*.txt|모든 파일|*.*",
                InitialDirectory = automatic ? ProgressBackupDirectory : "", CheckFileExists = true })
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

        private async Task ShowAccountManagement()
        {
            cloudDialogOpen = true;
            DialogResult result = DialogResult.Cancel;
            try
            {
                await WaitForCloudIdle();
                if (IsDisposed) return;
                using (var dialog = new CloudAccountWindow(cloudMenu.Text,
                    lastCloudSuccess.HasValue ? lastCloudSuccess.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss") : "아직 동기화하지 않음",
                    cloudNeedsLogin, () => OpenSupport(SupportUrl))) result = dialog.ShowDialog(this);
                if (result == DialogResult.No)
                {
                    if (!TrySaveState()) throw new IOException("현재 기록을 저장하지 못했습니다.");
                    await cloudAccount.SignOut(cloudLifetime.Token); SwitchToGuest();
                }
                else if (result == DialogResult.Abort)
                {
                    using (var confirm = new DeleteAccountConfirmation())
                        if (confirm.ShowDialog(this) != DialogResult.OK) return;
                    if (!TrySaveState()) throw new IOException("현재 기록을 저장하지 못했습니다.");
                    bool cleaned = await cloudAccount.DeleteAccount(displayedAccount, cloudLifetime.Token);
                    SwitchToGuest();
                    MessageBox.Show(this, cleaned ? "계정과 서버 진행 기록이 삭제됐습니다.\n이 PC의 비로그인 기록과 별도 백업은 유지됩니다." :
                        "서버의 계정 삭제는 완료됐지만 이 PC의 계정 캐시 정리에 실패했습니다.\n앱을 종료하고 고객 지원에 문의해 주세요.", "Pokechi 계정");
                }
            }
            catch (OperationCanceledException) { }
            catch (CloudRequestException ex)
            {
                MessageBox.Show(this, ex.StatusCode == 404 ? "계정 삭제 서버가 아직 준비되지 않았습니다. 계정은 삭제되지 않았습니다." : ex.Message, "Pokechi 계정");
            }
            catch (Exception) { MessageBox.Show(this, "계정 작업을 완료하지 못했습니다. 연결 상태를 확인한 뒤 다시 시도해 주세요.", "Pokechi 계정"); }
            finally { cloudDialogOpen = false; }
            if (result == DialogResult.Retry) {
                cloudRetryAfter = cloudDebounceUntil = cloudHardDeadline = DateTime.MinValue;
                cloudRequested = true; await SyncCloud();
            }
            else if (result == DialogResult.Yes) ShowCloudAccount(true);
        }

        private void SwitchToGuest()
        {
            if (realtimeStop != null) realtimeStop.Cancel();
            displayedAccount = null; cloudNeedsLogin = false; lastCloudSuccess = null;
            if (pokedex != null && !pokedex.IsDisposed) pokedex.Close(); pokedex = null;
            statePath = guestStatePath; state = PetState.Load(statePath, catalog);
            autoRerollAt = null;
            if (state.AutoRerollPending) ScheduleAutoReroll(DateTime.UtcNow);
            UpdateAutoRerollButton(); UpdateSprite();
            cloudMenu.Text = "계정 · 동기화 (로그아웃)";
        }
    }

    internal sealed class CloudAccountWindow : Form
    {
        internal CloudAccountWindow(string status, string lastSync, bool needsLogin, Action support)
        {
            Text = "Pokechi 계정 관리"; ClientSize = new Size(460, 310);
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent; Font = new Font("Malgun Gothic", 9f);
            Controls.Add(new Label { Text = "계정 연결 상태", Bounds = new Rectangle(20, 18, 420, 25), Font = new Font(Font, FontStyle.Bold) });
            Controls.Add(new Label { Text = status + "\n마지막 동기화: " + lastSync + "\n\n오프라인에서도 이 PC의 진행은 저장됩니다.\n로그아웃해도 계정의 진행 기록은 삭제되지 않습니다.", Bounds = new Rectangle(20, 50, 420, 100) });
            Controls.Add(new Button { Text = "지금 동기화", Enabled = !needsLogin, Bounds = new Rectangle(20, 160, 125, 32), DialogResult = DialogResult.Retry });
            Controls.Add(new Button { Text = "다시 로그인", Bounds = new Rectangle(160, 160, 125, 32), DialogResult = DialogResult.Yes });
            Controls.Add(new Button { Text = "로그아웃", Bounds = new Rectangle(300, 160, 140, 32), DialogResult = DialogResult.No });
            Controls.Add(new Button { Text = "계정 탈퇴 · 서버 기록 삭제...", Bounds = new Rectangle(20, 207, 265, 32), DialogResult = DialogResult.Abort });
            var help = new LinkLabel { Text = "문의 · 개인정보 · 이용 안내", Bounds = new Rectangle(20, 263, 300, 24) };
            help.LinkClicked += delegate { support(); }; Controls.Add(help);
            var close = new Button { Text = "닫기", Bounds = new Rectangle(345, 258, 95, 32), DialogResult = DialogResult.Cancel };
            Controls.Add(close); CancelButton = close;
        }
    }

    internal sealed class DeleteAccountConfirmation : Form
    {
        internal DeleteAccountConfirmation()
        {
            Text = "계정 탈퇴 확인"; ClientSize = new Size(460, 235);
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent; Font = new Font("Malgun Gothic", 9f);
            Controls.Add(new Label { Text = "이 계정과 서버에 저장된 모든 모드의 진행 기록을 삭제합니다.\n서버 기록은 되돌릴 수 없습니다.\n이 PC의 비로그인 기록과 별도 백업은 유지됩니다.\n\n계속하려면 아래에 ‘탈퇴’를 입력하세요.", Bounds = new Rectangle(20, 18, 420, 110) });
            var input = new TextBox { Bounds = new Rectangle(20, 134, 420, 27), MaxLength = 10 };
            var confirm = new Button { Text = "계정 영구 삭제", Enabled = false, Bounds = new Rectangle(285, 183, 155, 32), DialogResult = DialogResult.OK };
            var cancel = new Button { Text = "취소", Bounds = new Rectangle(175, 183, 95, 32), DialogResult = DialogResult.Cancel };
            input.TextChanged += delegate { confirm.Enabled = input.Text == "탈퇴"; };
            Controls.AddRange(new Control[] { input, confirm, cancel }); CancelButton = cancel;
        }
    }
#endif
}
