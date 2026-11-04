using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace PokechiDesktop
{
    internal static class CloudAccountTests
    {
        const string A = "11111111-2222-3333-4444-555555555555";
        const string B = "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee";
        sealed class Backend : HttpMessageHandler
        {
            internal bool Offline;
            internal bool LegacyOnly;
            internal int DeleteStatus = 200;
            internal bool WrongDeleteIdentity;
            internal TaskCompletionSource<bool> Entered, Release;
            internal int Refreshes;
            internal int V2Calls, V2FullResponses;
            readonly JavaScriptSerializer json = new JavaScriptSerializer();
            readonly Dictionary<string, object> states = new Dictionary<string, object>();
            readonly Dictionary<string, long> revisions = new Dictionary<string, long>();
            readonly Dictionary<string, string[]> rewards = new Dictionary<string, string[]>();
            readonly HashSet<string> revealed = new HashSet<string>();
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            {
                if (Offline) throw new HttpRequestException("Simulated offline");
                if (LegacyOnly && request.RequestUri.AbsolutePath.EndsWith("pokechi_sync_v2"))
                    return new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent(
                        "{\"code\":\"PGRST202\",\"message\":\"Function not found\"}") };
                var body = json.Deserialize<Dictionary<string, object>>(await request.Content.ReadAsStringAsync());
                object result;
                if (request.RequestUri.AbsolutePath == "/auth/v1/token")
                {
                    bool refresh = request.RequestUri.Query.Contains("refresh_token");
                    string id = refresh ? (string)body["refresh_token"] : ((string)body["email"] == "b@example.invalid" ? B : A);
                    if (refresh) Refreshes++;
                    result = new { user = new { id = id }, access_token = id, refresh_token = id, expires_in = 3600 };
                }
                else if (request.RequestUri.AbsolutePath == "/functions/v1/pokechi-delete-account")
                {
                    Check((string)body["confirmation"] == "delete-my-account", "Missing delete confirmation");
                    return new HttpResponseMessage((HttpStatusCode)DeleteStatus) { Content = new StringContent(
                        json.Serialize(DeleteStatus == 200 ? (object)new { deleted = true, userId = WrongDeleteIdentity ? B : request.Headers.Authorization.Parameter } :
                        new { code = "deletion_unavailable", message = "unavailable" })) };
                }
                else if (request.RequestUri.AbsolutePath == "/rest/v1/rpc/pokechi_claim_reward")
                {
                    string owner = request.Headers.Authorization.Parameter;
                    string[] keys;
                    if (!rewards.TryGetValue(owner, out keys))
                        rewards[owner] = keys = ((System.Collections.IList)body["p_keys"]).Cast<object>().Select(value => (string)value).ToArray();
                    result = new { keys = keys, revealed = revealed.Contains(owner) };
                }
                else if (request.RequestUri.AbsolutePath == "/rest/v1/rpc/pokechi_finish_reward")
                {
                    string owner = request.Headers.Authorization.Parameter;
                    if (!rewards.ContainsKey(owner)) throw new Exception("Unclaimed reward finished");
                    revealed.Add(owner);
                    result = new { revealed = true };
                }
                else
                {
                    if (Entered != null) { Entered.TrySetResult(true); await Release.Task; Entered = null; }
                    string key = request.Headers.Authorization.Parameter + ":" + body["p_mode"];
                    long revision; revisions.TryGetValue(key, out revision);
                    object snapshot;
                    if (!states.TryGetValue(key, out snapshot)) snapshot = new Dictionary<string, object>();
                    bool accepted = revision == Convert.ToInt64(body["p_expected_revision"]);
                    if (request.RequestUri.AbsolutePath.EndsWith("pokechi_sync_v2"))
                    {
                        V2Calls++;
                        if (!accepted) { V2FullResponses++; result = new { accepted = false, revision = revision, snapshot = snapshot }; }
                        else
                        {
                            object proposed = body["p_snapshot"];
                            if (proposed != null && json.Serialize(proposed) != json.Serialize(snapshot))
                            { states[key] = proposed; revisions[key] = ++revision; }
                            result = new { accepted = true, revision = revision };
                        }
                    }
                    else
                    {
                        if (accepted) { states[key] = body["p_snapshot"]; revisions[key] = ++revision; }
                        result = new { accepted = accepted, revision = revision, snapshot = accepted ? states[key] : snapshot };
                    }
                }
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json.Serialize(result)) };
            }
        }
        static void Check(bool value, string message) { if (!value) throw new Exception(message); }
        static CloudProgress Progress(string key) { var p = new CloudProgress(); p.Discovered.Add(key); return p; }
        static async Task Run(string root)
        {
            string folder = Path.Combine(root, "diagnostics", "cloud-account-" + Guid.NewGuid().ToString("N"));
            const string url = "https://example.supabase.co";
            var server = new Backend();
            var catalog = new PokemonCatalog(root);
            using (var api = new CloudApi(url, "test-public-key", server))
            {
                var store1 = new CloudLocalStore(Path.Combine(folder, "pc1"), url);
                var pc1 = new CloudAccount(api, store1, catalog, "normal");
                var pc2 = new CloudAccount(api, new CloudLocalStore(Path.Combine(folder, "pc2"), url), catalog, "normal");
                Check(await pc1.SignIn("a@example.invalid", "fake", CancellationToken.None) == A, "Wrong login identity");
                await pc2.SignIn("a@example.invalid", "fake", CancellationToken.None);
                var firstReward = await pc1.ClaimReward(A, new[] { "bulbasaur", "charmander", "squirtle" }, CancellationToken.None);
                var sameReward = await pc2.ClaimReward(A, new[] { "snivy", "tepig", "oshawott" }, CancellationToken.None);
                Check(!firstReward.Revealed && !sameReward.Revealed &&
                    sameReward.Keys[0] == "bulbasaur" && sameReward.Keys[2] == "squirtle",
                    "Two devices must receive the same account-scoped reward selection");
                await pc1.FinishReward(A, CancellationToken.None);
                Check((await pc2.ClaimReward(A, new[] { "snivy", "tepig", "oshawott" }, CancellationToken.None)).Revealed,
                    "Reinstall/second device must not reopen a completed reward");
                pc1.Remember(A, Progress("snivy"));
                server.Offline = true;
                try { await pc1.Synchronize(A, CancellationToken.None); throw new Exception("Offline not detected"); }
                catch (HttpRequestException) { }
                var restart = new CloudAccount(api, store1, catalog, "normal");
                Check(await restart.Restore(CancellationToken.None), "Offline restore failed");
                Check(restart.Snapshot(A).Discovered.Contains("snivy"), "Offline edit lost");
                server.Offline = false;
                await restart.Synchronize(A, CancellationToken.None);
                Check(server.Refreshes == 1, "Restored session not refreshed");
                int callsBeforeIdle = server.V2Calls, fullBeforeIdle = server.V2FullResponses;
                await restart.Synchronize(A, CancellationToken.None);
                Check(server.V2Calls == callsBeforeIdle + 1 && server.V2FullResponses == fullBeforeIdle,
                    "Unchanged account downloaded a full snapshot or made multiple RPC calls");
                server.LegacyOnly = true;
                var oldServerClient = new CloudAccount(api,
                    new CloudLocalStore(Path.Combine(folder, "old-server-client"), url), catalog, "normal");
                await oldServerClient.SignIn("a@example.invalid", "fake", CancellationToken.None);
                Check((await oldServerClient.Synchronize(A, CancellationToken.None)).Discovered.Contains("snivy"),
                    "Missing V2 function did not fall back to the old RPC");
                server.LegacyOnly = false;
                pc2.Remember(A, Progress("tepig"));
                var combined = await pc2.Synchronize(A, CancellationToken.None);
                Check(combined.Discovered.SetEquals(new[] { "snivy", "tepig" }), "Two-client merge failed");
                server.Entered = new TaskCompletionSource<bool>(); server.Release = new TaskCompletionSource<bool>();
                var inFlight = restart.Synchronize(A, CancellationToken.None);
                await server.Entered.Task;
                restart.Remember(A, Progress("servine"));
                server.Release.SetResult(true);
                var after = await inFlight;
                Check(after.Discovered.SetEquals(new[] { "snivy", "tepig", "servine" }), "Edit during upload lost");
                await restart.Synchronize(A, CancellationToken.None);
                Check((await pc2.Synchronize(A, CancellationToken.None)).Discovered.Contains("servine"), "Pending edit not sent next time");
                await restart.SignIn("b@example.invalid", "fake", CancellationToken.None);
                Check(restart.Snapshot(B).Discovered.Count == 0, "Previous account leaked into new login");
                var otherReward = await restart.ClaimReward(B, new[] { "snivy", "tepig", "oshawott" }, CancellationToken.None);
                Check(!otherReward.Revealed && otherReward.Keys[0] == "snivy",
                    "A different account on the same PC must get its own first-link reward");
                try { restart.Remember(A, Progress("oshawott")); throw new Exception("Stale account callback accepted"); }
                catch (InvalidOperationException) { }
                await restart.SignOut(CancellationToken.None);
                Check(restart.UserId == null && store1.LoadSession() == null, "Logout retained session");
                Check(store1.LoadProgress(A, "normal", catalog).Discovered.Contains("servine"), "Logout removed account progress");
                await restart.AcceptOAuthSession(pc2.LiveSession(), CancellationToken.None);
                Check(restart.UserId == A && restart.Snapshot(A).Discovered.Contains("servine"), "OAuth did not restore matching account cache");
                var oauthRestart = new CloudAccount(api, store1, catalog, "normal");
                Check(await oauthRestart.Restore(CancellationToken.None) && oauthRestart.UserId == A, "OAuth session did not persist");
                try { await restart.AcceptOAuthSession(new CloudSession(), CancellationToken.None); throw new Exception("Invalid OAuth session accepted"); }
                catch (ArgumentException) { }
                Check(restart.UserId == A, "Invalid OAuth changed active account");
                store1.SaveProgress(B, "normal", Progress("oshawott"));
                server.DeleteStatus = 503;
                try { await restart.DeleteAccount(A, CancellationToken.None); throw new Exception("Failed deletion accepted"); }
                catch (CloudRequestException) { }
                Check(restart.UserId == A && store1.LoadSession() != null && restart.Snapshot(A).Discovered.Contains("servine"), "Failed deletion lost local data");
                server.DeleteStatus = 200; server.WrongDeleteIdentity = true;
                bool rejected = false;
                try { await restart.DeleteAccount(A, CancellationToken.None); } catch (Exception) { rejected = true; }
                Check(rejected && restart.UserId == A && store1.LoadSession() != null, "Unverified deletion cleared account");
                server.WrongDeleteIdentity = false;
                Check(await restart.DeleteAccount(A, CancellationToken.None), "Verified deletion cleanup failed");
                Check(restart.UserId == null && store1.LoadSession() == null && store1.LoadProgress(A, "normal", catalog) == null, "Deleted account cache retained");
                Check(store1.LoadProgress(B, "normal", catalog).Discovered.Contains("oshawott"), "Deletion removed another account");
            }
        }
        static int Main(string[] args)
        {
            try { Run(args[0]).GetAwaiter().GetResult(); Console.WriteLine("PASS: two simulated clients, offline restart/refresh, conflict merge, edits during upload, account switch and logout isolation. Live service not tested."); return 0; }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }
    }
}
