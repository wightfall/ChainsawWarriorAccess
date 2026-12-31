using System.Collections.Generic;
using System.Linq;
using CWAccess.Audio;
using CWAccess.Game;
using CWAccess.Nav;
using CWAccess.Patches;
using CWAccess.Screens;
using UnityEngine;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// The equipment shop, the picker of your own cards and the house card picker, built from fake game objects: what
    /// they list, say, refuse and press, and the keys their F1 names.
    /// </summary>
    public class CardScreenTests : ModTest
    {
        private CGame game;

        public CardScreenTests()
        {
            game = FakeGame.Start();
            game.mpPlayer.mpEquipment = new List<WeaponInfo>();
            FakeGame.Equipment(
                new StatsEquipmentType { Code = "C", Name = "Clothing", Cost = 1 },
                new StatsEquipmentType { Code = "D", Name = "Device", Cost = 1 },
                new StatsEquipmentType { Code = "G", Name = "Gun", Cost = 2 },
                new StatsEquipmentType { Code = "H", Name = "HtH", Cost = 1 },
                new StatsEquipmentType { Code = "W", Name = "Heavy", Cost = 3 },
                new StatsEquipmentType { Code = "S", Name = "Special", Cost = 1 });
            FakeGame.Texts("Item_Laser_Name", "Laser", "Item_Rope_Name", "Rope", "Item_Pistol_Name", "Pistol",
                "Enemy_Zombie_Name", "Zombie", "Enemy_Mutant_Name", "Mutant",
                "EquipmentSelect_CATS", "Select Gun to attach C.A.T.S to.", "EquipmentSelect_SelectItemText", "Select item.");
        }

        private UILabel Label(GameObject parent, string text)
        {
            UILabel l = Unity.Add<UILabel>(Unity.Object("Label", parent));
            FakeGame.SetField(l, "mText", text);
            return l;
        }

        private static StatsEquipmentBase Item(string name, string code)
        {
            return new StatsObject { Name = name, Code = code };
        }

        // ---------------- The shop ----------------

        private CEquipmentScreen shop;
        private GameObject[] radios;

        private EquipmentBuyScreen Shop(bool pointBased, bool locked, params StatsEquipmentBase[] cards)
        {
            GameObject root = Unity.Object("Equipment");
            shop = Unity.Add<CEquipmentScreen>(root);
            shop.mlEquipmentCards = new List<StatsEquipmentBase>(cards);
            shop.mlSelectedCards = new List<StatsEquipmentBase>();
            radios = new GameObject[7];
            for (int i = 0; i < 7; i++) radios[i] = Unity.Object("Tab" + i, root);
            FakeGame.SetField(shop, "mpRadioButtons", radios);
            FakeGame.SetField(shop, "mlAllowedCodes", new List<string> { cards.Length > 0 ? cards[0].Code : "H" });
            FakeGame.SetField(shop, "mbPointBased", pointBased);
            FakeGame.SetField(shop, "mbLockToggle", locked);
            FakeGame.SetField(shop, "mpTextPoints", Label(root, "Points Remaining: 4"));
            FakeGame.SetField(shop, "mpTextInfo", Label(root, "Tabs separate item types."));
            FakeGame.SetField(shop, "mpCurrentCards", new List<GameObject>());
            var screen = new EquipmentBuyScreen(root);
            screen.ButtonsForTests = () => new List<NavItem> { NavItem.Button("ctl:continue", () => "Continue, button", () => { }) };
            return screen;
        }

        /// <summary>The shop lists its cards with cost and place, the tabs with cost per card, and the buttons.</summary>
        [Fact]
        public void TheShopListsCardsTabsAndButtons()
        {
            game.mpPlayer.mbRevealed = true;
            Navigator.SetContext(Shop(true, false, Item("Item_Laser_Name", "D"), Item("Item_Rope_Name", "D")), announce: false);
            List<string> keys = Navigator.Items.Select(i => i.Key).ToList();
            Assert.Equal("info", keys[0]);
            Assert.Equal("cardItem_Laser_Name", Navigator.Focused.Key);
            Assert.Equal(Loc.Get("card_buy", "Laser", 1, 1, 2), Navigator.Focused.Speak());
            Assert.Contains("tabG", keys);
            Assert.Equal(Loc.Get("tab", "Gun", 2), Navigator.Items.Single(i => i.Key == "tabG").Speak());
            Assert.Equal("ctl:continue", keys.Last());
        }

        /// <summary>
        /// After the game's question box over the shop (Buy Reveal) closes with No, the focus is back on Buy Reveal; after
        /// Yes the button is gone and the focus starts on the first card.
        /// </summary>
        [Fact]
        public void TheFocusComesBackToBuyRevealAfterItsQuestion()
        {
            game.mpPlayer.mbRevealed = true;
            EquipmentBuyScreen screen = Shop(true, false, Item("Item_Laser_Name", "D"));
            screen.ButtonsForTests = () => new List<NavItem>
            {
                NavItem.Button("ctl:reveal", () => "Buy Reveal (2 Points), button", () => { }),
                NavItem.Button("ctl:continue", () => "Continue, button", () => { }),
            };
            Navigator.SetContext(screen, announce: false);
            Assert.Equal("cardItem_Laser_Name", Navigator.Focused.Key);
            Navigator.FocusIndex(Navigator.Items.ToList().FindIndex(i => i.Key == "ctl:reveal"), speak: false);
            // The question box is current for a while; when it closes it tells the screen under it (ConfirmDialog.OnLeave).
            Navigator.SetContext(null, announce: false);
            screen.BackFromQuestion();
            Navigator.SetContext(screen, announce: false);
            Assert.Equal("ctl:reveal", Navigator.Focused.Key);

            Navigator.SetContext(null, announce: false);
            screen.BackFromQuestion();
            screen.ButtonsForTests = () => new List<NavItem> { NavItem.Button("ctl:continue", () => "Continue, button", () => { }) };
            Navigator.SetContext(screen, announce: false);
            Assert.Equal("cardItem_Laser_Name", Navigator.Focused.Key);
        }

        /// <summary>An answer that leads to another screen leaves nothing behind: opened again later, the shop starts on its first card.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void AnAnswerThatLeadsElsewhereDoesNotMoveTheFocusLater(bool toTheBoard)
        {
            game.mpPlayer.mbRevealed = true;
            EquipmentBuyScreen screen = Shop(true, false, Item("Item_Laser_Name", "D"));
            screen.ButtonsForTests = () => new List<NavItem> { NavItem.Button("ctl:quit", () => "Quit, button", () => { }) };
            Navigator.SetContext(screen, announce: false);
            Assert.True(Navigator.FocusKey("ctl:quit", speak: false));
            Navigator.SetContext(null, announce: false);
            screen.BackFromQuestion();
            ScreenContext elsewhere = toTheBoard ? new Board(null) : (ScreenContext)Picker("Select weapon.", true, Item("Item_Pistol_Name", "G"));
            Navigator.SetContext(elsewhere, announce: false);
            Navigator.SetContext(screen, announce: false);
            Assert.Equal("cardItem_Laser_Name", Navigator.Focused.Key);
        }

        /// <summary>A card the player cannot afford: the Unavailable cue and the reason; nothing is selected.</summary>
        [Fact]
        public void ACardTooDearIsRefusedWithTheReason()
        {
            game.mpPlayer.mnEquipmentPoints = 1;
            Navigator.SetContext(Shop(true, false, Item("Item_Pistol_Name", "G")), announce: false);
            TakeSpeech();
            Navigator.Focused.Activate();
            Assert.Equal(Cue.Unavailable, Cues.Single());
            Assert.Equal(Loc.Get("buy_no_points"), LastSpoken);
            Assert.Empty(shop.mlSelectedCards);
        }

        /// <summary>Special cards are refused with the cue as well (the game ignores clicks on them).</summary>
        [Fact]
        public void ASpecialCardIsRefusedWithTheCue()
        {
            game.mpPlayer.mnEquipmentPoints = 10;
            Navigator.SetContext(Shop(true, false, Item("Item_Laser_Name", "S")), announce: false);
            TakeSpeech();
            Navigator.Focused.Activate();
            Assert.Equal(Cue.Unavailable, Cues.Single());
            Assert.Equal(Loc.Get("buy_special"), LastSpoken);
        }

        /// <summary>Buying a card selects it, counts its cost and lights its glow; Enter again puts it back.</summary>
        [Fact]
        public void BuyingAndPuttingBackACard()
        {
            game.mpPlayer.mnEquipmentPoints = 5;
            StatsEquipmentBase pistol = Item("Item_Pistol_Name", "G");
            EquipmentBuyScreen screen = Shop(true, false, pistol);
            GameObject cardGo = Unity.Object("Card", Unity.Object("Holder"));
            EquipmentCard card = Unity.Add<EquipmentCard>(cardGo);
            card.mpStatsCard = new WeaponInfo(pistol);
            card.mpGlow = Unity.Object("Glow", cardGo);
            FakeGame.SetField(shop, "mpCurrentCards", new List<GameObject> { cardGo });
            var glow = new List<bool>();
            screen.ShowForTests = (go, on) => { if (ReferenceEquals(go, card.mpGlow)) glow.Add(on); };
            Navigator.SetContext(screen, announce: false);
            TakeSpeech();
            Navigator.Focused.Activate();
            Assert.Same(pistol, shop.mlSelectedCards.Single());
            Assert.Equal(2, shop.CurrentCost);
            Assert.Equal(Cue.Select, Cues.Last());
            Assert.StartsWith(Loc.Get("state_selected"), LastSpoken);
            Navigator.Focused.Activate();
            Assert.Empty(shop.mlSelectedCards);
            Assert.Equal(0, shop.CurrentCost);
            Assert.Equal(new[] { true, false }, glow);
        }

        /// <summary>Right switches to the next tab by pressing the game's tab button; at a dump the arrows say why they cannot.</summary>
        [Fact]
        public void LeftAndRightSwitchTabsOrSayTheDumpIsOneKind()
        {
            Navigator.SetContext(Shop(true, false, Item("Item_Laser_Name", "D")), announce: false);
            Assert.True(Navigator.Context.HandleKey(KeyCode.RightArrow, false, false));
            Assert.Same(radios[2], Unity.Clicked.Single());

            Navigator.SetContext(Shop(false, true, Item("Item_Laser_Name", "D")), announce: false);
            TakeSpeech();
            Unity.Clicked.Clear();
            Assert.True(Navigator.Context.HandleKey(KeyCode.LeftArrow, false, false));
            Assert.Empty(Unity.Clicked);
            Assert.Equal(Cue.Unavailable, Cues.Single());
            Assert.StartsWith(Loc.Get("category_locked"), LastSpoken);
        }

        /// <summary>P says the points and items left and what the shop is for.</summary>
        [Fact]
        public void PSaysThePointsLeft()
        {
            Navigator.SetContext(Shop(true, false, Item("Item_Laser_Name", "D")), announce: false);
            Assert.True(Navigator.Context.HandleKey(KeyCode.P, false, false));
            Assert.Equal("Points Remaining: 4. Tabs separate item types.", LastSpoken);
        }

        /// <summary>The shop's F1 names every key it handles: moving, buying, details, tabs, buttons, P and other letters.</summary>
        [Fact]
        public void TheShopsF1NamesEveryKeyItHandles()
        {
            Navigator.SetContext(Shop(true, false, Item("Item_Laser_Name", "D"), Item("Item_Rope_Name", "D")), announce: false);
            List<string> lines = Navigator.Context.HelpLines(Navigator.Items);
            Assert.Equal(new[]
            {
                Loc.Get("keys_cards_move"), Loc.Get("keys_buy_card"), Loc.Get("keys_card_details"), Loc.Get("keys_tabs"),
                Loc.Get("keys_tab_enter"), Loc.Get("keys_press"), Loc.Get("keys_points"), Loc.Get("keys_letters_other"),
            }, lines);
            Assert.Contains("Tab", Loc.Get("keys_cards_move"));
            Assert.Contains("Home", Loc.Get("keys_cards_move"));
            Assert.Contains(Loc.Get("keys_page_groups"), KeyHelp.ScreenText(Navigator.Context, Navigator.Items));
        }

        /// <summary>At a dump F1 says taking, not buying, and no tabs.</summary>
        [Fact]
        public void TheDumpsF1SaysTakingAndNoTabs()
        {
            Navigator.SetContext(Shop(false, true, Item("Item_Laser_Name", "D")), announce: false);
            List<string> lines = Navigator.Context.HelpLines(Navigator.Items);
            Assert.Contains(Loc.Get("keys_take_card"), lines);
            Assert.DoesNotContain(Loc.Get("keys_buy_card"), lines);
            Assert.DoesNotContain(Loc.Get("keys_tabs"), lines);
        }

        /// <summary>
        /// "Show the cards you selected" swaps the shop's cards: the Enter key on it says the new list once, also when every
        /// card in it is of the tab's own kind or there is none. A tab pressed after it is said as a tab again.
        /// </summary>
        [Theory]
        [InlineData("Item_Laser_Name", "D")]
        [InlineData("Item_Pistol_Name", "G")]
        [InlineData(null, null)]
        public void TheSelectedCardsButtonSaysItsList(string name, string code)
        {
            game.mpPlayer.mbRevealed = true;
            StatsEquipmentBase laser = Item("Item_Laser_Name", "D"), rope = Item("Item_Rope_Name", "D");
            EquipmentBuyScreen screen = Shop(true, false, laser, rope);
            if (name != null) shop.mlSelectedCards.Add(name == "Item_Laser_Name" ? laser : Item(name, code));
            GameObject button = Unity.Object("Button_Select", Unity.Object("Holder"));
            Unity.OnClick(button, () => shop.mlEquipmentCards = new List<StatsEquipmentBase>(shop.mlSelectedCards));
            Unity.OnClick(radios[1], () => shop.mlEquipmentCards = new List<StatsEquipmentBase> { laser, rope });
            screen.ButtonsForTests = () => new List<NavItem>
            {
                new NavItem { Key = "ctl:select", Go = button, Text = () => "Show the cards you selected, button", Activate = () => ClickPatches.Click(button) },
            };
            Navigator.SetContext(screen, announce: false);
            Assert.True(Navigator.FocusKey("ctl:select", speak: false));
            TakeSpeech();
            AccessController.InjectKey(KeyCode.Return, false, false);
            for (int i = 0; i < 10; i++)
            {
                Wait(0.1f);
                Navigator.Tick();
            }
            string list = Loc.Get("cards_selected_list");
            Assert.Equal(name != null ? Loc.Get("cards_in_category_one", list) : Loc.Get("cards_in_category", list, 0), Assert.Single(Spoken));
            Assert.Equal("ctl:select", Navigator.Focused.Key);

            TakeSpeech();
            Navigator.Items.Single(i => i.Key == "tabD").Activate();
            Assert.EndsWith(Loc.Get("cards_in_category", CardText.CategoryName("D"), 2), LastSpoken);
        }

        // ---------------- The picker of your own cards ----------------

        private CEquipmentSelectionScreen picker;
        private GameObject pickContinue;
        private GameObject[] pickTabs;

        private EquipmentPickScreen Picker(string question, bool locked, params StatsEquipmentBase[] cards)
        {
            GameObject root = Unity.Object("EquipmentSelection");
            picker = Unity.Add<CEquipmentSelectionScreen>(root);
            FakeGame.SetField(picker, "mlEquipmentAllowed", cards.Select(c => new WeaponInfo(c)).ToList());
            FakeGame.SetField(picker, "mpTextInfo", Label(root, question));
            FakeGame.SetField(picker, "mbLockToggle", locked);
            FakeGame.SetField(picker, "mbRequiresSelect", true);
            FakeGame.SetField(picker, "mlAllowedCodes", new List<string> { "C", "D", "H", "G", "W", "S" });
            FakeGame.SetField(picker, "mpCurrentCards", new List<GameObject>());
            pickContinue = Unity.Object("Button_Continue", root);
            FakeGame.SetField(picker, "mpContinue", pickContinue);
            pickTabs = new GameObject[6];
            string[] names = { "mpC", "mpD", "mpG", "mpH", "mpW", "mpS" };
            for (int i = 0; i < 6; i++)
            {
                pickTabs[i] = Unity.Object("Tab" + i, root);
                FakeGame.SetField(picker, names[i], pickTabs[i]);
            }
            return new EquipmentPickScreen(root);
        }

        private List<WeaponInfo> PickCards => (List<WeaponInfo>)typeof(CEquipmentSelectionScreen).GetField("mlEquipmentAllowed", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(picker);

        private object PickSelected => typeof(CEquipmentSelectionScreen).GetField("mpSelectedStats", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(picker);

        /// <summary>Enter on a card chooses it at once: it is selected and Continue is pressed.</summary>
        [Fact]
        public void EnterOnACardChoosesItAtOnce()
        {
            game.meGameState = EGameState.GS_Ranged;
            Navigator.SetContext(Picker("Select weapon.", true, Item("Item_Pistol_Name", "G")), announce: false);
            Navigator.Focused.Activate();
            Assert.Same(PickCards[0], PickSelected);
            Assert.Same(pickContinue, Unity.Clicked.Single());
        }

        /// <summary>Discarding takes two Enters on the same card: the first selects and says what the second does.</summary>
        [Fact]
        public void DiscardingTakesASecondEnter()
        {
            game.meGameState = EGameState.GS_LoseEquipment;
            Navigator.SetContext(Picker("Select an Item to discard.", false, Item("Item_Laser_Name", "D"), Item("Item_Rope_Name", "D")), announce: false);
            // The game may have selected the last card used already: the first Enter still only selects.
            FakeGame.SetField(picker, "mpSelectedStats", PickCards[0]);
            Navigator.Focused.Activate();
            Assert.Empty(Unity.Clicked);
            Assert.Equal(TextUtil.Join(Loc.Get("state_selected"), Loc.Get("eq_confirm_discard", "Laser")), LastSpoken);
            // Another card: again only selected.
            Navigator.Move(1);
            Navigator.Focused.Activate();
            Assert.Empty(Unity.Clicked);
            Assert.Same(PickCards[1], PickSelected);
            Navigator.Focused.Activate();
            Assert.Same(pickContinue, Unity.Clicked.Single());
            Assert.Contains(Loc.Get("keys_confirm_card"), Navigator.Context.HelpLines(Navigator.Items));
        }

        /// <summary>Reloading: the game leaves an old question on screen; the picker says the real one.</summary>
        [Fact]
        public void ReloadingSaysItsOwnQuestion()
        {
            game.meGameState = EGameState.GS_RestReload;
            var screen = Picker("Select an Item to discard.", false, Item("Item_Pistol_Name", "G"));
            Assert.StartsWith(Loc.Get("eq_ask_reload"), screen.Intro());
        }

        /// <summary>Using an item on a cleared card: the game shows the C.A.T.S question, the picker says "Select item".</summary>
        [Fact]
        public void AnItemOnAClearedCardIsNotTheCatsQuestion()
        {
            game.meGameState = EGameState.GS_EndCard;
            var screen = Picker("Select Gun to attach C.A.T.S to.", false, Item("Item_Laser_Name", "D"));
            Assert.Equal(Game.G.Text("EquipmentSelect_SelectItemText"), screen.Question());
            Assert.StartsWith("Select item.", screen.Question());
        }

        /// <summary>
        /// After choosing C.A.T.S the game asks for the weapon on the same screen without writing the new question:
        /// the new cards and the C.A.T.S question are said.
        /// </summary>
        [Fact]
        public void TheCatsQuestionIsSaidWhenTheCardsChange()
        {
            game.meGameState = EGameState.GS_Item;
            EquipmentPickScreen screen = Picker("Select item.", true, Item("Item_Laser_Name", "D"));
            Navigator.SetContext(screen, announce: false);
            TakeSpeech();
            game.meGameState = EGameState.GS_AttachCATS;
            FakeGame.SetField(picker, "mlEquipmentAllowed", new List<WeaponInfo> { new WeaponInfo(Item("Item_Pistol_Name", "G")) });
            screen.Tick();
            Assert.StartsWith("Select Gun to attach C.A.T.S to.", LastSpoken);
            Assert.Contains("Pistol", LastSpoken);
        }

        /// <summary>
        /// The same change while one of the mod's lists is open over the cards: the question is said when the list closes,
        /// and only when it changed.
        /// </summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void AQuestionThatCameUnderAListIsSaidWhenItCloses(bool changes)
        {
            game.meGameState = EGameState.GS_Item;
            Navigator.SetContext(Picker("Select item.", true, Item("Item_Laser_Name", "D"), Item("Item_Rope_Name", "D")), announce: false);
            Navigator.Move(1);
            AccessController.InjectKey(KeyCode.F2, false, false);
            Navigator.Tick();
            if (changes)
            {
                game.meGameState = EGameState.GS_AttachCATS;
                FakeGame.SetField(picker, "mlEquipmentAllowed", new List<WeaponInfo> { new WeaponInfo(Item("Item_Pistol_Name", "G")) });
            }
            TakeSpeech();
            AccessController.InjectKey(KeyCode.Escape, false, false);
            Navigator.Tick();
            Assert.Equal(Loc.Get("panel_closed"), Spoken[0]);
            Assert.Contains(changes ? "Pistol" : "Rope", LastSpoken);
            Assert.Equal(changes ? 3 : 2, Spoken.Count);
            if (changes) Assert.StartsWith("Select Gun to attach C.A.T.S to.", Spoken[1]);
        }

        /// <summary>The tabs of your own cards say no cost; Right goes to the first tab when every kind is shown.</summary>
        [Fact]
        public void YourOwnCardsTabsHaveNoCostAndSwitchWithTheArrows()
        {
            game.meGameState = EGameState.GS_LoseEquipment;
            Navigator.SetContext(Picker("Select an Item to discard.", false, Item("Item_Laser_Name", "D")), announce: false);
            Assert.Equal(Loc.Get("tab_own", "Gun"), Navigator.Items.Single(i => i.Key == "tabG").Speak());
            Assert.True(Navigator.Context.HandleKey(KeyCode.RightArrow, false, false));
            Assert.Same(pickTabs[0], Unity.Clicked.Single());
            Assert.Contains(Loc.Get("keys_tabs"), Navigator.Context.HelpLines(Navigator.Items));
        }

        /// <summary>
        /// The cards of another tab are said by the switch, with the arrows or with Enter on a tab, and not a second time as
        /// cards the game changed; a change by the game after it still is.
        /// </summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void SwitchingTabsOnYourOwnCardsIsSaidOnce(bool withArrow)
        {
            game.meGameState = EGameState.GS_LoseEquipment;
            EquipmentPickScreen screen = Picker("Select an Item to discard.", false, Item("Item_Laser_Name", "D"));
            for (int i = 0; i < 6; i++)
            {
                Unity.OnClick(pickTabs[i], () =>
                {
                    FakeGame.SetField(picker, "mlEquipmentAllowed", new List<WeaponInfo> { new WeaponInfo(Item("Item_Pistol_Name", "G")) });
                    FakeGame.SetField(picker, "mlAllowedCodes", new List<string> { "G" });
                });
            }
            Navigator.SetContext(screen, announce: false);
            TakeSpeech();
            if (withArrow) Assert.True(screen.HandleKey(KeyCode.RightArrow, false, false));
            else Navigator.Items.Single(i => i.Key == "tabG").Activate();
            Assert.Contains("Gun", Assert.Single(Spoken));
            TakeSpeech();
            screen.Tick();
            Assert.Empty(Spoken);
            FakeGame.SetField(picker, "mlEquipmentAllowed", new List<WeaponInfo> { new WeaponInfo(Item("Item_Laser_Name", "D")) });
            screen.Tick();
            Assert.Contains("Laser", LastSpoken);
        }

        /// <summary>
        /// The Enter key on a tab, in the shop and on your own cards: the press says the tab and its cards, and the tab is
        /// not read again because it now ends in "current". Pressed through the keyboard, with the frames after it.
        /// </summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void TheEnterKeyOnATabSaysItOnce(bool inShop)
        {
            StatsEquipmentBase laser = Item("Item_Laser_Name", "D"), pistol = Item("Item_Pistol_Name", "G");
            ScreenContext screen = inShop ? (ScreenContext)Shop(true, false, laser) : Picker("Select an Item to discard.", false, laser);
            // The shop's tabs are in the order of the game's codes, C D G H W S, as the picker's are.
            Unity.OnClick(inShop ? radios[2] : pickTabs[2], () =>
            {
                if (inShop) shop.mlEquipmentCards = new List<StatsEquipmentBase> { pistol };
                else FakeGame.SetField(picker, "mlEquipmentAllowed", new List<WeaponInfo> { new WeaponInfo(pistol) });
                FakeGame.SetField(inShop ? (object)shop : picker, "mlAllowedCodes", new List<string> { "G" });
            });
            Navigator.SetContext(screen, announce: false);
            Assert.True(Navigator.FocusKey("tabG", speak: false));
            TakeSpeech();
            AccessController.InjectKey(KeyCode.Return, false, false);
            for (int i = 0; i < 10; i++)
            {
                Wait(0.1f);
                Navigator.Tick();
            }
            Assert.Contains("Gun", Assert.Single(Spoken));
            Assert.EndsWith(Loc.Get("tab_current"), Navigator.Focused.Speak());
        }

        /// <summary>Where the game allows no tabs, the arrows are not taken and F1 does not name them.</summary>
        [Fact]
        public void LockedPickersHaveNoTabs()
        {
            game.meGameState = EGameState.GS_Ranged;
            Navigator.SetContext(Picker("Select weapon.", true, Item("Item_Pistol_Name", "G")), announce: false);
            Assert.False(Navigator.Context.HandleKey(KeyCode.RightArrow, false, false));
            Assert.False(Navigator.Context.HandleKey(KeyCode.P, false, false));
            List<string> lines = Navigator.Context.HelpLines(Navigator.Items);
            Assert.Equal(new[] { Loc.Get("keys_cards_move"), Loc.Get("keys_choose_card"), Loc.Get("keys_select_card"), Loc.Get("keys_card_details") }, lines);
        }

        /// <summary>Your cards opened from the board (no Continue) are only read: Enter chooses nothing and F1 says only I.</summary>
        [Fact]
        public void TheBoardsEquipmentCardsAreOnlyRead()
        {
            game.meGameState = EGameState.GS_EndCard;
            EquipmentPickScreen screen = Picker("Electric items use yellow icon.", true, Item("Item_Laser_Name", "D"));
            Unity.Hide(pickContinue);
            Navigator.SetContext(screen, announce: false);
            Assert.Null(Navigator.Focused.Activate);
            Assert.DoesNotContain(Loc.Get("keys_choose_card"), screen.HelpLines(Navigator.Items));
            Assert.Contains(Loc.Get("keys_card_details"), screen.HelpLines(Navigator.Items));
        }

        /// <summary>The game's selected card is set whole or not at all: when its object cannot be set, its data is put back.</summary>
        [Fact]
        public void ASelectionIsSetWholeOrNotAtAll()
        {
            Picker("Select weapon.", true, Item("Item_Pistol_Name", "G"), Item("Item_Laser_Name", "D"));
            FakeGame.SetField(picker, "mpSelectedStats", PickCards[0]);
            // The game keeps an EquipmentCard there: a text does not fit.
            Assert.False(CardListScreen.SetSelection(picker, PickCards[1], "not a card"));
            Assert.Same(PickCards[0], PickSelected);
            Assert.True(CardListScreen.SetSelection(picker, PickCards[1], null));
            Assert.Same(PickCards[1], PickSelected);
        }

        // ---------------- The house card picker ----------------

        private CCardSelectScreen cardSelect;
        private GameObject cardContinue;
        private HouseCard[] houseCards;

        private CardPickScreen Cards(bool setsEnemy, params StatsCardBase[] cards)
        {
            GameObject root = Unity.Object("CardSelect");
            cardSelect = Unity.Add<CCardSelectScreen>(root);
            cardSelect.mlHouseCards = new List<StatsCardBase>(cards);
            FakeGame.SetField(cardSelect, "mbSetCombatCard", setsEnemy);
            FakeGame.SetField(cardSelect, "mbRequiresSelect", setsEnemy);
            FakeGame.SetField(cardSelect, "mpTitleText", Label(root, setsEnemy ? "Select enemy." : "Remote Camera"));
            FakeGame.SetField(cardSelect, "mpInfoText", Label(root, "Select an enemy to fight."));
            cardContinue = Unity.Object("Button_Continue", root);
            FakeGame.SetField(cardSelect, "mpContinue", cardContinue);
            // The carousel shows the first two cards.
            houseCards = new HouseCard[System.Math.Min(2, cards.Length)];
            var objects = new GameObject[houseCards.Length];
            for (int i = 0; i < houseCards.Length; i++)
            {
                objects[i] = Unity.Object("Card" + i, root);
                houseCards[i] = Unity.Add<HouseCard>(objects[i]);
                houseCards[i].mpStatsCard = cards[i];
                houseCards[i].mpHighlight = Unity.Object("Highlight", objects[i]);
            }
            FakeGame.SetField(cardSelect, "mpCards", objects);
            return new CardPickScreen(root);
        }

        private static StatsCardBase Enemy(string name, string id)
        {
            return new StatsEnemy { Name = name, Identifier = id, Class = "Enemy", Type = "Zombie", Rating = 3 };
        }

        private object CardSelected => typeof(CCardSelectScreen).GetField("mpSelectedStats", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(cardSelect);

        /// <summary>The game's highlight moves with the focus from card to card, and stays on the selected card on a button.</summary>
        [Fact]
        public void TheEnemyHighlightFollowsTheFocus()
        {
            CardPickScreen screen = Cards(true, Enemy("Enemy_Zombie_Name", "Zombie01"), Enemy("Enemy_Mutant_Name", "Mutant01"));
            var lit = new Dictionary<GameObject, bool>(new RefEq());
            screen.ShowForTests = (go, on) => lit[go] = on;
            Navigator.SetContext(screen, announce: false);
            screen.Tick();
            Assert.True(lit[houseCards[0].mpHighlight]);
            Assert.False(lit[houseCards[1].mpHighlight]);
            Navigator.Move(1);
            screen.Tick();
            Assert.False(lit[houseCards[0].mpHighlight]);
            Assert.True(lit[houseCards[1].mpHighlight]);
            // Space selects the second; on the question (no card) the highlight shows the selection.
            Navigator.ToggleFocused();
            Assert.Same(cardSelect.mlHouseCards[1], CardSelected);
            Navigator.Home();
            screen.Tick();
            Assert.True(lit[houseCards[1].mpHighlight]);
            Assert.False(lit[houseCards[0].mpHighlight]);
        }

        /// <summary>Enter on an enemy selects it and presses Continue at once.</summary>
        [Fact]
        public void EnterOnAnEnemyFightsIt()
        {
            Navigator.SetContext(Cards(true, Enemy("Enemy_Zombie_Name", "Zombie01"), Enemy("Enemy_Mutant_Name", "Mutant01")), announce: false);
            Navigator.Move(1);
            Navigator.Focused.Activate();
            Assert.Same(cardSelect.mlHouseCards[1], CardSelected);
            Assert.Same(cardContinue, Unity.Clicked.Single());
        }

        /// <summary>The Remote Camera's cards: the first Enter says a second one ends the look, the second presses Continue.</summary>
        [Fact]
        public void TheRemoteCamerasCardsTakeASecondEnter()
        {
            CardPickScreen screen = Cards(false, Enemy("Enemy_Zombie_Name", "Zombie01"), Enemy("Enemy_Mutant_Name", "Mutant01"));
            Navigator.SetContext(screen, announce: false);
            Assert.Equal("Remote Camera", screen.Title());
            Navigator.Focused.Activate();
            Assert.Empty(Unity.Clicked);
            Assert.Equal(Loc.Get("card_confirm_peek"), LastSpoken);
            Navigator.Focused.Activate();
            Assert.Same(cardContinue, Unity.Clicked.Single());
            Assert.Contains(Loc.Get("keys_confirm_card"), screen.HelpLines(Navigator.Items));
        }

        /// <summary>The enemy picker's F1: moving, choosing, selecting and details; no Escape without a Cancel button.</summary>
        [Fact]
        public void TheEnemyPickersF1()
        {
            CardPickScreen screen = Cards(true, Enemy("Enemy_Zombie_Name", "Zombie01"), Enemy("Enemy_Mutant_Name", "Mutant01"));
            Navigator.SetContext(screen, announce: false);
            Assert.Equal(new[] { Loc.Get("keys_cards_move"), Loc.Get("keys_choose_card"), Loc.Get("keys_select_card"), Loc.Get("keys_card_details") },
                screen.HelpLines(Navigator.Items));
        }

        private sealed class RefEq : IEqualityComparer<GameObject>
        {
            public bool Equals(GameObject a, GameObject b)
            {
                return ReferenceEquals(a, b);
            }

            public int GetHashCode(GameObject o)
            {
                return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o);
            }
        }
    }
}
