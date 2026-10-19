using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace PokechiDesktop
{
    internal sealed partial class PetWindow
    {
        private CloudApi cloudApi;
        private CloudAccount cloudAccount;
        private CloudLocalStore cloudStore;
        private string cloudUrl, cloudKey, cloudMode, guestStatePath, displayedAccount;
        private string realtimeToken;
        private ToolStripMenuItem cloudMenu;
        private System.Windows.Forms.Timer cloudTimer;
        private readonly CancellationTokenSource cloudLifetime = new CancellationTokenSource();
        private CancellationTokenSource realtimeStop;
        private Task realtimeTask;
        private bool cloudBusy, cloudRequested, cloudDialogOpen;
        private bool rewardReady, rewardBusy, rewardChecked;
        private DateTime cloudNextPoll, cloudRetryAfter;

        partial void InitializeCloud(bool enabled)
        {
            if (!enabled) return; // Isolated sprite/model QA must never use a real account.
            guestStatePath = statePath;
            cloudMode = catalog.Gen5Only ? "gen5-test" : "normal";
            cloudMenu = new ToolStripMenuItem("계정 · 동기화");
            cloudMenu.Click += delegate { ShowCloudAccount(); };
            ContextMenuStrip.Items.Insert(ContextMenuStrip.Items.Count - 1, cloudMenu);
            try
            {
                string configPath = Path.Combine(basePath, "pokechi-cloud.json");
                if (!File.Exists(configPath)) { cloudMenu.Text = "계정 · 동기화 (서버 준비 중)"; return; }
                var config = CloudApi.ReadConfiguration(configPath);
                cloudUrl = config["url"]; cloudKey = config["publicKey"];
                cloudApi = new CloudApi(cloudUrl, cloudKey);
                cloudStore = new CloudLocalStore(Path.GetDirectoryName(guestStatePath), cloudUrl);
                cloudAccount = new CloudAccount(cloudApi, cloudStore, catalog, cloudMode);
                cloudTimer = new System.Windows.Forms.Timer { Interval = 1000 };
                cloudTimer.Tick += async delegate { await SyncCloud(); };
                Shown += async delegate {
                    try
                    {
                        if (await cloudAccount.Restore(cloudLifetime.Token)) ActivateCloudAccount(cloudAccount.UserId);
                        cloudTimer.Start();
                        await SyncCloud();
                    }
                    catch (Exception) { if (!IsDisposed) cloudMenu.Text = "계정 · 동기화 (저장 확인 필요)"; }
                };
            }
            catch (Exception) { cloudMenu.Text = "계정 · 동기화 (서버 설정 오류)"; }
        }

        private void ActivateCloudAccount(string user)
        {
            string path = cloudStore.PetStatePath(user, cloudMode);
            PetState next = PetState.Load(path, catalog);
            CloudStateBridge.Apply(next, cloudAccount.Snapshot(user), catalog);
            if (pokedex != null && !pokedex.IsDisposed) pokedex.Close();
            pokedex = null;
            state = next; statePath = path; displayedAccount = user;
            rewardReady = true; rewardChecked = false;
            autoRerollAt = null;
            if (state.AutoRerollPending) ScheduleAutoReroll(DateTime.UtcNow);
            UpdateAutoRerollButton(); UpdateSprite();
            dirty = true; cloudRequested = true;
            cloudRetryAfter = DateTime.MinValue;
            cloudMenu.Text = "계정 · 동기화 (연결 중)";
        }

        partial void SaveCloudProgress()
        {
            if (displayedAccount == null || cloudAccount == null) return;
            cloudAccount.Remember(displayedAccount, CloudProgress.Capture(state, catalog));
            cloudRequested = true;
        }
        partial void RestoreCloudSelection()
        {
            if (displayedAccount != null && cloudAccount != null)
                CloudStateBridge.RestoreSelection(state, cloudAccount.Snapshot(displayedAccount), catalog);
        }

        private async Task SyncCloud()
        {
            if (cloudBusy || cloudDialogOpen || displayedAccount == null || cloudLifetime.IsCancellationRequested) return;
            if (DateTime.UtcNow < cloudRetryAfter) return;
            if (!cloudRequested && DateTime.UtcNow < cloudNextPoll) return;
            cloudBusy = true; cloudRequested = false;
            string user = displayedAccount;
            try
            {
                cloudAccount.Remember(user, CloudProgress.Capture(state, catalog));
                var progress = await cloudAccount.Synchronize(user, cloudLifetime.Token);
                if (IsDisposed || cloudLifetime.IsCancellationRequested || displayedAccount != user) return;
                // Include typing that arrived while the HTTP request was running.
                cloudAccount.Remember(user, CloudProgress.Capture(state, catalog));
                progress = cloudAccount.Snapshot(user);
                bool spriteChanged = CloudStateBridge.Apply(state, progress, catalog);
                if (spriteChanged) { UpdateSprite(); ScheduleAutoReroll(DateTime.UtcNow); }
                if (pokedex != null && !pokedex.IsDisposed) pokedex.RefreshDiscoveries();
                state.Save(statePath);
                Invalidate();
                cloudMenu.Text = "계정 · 동기화 (연결됨)";
                EnsureRealtime();
                cloudNextPoll = DateTime.UtcNow.AddSeconds(30);
                rewardReady = true;
            }
            catch (OperationCanceledException) { }
            catch (Exception)
            {
                if (!IsDisposed) cloudMenu.Text = "계정 · 동기화 (로컬 보관 · 재시도 중)";
                cloudRetryAfter = DateTime.UtcNow.AddSeconds(10);
                cloudNextPoll = cloudRetryAfter;
            }
            finally { cloudBusy = false; }
            if (rewardReady && startupNoticeHandled) TryAccountReward();
        }

        partial void ContinueAccountReward() { if (rewardReady) TryAccountReward(); }

        private void TryAccountReward()
        {
            if (rewardBusy || rewardChecked || !rewardReady || !startupNoticeHandled ||
                displayedAccount == null || catalog.Gen5Only || cloudLifetime.IsCancellationRequested) return;
            rewardBusy = true;
            string user = displayedAccount;
            try
            {
                var claim = cloudStore.LoadReward(user, catalog);
                if (claim == null)
                {
                    if (state.UpdateRewardClaimed) { rewardChecked = true; return; }
                    var legacy = UpdateRewardManager.LegacyReceipt(rewardDirectory, catalog);
                    claim = cloudStore.ClaimReward(user, UpdateRewardManager.PickThree(catalog, state), legacy, catalog);
                }
                if (IsDisposed || displayedAccount != user) return;
                bool changed = UpdateRewardManager.ApplyReceipt(state, claim, statePath, catalog);
                if (changed)
                {
                    SaveCloudProgress();
                    if (pokedex != null && !pokedex.IsDisposed) pokedex.RefreshDiscoveries();
                }
                rewardChecked = true;
                if (!claim.Revealed)
                {
                    using (var reward = new UpdateRewardWindow(catalog, new UpdateRewardReceipt { Keys = claim.Keys }))
                    {
                        reward.ShowDialog(this);
                        if (reward.AllRevealed && !IsDisposed && displayedAccount == user)
                            cloudStore.FinishReward(user, catalog);
                    }
                }
                cloudRequested = true;
            }
            catch (OperationCanceledException) { }
            catch (Exception)
            {
                if (!IsDisposed && displayedAccount == user)
                    cloudMenu.Text = "계정 · 동기화 (선물 확인 재시도 중)";
            }
            finally { rewardBusy = false; }
        }

        private void EnsureRealtime()
        {
            var session = cloudAccount.LiveSession();
            if (session == null) return;
            if (realtimeTask != null && !realtimeTask.IsCompleted && realtimeToken == session.AccessToken) return;
            if (realtimeStop != null) realtimeStop.Cancel();
            realtimeStop = CancellationTokenSource.CreateLinkedTokenSource(cloudLifetime.Token);
            realtimeToken = session.AccessToken;
            realtimeTask = ListenForChanges(session, realtimeStop.Token);
        }
        private async Task ListenForChanges(CloudSession session, CancellationToken token)
        {
            try
            {
                await CloudRealtime.Listen(cloudUrl, cloudKey, session, cloudMode, () => {
                    if (IsDisposed || token.IsCancellationRequested) return;
                    try { BeginInvoke((Action)(() => { if (displayedAccount == session.UserId) cloudRequested = true; })); }
                    catch (InvalidOperationException) { }
                }, token);
            }
            catch (Exception) { /* Periodic authenticated sync restores missed changes and reconnects. */ }
        }

        private async void ShowCloudAccount()
        {
            if (cloudDialogOpen) return;
            if (cloudAccount == null)
            {
                MessageBox.Show(this, "동기화 서버 설정이 아직 준비되지 않았습니다. 현재 진행은 이 PC에 저장됩니다.", "Pokechi 동기화"); return;
            }
            cloudDialogOpen = true;
            try
            {
                using (var dialog = new CloudLoginWindow(cloudApi, displayedAccount != null))
                {
                    var result = dialog.ShowDialog(this);
                    if (result != DialogResult.OK && result != DialogResult.No) return;
                    if (!TrySaveState()) throw new IOException("진행 저장 실패");
                    if (result == DialogResult.No)
                    {
                        await cloudAccount.SignOut(cloudLifetime.Token);
                        PersistDisplayedState();
                        if (realtimeStop != null) realtimeStop.Cancel();
                        displayedAccount = null;
                        if (pokedex != null && !pokedex.IsDisposed) pokedex.Close(); pokedex = null;
                        statePath = guestStatePath; state = PetState.Load(statePath, catalog);
                        autoRerollAt = null;
                        if (state.AutoRerollPending) ScheduleAutoReroll(DateTime.UtcNow);
                        UpdateAutoRerollButton(); UpdateSprite();
                        cloudMenu.Text = "계정 · 동기화 (로그아웃)";
                    }
                    else
                    {
                        var nextAccount = new CloudAccount(cloudApi, cloudStore, catalog, cloudMode);
                        string user = dialog.OAuthSession == null
                            ? await nextAccount.SignIn(dialog.Email, dialog.Password, cloudLifetime.Token)
                            : await nextAccount.AcceptOAuthSession(dialog.OAuthSession, cloudLifetime.Token);
                        PersistDisplayedState();
                        cloudAccount = nextAccount;
                        if (dialog.ImportLocal)
                            cloudAccount.Remember(user, CloudProgress.Capture(PetState.Load(guestStatePath, catalog), catalog));
                        ActivateCloudAccount(user);
                        if (!TrySaveState()) throw new IOException("계정 진행 저장 실패");
                    }
                }
            }
            catch (Exception ex) { if (!IsDisposed) MessageBox.Show(this, ex is CloudRequestException ? ex.Message : "계정 연결 또는 저장에 실패했습니다. 이메일 인증·로그인 정보·네트워크를 확인해 주세요. 기존 저장은 보관됩니다.", "Pokechi 동기화"); }
            finally { cloudDialogOpen = false; }
            if (rewardReady && startupNoticeHandled) TryAccountReward();
            await SyncCloud();
        }

        private void PersistDisplayedState()
        {
            // Authentication can finish after more typing. Save that old
            // displayed account directly before replacing the visible state.
            if (displayedAccount != null)
            {
                var saved = cloudStore.LoadProgress(displayedAccount, cloudMode, catalog) ?? new CloudProgress();
                cloudStore.SaveProgress(displayedAccount, cloudMode, CloudProgress.Merge(saved, CloudProgress.Capture(state, catalog)));
            }
            state.Save(statePath);
        }

        partial void StopCloud()
        {
            cloudLifetime.Cancel();
            if (realtimeStop != null) realtimeStop.Cancel();
            if (cloudTimer != null) { cloudTimer.Stop(); cloudTimer.Dispose(); }
        }
    }

    internal sealed class CloudLoginWindow : Form
    {
        private readonly CancellationTokenSource loginLifetime = new CancellationTokenSource();
        internal CloudSession OAuthSession { get; private set; }
        readonly TextBox email = new TextBox(), password = new TextBox { UseSystemPasswordChar = true };
        readonly CheckBox import = new CheckBox { Text = "이 PC의 기존 로컬 기록도 이 계정에 합치기", AutoSize = true, Checked = true };
        internal string Email { get { return email.Text.Trim(); } }
        internal string Password { get { return password.Text; } }
        internal bool ImportLocal { get { return import.Checked; } }
        internal CloudLoginWindow(CloudApi api, bool signedIn)
        {
            Text = "Pokechi 계정 · 동기화"; ClientSize = new Size(420, 304); FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; StartPosition = FormStartPosition.CenterParent;
            var info = new Label { Text = "다른 PC에서도 같은 이메일 계정으로 로그인하세요.\n발견·이로치·성장 진행이 연결됩니다.", Bounds = new Rectangle(18, 15, 384, 42) };
            Controls.Add(info);
            Controls.Add(new Label { Text = "이메일", Bounds = new Rectangle(18, 70, 70, 24) });
            email.Bounds = new Rectangle(92, 67, 306, 26); Controls.Add(email);
            Controls.Add(new Label { Text = "비밀번호", Bounds = new Rectangle(18, 106, 70, 24) });
            password.Bounds = new Rectangle(92, 103, 306, 26); Controls.Add(password);
            import.Location = new Point(18, 148); Controls.Add(import);
            var login = new Button { Text = "로그인", Bounds = new Rectangle(306, 248, 92, 32), DialogResult = DialogResult.OK };
            Controls.Add(login); AcceptButton = login;
            var signup = new Button { Text = "회원가입", Bounds = new Rectangle(208, 248, 92, 32) };
            var google = new Button { Text = "Google로 로그인", Bounds = new Rectangle(18, 182, 380, 36) };
            var logout = new Button { Text = "로그아웃", Bounds = new Rectangle(18, 248, 92, 32), DialogResult = DialogResult.No };
            google.Click += async delegate {
                google.Enabled = login.Enabled = signup.Enabled = logout.Enabled = false;
                google.Text = "브라우저에서 로그인을 완료해 주세요";
                try
                {
                    var session = await CloudOAuth.SignIn(api, url => System.Diagnostics.Process.Start(
                        new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }), loginLifetime.Token);
                    if (IsDisposed || loginLifetime.IsCancellationRequested) return;
                    OAuthSession = session; DialogResult = DialogResult.OK; Close();
                }
                catch (OperationCanceledException)
                {
                    if (!IsDisposed) MessageBox.Show(this, "Google 로그인이 취소됐거나 대기 시간이 지났습니다. 다시 시도해 주세요.", "Pokechi 로그인");
                }
                catch (Exception)
                {
                    if (!IsDisposed) MessageBox.Show(this, "Google 로그인에 실패했습니다. 브라우저의 안내와 네트워크 연결을 확인해 주세요.", "Pokechi 로그인");
                }
                finally
                {
                    if (!IsDisposed) { google.Enabled = login.Enabled = signup.Enabled = logout.Enabled = true; google.Text = "Google로 로그인"; }
                }
            };
            Controls.Add(google);
            var privacy = new LinkLabel { Text = "개인정보 · 이용 안내", AutoSize = true, Location = new Point(18, 224) };
            privacy.LinkClicked += delegate {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://korearororo.github.io/pokechi-info/") { UseShellExecute = true }); }
                catch (Exception) { MessageBox.Show(this, "브라우저에서 korearororo.github.io/pokechi-info 주소를 열어 주세요.", "Pokechi 안내"); }
            };
            Controls.Add(privacy);
            signup.Click += async delegate {
                signup.Enabled = login.Enabled = google.Enabled = logout.Enabled = false;
                try { await api.SignUp(Email, Password, loginLifetime.Token); if (!IsDisposed) MessageBox.Show(this, "메일함의 인증 링크를 확인한 후 로그인해 주세요.", "Pokechi 회원가입"); }
                catch (Exception ex) { if (!IsDisposed) MessageBox.Show(this, ex is CloudRequestException ? ex.Message : "가입 요청에 실패했습니다. 이메일·비밀번호·연결 상태를 확인해 주세요."); }
                finally { if (!IsDisposed) signup.Enabled = login.Enabled = google.Enabled = logout.Enabled = true; }
            };
            Controls.Add(signup);
            if (signedIn) Controls.Add(logout);
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) { loginLifetime.Cancel(); password.Clear(); }
            base.Dispose(disposing);
        }
    }
}
