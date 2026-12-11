using System.Collections.Generic;
using System.Linq;
using CWAccess.Game;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// What the player hears about the cards: the room on the back of a house card, the short line and the whole front
    /// of an enemy, a trap or a safe room, whether an enemy can be escaped, the warning an item gives about the face-down
    /// card, and each piece of equipment with its state, cost and the numbers it needs to hit.
    /// </summary>
    public class CardTextTests : ModTest
    {
        private readonly CGame game;

        public CardTextTests()
        {
            game = FakeGame.Start();
            FakeGame.Texts(
                "Enemy_Ghoul_Name", "Ghoul",
                "Enemy_Ghoul_Text", "Ghouls fight to the death.",
                "Enemy_ZombieDog_Name", "Zombie Dog",
                "Enemy_Agent_Name", "Chaos Agent",
                "Trap_Pit_Name", "Pit",
                "Trap_Pit_Text", "Lose 1 endurance.",
                "Item_SonicAmplifier_Name", "Sonic Amplifier",
                "Item_Medikit_Name", "Medikit",
                "Item_Medikit_Text", "Heals 2 wounds.",
                "Weapon_Shotgun_Name", "Shotgun",
                "Weapon_Shotgun_Text", "Fires twice.");
            FakeGame.Equipment(
                new StatsEquipmentType { Code = "G", Name = "Gun", Cost = 2 },
                new StatsEquipmentType { Code = "D", Name = "Device", Cost = 3 },
                new StatsEquipmentType { Code = "X", Name = "[ff0000]Extra[-]", Cost = 1 });
        }

        private static StatsCardBase Enemy(string name, string type, int rating, bool escape = true, string text = null)
        {
            return new StatsEnemy { Name = name, Type = type, Class = "Enemy", Rating = rating, Escape = escape, CardText = text, CardBack = "Corridor" };
        }

        /// <summary>The Sonic Amplifier as the game knows it: an item with one use that works on zombies before the card is turned over.</summary>
        private static StatsObject SonicAmplifier(string warningPicture = "FX_Threat")
        {
            return new StatsObject
            {
                Name = "Item_SonicAmplifier_Name",
                Code = "D",
                Uses = 1,
                CardTypes = new List<string> { "Item" },
                CardEffects = new List<CardEffect> { new CardEffect { IAbility = "Back", IEnemies = new List<string> { "Zombie" } } },
                DetectionFX = warningPicture,
            };
        }

        /// <summary>The player hears the room on the back of a face-down card, even one the mod has no name for.</summary>
        [Fact]
        public void TheBackOfACardSaysItsRoom()
        {
            Assert.Equal("Room: Corridor", CardText.Room(new StatsCardBase { CardBack = "Corridor" }));
            Assert.Equal("Room: Boiler Room", CardText.Room(new StatsCardBase { CardBack = "Boiler_Room" }));
            Assert.Equal("Room: unknown room", CardText.Room(new StatsCardBase()));
            Assert.Equal(string.Empty, CardText.Room(null));
        }

        /// <summary>The short line of an enemy gives its name, its kind and the hand-to-hand rating printed on the card.</summary>
        [Fact]
        public void AnEnemyWithAHandToHandRatingSaysItInItsShortLine()
        {
            Assert.Equal("Ghoul, mutant, hand-to-hand 5", CardText.Short(Enemy("Enemy_Ghoul_Name", "Mutant", 5)));
        }

        /// <summary>An enemy whose card prints no rating is not said to have "hand-to-hand 0".</summary>
        [Fact]
        public void AnEnemyWithoutARatingDoesNotSayHandToHandZero()
        {
            StatsCardBase dog = Enemy("Enemy_ZombieDog_Name", "Zombie", 0);
            Assert.Equal("Zombie Dog, enemy", CardText.Short(dog));
            Assert.Equal("Zombie Dog, enemy. You can escape from it after the first round of hand-to-hand", CardText.Full(dog, true));
        }

        /// <summary>The kind is not said twice when the name already says it.</summary>
        [Fact]
        public void AnEnemyNamedAfterItsKindIsJustCalledAnEnemy()
        {
            Assert.Equal("Chaos Agent, enemy, hand-to-hand 4", CardText.Short(Enemy("Enemy_Agent_Name", "ChaosAgent", 4)));
        }

        /// <summary>The whole enemy card gives the rating, whether it can be escaped and its special rule.</summary>
        [Fact]
        public void TheWholeEnemyCardSaysItsRatingItsEscapeAndItsSpecialRule()
        {
            StatsCardBase ghoul = Enemy("Enemy_Ghoul_Name", "Mutant", 5, text: "Enemy_Ghoul_Text");
            Assert.Equal(
                "Ghoul, mutant. Hand-to-hand rating 5. You can escape from it after the first round of hand-to-hand. Ghouls fight to the death.",
                CardText.Full(ghoul, true));
            Assert.Equal("Ghoul, mutant. Hand-to-hand rating 5. No escape. Ghouls fight to the death.", CardText.Full(ghoul, false));
        }

        /// <summary>A trap is called a trap, in the short line and with its text on the whole card.</summary>
        [Fact]
        public void ATrapSaysTrapAndItsText()
        {
            var pit = new StatsTrap { Name = "Trap_Pit_Name", Class = "Trap", Type = "Pit", CardText = "Trap_Pit_Text" };
            Assert.Equal("Trap: Pit", CardText.Short(pit));
            Assert.Equal("Trap: Pit. Lose 1 endurance.", CardText.Full(pit, true));
        }

        /// <summary>A safe room without a name of its own is called by its kind, else by the card's identifier.</summary>
        [Fact]
        public void ASafeRoomWithoutANameIsCalledByItsKind()
        {
            Assert.Equal("Empty room", CardText.Short(new StatsCardBase { Class = "Empty", Identifier = "Other_Empty01" }));
            Assert.Equal("First aid", CardText.Full(new StatsCardBase { Class = "FirstAid", Identifier = "Other_FirstAid01" }, true));
            Assert.Equal("Strange Room", CardText.Short(new StatsCardBase { Class = "Strange", Identifier = "Strange_Room" }));
        }

        /// <summary>Without a card there is nothing to say.</summary>
        [Fact]
        public void NoCardSaysNothing()
        {
            Assert.Equal(string.Empty, CardText.Short(null));
            Assert.Equal(string.Empty, CardText.Full(null, true));
            Assert.False(CardText.EscapableNow(game, null));
            Assert.False(CardText.EscapableOnPicker(null));
        }

        /// <summary>
        /// An enemy can be escaped only when the house card turned over allows it, as the game offers Escape; its own
        /// flag does not decide it.
        /// </summary>
        [Fact]
        public void AnEnemyCanBeEscapedOnlyWhenTheCardTurnedOverAllowsIt()
        {
            StatsCardBase ghoul = Enemy("Enemy_Ghoul_Name", "Mutant", 5, escape: true);
            FakeGame.SetField(game, "mbCardIsEscapeable", true);
            Assert.True(CardText.EscapableNow(game, ghoul));
            FakeGame.SetField(game, "mbCardIsEscapeable", false);
            Assert.False(CardText.EscapableNow(game, ghoul));
        }

        /// <summary>A wandering zombie that turns up in an empty room cannot be escaped, whatever its own card shows.</summary>
        [Fact]
        public void AWanderingZombieInAnEmptyRoomCannotBeEscaped()
        {
            StatsCardBase zombie = Enemy("Enemy_ZombieDog_Name", "Zombie", 0, escape: true);
            game.mpCurrentCard = new StatsCardBase { Class = "Empty" };
            game.mpCurrentCombat = zombie;
            game.mlCurrentCombat = new List<StatsCardBase> { zombie };
            FakeGame.SetField(game, "mbCardIsEscapeable", false);
            Assert.False(CardText.EscapableNow(game, zombie));
            Assert.False(CardText.EscapableOnPicker(zombie));
        }

        /// <summary>Traps and rooms are never escaped: only enemies are.</summary>
        [Fact]
        public void OnlyEnemiesAreEscaped()
        {
            FakeGame.SetField(game, "mbCardIsEscapeable", true);
            var pit = new StatsTrap { Name = "Trap_Pit_Name", Class = "Trap", Escape = true };
            Assert.False(CardText.EscapableNow(game, pit));
            Assert.False(CardText.EscapableOnPicker(pit));
        }

        /// <summary>
        /// On a card screen, an enemy of the fight on the board follows the fight, and a card still in the deck (seen
        /// with the camera) is said with its own flag, as the game will use it when it is turned over.
        /// </summary>
        [Fact]
        public void OnACardScreenTheFightsEnemiesFollowTheFightAndDeckCardsTheirOwnFlag()
        {
            StatsCardBase fighting = Enemy("Enemy_Ghoul_Name", "Mutant", 5, escape: true);
            StatsCardBase inDeck = Enemy("Enemy_Agent_Name", "ChaosAgent", 4, escape: true);
            StatsCardBase cornered = Enemy("Enemy_ZombieDog_Name", "Zombie", 0, escape: false);
            game.mlCurrentCombat = new List<StatsCardBase> { fighting };
            FakeGame.SetField(game, "mbCardIsEscapeable", false);
            Assert.False(CardText.EscapableOnPicker(fighting));
            Assert.True(CardText.EscapableOnPicker(inDeck));
            Assert.False(CardText.EscapableOnPicker(cornered));
            FakeGame.SetField(game, "mbCardIsEscapeable", true);
            Assert.True(CardText.EscapableOnPicker(fighting));
        }

        /// <summary>
        /// While the card lies face down, a carried Sonic Amplifier that works against it gives its warning: the player
        /// is told to use it before turning the card over.
        /// </summary>
        [Fact]
        public void ACarriedDetectorWarnsAboutAFaceDownCardItWorksAgainst()
        {
            game.meGameState = EGameState.GS_PreAction;
            game.mpCurrentCard = game.mpCurrentCombat = Enemy("Enemy_ZombieDog_Name", "Zombie", 0);
            game.mpPlayer.mpEquipment.Add(new WeaponInfo(SonicAmplifier()));
            Assert.Equal("Sonic Amplifier warning: use it before you turn over the card", CardText.FaceDownWarning(game));
        }

        /// <summary>
        /// There is no warning once the card is turned over, against other kinds of cards, from an item used up or
        /// scrambled, or from an item that shows no warning (as the game shows none).
        /// </summary>
        [Fact]
        public void NoWarningWhenTheGameShowsNone()
        {
            game.meGameState = EGameState.GS_PreAction;
            game.mpCurrentCard = game.mpCurrentCombat = Enemy("Enemy_ZombieDog_Name", "Zombie", 0);
            var sonic = new WeaponInfo(SonicAmplifier());
            game.mpPlayer.mpEquipment.Add(sonic);

            game.meGameState = EGameState.GS_Responce;
            Assert.Null(CardText.FaceDownWarning(game));
            game.meGameState = EGameState.GS_PreAction;

            game.mpCurrentCombat = Enemy("Enemy_Ghoul_Name", "Mutant", 5);
            Assert.Null(CardText.FaceDownWarning(game));
            game.mpCurrentCombat = game.mpCurrentCard;

            sonic.mnWeaponUses = 0;
            Assert.Null(CardText.FaceDownWarning(game));
            sonic.mnWeaponUses = 1;

            sonic.mnRoundsDisabled = 2;
            Assert.Null(CardText.FaceDownWarning(game));
            sonic.mnRoundsDisabled = 0;

            sonic.mpEquipment.DetectionFX = null;
            Assert.Null(CardText.FaceDownWarning(game));
            Assert.Null(CardText.FaceDownWarning(null));
        }

        /// <summary>Scrambled equipment says how long it stays scrambled as the game's clock shows time (rounds of 30 seconds).</summary>
        [Fact]
        public void ScrambledEquipmentSaysTheGameTimeLeftAsTheClockShowsIt()
        {
            Assert.Equal("0:30", CardText.GameTime(1));
            Assert.Equal("1:00", CardText.GameTime(2));
            Assert.Equal("3:30", CardText.GameTime(7));
            var scanner = new WeaponInfo(new StatsObject { Name = "Item_SonicAmplifier_Name", Code = "D", Electrical = true }) { mnRoundsDisabled = 3 };
            Assert.Equal(new[] { "scrambled for another 1:30 of game time" }, CardText.State(scanner).ToArray());
            var medikit = new WeaponInfo(new StatsObject { Name = "Item_Medikit_Name", Code = "D" }) { mnRoundsDisabled = 3 };
            Assert.Empty(CardText.State(medikit));
        }

        /// <summary>A gun gives its category, its spare clips and its CATS sight; an item its uses left.</summary>
        [Fact]
        public void EquipmentSaysItsCategoryAndState()
        {
            var shotgun = new WeaponInfo(new StatsWeapon { Name = "Weapon_Shotgun_Name", Code = "G", CATS = true }) { mnClips = 2, mbCats = true };
            Assert.Equal("Shotgun, Gun. 2 spare clips. with CATS", CardText.EquipmentShort(shotgun));
            var medikit = new WeaponInfo(new StatsObject { Name = "Item_Medikit_Name", Code = "D", Uses = 3 }) { mnWeaponUses = 1 };
            Assert.Equal("Medikit, Device. 1 of 3 uses left", CardText.EquipmentShort(medikit));
            Assert.Equal(string.Empty, CardText.EquipmentShort(null));
        }

        /// <summary>The whole equipment card gives the cost, the state, the text, the numbers to hit and what kind of card it is.</summary>
        [Fact]
        public void TheWholeEquipmentCardSaysCostTextNumbersToHitAndFlags()
        {
            var medikit = new WeaponInfo(new StatsObject { Name = "Item_Medikit_Name", Code = "D", Uses = 2, Text = "Item_Medikit_Text", Discard = true, Electrical = true });
            Assert.Equal("Medikit, Device. Cost 3 points. 2 of 2 uses left. Heals 2 wounds. electrical, discarded after use", CardText.EquipmentFull(medikit, true));
            Assert.Equal("Medikit, Device. 2 of 2 uses left. Heals 2 wounds. electrical, discarded after use", CardText.EquipmentFull(medikit, false));
        }

        /// <summary>The numbers to hit are those printed on the card, lowered by a CATS sight and never below 0.</summary>
        [Fact]
        public void AGunSaysTheScoreItNeedsAgainstEachTarget()
        {
            var shotgun = new StatsWeapon
            {
                Name = "Weapon_Shotgun_Name", Code = "G", CATS = true, Text = "Weapon_Shotgun_Text",
                HitZombie = 7, HitChaosAgent = 8, HitDoor = 1, HitMeatMachine = 10, HitMutant = 11, HitRat = 12,
            };
            var w = new WeaponInfo(shotgun) { mbCats = true };
            Assert.Equal(
                "Score needed with 2 dice: zombies 5, chaos agents 6, doors 0, meat machines 8, mutants 9, rat packs 10",
                CardText.HitNumbers(w));
            Assert.Equal(
                "Shotgun, Gun. Cost 2 points. with CATS. Fires twice. "
                + "Score needed with 2 dice: zombies 5, chaos agents 6, doors 0, meat machines 8, mutants 9, rat packs 10. CATS sight attached",
                CardText.EquipmentFull(w, true));
            Assert.Equal(string.Empty, CardText.HitNumbers(new WeaponInfo(new StatsWeapon { Code = "H" })));
        }

        /// <summary>Categories have the mod's own names; one the mod does not know takes the game's name, else its code.</summary>
        [Fact]
        public void CategoriesHaveTheModsNamesElseTheGames()
        {
            Assert.Equal("Gun", CardText.CategoryName("G"));
            Assert.Equal("Clothing", CardText.CategoryName("C"));
            Assert.Equal("Extra", CardText.CategoryName("X"));
            Assert.Equal("Q", CardText.CategoryName("Q"));
            Assert.Equal(3, CardText.Cost(new StatsObject { Code = "D" }));
            Assert.Equal(0, CardText.Cost(new StatsObject { Code = "Q" }));
        }
    }
}
