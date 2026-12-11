using System;
using System.Collections.Generic;
using System.Reflection;
using AurochDigital;
using HarmonyLib;

namespace CWAccess.Patches
{
    /// <summary>
    /// Developer testing ("sandbox on" in the command file): the game's own writes to the player's Steam account are
    /// kept back - achievements, statistics, leaderboard scores and the files in Steam Cloud (the save slots, and
    /// meta.dat with the best scores) - so that test games leave the player's records as they were. A game that ends
    /// still shows its end screen and score; none of it reaches Steam. Off whenever the game starts. The debug commands
    /// that change saves or achievements on purpose still write: deletesave and bestscore through Allow, restoresaves
    /// and clearachievement straight through Steam.
    /// </summary>
    internal static class TestSandbox
    {
        /// <summary>The sandbox is on (the debug command "sandbox on").</summary>
        internal static bool On;

        /// <summary>The writes kept back since the sandbox was last turned on.</summary>
        internal static int Kept;

        /// <summary>Debug commands writing on purpose at the moment (Allow).</summary>
        private static int allowed;

        /// <summary>The game's writes are kept back now: the sandbox is on and no debug command is writing on purpose.</summary>
        internal static bool Holds => On && allowed == 0;

        /// <summary>Until the result is disposed, the game's methods write even with the sandbox on.</summary>
        internal static IDisposable Allow()
        {
            allowed++;
            return new Allowance();
        }

        /// <summary>Asked by SandboxPatch before each write: false keeps it back, and the log says what it was.</summary>
        internal static bool Lets(string what)
        {
            if (!Holds) return true;
            Kept++;
            Log.Info("sandbox: kept from Steam: " + what);
            return false;
        }

        /// <summary>Tests: off, nothing kept, no command writing.</summary>
        internal static void ResetForTests()
        {
            On = false;
            Kept = 0;
            allowed = 0;
        }

        private sealed class Allowance : IDisposable
        {
            private bool done;

            public void Dispose()
            {
                if (done) return;
                done = true;
                allowed--;
            }
        }
    }

    /// <summary>
    /// Keeps the game's writes to Steam back while TestSandbox holds them. These are every method through which the
    /// game writes to Steam: achievements and statistics (StatsAndAchievementsSteam), leaderboards (CScoresSteam) and
    /// Steam Cloud (CSavesSteam). Saving is kept back as a whole too, so a test save does not even change which slot
    /// the game takes for the latest save. The game calls each of the Steam methods on an object through a virtual
    /// method, so none of them is copied into its callers, where a patch would miss it.
    /// </summary>
    [HarmonyPatch]
    internal static class SandboxPatch
    {
        /// <summary>The methods kept back: the class and the name of each.</summary>
        internal static readonly KeyValuePair<Type, string>[] Writers =
        {
            new KeyValuePair<Type, string>(typeof(StatsAndAchievementsSteam), nameof(StatsAndAchievementsSteam.SetAchievement)),
            new KeyValuePair<Type, string>(typeof(StatsAndAchievementsSteam), nameof(StatsAndAchievementsSteam.IncrementAchievementStat)),
            new KeyValuePair<Type, string>(typeof(StatsAndAchievementsSteam), nameof(StatsAndAchievementsSteam.SetIntStat)),
            new KeyValuePair<Type, string>(typeof(StatsAndAchievementsSteam), nameof(StatsAndAchievementsSteam.SetFloatStat)),
            new KeyValuePair<Type, string>(typeof(StatsAndAchievementsSteam), nameof(StatsAndAchievementsSteam.StoreStats)),
            new KeyValuePair<Type, string>(typeof(StatsAndAchievementsSteam), nameof(StatsAndAchievementsSteam.ResetStats)),
            new KeyValuePair<Type, string>(typeof(CScoresSteam), nameof(CScoresSteam.AddScore)),
            new KeyValuePair<Type, string>(typeof(CSavesSteam), nameof(CSavesSteam.SaveData)),
            new KeyValuePair<Type, string>(typeof(CSavesSteam), nameof(CSavesSteam.DeleteData)),
            new KeyValuePair<Type, string>(typeof(CGameManager), nameof(CGameManager.SaveGame)),
        };

        /// <summary>Harmony: the methods to patch. One the game does not have is left out (Uncovered names it).</summary>
        internal static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (KeyValuePair<Type, string> w in Writers)
            {
                MethodBase m = Find(w);
                if (m != null) yield return m;
            }
        }

        /// <summary>The method of a writer; null when the game has none of that name.</summary>
        internal static MethodBase Find(KeyValuePair<Type, string> writer)
        {
            // Plain reflection, as AccessTools needs the old Cecil the game folder ships, which the tests do not load.
            return writer.Key.GetMethod(writer.Value, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly);
        }

        /// <summary>Whether this patch is on a method. Harmony keeps that record only in the game: tests replace it.</summary>
        internal static Func<MethodBase, bool> IsPatched = HasPrefix;

        /// <summary>Tests: Harmony's record again.</summary>
        internal static void ResetForTests()
        {
            IsPatched = HasPrefix;
        }

        /// <summary>
        /// The writers this patch is not on (a method the game does not have, or a patch that failed): "sandbox on" is
        /// refused while there is any, as the game could still write to Steam through it.
        /// </summary>
        internal static List<string> Uncovered()
        {
            var missing = new List<string>();
            foreach (KeyValuePair<Type, string> w in Writers)
            {
                MethodBase m = Find(w);
                if (m == null || !IsPatched(m)) missing.Add(w.Key.Name + "." + w.Value);
            }
            return missing;
        }

        private static bool HasPrefix(MethodBase method)
        {
            HarmonyLib.Patches info = Harmony.GetPatchInfo(method);
            if (info == null) return false;
            foreach (Patch p in info.Prefixes)
            {
                if (p.PatchMethod != null && p.PatchMethod.DeclaringType == typeof(SandboxPatch)) return true;
            }
            return false;
        }

        /// <summary>
        /// Runs after the mod's own prefixes on the same methods (the achievement and saving announcements), so they
        /// still note what they need; they then see that nothing changed and say nothing.
        /// </summary>
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(MethodBase __originalMethod, object[] __args)
        {
            // Normal play: the game goes on at once.
            if (!TestSandbox.Holds) return true;
            string what;
            try
            {
                what = Describe(__originalMethod, __args);
            }
            catch (Exception)
            {
                what = __originalMethod != null ? __originalMethod.Name : "?";
            }
            return TestSandbox.Lets(what);
        }

        /// <summary>"CSavesSteam.SaveData(meta.dat, LatestSave:0,...)": the method and its arguments, each one short.</summary>
        internal static string Describe(MethodBase method, object[] args)
        {
            string name = method == null ? "?" : (method.DeclaringType != null ? method.DeclaringType.Name + "." : string.Empty) + method.Name;
            if (args == null || args.Length == 0) return name + "()";
            var parts = new string[args.Length];
            for (int i = 0; i < args.Length; i++) parts[i] = Short(args[i]);
            return name + "(" + string.Join(", ", parts) + ")";
        }

        private static string Short(object arg)
        {
            if (arg == null) return "null";
            var score = arg as IScores.Score;
            string text = score != null ? score.leaderboard + ": " + score.score : Convert.ToString(arg, System.Globalization.CultureInfo.InvariantCulture);
            return text.Length > 60 ? text.Substring(0, 57) + "..." : text;
        }
    }
}
