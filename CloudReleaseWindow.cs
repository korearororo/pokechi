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
        private DateTime? lastCloudSuccess;
        private bool cloudNeedsLogin;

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
}
