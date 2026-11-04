using System;

namespace PokechiDesktop
{
    internal static class CloudSyncTimingTests
    {
        static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
        static int Main()
        {
            try
            {
                DateTime start = new DateTime(2026, 11, 4, 0, 0, 0, DateTimeKind.Utc);
                DateTime debounce = DateTime.MinValue, deadline = DateTime.MinValue;
                CloudSyncTiming.Queue(ref debounce, ref deadline, start, false);
                Check(CloudSyncTiming.Deferred(debounce, deadline, start.AddSeconds(19)), "Typing sent too early");
                CloudSyncTiming.Queue(ref debounce, ref deadline, start.AddSeconds(15), false);
                Check(deadline == start.AddMinutes(5) &&
                    CloudSyncTiming.Deferred(debounce, deadline, start.AddSeconds(30)) &&
                    !CloudSyncTiming.Deferred(debounce, deadline, start.AddSeconds(35)), "Quiet period or maximum delay changed");
                CloudSyncTiming.Queue(ref debounce, ref deadline, start.AddMinutes(4).AddSeconds(59), false);
                Check(!CloudSyncTiming.Deferred(debounce, deadline, start.AddMinutes(5)), "Continuous typing never sends");
                CloudSyncTiming.Queue(ref debounce, ref deadline, start.AddMinutes(5), true);
                Check(!CloudSyncTiming.Deferred(debounce, deadline, start.AddMinutes(5)), "Discovery was delayed");
                Check(CloudSyncTiming.IdlePoll == TimeSpan.FromMinutes(10) &&
                    CloudSyncTiming.RetryDelay(1, 402) == TimeSpan.FromMinutes(10) &&
                    CloudSyncTiming.RetryDelay(1, 0) == TimeSpan.FromSeconds(10) &&
                    CloudSyncTiming.RetryDelay(6, 0) == TimeSpan.FromMinutes(5), "Polling or backoff interval changed");
                Console.WriteLine("PASS: quiet-period batching, bounded continuous typing, immediate discovery, idle polling and quota backoff.");
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }
    }
}
