using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace PokechiDesktop
{
    internal static class CloudRuntimeTests
    {
        const string User = "11111111-2222-3333-4444-555555555555";
        const string Other = "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee";
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        static void Set(object target, string field, object value) { target.GetType().GetField(field, Private).SetValue(target, value); }
        static T Get<T>(object target, string field) { return (T)target.GetType().GetField(field, Private).GetValue(target); }
        static object Call(object target, string method, params object[] args) { return target.GetType().GetMethod(method, Private).Invoke(target, args); }
        static void Check(bool value, string message) { if (!value) throw new Exception(message); }
        sealed class FakeServer : HttpMessageHandler
        {
            internal int Requests;
            internal bool Offline;
            readonly Dictionary<string, object> snapshots = new Dictionary<string, object>();
            readonly Dictionary<string, long> revisions = new Dictionary<string, long>();
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            {
                Requests++;
                if (Offline) throw new HttpRequestException("Offline simulation");
                var json = new JavaScriptSerializer();
                var body = json.Deserialize<Dictionary<string, object>>(await request.Content.ReadAsStringAsync());
                object response;
                if (request.RequestUri.AbsolutePath.Contains("/auth/"))
                {
                    string id = (string)body["email"] == "other@example.invalid" ? Other : User;
                    response = new { user = new { id = id }, access_token = id, refresh_token = id, expires_in = 3600 };
                }
                else
                {
                    string key = request.Headers.Authorization.Parameter + ":" + body["p_mode"];
                    long revision; revisions.TryGetValue(key, out revision);
                    object snapshot;
                    if (!snapshots.TryGetValue(key, out snapshot)) snapshot = new Dictionary<string, object>();
                    bool accepted = revision == Convert.ToInt64(body["p_expected_revision"]);
                    if (!accepted) response = new { accepted = false, revision = revision, snapshot = snapshot };
                    else if (request.RequestUri.AbsolutePath.EndsWith("pokechi_sync_v2"))
                    {
                        object proposed = body["p_snapshot"];
                        if (proposed != null) { snapshots[key] = proposed; revisions[key] = ++revision; }
                        response = new { accepted = true, revision = revision };
                    }
                    else
                    {
                        snapshots[key] = body["p_snapshot"]; revisions[key] = ++revision;
                        response = new { accepted = true, revision = revision, snapshot = snapshots[key] };
                    }
                }
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json.Serialize(response)) };
            }
        }
        static void Wait(Task task)
        {
            DateTime timeout = DateTime.UtcNow.AddSeconds(15);
            while (!task.IsCompleted && DateTime.UtcNow < timeout) { Application.DoEvents(); Thread.Sleep(5); }
            if (!task.IsCompleted) throw new Exception("Runtime test timed out");
            task.GetAwaiter().GetResult();
        }
        [STAThread] static int Main(string[] args)
        {
            try
            {
                Application.EnableVisualStyles();
                string folder = Path.Combine(args[0], "diagnostics", "cloud-runtime-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(folder);
                string guestPath = Path.Combine(folder, "state.txt");
                var catalog = new PokemonCatalog(args[0]);
                string path = catalog.PickPath("snivy", null).Id;
                var guest = new PetState { ActivePath = path, ActiveKey = "snivy", Stage = 1, Xp = 25 };
                guest.DiscoveredKeys.Add("snivy"); guest.Save(guestPath);
                string original = File.ReadAllText(guestPath);
                var server = new FakeServer();
                using (var api = new CloudApi("https://example.supabase.co", "test-public-key", server))
                using (var window = new PetWindow(args[0], guestPath, false))
                {
                    var store = new CloudLocalStore(folder, "https://example.supabase.co");
                    var account = new CloudAccount(api, store, catalog, "normal");
                    Wait(account.SignIn("test@example.invalid", "fake", CancellationToken.None));
                    var progress = new CloudProgress(); progress.Discovered.Add("snivy"); progress.Discovered.Add("servine"); progress.Shiny.Add("snivy");
                    progress.Put(CloudProgress.ProgressId(path, "snivy", true, false), 70);
                    progress.Put(CloudProgress.ProgressId(path, "servine", false, false), 140);
                    account.Remember(User, progress);
                    Set(window, "cloudAccount", account); Set(window, "cloudStore", store); Set(window, "cloudMode", "normal");
                    Set(window, "guestStatePath", guestPath); Set(window, "cloudMenu", new ToolStripMenuItem());
                    // Suppress external WSS: transport is verified separately.
                    Set(window, "realtimeTask", new TaskCompletionSource<bool>().Task); Set(window, "realtimeToken", User);
                    Call(window, "ActivateCloudAccount", User);
                    Check(Get<string>(window, "statePath") != guestPath, "Account reused guest save path");
                    Call(window, "SelectPokemonFromPokedex", "snivy", true);
                    var state = Get<PetState>(window, "state");
                    Check(state.ActiveShiny && state.Xp == 70, "UI selection lost shiny XP");
                    state.Xp = 95;
                    Call(window, "SelectPokemonFromPokedex", "servine", false);
                    Check(state.Xp == 140 && !state.ActiveShiny, "UI selection mixed colors");
                    Check(account.Snapshot(User).Experience[CloudProgress.ProgressId(path, "snivy", true, false)] == 95, "Selection lost typing before save timer");
                    Set(window, "cloudDebounceUntil", DateTime.MinValue);
                    Wait((Task)Call(window, "SyncCloud"));
                    Check(File.ReadAllText(guestPath) == original, "Account sync overwrote original guest state");
                    server.Offline = true; Set(window, "cloudRequested", true);
                    Wait((Task)Call(window, "SyncCloud"));
                    int requests = server.Requests;
                    Set(window, "cloudRequested", true); Wait((Task)Call(window, "SyncCloud"));
                    Check(server.Requests == requests, "Local activity bypassed offline backoff");
                    server.Offline = false;
                    var other = new CloudAccount(api, store, catalog, "normal");
                    Wait(other.SignIn("other@example.invalid", "fake", CancellationToken.None));
                    Call(window, "PersistDisplayedState"); Set(window, "cloudAccount", other);
                    Call(window, "ActivateCloudAccount", Other);
                    Check(Get<PetState>(window, "state").DiscoveredKeys.Count == 0, "Previous account discoveries leaked");
                    Check(store.LoadProgress(User, "normal", catalog).Shiny.Contains("snivy"), "Previous account progress erased");
                    using (var dialog = new CloudLoginWindow(api, true))
                    {
                        dialog.Show(); Application.DoEvents();
                        Check(dialog.Controls.OfType<TextBox>().Any(x => x.UseSystemPasswordChar), "Password field unmasked");
                        Check(dialog.ImportLocal, "Local import should be checked by default");
                        using (var screenshot = new Bitmap(dialog.Width, dialog.Height)) { dialog.DrawToBitmap(screenshot, new Rectangle(Point.Empty, screenshot.Size)); screenshot.Save(Path.Combine(folder, "login.png")); }
                        dialog.Close();
                    }
                    window.Close();
                }
                Console.WriteLine("PASS: actual PetWindow cloud hooks, account save isolation, dex color/XP selection, pre-selection typing preservation, offline backoff, account switching, login form rendering. Mock HTTP only; WSS suppressed.");
                Console.WriteLine("UI capture: " + Path.Combine(folder, "login.png"));
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }
    }
}
