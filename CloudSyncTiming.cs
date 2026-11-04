using System;

namespace PokechiDesktop
{
    internal static class CloudSyncTiming
    {
        internal static readonly TimeSpan IdlePoll = TimeSpan.FromMinutes(10);
        internal static readonly TimeSpan QuietPeriod = TimeSpan.FromSeconds(20);
        internal static readonly TimeSpan MaximumPending = TimeSpan.FromMinutes(5);

        internal static void Queue(ref DateTime debounceUntil, ref DateTime hardDeadline,
            DateTime now, bool urgent)
        {
            debounceUntil = urgent ? now : now.Add(QuietPeriod);
            if (hardDeadline == DateTime.MinValue && !urgent) hardDeadline = now.Add(MaximumPending);
        }

        internal static bool Deferred(DateTime debounceUntil, DateTime hardDeadline, DateTime now)
        {
            return now < debounceUntil && now < hardDeadline;
        }

        internal static TimeSpan RetryDelay(int failures, int status)
        {
            if (status == 402) return IdlePoll;
            return TimeSpan.FromSeconds(Math.Min(300, 10 * (1 << Math.Min(Math.Max(failures - 1, 0), 5))));
        }
    }
}
