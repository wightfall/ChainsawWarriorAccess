using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using CWAccess.Game;
using CWAccess.Nav;
using CWAccess.Patches;
using CWAccess.Speech;
using UnityEngine;

namespace CWAccess.Screens
{
    /// <summary>
    /// The rules and decisions of the card screens, apart from the screens so they can be tested: what the game refuses
    /// in the shop, which picker question is the current one, which tab comes next, which choices take a second Enter.
    /// </summary>
    internal static class CardRules
    {
        /// <summary>Equipment kinds in the order of the game's tabs.</summary>
        public static readonly string[] TabCodes = { "C", "D", "G", "H", "W", "S" };

        /// <summary>Most cards a player can carry (the game's own limit).</summary>
        public const int MostCards = 13;

        /// <summary>
        /// Why the shop (or a dump) refuses a click on this card, as a text key; null when the game takes it. The same
        /// checks in the same order as CEquipmentScreen.Update: special cards are never taken, a card already selected can
        /// always be put back, then 13 cards, one gun, one heavy weapon and the points.
        /// </summary>
        public static string BuyRefusal(string code, bool selected, int total, int guns, int heavies, bool pointBased, int selectedCost, int cost, int points)
        {
            if (code == "S") return "buy_special";
            if (selected) return null;
            if (total >= MostCards) return "buy_full";
            if (code == "G" && guns > 0) return "buy_one_gun";
            if (code == "W" && heavies > 0) return "buy_one_heavy";
            if (pointBased && selectedCost + cost > points) return "buy_no_points";
            return null;
        }

        /// <summary>
        /// The tab Left (dir -1) or Right (+1) goes to from the tab at index current (-1: every kind is shown, no tab is
        /// current), going round; -1 when there are no tabs.
        /// </summary>
        public static int NextTab(int current, int dir, int count)
        {
            if (count <= 0) return -1;
            if (current < 0 || current >= count) return dir > 0 ? 0 : count - 1;
            return ((current + dir) % count + count) % count;
        }

        /// <summary>What the equipment picker asks.</summary>
        public enum Question
        {
            /// <summary>The question on screen is right.</summary>
            OnScreen,

            /// <summary>Which weapon gets the C.A.T.S sight.</summary>
            Cats,

            /// <summary>Which weapon to reload with a spare clip.</summary>
            Reload,

            /// <summary>Which item to use.</summary>
            Item,
        }

        /// <summary>
        /// The game does not always write the picker's question anew: reloading a weapon leaves the last question on
        /// screen, attaching a C.A.T.S after choosing it leaves "Select item", and using an item on a cleared card shows
        /// the C.A.T.S question. Those are answered from the game's state; the others are read from the screen.
        /// </summary>
        public static Question WhatIsAsked(EGameState state, bool screenShowsCatsQuestion)
        {
            if (state == EGameState.GS_AttachCATS) return Question.Cats;
            if (state == EGameState.GS_RestReload) return Question.Reload;
            if (screenShowsCatsQuestion) return Question.Item;
            return Question.OnScreen;
        }

        /// <summary>
        /// Whether Enter on a card of the equipment picker only selects it at first and needs a second Enter on the same
        /// card: discarding an item cannot be undone (and that screen has no Cancel).
        /// </summary>
        public static bool PickNeedsConfirm(EGameState state)
        {
            return state == EGameState.GS_LoseEquipment;
        }

        /// <summary>
        /// Whether Enter on a card of the house card picker needs a second Enter: the Remote Camera's cards are only looked
        /// at (choosing one changes nothing), and going on ends the look for good.
        /// </summary>
        public static bool CardPickNeedsConfirm(bool setsEnemy)
        {
            return !setsEnemy;
        }

        /// <summary>
        /// The card the house card picker's highlight is on: the card the focus is on, or the selected one while the focus
        /// is on something else (the question, a button).
        /// </summary>
        public static StatsCardBase HighlightTarget(StatsCardBase focused, StatsCardBase selected)
        {
            return focused ?? selected;
        }
    }

    /// <summary>
    /// Base for the card pickers. The game shows two cards at a time in a carousel and selects them by
    /// mouse click; here every card of the list is an item, Enter selects it, and the screen's buttons follow.
    /// </summary>
    internal abstract class CardListScreen : GenericScreen
    {
        /// <summary>In a list of this many items or fewer, F1 does not mention jumping by letter (as KeyHelp does).</summary>
        private const int FewItems = 3;

        /// <summary>Tests only: the screen's buttons, since reading them from the game's objects needs the engine.</summary>
        internal Func<List<NavItem>> ButtonsForTests;

        /// <summary>Tests only: an object shown or hidden (a card's glow or highlight) instead of the engine doing it.</summary>
        internal Action<GameObject, bool> ShowForTests;

        /// <summary>Tests only: a button switched on or off (Continue, Buy Reveal) instead of the engine doing it.</summary>
        internal Action<GameObject, bool> EnableForTests;

