using System.Collections.Generic;
using CWAccess.Audio;
using CWAccess.Speech;

namespace CWAccess.Game
{
    /// <summary>
    /// Compares the player's numbers every frame and says what changed: wounds, endurance, venom, radiation, skills,
    /// equipment points, time, nightfall, equipment, and the choices offered. Every change plays its sound cue and goes
    /// into the game log (L); the announcement settings only decide whether it is spoken.
    /// </summary>
    internal static class GameWatcher
    {
        private sealed class Snapshot
        {
            public int Wounds, WoundsMax, Endurance, Poison, Radiation, HtH, HtHMod, Marksman, Reflex, Points, Time;
            public ESkillType Skill;
            public bool SkillKnown;
        }

        /// <summary>
        /// What can change on an item: the numbers behind CardText.State. Its text would also change with the language.
        /// </summary>
        private struct ItemState
        {
            public int Uses, Clips, Disabled;
            public bool Cats;

            public bool Same(ItemState other)
            {
                return Uses == other.Uses && Clips == other.Clips && Disabled == other.Disabled && Cats == other.Cats;
            }
        }

        /// <summary>Night falls when 30 minutes are left: 60 of the game's 30-second ticks.</summary>
        private const int NightTicks = 60;

        private static CGame watchedGame;
        private static Snapshot last;

        /// <summary>Reused for the next frame's values, so watching the stats makes no new objects.</summary>
        private static Snapshot spare = new Snapshot();

        /// <summary>Equipment and choices change rarely and cost more to read: they are checked this often (seconds).</summary>
        private const float SlowCheckEvery = 0.15f;

        private static float nextSlowCheck;
        private static Dictionary<WeaponInfo, ItemState> lastEquipment = new Dictionary<WeaponInfo, ItemState>();
        private static long lastActions;

        // The choices changed while one of the mod's lists was open: the board says them once the list is closed.
        private static bool actionsWaiting;
        private static EGameState lastState = EGameState.GS_None;

        /// <summary>The board has just said the choices itself: do not say them again.</summary>
        public static void MarkActionsAnnounced()
        {
            lastActions = ActionsSignature();
            actionsWaiting = false;
        }

        /// <summary>Stops watching a game. What D and R would still say of it goes too: it is not of the next game.</summary>
        public static void Reset()
        {
            watchedGame = null;
            last = null;
            lastEquipment.Clear();
            lastActions = 0;
            actionsWaiting = false;
            Patches.Dice.LastRoll = string.Empty;
            Patches.TutorialBoxPatch.Current = string.Empty;
        }

        /// <summary>Tests: no game watched, nothing remembered.</summary>
        internal static void ResetForTests()
        {
            Reset();
            spare = new Snapshot();
            nextSlowCheck = 0f;
            lastState = EGameState.GS_None;
        }

        /// <summary>
        /// When the game watched has just ended: says its last changes (the fatal wound) and stops watching it. Called
        /// before the screens are looked at, so the end screen, which is announced after what is being said, follows
        /// the wound that caused it. Nothing happens during a game or with no game watched.
        /// </summary>
        public static void TickEnded()
        {
            if (G.InGame || watchedGame == null) return;
            SayLastChanges();
            Reset();
        }

        public static void Tick()
        {
            if (!G.InGame)
            {
                TickEnded();
                return;
            }
            CGame game = G.Game;
            if (game != watchedGame)
            {
                // Another game took the place of the one watched (a save loaded during a game).
                if (watchedGame != null) Reset();
                watchedGame = game;
                last = Take(game, new Snapshot());
                lastEquipment = EquipmentState(game);
                lastActions = ActionsSignature();
                lastState = game.meGameState;
                GameLog.Clear();
                return;
            }
            Snapshot now = Take(game, spare);
            bool creating = game.meGameState <= EGameState.GS_InitEnd;
            bool rolled = game.meGameState == EGameState.GS_RollEnd && lastState != EGameState.GS_RollEnd;
            lastState = game.meGameState;
            // The stat just rolled is said with its roll; side effects of the roll (the Strength skill adds 1 to
            // hand-to-hand) are said as changes.
            SayStatChanges(last, now, rolled ? SayCreationRoll(game) : null, creating);
            SayTime(last.Time, now.Time);
            spare = last;
            last = now;
            float t = Clock.Now;
            if (t < nextSlowCheck) return;
            nextSlowCheck = t + SlowCheckEvery;
            SayEquipmentChanges(game);
            SayActions();
        }

