using System;
using System.Diagnostics;
using System.Globalization;

namespace CWAccess
{
    /// <summary>
    /// Debug command "perf [seconds]": how long the mod's work takes each frame and how often the garbage collector
    /// runs meanwhile, written to the log.
    /// </summary>
    internal static class Perf
    {
        private static bool on;
        private static float until;
        private static int frames;
        private static long ticks;
        private static long maxTicks;
        private static int collections;
        private static long memory;

        public static bool Measuring => on;

        /// <summary>Measures from now for this many seconds of the game's clock, then writes the result to the log.</summary>
        public static void Start(float now, float seconds)
        {
            on = true;
            until = now + seconds;
            frames = 0;
            ticks = 0;
            maxTicks = 0;
            collections = GC.CollectionCount(0);
            memory = GC.GetTotalMemory(false);
            Log.Info("perf: measuring for " + seconds.ToString(CultureInfo.InvariantCulture) + " s");
        }

        public static long Now()
        {
            return Stopwatch.GetTimestamp();
        }

        /// <summary>One frame of the mod took (Now() - started). The first frame at or after the end writes the result.</summary>
        public static void Frame(long started, float now)
        {
            // After the result is written, frames are no longer counted (a stray call would write a second result).
            if (!on) return;
            long t = Stopwatch.GetTimestamp() - started;
            frames++;
            ticks += t;
            if (t > maxTicks) maxTicks = t;
            if (now < until) return;
            on = false;
            double us = 1000000.0 / Stopwatch.Frequency;
            Log.Info(string.Format(CultureInfo.InvariantCulture,
                "perf: {0} frames, mod work per frame {1:0.0} us on average, {2:0} us at most, {3} garbage collections, heap {4:+0;-0} KB",
                frames, frames > 0 ? ticks * us / frames : 0, maxTicks * us, GC.CollectionCount(0) - collections, (GC.GetTotalMemory(false) - memory) / 1024));
        }

        /// <summary>Tests: not measuring.</summary>
        internal static void ResetForTests()
        {
            on = false;
            until = 0f;
            frames = 0;
            ticks = 0;
            maxTicks = 0;
            collections = 0;
            memory = 0;
        }
    }
}