        protected CardListScreen(string name, GameObject root) : base(name, root)
        {
            options.NoTexts = true;
            options.SkipNames.Add("Button_ArrowLeft");
            options.SkipNames.Add("Button_ArrowRight");
            backButtons = new[] { "Button_Cancel" };
            backHelp = "keys_back_cancel";
            // GenericScreen then starts on the first item, unless the game's question box over this screen (the shop's
            // Buy Reveal) just closed: then on the item the focus was on. InitialFocus tells the two apart.
            focusFirstItem = true;
        }

        public override int InitialFocus(List<NavItem> items)
        {
            // Back from the question box: on Buy Reveal again after No (after Yes the button is gone).
            int back = base.InitialFocus(items);
            if (back > 0) return back;
            int i = items.FindIndex(IsCard);
            return i >= 0 ? i : 0;
        }

        /// <summary>The screen's buttons (Continue, Cancel, Buy Reveal...), read from the game's objects.</summary>
        protected List<NavItem> Buttons()
        {
            if (ButtonsForTests != null) return ButtonsForTests();
            // A test that does not give buttons has none (scanning the objects needs the engine).
            if (UnityObj.Fake != null) return new List<NavItem>();
            return base.Build();
        }

        /// <summary>Shows or hides a part of a card (its glow, its highlight), as a click on it does in the game.</summary>
        protected void SetShown(GameObject go, bool on)
        {
            if (!UnityObj.Alive(go)) return;
            if (ShowForTests != null) ShowForTests(go, on);
            else if (UnityObj.Fake == null) NativeSetActive(go, on);
        }

        /// <summary>Lets a button take clicks or greys it out, as the game does.</summary>
        protected void SetEnabled(GameObject button, bool on)
        {
            if (!UnityObj.Alive(button)) return;
            if (EnableForTests != null) EnableForTests(button, on);
            else if (UnityObj.Fake == null) NativeEnable(button, on);
        }

