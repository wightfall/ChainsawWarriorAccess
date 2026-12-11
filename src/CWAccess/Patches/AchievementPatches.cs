using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using AurochDigital;
using CWAccess.Game;
using CWAccess.Speech;
using HarmonyLib;
using Steamworks;

namespace CWAccess.Patches
{
    /// <summary>
    /// An achievement the game unlocks during play (winning, Fisto, Chain of Skulls...) is said at once with its name and
    /// description; sighted players see it in Steam's pop-up. Only achievements that were not unlocked before count.
    /// </summary>
    [HarmonyPatch(typeof(StatsAndAchievementsSteam), nameof(StatsAndAchievementsSteam.SetAchievement))]
    internal static class AchievementPatch
    {
        private static void Prefix(StatsAndAchievements __instance, string achievement, out bool __state)
        {
            __state = Had(__instance, achievement);
            // Already unlocked: Steam's report of storing it again must not be announced either.
            if (__state) Achievements.FirstTime(achievement);
        }

        private static void Postfix(StatsAndAchievements __instance, string achievement, bool __state)
        {
            try
            {
                if (__state || !Had(__instance, achievement)) return;
                Achievements.Announce(achievement, "game");
            }
            catch (Exception e)
            {
                Log.Error("AchievementPatch: " + e);
            }
        }

