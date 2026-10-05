using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace PokechiDesktop
{
    internal static class CloudLiveResume
    {
        static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
        static async Task WaitEvent(Task signal, Task listener, CancellationToken token)
        {
            Task completed = await Task.WhenAny(signal, listener, Task.Delay(30000, token));
            if (completed == listener) await listener;
            if (completed != signal) throw new TimeoutException("Expected realtime event did not arrive");
        }
        static async Task Run(string root, string previous, string googleSessionFolder)
        {
            var config = CloudApi.ReadConfiguration(Path.Combine(root, "pokechi-cloud.json"));
            var catalog = new PokemonCatalog(root);
            using (var api = new CloudApi(config["url"], config["publicKey"]))
            using (var stop = new CancellationTokenSource(TimeSpan.FromMinutes(2)))
            {
                var a = new CloudAccount(api, new CloudLocalStore(googleSessionFolder ?? Path.Combine(previous,"client-a"),config["url"]), catalog,"gen5-test");
                var storeB = new CloudLocalStore(Path.Combine(previous,"client-b"),config["url"]);
                var b = new CloudAccount(api,storeB,catalog,"gen5-test");
                Check(await a.Restore(stop.Token) && await b.Restore(stop.Token), "Missing prior test session");
                string user = a.UserId; Check(user == b.UserId, "Test accounts differ");
                var initial = await a.Synchronize(user, stop.Token);
                await b.Synchronize(user,stop.Token);
                Console.WriteLine("PASS: cached test sessions refreshed against live Auth");
                string normalBefore = await api.Fetch("normal",a.LiveSession(),stop.Token);
                var ready = new TaskCompletionSource<bool>();
                var changed = new TaskCompletionSource<bool>();
                Task listener = CloudRealtime.Listen(config["url"],config["publicKey"],b.LiveSession(),"gen5-test",
                    () => { if (ready.Task.IsCompleted) changed.TrySetResult(true); },stop.Token,() => ready.TrySetResult(true));
                try
                {
                    await WaitEvent(ready.Task,listener,stop.Token);
                    Console.WriteLine("PASS: actual Postgres subscription ready");
                    string path = catalog.PickPath("snivy",null).Id;
                    string id = CloudProgress.ProgressId(path,"snivy",false,false);
                    int current; initial.Experience.TryGetValue(id,out current);
                    Check(current < 990,"Test XP too high");
                    var update = new CloudProgress(); update.Discovered.Add("snivy"); update.Put(id,current+1);
                    a.Remember(user,update); await a.Synchronize(user,stop.Token);
                    await WaitEvent(changed.Task,listener,stop.Token);
                    var result = await b.Synchronize(user,stop.Token);
                    Check(result.Experience[id] == current+1,"Realtime-triggered fetch lost XP");
                    Console.WriteLine("PASS: live write -> WSS notification -> second client XP restore");
                    var offline = new CloudProgress(); offline.Discovered.Add("tepig"); b.Remember(user,offline);
                    var restarted = new CloudAccount(api,storeB,catalog,"gen5-test");
                    Check(await restarted.Restore(stop.Token) && restarted.Snapshot(user).Discovered.Contains("tepig"),"Offline restore failed");
                    await restarted.Synchronize(user,stop.Token);
                    Check((await a.Synchronize(user,stop.Token)).Discovered.Contains("tepig"),"Reverse merge failed");
                    Check(normalBefore == await api.Fetch("normal",a.LiveSession(),stop.Token),"Normal mode changed");
                    Console.WriteLine("PASS: offline cache restart, reverse sync, normal-mode unchanged");
                }
                finally { stop.Cancel(); }
                try { await listener; } catch(OperationCanceledException) { } catch(System.Net.WebSockets.WebSocketException) { }
            }
        }
        static int Main(string[] args)
        {
            try { Run(args[0],args[1],args.Length > 2 ? args[2] : null).GetAwaiter().GetResult(); return 0; }
            catch(Exception ex) { Console.Error.WriteLine(ex.GetType().Name+": "+ex.Message); return 1; }
        }
    }
}
