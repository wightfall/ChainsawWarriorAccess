using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CWAccess.Audio;
using CWAccess.Game;
using CWAccess.Patches;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// What the game's own events make the mod say: the message box, a new card face down, a card turned over, a new
    /// opponent, tutorial boxes and the warning an item gives about the face-down card; and the mod still starts when
    /// some of its patches no longer fit the game.
    /// </summary>
    public class PatchTests : ModTest
    {
        private readonly CGame game;
        private readonly HouseCard houseCard;

        public PatchTests()
        {
            game = FakeGame.Start();
            FakeGame.Texts(
                "Enemy_Ghoul_Name", "Ghoul",
                "Enemy_Ghoul_Text", "Ghouls fight to the death.",
                "Enemy_Zombie_Name", "Wandering Zombie",
                "Item_SonicAmplifier_Name", "Sonic Amplifier");
            houseCard = Unity.Add<HouseCard>(Unity.Object("HouseCard"));
            game.mpHouseCard = houseCard;
        }

        private static StatsCardBase Ghoul()
        {
            return new StatsEnemy { Name = "Enemy_Ghoul_Name", Type = "Mutant", Class = "Enemy", Rating = 5, Escape = true, CardText = "Enemy_Ghoul_Text", CardBack = "Corridor" };
        }

        private static StatsCardBase Zombie()
        {
            return new StatsEnemy { Name = "Enemy_Zombie_Name", Type = "Zombie", Class = "Enemy", Rating = 2, Escape = true, CardBack = "Corridor" };
        }

        /// <summary>A Sonic Amplifier with one use, which works on zombies before the card is turned over and shows a warning.</summary>
        private static WeaponInfo SonicAmplifier()
        {
            return new WeaponInfo(new StatsObject
            {
                Name = "Item_SonicAmplifier_Name",
                Code = "D",
                Uses = 1,
                CardTypes = new List<string> { "Item" },
                CardEffects = new List<CardEffect> { new CardEffect { IAbility = "Back", IEnemies = new List<string> { "Zombie" } } },
                DetectionFX = "FX_Threat",
            });
        }

        /// <summary>A new card lies face down in a corridor, as CGame.SetCard leaves it.</summary>
        private void SetCard(StatsCardBase card)
        {
            game.meGameState = EGameState.GS_SetCard;
            game.mpCurrentCard = game.mpCurrentCombat = card;
            game.mlCurrentCombat = new List<StatsCardBase> { card };
            FakeGame.SetField(game, "mbCardIsEscapeable", card.Class == "Enemy" && card.Escape);
            SetCardPatch.Postfix(game);
        }

        // ---------------- Message box ----------------

        /// <summary>Each game message is said and kept in the game log; its time is remembered.</summary>
        [Fact]
        public void AGameMessageIsSaidLoggedAndTimed()
        {
            Wait(5);
            MessageBoxPatch.Postfix("You enter the building.", "", "Round 2");
            Assert.Equal("You enter the building. Round 2", LastSpoken);
            Assert.Equal("You enter the building. Round 2", MessageBoxPatch.Last);
            Assert.Equal("You enter the building. Round 2", GameLog.Entries.Last());
            Assert.Equal(105f, MessageBoxPatch.LastTime);
        }

        /// <summary>An empty message box says nothing.</summary>
        [Fact]
        public void AnEmptyMessageSaysNothing()
        {
            MessageBoxPatch.Postfix("", null, " ");
            Assert.Empty(Spoken);
            Assert.Empty(GameLog.Entries);
            Assert.Equal(-10f, MessageBoxPatch.LastTime);
        }

        // ---------------- New card, card turned over ----------------

        /// <summary>A new face-down card says its room and plays the room cue; nothing is turned over yet.</summary>
        [Fact]
        public void ANewCardSaysItsRoom()
        {
            FlipCardPatch.Flipped = true;
            SetCard(Ghoul());
            Assert.False(FlipCardPatch.Flipped);
            Assert.Equal(new[] { "Room: Corridor" }, Spoken);
            Assert.Equal("Room: Corridor", GameLog.Entries.Last());
            Assert.Equal(new[] { Cue.Room }, Cues);
        }

        /// <summary>The room setting silences the speech only: the room is still logged and cued.</summary>
        [Fact]
        public void WithRoomsOffTheRoomIsOnlyLoggedAndCued()
        {
            Settings.AnnounceRoom.Value = false;
            SetCard(Ghoul());
            Assert.Empty(Spoken);
            Assert.Equal("Room: Corridor", GameLog.Entries.Last());
            Assert.Equal(new[] { Cue.Room }, Cues);
        }

        /// <summary>
        /// Escaping the building sets one more card and reshuffles the deck at once: that card is never met, so its room
        /// is not said (before, "Room: Room" came just before "You have escaped the building").
        /// </summary>
        [Fact]
        public void TheCardSetWhileEscapingTheBuildingIsNotAnnounced()
        {
            FlipCardPatch.Flipped = true;
            game.meGameState = EGameState.GS_EndCard;
            game.mpCurrentCard = Ghoul();
            SetCardPatch.Postfix(game);
            Assert.False(FlipCardPatch.Flipped);
            Assert.Empty(Spoken);
            Assert.Empty(GameLog.Entries);
            Assert.Empty(Cues);
        }

        /// <summary>Turning a card over says the whole card, with the cues of a turned card and an enemy, and logs it.</summary>
        [Fact]
        public void TurningACardOverSaysTheWholeCard()
        {
            StatsCardBase ghoul = Ghoul();
            SetCard(ghoul);
            TakeSpeech();
            houseCard.mpStatsCard = ghoul;
            FlipCardPatch.Postfix(game);
            string full = "Ghoul, mutant. Hand-to-hand rating 5. You can escape from it after the first round of hand-to-hand. Ghouls fight to the death.";
            Assert.True(FlipCardPatch.Flipped);
            Assert.Equal(new[] { full }, Spoken);
            Assert.Equal(full, GameLog.Entries.Last());
            Assert.Equal(new[] { Cue.CardTurn, Cue.Enemy }, Cues);
        }

        /// <summary>With the whole-card setting off only the short line is said; the log still keeps the whole card.</summary>
        [Fact]
        public void WithTheWholeCardOffTheShortLineIsSaid()
        {
            Settings.FullCardOnTurn.Value = false;
            StatsCardBase ghoul = Ghoul();
            SetCard(ghoul);
            TakeSpeech();
            houseCard.mpStatsCard = ghoul;
            FlipCardPatch.Postfix(game);
            Assert.Equal(new[] { "Ghoul, mutant, hand-to-hand 5" }, Spoken);
            Assert.StartsWith("Ghoul, mutant. Hand-to-hand rating 5.", GameLog.Entries.Last());
        }

        /// <summary>Without a house card on the board (or one already destroyed), nothing is said.</summary>
        [Fact]
        public void WithoutAHouseCardNothingIsSaid()
        {
            houseCard.mpStatsCard = Ghoul();
            Unity.Destroy(houseCard);
            FlipCardPatch.Postfix(game);
            game.mpHouseCard = null;
            FlipCardPatch.Postfix(game);
            Assert.True(FlipCardPatch.Flipped);
            Assert.Empty(Spoken);
            Assert.Empty(Cues);
        }

        // ---------------- New opponent ----------------

        /// <summary>
        /// A wandering zombie that turns up in an empty room is said with the room's rule: no escape, even though the
        /// zombie's own card allows it.
        /// </summary>
        [Fact]
        public void AWanderingZombieInAnEmptyRoomIsSaidWithoutEscape()
        {
            SetCard(new StatsCardBase { Class = "Empty", CardBack = "Corridor" });
            TakeSpeech();
            StatsCardBase zombie = Zombie();
            game.mpCurrentCombat = zombie;
            HouseCardPatch.Postfix(houseCard, zombie, true);
            Assert.Equal(new[] { "Wandering Zombie, enemy. Hand-to-hand rating 2. No escape" }, Spoken);
            Assert.Equal("Wandering Zombie, enemy. Hand-to-hand rating 2. No escape", GameLog.Entries.Last());
            Assert.Equal(new[] { Cue.Enemy }, Cues);
        }

        /// <summary>A wandering zombie that joins a fight the player may escape from can be escaped too.</summary>
        [Fact]
        public void AWanderingZombieInAnEscapableFightCanBeEscaped()
        {
            SetCard(Ghoul());
            TakeSpeech();
            HouseCardPatch.Postfix(houseCard, Zombie(), true);
            Assert.Contains("You can escape from it after the first round of hand-to-hand", LastSpoken);
        }

        /// <summary>
        /// Cards drawn on card screens, the card just turned over (said by the turn itself) and cards set face down are
        /// not said as new opponents.
        /// </summary>
        [Fact]
        public void OnlyANewOpponentOnTheBoardIsSaid()
        {
            StatsCardBase ghoul = Ghoul();
            SetCard(ghoul);
            TakeSpeech();
            HouseCardPatch.Postfix(Unity.Add<HouseCard>(Unity.Object("HouseCard(Clone)")), Zombie(), true);
            HouseCardPatch.Postfix(houseCard, Zombie(), false);
            HouseCardPatch.Postfix(houseCard, ghoul, true);
            HouseCardPatch.Postfix(houseCard, null, true);
            Assert.Empty(Spoken);
            Assert.Empty(Cues);
        }

        // ---------------- Tutorial boxes ----------------

        /// <summary>A tutorial box is said without the numbers of its pictures or repeated lines, and kept to be read again.</summary>
        [Fact]
        public void ATutorialBoxIsSaidAndKept()
        {
            TutorialBoxPatch.Read(new[] { "(A) Clock.", "12", "(A) Clock.", "  ", "(B) Day and night." });
            Assert.Equal(new[] { "(A) Clock. (B) Day and night." }, Spoken);
            Assert.Equal("(A) Clock. (B) Day and night.", GameLog.Entries.Last());
            Assert.Equal("(A) Clock. (B) Day and night.", TutorialBoxPatch.Current);
            TutorialBoxPatch.Postfix(null, true);
            Assert.Equal(string.Empty, TutorialBoxPatch.Current);
        }

        /// <summary>With tutorial boxes off, a box is not said but still goes into the game log (L reads it again).</summary>
        [Fact]
        public void WithTutorialsOffATutorialBoxIsOnlyLogged()
        {
            Settings.ReadTutorials.Value = false;
            TutorialBoxPatch.Read(new[] { "(C) Escape symbol." });
            Assert.Empty(Spoken);
            Assert.Equal("(C) Escape symbol.", GameLog.Entries.Last());
        }

        /// <summary>Lone numbers, signs and fractions belong to the pictures; words with numbers are read.</summary>
        [Fact]
        public void LoneNumbersAreNotRead()
        {
            Assert.True(TutorialBoxPatch.IsNumber("12"));
            Assert.True(TutorialBoxPatch.IsNumber("+2"));
            Assert.True(TutorialBoxPatch.IsNumber("3 - 4"));
            Assert.True(TutorialBoxPatch.IsNumber("1/2"));
            Assert.False(TutorialBoxPatch.IsNumber("2 wounds"));
            Assert.False(TutorialBoxPatch.IsNumber("A"));
        }

        // ---------------- Warning about the face-down card ----------------

        /// <summary>
        /// When the game shows a detector's warning before the card is turned over, the player hears it once, after the
        /// room, and it is kept in the game log; a new card can warn again, even the same card met again.
        /// </summary>
        [Fact]
        public void ADetectorsWarningIsSaidOncePerCard()
        {
            game.mpPlayer.mpEquipment.Add(SonicAmplifier());
            StatsCardBase zombie = Zombie();
            SetCard(zombie);
            game.meGameState = EGameState.GS_PreAction;
            FaceDownWarningPatch.Postfix(game);
            const string warning = "Sonic Amplifier warning: use it before you turn over the card";
            Assert.Equal(new[] { "Room: Corridor", warning }, Spoken);
            Assert.Equal(warning, GameLog.Entries.Last());

            Wait(5);
            FaceDownWarningPatch.Postfix(game);
            Assert.Equal(2, Spoken.Count);

            Wait(5);
            SetCard(zombie);
            game.meGameState = EGameState.GS_PreAction;
            FaceDownWarningPatch.Postfix(game);
            Assert.Equal(new[] { "Room: Corridor", warning, "Room: Corridor", warning }, Spoken);
        }

        /// <summary>Nothing is said when the game shows no warning: no detector, or another state than waiting for the turn.</summary>
        [Fact]
        public void NoWarningIsSaidWhenTheGameShowsNone()
        {
            SetCard(Zombie());
            TakeSpeech();
            GameLog.Clear();
            game.meGameState = EGameState.GS_PreAction;
            FaceDownWarningPatch.Postfix(game);
            game.mpPlayer.mpEquipment.Add(SonicAmplifier());
            game.meGameState = EGameState.GS_Responce;
            FaceDownWarningPatch.Postfix(game);
            Assert.Empty(Spoken);
            Assert.Empty(GameLog.Entries);
        }

        // ---------------- Starting the patches ----------------

        private sealed class FirstPatch
        {
        }

        private sealed class BrokenPatch
        {
        }

        private sealed class OtherBrokenPatch
        {
        }

        /// <summary>
        /// Each patch is put in on its own: one that no longer fits the game does not stop the others. Each failure is
        /// logged, and the player is told once that some features are unavailable.
        /// </summary>
        [Fact]
        public void APatchThatFailsDoesNotStopTheOthers()
        {
            string dir = TestPaths.NewTempDir();
            try
            {
                Log.Init(dir);
                var tried = new List<Type>();
                List<string> failed = Patcher.Apply(new[] { typeof(BrokenPatch), typeof(FirstPatch), typeof(OtherBrokenPatch) }, t =>
                {
                    tried.Add(t);
                    if (t != typeof(FirstPatch)) throw new InvalidOperationException("no such method");
                });
                Assert.Equal(new[] { typeof(BrokenPatch), typeof(FirstPatch), typeof(OtherBrokenPatch) }, tried);
                Assert.Equal(new[] { "BrokenPatch", "OtherBrokenPatch" }, failed);
                Assert.Equal(new[] { Loc.Get("mod_patches_failed") }, Spoken);
                string[] log = LogTests.ReadLines(Log.Path);
                Assert.Single(log, l => l.Contains("[Error] Patch BrokenPatch failed"));
                Assert.Single(log, l => l.Contains("[Error] Patch OtherBrokenPatch failed"));
                Assert.Single(log, l => l.Contains("[Info] Harmony patches applied: 1 of 3; failed: BrokenPatch, OtherBrokenPatch"));
            }
            finally
            {
                Log.ResetForTests();
                Directory.Delete(dir, true);
            }
        }

        /// <summary>When every patch fits, nothing is said.</summary>
        [Fact]
        public void NothingIsSaidWhenEveryPatchFits()
        {
            Assert.Empty(Patcher.Apply(new[] { typeof(FirstPatch) }, t => { }));
            Assert.Empty(Spoken);
        }

        /// <summary>Every patch class of the mod is put in, and only those.</summary>
        [Fact]
        public void EveryPatchClassOfTheModIsFound()
        {
            List<Type> classes = Patcher.PatchClasses(typeof(Patcher).Assembly);
            Assert.Contains(typeof(MessageBoxPatch), classes);
            Assert.Contains(typeof(PlayerDicePatch), classes);
            Assert.Contains(typeof(FlipCardPatch), classes);
            Assert.Contains(typeof(FaceDownWarningPatch), classes);
            Assert.DoesNotContain(typeof(Dice), classes);
            Assert.DoesNotContain(typeof(Patcher), classes);
        }
    }
}