        /// <summary>
        /// The game has just ended. It ends inside the very call that dealt the last wound (or venom, or radiation),
        /// so that change was never seen while the game ran; the player of the game just left still holds it.
        /// </summary>
        private static void SayLastChanges()
        {
            if (last == null || watchedGame.mpPlayer == null) return;
            SayStatChanges(last, Take(watchedGame, spare), null, false);
        }

        /// <summary>Copies the player's values into s and returns it.</summary>
        private static Snapshot Take(CGame g, Snapshot s)
        {
            PlayerStats p = g.mpPlayer;
            s.Wounds = p.mnWounds;
            s.WoundsMax = p.mnWoundsMax;
            s.Endurance = p.mnEndurance;
            s.Poison = p.mnPoison;
            s.Radiation = p.mnRadiation;
            s.HtH = p.mnHtH;
            s.HtHMod = g.mnHtHModifier;
            s.Marksman = p.mnMarksman;
            s.Reflex = p.mnReflex;
            s.Points = p.mnEquipmentPoints;
            s.Time = p.mnCurrentTime;
            s.Skill = p.meSkill;
            s.SkillKnown = Status.SkillKnown(g);
            return s;
        }

        /// <summary>Into the game log (L) always; spoken only when its setting is on.</summary>
        private static void Announce(string text, bool speak)
        {
            GameLog.Add(text);
            if (speak) Speaker.Queue(text);
        }

        /// <param name="rolled">The stat rolled in character creation just now (said with its roll), or null.</param>
        private static void SayStatChanges(Snapshot a, Snapshot b, string rolled, bool creating)
        {
            if (rolled == "Endurance") a.Endurance = b.Endurance;
            if (rolled == "InitialWoundsMax")
            {
                a.Wounds = b.Wounds;
                a.WoundsMax = b.WoundsMax;
            }
            if (rolled == "HtH") a.HtH = b.HtH;
            if (rolled == "InitialMarksman") a.Marksman = b.Marksman;
            if (rolled == "Reflex") a.Reflex = b.Reflex;
            if (rolled == "EquipmentPoints") a.Points = b.Points;
            if (rolled == "InitialSkill") a.Skill = b.Skill;
            if (b.Wounds < a.Wounds) CuePlayer.Play(Cue.Damage);
            else if (b.Wounds > a.Wounds && a.WoundsMax == b.WoundsMax) CuePlayer.Play(Cue.Heal);
            if (b.Poison > a.Poison || b.Radiation > a.Radiation) CuePlayer.Play(Cue.Contamination);
            var parts = new List<string>();
            if (a.Wounds != b.Wounds || a.WoundsMax != b.WoundsMax) parts.Add(Loc.Get("stat_wounds_change", b.Wounds, b.WoundsMax, Delta(b.Wounds - a.Wounds, creating)));
            if (a.Endurance != b.Endurance) parts.Add(Loc.Get("stat_endurance_change", b.Endurance, Delta(b.Endurance - a.Endurance, creating)));
            if (a.Poison != b.Poison) parts.Add(Loc.Get("stat_venom_change", b.Poison, b.Endurance, Delta(b.Poison - a.Poison, creating)));
            if (a.Radiation != b.Radiation) parts.Add(Loc.Get("stat_radiation_change", b.Radiation, b.Endurance, Delta(b.Radiation - a.Radiation, creating)));
            if (a.HtH != b.HtH) parts.Add(Loc.Get("stat_hth_change", b.HtH));
            if (a.HtHMod != b.HtHMod && b.HtHMod != 0) parts.Add(Loc.Get("stat_hthmod_change", Signed(b.HtHMod)));
            if (a.Marksman != b.Marksman) parts.Add(Loc.Get("stat_marksman_change", Signed(b.Marksman)));
            if (a.Reflex != b.Reflex) parts.Add(Loc.Get("stat_reflex_change", b.Reflex));
            // Before its roll the skill is only the default value: not a skill to announce.
            if (a.Skill != b.Skill && b.SkillKnown) parts.Add(Loc.Get("stat_skill_change", Status.SkillName(b.Skill)));
            if (a.Points != b.Points) parts.Add(Loc.Get("stat_points_change", b.Points));
            if (parts.Count > 0) Announce(TextUtil.Join(parts), Settings.AnnounceStats.Value);
        }