        /// <summary>The game's own sound of a click on a card (select, deselect, fail), as a mouse click makes it.</summary>
        protected static void GameSound(string sfx)
        {
            if (UnityObj.Fake == null) NativeSound(sfx);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void NativeSetActive(GameObject go, bool on)
        {
            if (go.activeSelf != on) go.SetActive(on);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void NativeEnable(GameObject go, bool on)
        {
            UIButton b = go.GetComponent<UIButton>();
            if (b != null) b.isEnabled = on;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void NativeSound(string sfx)
        {
            CSoundManager.PlaySFX(sfx);
        }

        /// <summary>The cards of type T the game shows now (the carousel's two, or one), from its list of card objects.</summary>
        protected static List<T> ShownCards<T>(IEnumerable<GameObject> objects) where T : Component
        {
            var cards = new List<T>();
            if (objects == null) return cards;
            foreach (GameObject go in objects)
            {
                T c = UnityObj.Get<T>(go);
                if (UnityObj.Alive(c)) cards.Add(c);
            }
            return cards;
        }

        /// <summary>
        /// Sets the game's selected card of a picker: its data and its object on screen, both or neither. False when the
        /// game's fields cannot be set; the first is put back when the second fails, so the game and the mod agree.
        /// </summary>
        internal static bool SetSelection(object screen, object stats, object shown)
        {
            object before = R.Get<object>(screen, "mpSelectedStats");
            if (!R.Set(screen, "mpSelectedStats", stats)) return false;
            if (R.Set(screen, "mpSelected", shown)) return true;
            R.Set(screen, "mpSelectedStats", before);
            return false;
        }

        /// <summary>A refused action: the Unavailable cue and why.</summary>
        protected static void Refuse(string text)
        {
            Audio.CuePlayer.Play(Audio.Cue.Unavailable);
            Speaker.Say(text);
        }

        /// <summary>The first lines of F1 on every card screen: moving, and the cards' keys.</summary>
        protected static List<string> MoveLines()
        {
            return new List<string> { Loc.Get("keys_cards_move") };
        }

        /// <summary>
        /// The last lines of F1 on a card screen: tabs, buttons, letters and Escape. P (the shop's points) is said by the
        /// shop before its letters line, which then says "other letters".
        /// </summary>
        protected List<string> EndLines(IList<NavItem> items, bool pTaken)
        {
            var lines = new List<string>();
            if (items.Any(IsTab))
            {
                lines.Add(Loc.Get("keys_tabs"));
                lines.Add(Loc.Get("keys_tab_enter"));
            }
            if (items.Any(i => i != null && !IsCard(i) && !IsTab(i) && i.Activate != null)) lines.Add(Loc.Get("keys_press"));
            if (pTaken) lines.Add(Loc.Get("keys_points"));
            if (items.Count > FewItems) lines.Add(Loc.Get(pTaken ? "keys_letters_other" : "keys_letters"));
            string back = BackHelp();
            if (back != null) lines.Add(back);
            return lines;
        }

        /// <summary>F1 on a card picker (a weapon, an item, an enemy...): only what this one offers.</summary>
        public override List<string> HelpLines(IList<NavItem> items)
        {
            List<string> lines = MoveLines();
            if (items.Any(i => IsCard(i) && i.Activate != null)) lines.Add(Loc.Get(ConfirmsChoice ? "keys_confirm_card" : "keys_choose_card"));
            if (items.Any(i => IsCard(i) && i.Toggle != null)) lines.Add(Loc.Get("keys_select_card"));
            if (items.Any(i => IsCard(i) && i.Details != null)) lines.Add(Loc.Get("keys_card_details"));
            lines.AddRange(EndLines(items, pTaken: false));
            return lines;
        }

        /// <summary>Whether Enter on a card only selects it at first, and a second Enter on it confirms.</summary>
        protected virtual bool ConfirmsChoice => false;

        protected static bool IsCard(NavItem i)
        {
            return i != null && i.Key != null && i.Key.StartsWith("card");
        }

        protected static bool IsTab(NavItem i)
        {
            return i != null && i.Key != null && i.Key.StartsWith("tab");
        }

        /// <summary>Page Up / Page Down groups: the information, the cards, the kinds of equipment, the buttons.</summary>
        protected static List<NavItem> WithGroups(List<NavItem> items)
        {
            foreach (NavItem i in items)
            {
                if (i == null || i.Key == null) continue;
                i.Group = IsCard(i) ? "cards" : IsTab(i) ? "tabs" : i.Key == "info" ? "info" : "buttons";
                // A card says "2 of 7" itself (its place among the cards of its kind).
                i.OwnPosition = IsCard(i);
            }
            return items;
        }

        /// <summary>The equipment tabs, in the order of TabCodes (the game's own objects).</summary>
        protected abstract GameObject[] Tabs { get; }

        /// <summary>The kind of equipment whose tab is showing; null when every kind is shown.</summary>
        protected abstract string CurrentCode();

        /// <summary>What is said after switching tabs: the kind and how many cards it has.</summary>
        protected abstract string CategoryText();

        /// <summary>
        /// The six equipment tabs as items: the name, which one is showing and, in the shop (withCost), the cost per card.
        /// Your own cards cost nothing, so the picker says no cost.
        /// </summary>
        protected List<NavItem> TabItems(bool withCost)
        {
            var items = new List<NavItem>();
            GameObject[] tabs = Tabs;
            for (int i = 0; i < CardRules.TabCodes.Length && i < tabs.Length; i++)
            {
                GameObject tab = tabs[i];
                if (!UnityObj.Shown(tab)) continue;
                string code = CardRules.TabCodes[i];
                items.Add(new NavItem
                {
                    Key = "tab" + code,
                    Go = tab,
                    SaysItsPress = true,
                    Text = () => TabName(code, withCost) + (CurrentCode() == code ? ", " + Loc.Get("tab_current") : string.Empty),
                    Activate = () =>
                    {
                        ClickPatches.Click(tab);
                        OnTabSwitched();
                        Navigator.Rebuild(keepFocus: true);
                        Speaker.Say(TextUtil.Join(Loc.Get("tab_current"), CategoryText()));
                    },
                });
            }
            return items;
        }

        private static string TabName(string code, bool withCost)
        {
            string name = CardText.CategoryName(code);
            if (!withCost) return Loc.Get("tab_own", name);
            StatsEquipmentType type = CStatsManager.GetEquipmentTypeFromCode(code);
            int cost = type != null ? type.Cost : 0;
            return cost == 1 ? Loc.Get("tab_one", name) : Loc.Get("tab", name, cost);
        }

        /// <summary>The player has just switched tabs, and the cards of the new one are said by that.</summary>
        protected virtual void OnTabSwitched()
        {
        }

        /// <summary>Left / Right: the previous or next tab, its cards listed from the first one.</summary>
        protected void SwitchTab(int dir)
        {
            GameObject[] tabs = Tabs;
            int count = Math.Min(tabs.Length, CardRules.TabCodes.Length);
            int next = CardRules.NextTab(Array.IndexOf(CardRules.TabCodes, CurrentCode()), dir, count);
            if (next < 0 || !UnityObj.Shown(tabs[next])) return;
            ClickPatches.Click(tabs[next]);
            OnTabSwitched();
            Navigator.Rebuild(keepFocus: false);
            Navigator.FocusIndex(InitialFocus(new List<NavItem>(Navigator.Items)), speak: false);
            NavItem f = Navigator.Focused;
            Speaker.Say(TextUtil.Join(CategoryText(), IsCard(f) ? f.Speak() : null));
        }

        protected static string CountText(string category, int count)
        {
            return count == 1 ? Loc.Get("cards_in_category_one", category) : Loc.Get("cards_in_category", category, count);
        }
    }

    /// <summary>Buying equipment with points (start of the game, leaving the house) or taking an item from a dump.</summary>
    internal sealed class EquipmentBuyScreen : CardListScreen
    {
        /// <summary>The game's button that lists the cards you selected.</summary>
        private const string SelectedButton = "Button_Select";

        private readonly CEquipmentScreen screen;

        // The button that lists the selected cards was pressed after the last tab.
        private bool showsSelected;

        public EquipmentBuyScreen(GameObject root) : base("Equipment", root)
        {
            screen = UnityObj.Get<CEquipmentScreen>(root);
            options.Skip = go => { int i = Array.IndexOf(Tabs, go); return i >= 0 && i < 6; };
        }

        protected override GameObject[] Tabs => R.Get<GameObject[]>(screen, "mpRadioButtons") ?? new GameObject[0];

        private bool Revealed => G.InGame && G.Game.CardsRevealed;

        private bool Locked => R.Get<bool>(screen, "mbLockToggle");

        public override string Intro()
        {
            return TextUtil.Join(InfoText(), CategoryText());
        }

        private string InfoText()
        {
            return TextUtil.Join(G.LabelText(R.Get<UILabel>(screen, "mpTextPoints")), G.LabelText(R.Get<UILabel>(screen, "mpTextInfo")));
        }

        protected override string CurrentCode()
        {
            var codes = R.Get<List<string>>(screen, "mlAllowedCodes");
            return codes != null && codes.Count > 0 ? codes[0] : null;
        }

        protected override string CategoryText()
        {
            List<StatsEquipmentBase> cards = Cards;
            string code = CurrentCode();
            string cat = code != null ? CardText.CategoryName(code) : string.Empty;
            // "Show the cards you selected" lists your picks of every kind under the old tab. Picks of that tab's kind only,
            // or none, look like the tab itself: then it counts that the button was pressed last.
            List<StatsEquipmentBase> selected = SelectedCards;
            if (cards.Exists(c => c.Code != code) || (showsSelected && cards.TrueForAll(selected.Contains))) cat = Loc.Get("cards_selected_list");
            return CountText(cat, cards.Count) + (Revealed ? string.Empty : ". " + Loc.Get("cards_face_down"));
        }

        private List<StatsEquipmentBase> Cards => (UnityObj.Alive(screen) ? screen.mlEquipmentCards : null) ?? new List<StatsEquipmentBase>();

        private List<StatsEquipmentBase> SelectedCards => (UnityObj.Alive(screen) ? screen.mlSelectedCards : null) ?? new List<StatsEquipmentBase>();

        public override List<NavItem> Build()
        {
            var items = new List<NavItem> { NavItem.Label("info", InfoText) };
            List<StatsEquipmentBase> cards = Cards;
            for (int i = 0; i < cards.Count; i++)
            {
                StatsEquipmentBase e = cards[i];
                int n = i + 1;
                int total = cards.Count;
                items.Add(new NavItem
                {
                    Key = "card" + e.Name,
                    // Face down, the name is not on screen either.
                    ScreenText = () => Revealed ? G.ScreenText(e.Name) : string.Empty,
                    Text = () => CardLabel(e, n, total),
                    Details = () => Revealed ? CardText.EquipmentFull(new WeaponInfo(e), true) : CardLabel(e, n, total),
                    Activate = () => Toggle(e),
                });
            }
            if (!Locked) items.AddRange(TabItems(withCost: true));
            List<NavItem> buttons = Buttons();
            foreach (NavItem b in buttons) if (UnityObj.Name(b.Go) == SelectedButton) SayListWhenPressed(b);
            items.AddRange(buttons);
            return WithGroups(items);
        }

        /// <summary>
        /// "Show the cards you selected" swaps the cards as a tab does, and nothing on the button changes: the press says the
        /// new list and how many cards it has, as a press on a tab does.
        /// </summary>
        private void SayListWhenPressed(NavItem button)
        {
            Action press = button.Activate;
            if (press == null) return;
            button.SaysItsPress = true;
            button.Activate = () =>
            {
                press();
                showsSelected = true;
                Navigator.Rebuild(keepFocus: true);
                Speaker.Say(CategoryText());
            };
        }

        protected override void OnTabSwitched()
        {
            showsSelected = false;
        }

        private string CardLabel(StatsEquipmentBase e, int n, int total)
        {
            bool selected = SelectedCards.Contains(e);
            string state = selected ? ", " + Loc.Get("state_selected") : string.Empty;
            if (!Revealed) return Loc.Get("card_hidden", n, total, CardText.CategoryName(e.Code), CardText.Cost(e)) + state;
            return Loc.Get("card_buy", G.Text(e.Name), CardText.Cost(e), n, total) + state;
        }

        /// <summary>The game's click logic for a card on this screen, with the reason spoken when it refuses.</summary>
        private void Toggle(StatsEquipmentBase e)
        {
            CGame game = G.Game;
            if (game == null || !UnityObj.Alive(screen)) return;
            List<StatsEquipmentBase> selected = SelectedCards;
            int cost = CardText.Cost(e);
            bool pointBased = screen.PointSelection;
            int current = R.Get<int>(screen, "mnEquipmentCurrent");
            int guns = R.Get<int>(screen, "mnGuns");
            int heavies = R.Get<int>(screen, "mnHeavies");
            int selectedCost = screen.CurrentCost;
            bool wasSelected = selected.Contains(e);
            string refuse = CardRules.BuyRefusal(e.Code, wasSelected, R.Get<int>(screen, "mnTotal"), guns, heavies, pointBased, selectedCost, cost, game.EquipmentPoints);
            if (refuse != null)
            {
                GameSound("SFX_Fail");
                Refuse(Loc.Get(refuse));
                return;
            }
            bool requires = R.Get<bool>(screen, "mbRequiresSelect");
            GameObject cont = R.Get<GameObject>(screen, "mpContinue");
            if (!wasSelected)
            {
                if (pointBased)
                {
                    // The cost first: if the game's field cannot be changed, the card is not taken either.
                    if (!R.Set(screen, "mnSelectedCost", selectedCost + cost))
                    {
                        Refuse(Loc.Get("state_unavailable"));
                        return;
                    }
                    selected.Add(e);
                    current++;
                }
                else
                {
                    selected.Clear();
                    current = 1;
                    selected.Add(e);
                }
                if (e.Code == "G") guns = 1;
                else if (e.Code == "W") heavies = 1;
                GameSound("SFX_Select");
                if (requires) SetEnabled(cont, true);
            }
            else
            {
                if (!R.Set(screen, "mnSelectedCost", selectedCost - cost))
                {
                    Refuse(Loc.Get("state_unavailable"));
                    return;
                }
                GameSound("SFX_DeSelect");
                selected.Remove(e);
                if (requires && selected.Count == 0) SetEnabled(cont, false);
                if (e.Code == "G") guns = 0;
                else if (e.Code == "W") heavies = 0;
                current--;
            }
            R.Set(screen, "mnEquipmentCurrent", current);
            R.Set(screen, "mnGuns", guns);
            R.Set(screen, "mnHeavies", heavies);
            R.Set(screen, "mnTotal", game.Equipment.Count + current);
            RefreshPointsText();
            if (CGameManager.meGameDifficulty == EGameDifficulty.GD_Medium)
            {
                SetEnabled(R.Get<GameObject>(screen, "mpReveal"), game.EquipmentPoints - screen.CurrentCost >= 2);
            }
            foreach (EquipmentCard c in ShownCards<EquipmentCard>(R.Get<List<GameObject>>(screen, "mpCurrentCards")))
            {
                SetShown(c.mpGlow, c.mpStatsCard != null && selected.Contains(c.mpStatsCard.mpEquipment));
            }
            bool now = selected.Contains(e);
            Audio.CuePlayer.Play(now ? Audio.Cue.Select : Audio.Cue.Deselect);
            Speaker.Say(TextUtil.Join(Loc.Get(now ? "state_selected" : "state_not_selected"), G.LabelText(R.Get<UILabel>(screen, "mpTextPoints"))));
        }

        /// <summary>The game writes the points and items left anew (its label's text needs the engine, so not in tests).</summary>
        private void RefreshPointsText()
        {
            if (UnityObj.Fake == null) R.Call(screen, "SetTextItems");
        }

        /// <summary>F1 in the equipment shop or at a dump: every key it handles.</summary>
        public override List<string> HelpLines(IList<NavItem> items)
        {
            List<string> lines = MoveLines();
            if (items.Any(IsCard))
            {
                lines.Add(Loc.Get(UnityObj.Alive(screen) && screen.PointSelection ? "keys_buy_card" : "keys_take_card"));
                if (items.Any(i => IsCard(i) && i.Details != null)) lines.Add(Loc.Get("keys_card_details"));
            }
            lines.AddRange(EndLines(items, pTaken: true));
            return lines;
        }

        public override bool HandleKey(KeyCode key, bool shift, bool ctrl)
        {
            if (key == KeyCode.LeftArrow || key == KeyCode.RightArrow)
            {
                if (Locked)
                {
                    // A dump offers one kind of card: the game's tabs do nothing there.
                    Refuse(TextUtil.Join(Loc.Get("category_locked"), CategoryText()));
                    return true;
                }
                SwitchTab(key == KeyCode.RightArrow ? 1 : -1);
                return true;
            }
            if (key == KeyCode.P)
            {
                Speaker.Say(InfoText());
                return true;
            }
            return false;
        }
    }

    /// <summary>Choosing one of your own cards: weapon to shoot with, item to use, item to drop, clip to refill...</summary>
    internal sealed class EquipmentPickScreen : CardListScreen
    {
        private readonly CEquipmentSelectionScreen screen;

        // The card the first Enter selected where a second Enter is needed (discarding); null until then.
        private WeaponInfo armed;

        // The cards and the question last said: the game can swap both while the screen stays open.
        private long shownCards;

        // They changed while one of the mod's lists was open over this screen.
        private bool changedUnderList;

        public EquipmentPickScreen(GameObject root) : base("EquipmentSelection", root)
        {
            screen = UnityObj.Get<CEquipmentSelectionScreen>(root);
            options.Skip = go => Array.IndexOf(Tabs, go) >= 0;
        }

        protected override GameObject[] Tabs => new[]
        {
            R.Get<GameObject>(screen, "mpC"), R.Get<GameObject>(screen, "mpD"), R.Get<GameObject>(screen, "mpG"),
            R.Get<GameObject>(screen, "mpH"), R.Get<GameObject>(screen, "mpW"), R.Get<GameObject>(screen, "mpS"),
        };

        protected override string CurrentCode()
        {
            var codes = R.Get<List<string>>(screen, "mlAllowedCodes");
            return codes != null && codes.Count == 1 ? codes[0] : null;
        }

        protected override string CategoryText()
        {
            string code = CurrentCode();
            int count = Cards.Count;
            if (code == null) return count == 1 ? Loc.Get("cards_count_one") : Loc.Get("cards_count", count);
            return CountText(CardText.CategoryName(code), count);
        }

        private List<WeaponInfo> Cards => R.Get<List<WeaponInfo>>(screen, "mlEquipmentAllowed") ?? new List<WeaponInfo>();

        private WeaponInfo Selected => R.Get<WeaponInfo>(screen, "mpSelectedStats");

        private bool Locked => R.Get<bool>(screen, "mbLockToggle");

        private GameObject ContinueButton => R.Get<GameObject>(screen, "mpContinue");

        /// <summary>Only looking at your cards (the board's equipment button): there is no Continue, nothing is chosen.</summary>
        private bool ViewOnly => !UnityObj.Shown(ContinueButton);

        private EGameState State => G.Game != null ? G.Game.meGameState : EGameState.GS_None;

        protected override bool ConfirmsChoice => CardRules.PickNeedsConfirm(State);

        public override string Title()
        {
            return Loc.Get("screen_EquipmentSelection");
        }

        /// <summary>The question above the cards, as it is on screen (raw, for noticing a change).</summary>
        private string QuestionOnScreen()
        {
            UILabel l = R.Get<UILabel>(screen, "mpTextInfo");
            return UnityObj.Alive(l) ? l.text ?? string.Empty : string.Empty;
        }

        /// <summary>The question the picker asks now; see CardRules.WhatIsAsked.</summary>
        internal string Question()
        {
            string onScreen = QuestionOnScreen();
            string cats = G.ScreenText("EquipmentSelect_CATS");
            bool showsCats = cats.Length > 0 && TextUtil.CleanRaw(onScreen) == cats;
            switch (CardRules.WhatIsAsked(State, showsCats))
            {
                case CardRules.Question.Cats:
                    return G.Text("EquipmentSelect_CATS");
                case CardRules.Question.Reload:
                    return Loc.Get("eq_ask_reload");
                case CardRules.Question.Item:
                    return G.Text("EquipmentSelect_SelectItemText");
                default:
                    return TextUtil.Clean(onScreen);
            }
        }

        public override string Intro()
        {
            int count = Cards.Count;
            return TextUtil.Join(Question(), count == 0 ? Loc.Get("cards_none") : count == 1 ? Loc.Get("cards_count_one") : Loc.Get("cards_count", count));
        }

        public override void OnEnter()
        {
            base.OnEnter();
            long now = CardsSignature();
            changedUnderList = now != shownCards;
            shownCards = now;
            armed = null;
        }

        /// <summary>
        /// The title with the question is not said when a list closes: a question the game swapped under the list is, from the
        /// first card on, which is said next.
        /// </summary>
        public override void OnListClosed()
        {
            if (!changedUnderList) return;
            Navigator.FocusIndex(InitialFocus(new List<NavItem>(Navigator.Items)), speak: false);
            Speaker.Queue(Intro());
        }

        /// <summary>The cards changed because the player switched tabs, not by the game: Tick does not say them again.</summary>
        protected override void OnTabSwitched()
        {
            shownCards = CardsSignature();
            armed = null;
        }

        /// <summary>Which cards the list holds and which question is on screen.</summary>
        private long CardsSignature()
        {
            List<WeaponInfo> cards = Cards;
            long sig = 17;
            foreach (WeaponInfo w in cards) sig = sig * 31 + (w != null && w.mpEquipment != null && w.mpEquipment.Name != null ? w.mpEquipment.Name.GetHashCode() : 0);
            sig = sig * 31 + QuestionOnScreen().GetHashCode();
            return sig * 31 + cards.Count;
        }

        /// <summary>
        /// The game reuses this screen for a second question without leaving it (after choosing C.A.T.S it asks for the
        /// weapon to attach it to): when the cards or the question change, start again at the first card and say the
        /// question as it is now.
        /// </summary>
        public override void Tick()
        {
            base.Tick();
            long now = CardsSignature();
            if (now == shownCards) return;
            shownCards = now;
            armed = null;
            Navigator.Rebuild(keepFocus: false);
            Navigator.FocusIndex(InitialFocus(new List<NavItem>(Navigator.Items)), speak: false);
            NavItem f = Navigator.Focused;
            Speaker.Queue(TextUtil.Join(Intro(), IsCard(f) ? f.Speak() : null));
        }

        public override List<NavItem> Build()
        {
            var items = new List<NavItem> { NavItem.Label("info", Question) };
            List<WeaponInfo> cards = Cards;
            bool viewOnly = ViewOnly;
            for (int i = 0; i < cards.Count; i++)
            {
                WeaponInfo w = cards[i];
                if (w == null || w.mpEquipment == null) continue;
                int n = i + 1;
                int total = cards.Count;
                var item = new NavItem
                {
                    Key = "card" + i + w.mpEquipment.Name,
                    ScreenText = () => G.ScreenText(w.mpEquipment.Name),
                    Text = () => Loc.Get("card_pick", CardText.EquipmentShort(w), n, total) + (ReferenceEquals(Selected, w) ? ", " + Loc.Get("state_selected") : string.Empty),
                    Details = () => CardText.EquipmentFull(w, false),
                };
                // Only looking: a card is read, nothing to choose.
                if (!viewOnly)
                {
                    item.Activate = () => Choose(w);
                    item.Toggle = () => Toggle(w);
                }
                items.Add(item);
            }
            if (!Locked) items.AddRange(TabItems(withCost: false));
            items.AddRange(Buttons());
            return WithGroups(items);
        }

        /// <summary>
        /// Enter on a card: select it and press Continue. Discarding takes a second Enter on the same card: the first
        /// selects it and says what the second does.
        /// </summary>
        private void Choose(WeaponInfo w)
        {
            if (ConfirmsChoice && !ReferenceEquals(armed, w))
            {
                if (!Select(w)) return;
                armed = w;
                Audio.CuePlayer.Play(Audio.Cue.Select);
                Speaker.Say(TextUtil.Join(Loc.Get("state_selected"), Loc.Get("eq_confirm_discard", G.Text(w.mpEquipment.Name))));
                return;
            }
            if (!Select(w)) return;
            armed = null;
            GameObject cont = ContinueButton;
            if (UnityObj.Shown(cont)) ClickPatches.Click(cont);
            else Speaker.Say(Loc.Get("state_selected"));
        }

        /// <summary>Space on a card: select it, or put it back when it is selected (as a click on it does).</summary>
        private void Toggle(WeaponInfo w)
        {
            if (ReferenceEquals(Selected, w))
            {
                if (!SetSelection(screen, null, null))
                {
                    Refuse(Loc.Get("state_unavailable"));
                    return;
                }
                armed = null;
                GameSound("SFX_DeSelect");
                Audio.CuePlayer.Play(Audio.Cue.Deselect);
                if (R.Get<bool>(screen, "mbRequiresSelect")) SetEnabled(ContinueButton, false);
                Glow(null);
                Speaker.Say(Loc.Get("state_not_selected"));
                return;
            }
            if (!Select(w)) return;
            if (!ReferenceEquals(armed, w)) armed = null;
            Audio.CuePlayer.Play(Audio.Cue.Select);
            Speaker.Say(TextUtil.Join(Loc.Get("state_selected"), UnityObj.Shown(ContinueButton) ? Loc.Get("hint_continue") : null));
        }

        /// <summary>Makes w the game's selected card (no change when it is); false, after saying so, when the game's fields cannot be set.</summary>
        private bool Select(WeaponInfo w)
        {
            if (ReferenceEquals(Selected, w)) return true;
            EquipmentCard shown = ShownCards<EquipmentCard>(R.Get<List<GameObject>>(screen, "mpCurrentCards")).FirstOrDefault(c => ReferenceEquals(c.mpStatsCard, w));
            if (!SetSelection(screen, w, shown))
            {
                Refuse(Loc.Get("state_unavailable"));
                return false;
            }
            GameSound("SFX_Select");
            if (R.Get<bool>(screen, "mbRequiresSelect")) SetEnabled(ContinueButton, true);
            Glow(w);
            return true;
        }

        /// <summary>The glow of the cards on screen: on the selected one only.</summary>
        private void Glow(WeaponInfo selected)
        {
            foreach (EquipmentCard c in ShownCards<EquipmentCard>(R.Get<List<GameObject>>(screen, "mpCurrentCards")))
            {
                SetShown(c.mpGlow, selected != null && ReferenceEquals(c.mpStatsCard, selected));
            }
        }

        public override bool HandleKey(KeyCode key, bool shift, bool ctrl)
        {
            // Left / Right switch the tabs where the game lets them (your cards without a question about one kind);
            // elsewhere they do nothing, as on any list.
            if ((key == KeyCode.LeftArrow || key == KeyCode.RightArrow) && !Locked)
            {
                SwitchTab(key == KeyCode.RightArrow ? 1 : -1);
                return true;
            }
            return false;
        }
    }

    /// <summary>Choosing which of several enemies to fight, or looking at the next cards with the Remote Camera.</summary>
    internal sealed class CardPickScreen : CardListScreen
    {
        private readonly CCardSelectScreen screen;

        // The card the first Enter selected where a second Enter is needed (the Remote Camera); null until then.
        private StatsCardBase armed;

        // The cards of the items, by item key (for the highlight that follows the focus).
        private readonly Dictionary<string, StatsCardBase> cardOfItem = new Dictionary<string, StatsCardBase>();

        // What the highlight was last put on: the card, and the card objects on screen then.
        private StatsCardBase highlighted;
        private GameObject[] highlightedObjects;
        private bool highlightSet;

        public CardPickScreen(GameObject root) : base("CardSelect", root)
        {
            screen = UnityObj.Get<CCardSelectScreen>(root);
        }

        protected override GameObject[] Tabs => new GameObject[0];

        protected override string CurrentCode()
        {
            return null;
        }

        protected override string CategoryText()
        {
            return null;
        }

        private StatsCardBase Selected => R.Get<StatsCardBase>(screen, "mpSelectedStats");

        private GameObject[] CardObjects => R.Get<GameObject[]>(screen, "mpCards") ?? new GameObject[0];

        /// <summary>Picking the enemy to fight; false for the Remote Camera's look at the next cards.</summary>
        private bool SetsEnemy => R.Get<bool>(screen, "mbSetCombatCard");

        protected override bool ConfirmsChoice => CardRules.CardPickNeedsConfirm(SetsEnemy);

        public override string Title()
        {
            string t = G.LabelText(R.Get<UILabel>(screen, "mpTitleText"));
            return t.Length > 0 ? t : Loc.Get("screen_CardSelect");
        }

        public override string Intro()
        {
            return G.LabelText(R.Get<UILabel>(screen, "mpInfoText"));
        }

        public override void OnEnter()
        {
            base.OnEnter();
            armed = null;
            highlightSet = false;
        }

        public override List<NavItem> Build()
        {
            var items = new List<NavItem> { NavItem.Label("info", Intro) };
            cardOfItem.Clear();
            List<StatsCardBase> cards = (UnityObj.Alive(screen) ? screen.mlHouseCards : null) ?? new List<StatsCardBase>();
            for (int i = 0; i < cards.Count; i++)
            {
                StatsCardBase c = cards[i];
                if (c == null) continue;
                int n = i + 1;
                int total = cards.Count;
                string key = "card" + i + c.Identifier;
                cardOfItem[key] = c;
                items.Add(new NavItem
                {
                    Key = key,
                    ScreenText = () => G.ScreenText(c.Name),
                    Text = () => Loc.Get("card_pick", CardText.Short(c), n, total) + (ReferenceEquals(Selected, c) ? ", " + Loc.Get("state_selected") : string.Empty),
                    Details = () => CardText.Full(c, CardText.EscapableOnPicker(c)),
                    Activate = () => Choose(c),
                    Toggle = () => Toggle(c),
                });
            }
            items.AddRange(Buttons());
            return WithGroups(items);
        }

        /// <summary>The game's highlight follows the focus, so anyone watching sees the card being read.</summary>
        public override void Tick()
        {
            base.Tick();
            NavItem f = Navigator.Focused;
            StatsCardBase focused = f != null && f.Key != null && cardOfItem.TryGetValue(f.Key, out StatsCardBase c) ? c : null;
            Highlight(CardRules.HighlightTarget(focused, Selected));
        }

        /// <summary>The highlight on the card objects showing target (when shown), off on the others; only when something changed.</summary>
        internal void Highlight(StatsCardBase target)
        {
            GameObject[] objects = CardObjects;
            if (highlightSet && ReferenceEquals(target, highlighted) && SameObjects(objects, highlightedObjects)) return;
            highlightSet = true;
            highlighted = target;
            highlightedObjects = (GameObject[])objects.Clone();
            foreach (HouseCard h in ShownCards<HouseCard>(objects))
            {
                SetShown(h.mpHighlight, target != null && ReferenceEquals(h.mpStatsCard, target));
            }
        }

        private static bool SameObjects(GameObject[] a, GameObject[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (!ReferenceEquals(a[i], b[i])) return false;
            }
            return true;
        }

        /// <summary>
        /// Enter on an enemy: fight this one. On the Remote Camera's cards the first Enter only selects and says that a
        /// second one ends the look.
        /// </summary>
        private void Choose(StatsCardBase c)
        {
            if (ConfirmsChoice && !ReferenceEquals(armed, c))
            {
                if (!Select(c)) return;
                armed = c;
                Speaker.Say(Loc.Get("card_confirm_peek"));
                return;
            }
            if (!Select(c)) return;
            armed = null;
            GameObject cont = R.Get<GameObject>(screen, "mpContinue");
            if (UnityObj.Shown(cont)) ClickPatches.Click(cont);
            else Refuse(Loc.Get("state_unavailable"));
        }

        /// <summary>Space: select the card, or put it back when it is selected (as a click on it does).</summary>
        private void Toggle(StatsCardBase c)
        {
            if (ReferenceEquals(Selected, c))
            {
                if (!SetSelection(screen, null, null))
                {
                    Refuse(Loc.Get("state_unavailable"));
                    return;
                }
                armed = null;
                if (R.Get<bool>(screen, "mbRequiresSelect")) SetEnabled(R.Get<GameObject>(screen, "mpContinue"), false);
                Audio.CuePlayer.Play(Audio.Cue.Deselect);
                Speaker.Say(Loc.Get("state_not_selected"));
                return;
            }
            if (!Select(c)) return;
            if (!ReferenceEquals(armed, c)) armed = null;
            Audio.CuePlayer.Play(Audio.Cue.Select);
            Speaker.Say(TextUtil.Join(Loc.Get("state_selected"), Loc.Get("hint_continue")));
        }

        /// <summary>Makes c the game's selected card, with its highlight; false, after saying so, when the game's fields cannot be set.</summary>
        private bool Select(StatsCardBase c)
        {
            HouseCard shown = ShownCards<HouseCard>(CardObjects).FirstOrDefault(h => ReferenceEquals(h.mpStatsCard, c));
            if (!ReferenceEquals(Selected, c) && !SetSelection(screen, c, shown))
            {
                Refuse(Loc.Get("state_unavailable"));
                return false;
            }
            // The game greys Continue a moment after the screen opens; a selection lets it take clicks again.
            if (R.Get<bool>(screen, "mbRequiresSelect")) SetEnabled(R.Get<GameObject>(screen, "mpContinue"), true);
            Highlight(c);
            return true;
        }
    }
}
