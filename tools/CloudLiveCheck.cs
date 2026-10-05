using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace PokechiDesktop
{
    internal sealed class CloudLiveCheck : Form
    {
        readonly string root, folder;
        readonly TextBox status = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical };
        readonly Button start = new Button { Text = "포켓치 계정 로그인 · 검증 시작" };
        readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        internal CloudLiveCheck(string root)
        {
            this.root = root;
            folder = Path.Combine(root, "diagnostics", "cloud-live-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            Text = "Pokechi 실제 서버 동기화 검사"; ClientSize = new Size(630, 370);
            StartPosition = FormStartPosition.CenterScreen;
            Controls.Add(new Label { Text = "Supabase 관리 계정과 별개인 포켓치 앱 계정으로 로그인합니다.\n처음이면 회원가입 후 인증 메일을 확인해 주세요.\n빈 5세대 테스트 저장에 검사 기록을 추가합니다. 일반 모드·기존 PC 저장은 바꾸지 않습니다.", Bounds = new Rectangle(15, 15, 600, 65) });
            start.Bounds = new Rectangle(15, 87, 300, 32); Controls.Add(start);
            status.Bounds = new Rectangle(15, 132, 600, 220); Controls.Add(status);
            start.Click += async delegate {
                start.Enabled = false;
                try { await RunCheck(); }
                catch (OperationCanceledException) { Log("검사가 취소됐습니다."); }
                catch (Exception ex)
                {
                    var request = ex as CloudRequestException;
                    Log("미완료: " + (request == null ? ex.GetType().Name : request.Message));
                    if (request != null && request.StatusCode == 400) Log("이메일 인증과 로그인 정보를 확인해 주세요.");
                }
                finally { if (!IsDisposed) start.Enabled = true; }
            };
            Shown += delegate { start.PerformClick(); };
        }
        void Log(string message)
        {
            if (!IsDisposed) status.AppendText(message + Environment.NewLine);
            File.AppendAllText(Path.Combine(folder, "result.txt"), message + Environment.NewLine);
        }
        static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
        async Task EventOrFailure(Task signal, Task listener)
        {
            var completed = await Task.WhenAny(signal, listener, Task.Delay(30000, lifetime.Token));
            if (completed == listener) await listener;
            if (completed != signal) throw new TimeoutException("Realtime event did not arrive");
            await signal;
        }
        async Task RunCheck()
        {
            var config = CloudApi.ReadConfiguration(Path.Combine(root, "pokechi-cloud.json"));
            var catalog = new PokemonCatalog(root);
            using (var api = new CloudApi(config["url"], config["publicKey"]))
            using (var login = new CloudLoginWindow(api, false))
            using (var stop = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token))
            {
                foreach (Control control in login.Controls) if (control is CheckBox) control.Visible = false;
                if (login.ShowDialog(this) != DialogResult.OK) return;
                const string mode = "gen5-test";
                var storeA = new CloudLocalStore(Path.Combine(folder, "client-a"), config["url"]);
                var storeB = new CloudLocalStore(Path.Combine(folder, "client-b"), config["url"]);
                var a = new CloudAccount(api, storeA, catalog, mode);
                var b = new CloudAccount(api, storeB, catalog, mode);
                string user;
                string secondUser;
                if (login.OAuthSession != null)
                {
                    user = await a.AcceptOAuthSession(login.OAuthSession, stop.Token);
                    var second = await CloudOAuth.SignIn(api, url => System.Diagnostics.Process.Start(
                        new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }), stop.Token);
                    secondUser = await b.AcceptOAuthSession(second, stop.Token);
                }
                else
                {
                    user = await a.SignIn(login.Email, login.Password, stop.Token);
                    secondUser = await b.SignIn(login.Email, login.Password, stop.Token);
                }
                Check(secondUser == user, "Account mismatch");
                Log("PASS: 실제 Auth 로그인 두 세션, 같은 계정 확인");
                string normalBefore = await api.Fetch("normal", a.LiveSession(), stop.Token);
                var initial = await a.Synchronize(user, stop.Token);
                if (initial.Discovered.Count != 0 || initial.Experience.Count != 0)
                {
                    Log("중단: 이 계정의 5세대 테스트 저장에 기존 기록이 있습니다. 기록을 보존했습니다."); return;
                }
                // Wait for the actual Postgres subscription, not only channel
                // join acknowledgement, before making the test write.
                var ready = new TaskCompletionSource<bool>();
                var changed = new TaskCompletionSource<bool>();
                Task listener = CloudRealtime.Listen(config["url"], config["publicKey"], b.LiveSession(), mode,
                    () => { if (ready.Task.IsCompleted) changed.TrySetResult(true); }, stop.Token, () => ready.TrySetResult(true));
                try
                {
                    await EventOrFailure(ready.Task, listener);
                    Log("PASS: 실제 WSS 구독 승인");
                    var first = new CloudProgress(); first.Discovered.Add("snivy");
                    string path = catalog.PickPath("snivy", null).Id;
                    string id = CloudProgress.ProgressId(path, "snivy", false, false);
                    first.Put(id, 80); a.Remember(user, first);
                    await a.Synchronize(user, stop.Token);
                    await EventOrFailure(changed.Task, listener);
                    var received = await b.Synchronize(user, stop.Token);
                    Check(received.Discovered.Contains("snivy") && received.Experience[id] == 80, "Remote progress missing");
                    Log("PASS: A 저장 → 서버 변경 알림 → B 발견/XP 복원");
                    var offline = new CloudProgress(); offline.Discovered.Add("tepig"); b.Remember(user, offline);
                    var restart = new CloudAccount(api, storeB, catalog, mode);
                    Check(await restart.Restore(stop.Token), "Offline cache restore failed");
                    Check(restart.Snapshot(user).Discovered.Contains("tepig"), "Offline progress missing");
                    await restart.Synchronize(user, stop.Token);
                    Check((await a.Synchronize(user, stop.Token)).Discovered.Contains("tepig"), "Reverse merge missing");
                    Log("PASS: 네트워크 전송 전 로컬 저장 → 세션 복원 → B 진행을 A로 병합");
                    Check(normalBefore == await api.Fetch("normal", a.LiveSession(), stop.Token), "Normal mode changed");
                    Log("PASS: 일반 모드 서버 기록 불변");
                    Log("완료: 한 PC의 독립 클라이언트 2개로 실제 서버 HTTP/WSS 통신 검증. 서로 다른 물리 PC 검증은 별도입니다.");
                }
                finally { stop.Cancel(); }
                try { await listener; } catch (OperationCanceledException) { } catch (System.Net.WebSockets.WebSocketException) { }
            }
        }
        protected override void OnFormClosing(FormClosingEventArgs e) { lifetime.Cancel(); base.OnFormClosing(e); }
        [STAThread] static void Main(string[] args)
        {
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new CloudLiveCheck(Path.GetFullPath(args[0])));
        }
    }
}
