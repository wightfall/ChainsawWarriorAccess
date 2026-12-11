using System;
using System.Collections.Generic;

namespace CWAccess.Game
{
    /// <summary>Spoken descriptions of house cards (rooms, enemies, traps) and equipment cards.</summary>
    internal static class CardText
    {
        // ---------------- House cards ----------------

        /// <summary>Back of a house card: just the room.</summary>
        public static string Room(StatsCardBase card)
        {
            if (card == null) return string.Empty;
            return Loc.Get("card_room", RoomName(card.CardBack));
        }

        public static string RoomName(string cardBack)
        {
            if (string.IsNullOrEmpty(cardBack)) return Loc.Get("card_room_unknown");
            return Loc.TryGet("room_" + cardBack) ?? TextUtil.FromObjectName(cardBack);
        }

        /// <summary>
        /// The warning an item gives about the face-down house card, or null when none shows. The Sonic Amplifier, the
        /// Heat Detector and the Geiger Counter work only before the card is turned over; while the game waits for that,
        /// it shows a warning picture when one of them (carried and usable) works against this card.
        /// </summary>
        public static string FaceDownWarning(CGame g)
        {
            if (g == null || g.mpPlayer == null || g.meGameState != EGameState.GS_PreAction || g.mpCurrentCombat == null) return null;
            // The game's own choice (CGame.SetActionButtons): the first such item that has a warning picture.
            foreach (WeaponInfo w in CGameManager.GetCards("Item", g.mpCurrentCombat.Type, "Back"))
            {
                if (w.mpEquipment.DetectionFX != null) return Loc.Get("card_warning", G.Text(w.mpEquipment.Name));
            }
            return null;
        }

        /// <summary>Short line: name and kind, and an enemy's hand-to-hand rating when the card prints one.</summary>
        public static string Short(StatsCardBase card)
        {
            if (card == null) return string.Empty;
            string name = NameOf(card);
            switch (card.Class)
            {
                case "Enemy":
                    // The card prints no rating when it is 0 (HouseCard.SetCardData hides the number).
                    string kind = NameAndType(name, card.Type);
                    return card.Rating != 0 ? Loc.Get("card_enemy_short", kind, card.Rating) : kind;
                case "Trap":
                    return Loc.Get("card_trap_short", name);
                default:
                    return name;
            }
        }

        /// <summary>
        /// Whether the enemy fought on the board can be escaped (said in its text). The game offers Escape
        /// (CGame.SetActionButtons) only when the fight allows it, and that is decided once, by the house card turned
        /// over (CGame.SetCard: its own flag for enemies and traps, never for other cards). Every enemy of that card
        /// keeps it, wandering zombies included, whatever the zombie's own card shows: a zombie that turns up in an empty
        /// room or under razor wire cannot be escaped.
        /// </summary>
        public static bool EscapableNow(CGame g, StatsCardBase shown)
        {
            if (g == null || shown == null || shown.Class != "Enemy") return false;
            return R.Get<bool>(g, "mbCardIsEscapeable");
        }

        /// <summary>
        /// Whether a card offered on a card screen can be escaped (said in its text): an enemy of the fight on the board
        /// (choosing which one to fight) follows the fight's rule; a card still in the deck (the camera shows the next
        /// cards) takes its own flag, as the game does when it is turned over.
        /// </summary>
        public static bool EscapableOnPicker(StatsCardBase c)
        {
            if (c == null || c.Class != "Enemy") return false;
            CGame g = G.InGame ? G.Game : null;
            if (g != null && (c == g.mpCurrentCombat || (g.mlCurrentCombat != null && g.mlCurrentCombat.Contains(c)))) return EscapableNow(g, c);
            return c.Escape;
        }

        /// <summary>Everything printed on the front of the card.</summary>
        public static string Full(StatsCardBase card, bool escapable)
        {
            if (card == null) return string.Empty;
            var parts = new List<string>();
            string name = NameOf(card);
            switch (card.Class)
            {
                case "Enemy":
                    parts.Add(NameAndType(name, card.Type));
                    if (card.Rating != 0) parts.Add(Loc.Get("card_rating", card.Rating));
                    parts.Add(Loc.Get(escapable ? "card_can_escape" : "card_no_escape"));
                    break;
                case "Trap":
                    parts.Add(Loc.Get("card_trap", name));
                    break;
                default:
                    parts.Add(name);
                    break;
            }
            parts.Add(G.Text(card.CardText));
            return TextUtil.Join(parts);
        }

        /// <summary>The card's name from the game's texts; else its kind (a safe room), else its identifier.</summary>
        private static string NameOf(StatsCardBase card)
        {
            string name = G.Text(card.Name);
            if (name.Length > 0) return name;
            string kind = card.Class == "Enemy" || card.Class == "Trap" ? null : Loc.TryGet("card_class_" + card.Class);
            return kind ?? TextUtil.FromObjectName(card.Identifier);
        }

        /// <summary>"Ghoul, mutant"; but "Chaos Agent, enemy" rather than "Chaos Agent, chaos agent" when the name says the kind.</summary>
        private static string NameAndType(string name, string type)
        {
            string t = TypeName(type);
            bool redundant = t.Length == 0 || name.ToLowerInvariant().Contains(t.ToLowerInvariant());
            return redundant ? Loc.Get("card_enemy_plain", name) : Loc.Get("card_enemy", name, t);
        }