        /// <summary>
        /// Character creation: say the stat just rolled, even when it is 0 or unchanged. Always spoken: it is the
        /// answer to the player's own roll. Returns the stat's name in the game's list ("Endurance"), or null.
        /// </summary>
        private static string SayCreationRoll(CGame g)
        {
            int i = g.mnStatVar - 1;
            if (g.mpPlayer.mlStats == null || i < 0 || i >= g.mpPlayer.mlStats.Count) return null;
            Dictionary<string, string> stat = g.mpPlayer.mlStats[i];
            if (stat == null) return null;
            string var = stat.ContainsKey("var") ? stat["var"] : string.Empty;
            PlayerStats p = g.mpPlayer;
            string value;
            switch (var)
            {
                case "Endurance": value = p.mnEndurance.ToString(); break;
                case "InitialWoundsMax": value = p.mnWoundsMax.ToString(); break;
                case "HtH": value = p.mnHtH.ToString(); break;
                case "InitialMarksman": value = Signed(p.mnMarksman); break;
                case "Reflex": value = p.mnReflex.ToString(); break;
                case "InitialSkill": value = Status.SkillName(p.meSkill); break;
                case "EquipmentPoints": value = p.mnEquipmentPoints.ToString(); break;
                default: return null;
            }
            // The game's stat titles are plain English strings; spoken in the mod's language when translated.
            string title = stat.ContainsKey("title") ? GameText.Speak(stat["title"]) : var;
            if (var == "EquipmentPoints") title = Loc.Get("stat_points", string.Empty).Trim();
            Announce(Loc.Get("stat_rolled", title, value), true);
            return var;
        }

        private static void SayTime(int before, int after)
        {
            if (after >= before) return;
            bool nightfall = before > NightTicks && after <= NightTicks;
            int every = Settings.TimeEveryMinutes.Value;
            // One tick is 30 seconds; 120 ticks are the full hour. Rounded up, so reaching exactly 50:00 counts as
            // passing the 50 minute mark.
            int step = every * 2;
            bool mark = every > 0 && after > 0 && (before + step - 1) / step != (after + step - 1) / step;
            if (nightfall) CuePlayer.Play(Cue.Night);
            if (mark) CuePlayer.Play(Cue.Time);
            // Time running out ends the game, and the end screen says so.
            if (after <= 0) return;
            // Nightfall changes the rules (hand-to-hand is 1 lower without a torch or goggles), so it is always said;
            // it gives the time left too, in place of a time mark passed at the same moment.
            if (nightfall) Announce(Loc.Get("night_falls", Status.ClockText(after)), true);
            else if (mark) Announce(Status.TimeText(after), true);
        }

        private static string Delta(int d, bool creating)
        {
            if (d == 0 || creating) return string.Empty;
            return "(" + (d > 0 ? "+" : string.Empty) + d + ")";
        }

        public static string Signed(int v)
        {
            return v > 0 ? "+" + v : v.ToString();
        }

