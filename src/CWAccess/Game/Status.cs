using System.Collections.Generic;

namespace CWAccess.Game
{
    /// <summary>Spoken summaries of the player's state (what the top bar, clock and gauges show).</summary>
    internal static class Status
    {
        public static string TimeText(int ticks)
        {
            return Loc.Get(ticks <= 60 ? "time_left_night" : "time_left_day", ClockText(ticks));
        }

        /// <summary>The game's clock for a number of its 30-second ticks: 61 is "30:30", 60 is "30:00".</summary>
        public static string ClockText(int ticks)
        {
            if (ticks < 0) ticks = 0;
            return ticks / 2 + ":" + (ticks % 2 == 1 ? "30" : "00");
        }

        public static string SkillName(ESkillType skill)
        {
            string t = G.Text(skill.ToString());
            if (t.Length > 0) return t;
            return Loc.TryGet("skill_" + skill) ?? skill.ToString();
        }

        /// <summary>
        /// Whether the player's skill is known: rolled in character creation, or any game past its rolls (a loaded game
        /// has no list of rolls). Until its roll the player holds the first skill of the game's list (Marksman) only
        /// because it is the default value, so it must not be said.
        /// </summary>
        public static bool SkillKnown(CGame g)
        {
            PlayerStats p = g.mpPlayer;
            if (p == null) return false;
            if (p.mnSkill != 0 || g.meGameState > EGameState.GS_RollEnd || p.mlStats == null) return true;
            // The stats are rolled in the order of the list; mnStatVar is the next one to roll.
            for (int i = 0; i < p.mlStats.Count; i++)
            {
                Dictionary<string, string> stat = p.mlStats[i];
                if (stat != null && stat.TryGetValue("var", out string v) && v == "InitialSkill") return g.mnStatVar > i;
            }
            return true;
        }

        public static string Wounds()
        {
            PlayerStats p = G.Game.mpPlayer;
            return Loc.Get("stat_wounds", p.mnWounds, p.mnWoundsMax);
        }

        public static string Endurance()
        {
            PlayerStats p = G.Game.mpPlayer;
            return Loc.Get("stat_endurance", p.mnEndurance, p.mnPoison, p.mnRadiation);
        }

        public static string Fighting()
        {
            CGame g = G.Game;
            PlayerStats p = g.mpPlayer;
            var parts = new List<string>();
            string hth = Loc.Get("stat_hth", p.mnHtH);
            if (g.mnHtHModifier != 0) hth += " " + Loc.Get("stat_hth_mod", GameWatcher.Signed(g.mnHtHModifier));
            parts.Add(hth);
            parts.Add(Loc.Get("stat_marksman", GameWatcher.Signed(p.mnMarksman)));
            parts.Add(Loc.Get("stat_reflex", p.mnReflex));
            return TextUtil.Join(parts);
        }

        public static string Skill()
        {
            CGame g = G.Game;
            if (!SkillKnown(g)) return Loc.Get("stat_skill_none");
            return Loc.Get("stat_skill", SkillName(g.mpPlayer.meSkill));
        }

        public static string Points()
        {
            return Loc.Get("stat_points", G.Game.mpPlayer.mnEquipmentPoints);
        }

        public static string Deck()
        {
            CGame g = G.Game;
            if (g.mlCurrentDeck == null || g.mlCurrentDiscard == null) return string.Empty;
            int current = g.mlCurrentDiscard.Count + 1;
            int total = g.mlCurrentDiscard.Count + g.mlCurrentDeck.Count;
            string deck = Loc.Get(g.mpPlayer.mbSecondDeck ? "deck_two" : "deck_one");
            string text = Loc.Get("deck_position", deck, current, total);
            if (g.ExitRounds >= 0) text += ". " + Loc.Get("deck_exit_rounds", g.ExitRounds + 1);
            if (g.BypassRounds > 0) text += ". " + Loc.Get("deck_bypass", g.BypassRounds);
            return text;
        }

        /// <summary>Everything at once (S key).</summary>
        public static string Summary()
        {
            if (!G.InGame) return Loc.Get("not_in_game");
            CGame g = G.Game;
            return TextUtil.Join(Wounds(), Endurance(), Fighting(), Skill(), TimeText(g.GameTime), Points(),
                Loc.Get("status_difficulty", Loc.Get("difficulty_" + g.Difficulty)));
        }
    }
}
