using System;
namespace PokechiDesktop
{
    internal static class ValidateCloudConfig
    {
        static int Main(string[] args)
        {
            try { CloudApi.ReadConfiguration(args[0]); Console.WriteLine("Public cloud configuration validated."); return 0; }
            catch { Console.Error.WriteLine("Invalid cloud configuration. Only an HTTPS URL and public publishable/anon key may be packaged."); return 1; }
        }
    }
}
