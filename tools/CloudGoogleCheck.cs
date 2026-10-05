using System;
using System.IO;
using System.Threading;

namespace PokechiDesktop
{
    // Read-only live login check. Session remains in an isolated DPAPI store.
    internal static class CloudGoogleCheck
    {
        static int Main(string[] args)
        {
            try
            {
                string root = Path.GetFullPath(args[0]);
                string folder = Path.Combine(root, "diagnostics", "google-login-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(folder);
                var config = CloudApi.ReadConfiguration(Path.Combine(root, "pokechi-cloud.json"));
                using (var api = new CloudApi(config["url"], config["publicKey"]))
                {
                    var session = CloudOAuth.SignIn(api, url => {
                        File.WriteAllText(Path.Combine(folder, "authorize-url.txt"), url);
                        Console.WriteLine("Authorize URL file: " + Path.Combine(folder, "authorize-url.txt"));
                    }, CancellationToken.None).GetAwaiter().GetResult();
                    var store = new CloudLocalStore(folder, config["url"]);
                    store.SaveSession(session);
                    api.Fetch("normal", session, CancellationToken.None).GetAwaiter().GetResult();
                    api.Fetch("gen5-test", session, CancellationToken.None).GetAwaiter().GetResult();
                    Console.WriteLine("PASS: Google PKCE session and authenticated reads in both modes. No progress written.");
                    Console.WriteLine("Isolated session folder: " + folder);
                }
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine("Login check failed: " + ex.GetType().Name); return 1; }
        }
    }
}