        private static Dictionary<WeaponInfo, ItemState> EquipmentState(CGame g)
        {
            var d = new Dictionary<WeaponInfo, ItemState>();
            foreach (WeaponInfo w in g.Equipment)
            {
                // Only what CardText.State says: a number an item does not use is no change.
                StatsEquipmentBase e = w.mpEquipment;
                d[w] = new ItemState
                {
                    Uses = e.Uses > 0 ? w.mnWeaponUses : 0,
                    Clips = w.mnClips > 0 ? w.mnClips : 0,
                    Cats = e.CATS && w.mbCats,
                    Disabled = e.Electrical && w.mnRoundsDisabled > 0 ? w.mnRoundsDisabled : 0,
                };
            }
            return d;
        }

        /// <summary>An item's state after a change; one that was scrambled and no longer is "works again".</summary>
        private static string ChangedState(WeaponInfo w, ItemState before, ItemState now)
        {
            var parts = new List<string>();
            if (before.Disabled > 0 && now.Disabled == 0) parts.Add(Loc.Get("eq_works_again"));
            parts.AddRange(CardText.State(w));
            return string.Join(", ", parts.ToArray());
        }

        private static void SayEquipmentChanges(CGame g)
        {
            Dictionary<WeaponInfo, ItemState> now = EquipmentState(g);
            var parts = new List<string>();
            // Gains and losses count cards of each kind, so a second copy of a card is a gain too, while the new
            // objects a loaded game makes for the same cards are not.
            var cardsBefore = new List<StatsEquipmentBase>();
            foreach (WeaponInfo w in lastEquipment.Keys) cardsBefore.Add(w.mpEquipment);
            var cardsNow = new List<StatsEquipmentBase>();
            foreach (WeaponInfo w in now.Keys) cardsNow.Add(w.mpEquipment);
            foreach (StatsEquipmentBase e in Changes.Added(cardsBefore, cardsNow))
            {
                CuePlayer.Play(Cue.ItemGained);
                parts.Add(Loc.Get("eq_gained", G.Text(e.Name)));
            }
            foreach (KeyValuePair<WeaponInfo, ItemState> kv in now)
            {
                if (!lastEquipment.TryGetValue(kv.Key, out ItemState before) || before.Same(kv.Value)) continue;
                string state = ChangedState(kv.Key, before, kv.Value);
                if (state.Length > 0) parts.Add(G.Text(kv.Key.mpEquipment.Name) + ": " + state);
            }
            foreach (StatsEquipmentBase e in Changes.Added(cardsNow, cardsBefore))
            {
                CuePlayer.Play(Cue.ItemLost);
                parts.Add(Loc.Get("eq_lost", G.Text(e.Name)));
            }
            lastEquipment = now;
            if (parts.Count > 0) Announce(TextUtil.Join(parts), Settings.AnnounceEquipment.Value);
        }

        /// <summary>The choices on offer as one number, in order (0: none); comparing it builds no text.</summary>
        private static long ActionsSignature()
        {
            long sig = 0;
            foreach (EActionType a in G.Actions)
            {
                if (a != EActionType.AT_None) sig = sig * 1000 + (int)a + 1;
            }
            return sig;
        }

        /// <summary>
        /// Says the choices once they change (and are not empty). They are not written to the game log: they are what
        /// can be done now, not something that happened, and A says them again.
        /// </summary>
        private static void SayActions()
        {
            long key = ActionsSignature();
            bool changed = key != lastActions;
            lastActions = key;
            // Under one of the mod's lists they wait: closing a list over the board does not say them.
            if (Nav.Navigator.Context is Nav.InfoPanel)
            {
                actionsWaiting |= changed;
                return;
            }
            changed |= actionsWaiting;
            actionsWaiting = false;
            if (!changed || key == 0) return;
            // On other screens the board says the choices when it comes back.
            if (!(Nav.Navigator.Context is Board)) return;
            Board.OnActionsChanged();
            CuePlayer.Play(Cue.Choices);
            if (!Settings.AnnounceActions.Value) return;
            Speaker.Queue(Board.ActionsSummary());
        }
    }
}