        private static bool Had(StatsAndAchievements stats, string id)
        {
            try
            {
                return stats != null && !string.IsNullOrEmpty(id) && stats.DidGetAchievement(id);
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    /// <summary>
    /// Steam reports every achievement it stores; with no progress numbers that means it has just been unlocked. This
    /// catches the achievements Steam unlocks by itself from statistics (kill counts, damage taken, endings seen), which
    /// never pass through the game: they are said as soon as Steam has stored them. A report with numbers is the
    /// progress Steam shows in a pop-up ("Zombie Zapper 50/200"), and is said too.
    /// </summary>
    [HarmonyPatch(typeof(StatsAndAchievementsSteam), "UserAchievementStored")]
    internal static class AchievementStoredPatch
    {
        private static void Postfix(UserAchievementStored_t callbackResult)
        {
            try
            {
                if (callbackResult.m_nGameID != SteamUtils.GetAppID().m_AppId) return;
                string id = callbackResult.m_rgchAchievementName;
                uint current = callbackResult.m_nCurProgress, max = callbackResult.m_nMaxProgress;
                Log.Info("Steam stored achievement " + id + " (" + current + " of " + max + ")");
                Achievements.Stored(id, current, max);
            }
            catch (Exception e)
            {
                Log.Error("AchievementStoredPatch: " + e);
            }
        }
    }

    internal static class Achievements
    {
        // Achievements already said (or already unlocked when the game set them again) in this session.
        private static readonly HashSet<string> said = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // The progress last said for each achievement. The main menu makes a new Steam listener each time it opens
        // and the old ones keep listening, so one report of Steam can arrive several times.
        private static readonly Dictionary<string, uint> progressSaid = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Tests: nothing said yet.</summary>
        internal static void ResetForTests()
        {
            said.Clear();
            progressSaid.Clear();
        }

        /// <summary>True the first time an achievement comes up in this session (the game and Steam both report it).</summary>
        public static bool FirstTime(string id)
        {
            return !string.IsNullOrEmpty(id) && said.Add(id);
        }

        /// <summary>Steam's report means "unlocked" when it has no progress numbers; with numbers it is only progress.</summary>
        public static bool IsUnlock(uint current, uint max)
        {
            return current == 0 && max == 0;
        }

        /// <summary>Steam has stored an achievement: unlocked (no numbers), or progress towards it.</summary>
        public static void Stored(string id, uint current, uint max)
        {
            if (IsUnlock(current, max)) Announce(id, "Steam");
            else if (max > 0) AnnounceProgress(id, current, max);
        }

        /// <summary>An unlocked achievement, once: always said (there is no setting for it) and written to the game log.</summary>
        public static void Announce(string id, string source)
        {
            if (!FirstTime(id)) return;
            Log.Info("Achievement unlocked (" + source + "): " + id);
            string text = Unlocked(id);
            GameLog.Add(text);
            Speaker.Queue(text);
        }

        /// <summary>
        /// Progress towards an achievement, once for each new number: written to the game log, and said when the setting
        /// Announce achievement progress is on.
        /// </summary>
        public static void AnnounceProgress(string id, uint current, uint max)
        {
            if (string.IsNullOrEmpty(id)) return;
            if (progressSaid.TryGetValue(id, out uint before) && before == current) return;
            progressSaid[id] = current;
            string text = Progress(id, current, max);
            GameLog.Add(text);
            if (Settings.AnnounceAchievementProgress.Value) Speaker.Queue(text);
        }

        /// <summary>"Achievement progress: name, 50 of 200."</summary>
        public static string Progress(string id, uint current, uint max)
        {
            Title(id, out string name, out string desc);
            return Loc.Get("achievement_progress", name, current, max);
        }

        /// <summary>
        /// "Achievement unlocked: title. description": the name and description Steam shows in its pop-up, else the
        /// game's own list (most of its entries have no title), else a readable form of the id.
        /// </summary>
        public static string Unlocked(string id)
        {
            Title(id, out string name, out string desc);
            // The language's own wording decides the punctuation (Thai has no full stops).
            return Loc.Get("achievement_unlocked", name, desc ?? string.Empty).Trim();
        }

        internal static void Title(string id, out string name, out string desc)
        {
            // The mod's own texts first: they follow the mod's language (Thai...).
            name = Loc.TryGet("achname_" + id);
            desc = Loc.TryGet("achdesc_" + id);
            if (!string.IsNullOrEmpty(name)) return;
            if (!SteamTitle(id, out name, out desc) || string.IsNullOrEmpty(name))
            {
                name = null;
                desc = null;
                foreach (Achievement a in GameList())
                {
                    if (a == null || !string.Equals(a.ID, id, StringComparison.OrdinalIgnoreCase)) continue;
                    name = G.Text(a.Name);
                    desc = G.Text(a.Description);
                    break;
                }
            }
            if (string.IsNullOrEmpty(name)) name = NameOf(id);
        }

        /// <summary>The game's own list of achievements; empty before the game has read its data.</summary>
        private static List<Achievement> GameList()
        {
            AchievementData data = R.GetStatic<AchievementData>(typeof(CStatsManager), "mpAchievementData");
            return data != null && data.Achievements != null ? data.Achievements : new List<Achievement>();
        }

        /// <summary>Steam's name and description of an achievement, in Steam's language; false without Steam.</summary>
        private static bool SteamTitle(string id, out string name, out string desc)
        {
            name = null;
            desc = null;
            try
            {
                return NativeSteamTitle(id, out name, out desc);
            }
            catch (Exception)
            {
                // Steam is not running, or its library is missing (as in the tests): the game's texts are used.
                return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool NativeSteamTitle(string id, out string name, out string desc)
        {
            name = null;
            desc = null;
            if (!SteamManager.Initialized) return false;
            name = SteamUserStats.GetAchievementDisplayAttribute(id, "name");
            desc = SteamUserStats.GetAchievementDisplayAttribute(id, "desc");
            return true;
        }

        /// <summary>
        /// Every Steam achievement of the game as "name, unlocked/locked. description" (the game's own screen shows only
        /// three; the rest are only in Steam's overlay, which screen readers cannot read). Empty without Steam.
        /// </summary>
        public static List<KeyValuePair<string, bool>> SteamList()
        {
            var list = new List<KeyValuePair<string, bool>>();
            List<KeyValuePair<string, bool>> ids;
            try
            {
                ids = NativeSteamList();
            }
            catch (Exception e)
            {
                Log.Warn("Steam achievements: " + e.Message);
                return list;
            }
            foreach (KeyValuePair<string, bool> kv in ids) list.Add(new KeyValuePair<string, bool>(Describe(kv.Key, kv.Value), kv.Value));
            return list;
        }

        /// <summary>One achievement of the Steam list: "name, unlocked. description".</summary>
        internal static string Describe(string id, bool had)
        {
            Title(id, out string name, out string desc);
            return TextUtil.Join(name, Loc.Get(had ? "ach_unlocked" : "ach_locked"), desc);
        }

        /// <summary>Steam's achievements of the game (id, unlocked); empty when Steam is not running.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static List<KeyValuePair<string, bool>> NativeSteamList()
        {
            var ids = new List<KeyValuePair<string, bool>>();
            if (!SteamManager.Initialized) return ids;
            uint n = SteamUserStats.GetNumAchievements();
            for (uint i = 0; i < n; i++)
            {
                string id = SteamUserStats.GetAchievementName(i);
                if (string.IsNullOrEmpty(id)) continue;
                SteamUserStats.GetAchievement(id, out bool had);
                ids.Add(new KeyValuePair<string, bool>(id, had));
            }
            return ids;
        }

        /// <summary>"ACHIEVEMENT_WIN_EASY" -> "Win easy", when the game's list does not have the achievement.</summary>
        public static string NameOf(string id)
        {
            string s = (id ?? string.Empty).Replace("ACHIEVEMENT_", string.Empty).Replace('_', ' ').Trim().ToLowerInvariant();
            return s.Length > 0 ? char.ToUpperInvariant(s[0]) + s.Substring(1) : s;
        }
    }
}