        public static string TypeName(string type)
        {
            if (string.IsNullOrEmpty(type)) return string.Empty;
            return Loc.TryGet("type_" + type) ?? TextUtil.FromObjectName(type).ToLowerInvariant();
        }

        // ---------------- Equipment cards ----------------

        public static string CategoryName(string code)
        {
            string own = Loc.TryGet("category_" + code);
            if (own != null) return own;
            StatsEquipmentType t = CStatsManager.GetEquipmentTypeFromCode(code);
            return t != null ? TextUtil.Clean(t.Name) : code;
        }

        public static int Cost(StatsEquipmentBase e)
        {
            StatsEquipmentType t = CStatsManager.GetEquipmentTypeFromCode(e.Code);
            return t != null ? t.Cost : 0;
        }

        /// <summary>Name, category and current state (uses, clips, CATS, scrambled).</summary>
        public static string EquipmentShort(WeaponInfo w)
        {
            if (w == null || w.mpEquipment == null) return string.Empty;
            StatsEquipmentBase e = w.mpEquipment;
            var parts = new List<string> { G.Text(e.Name) + ", " + CategoryName(e.Code) };
            parts.AddRange(State(w));
            return TextUtil.Join(parts);
        }

        public static IEnumerable<string> State(WeaponInfo w)
        {
            StatsEquipmentBase e = w.mpEquipment;
            if (e.Uses > 0) yield return Loc.Get("eq_uses", w.mnWeaponUses, e.Uses);
            if (w.mnClips > 0) yield return Loc.Get("eq_clips", w.mnClips);
            if (e.CATS && w.mbCats) yield return Loc.Get("eq_cats_on");
            // The game counts rounds of 30 seconds (two a minute, CGame.ReduceTime); said as its clock shows time.
            if (e.Electrical && w.mnRoundsDisabled > 0) yield return Loc.Get("eq_scrambled", GameTime(w.mnRoundsDisabled));
        }

        /// <summary>Rounds of 30 seconds of game time as the game's clock shows time: 7 is "3:30".</summary>
        internal static string GameTime(int rounds)
        {
            return rounds / 2 + ":" + (rounds % 2 == 1 ? "30" : "00");
        }

        /// <summary>The whole card: name, category, cost, state, text and the numbers to hit.</summary>
        public static string EquipmentFull(WeaponInfo w, bool showCost)
        {
            if (w == null || w.mpEquipment == null) return string.Empty;
            StatsEquipmentBase e = w.mpEquipment;
            var parts = new List<string> { G.Text(e.Name) + ", " + CategoryName(e.Code) };
            if (showCost) parts.Add(Loc.Get("eq_cost", Cost(e)));
            parts.AddRange(State(w));
            parts.Add(G.Text(e.Text));
            string hits = HitNumbers(w);
            if (hits.Length > 0) parts.Add(hits);
            var flags = new List<string>();
            if (e.Electrical) flags.Add(Loc.Get("eq_electrical"));
            if (e.CATS) flags.Add(Loc.Get(w.mbCats ? "eq_cats_attached" : "eq_cats_possible"));
            if (e.Discard) flags.Add(Loc.Get("eq_discard"));
            if (flags.Count > 0) parts.Add(string.Join(", ", flags.ToArray()));
            return TextUtil.Join(parts);
        }

        /// <summary>For guns: the 2-dice score needed against each kind of target, as printed on the card.</summary>
        public static string HitNumbers(WeaponInfo w)
        {
            StatsWeapon weapon = w.mpEquipment as StatsWeapon;
            if (weapon == null) return string.Empty;
            string code = w.mpEquipment.Code;
            if (code != "S" && code != "W" && code != "G") return string.Empty;
            int mod = 0;
            if (G.InGame) mod = G.Game.mnMarksCombat + G.Game.Marksman;
            if (w.mbCats) mod += 2;
            var list = new List<string>
            {
                Loc.Get("hit_entry", Loc.Get("hits_Zombie"), Clamp(weapon.HitZombie - mod)),
                Loc.Get("hit_entry", Loc.Get("hits_ChaosAgent"), Clamp(weapon.HitChaosAgent - mod)),
                Loc.Get("hit_entry", Loc.Get("hits_Door"), Clamp(weapon.HitDoor - mod)),
                Loc.Get("hit_entry", Loc.Get("hits_MeatMachine"), Clamp(weapon.HitMeatMachine - mod)),
                Loc.Get("hit_entry", Loc.Get("hits_Mutant"), Clamp(weapon.HitMutant - mod)),
                Loc.Get("hit_entry", Loc.Get("hits_RatPack"), Clamp(weapon.HitRat - mod)),
            };
            return Loc.Get("hit_numbers", string.Join(", ", list.ToArray()));
        }

        /// <summary>As EquipmentCard prints it (0 to 100).</summary>
        private static int Clamp(int v)
        {
            return Math.Min(Math.Max(v, 0), 100);
        }
    }
}
