using System.Collections.Generic;
using System.Linq;
using CWAccess.Audio;
using CWAccess.Game;
using CWAccess.Nav;
using CWAccess.Patches;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// What changes in a game is said by itself: wounds, endurance, venom, radiation, skills, points, equipment, the
    /// time, nightfall and the choices. Each change also plays its sound cue and goes into the game log (L), even when its
    /// announcement setting is off.
    /// </summary>
    public class GameWatcherTests : ModTest
    {
        public GameWatcherTests()
        {
            Loc.Use("en");
        }

        /// <summary>A game on the board (past character creation), watched since the last tick; nothing said yet.</summary>
        private CGame Playing()
        {
            CGame game = FakeGame.Start();
            game.meGameState = EGameState.GS_PreAction;
            PlayerStats p = game.mpPlayer;
            p.mnWounds = 10;
            p.mnWoundsMax = 12;
            p.mnEndurance = 20;
            p.mnHtH = 10;
            p.mnMarksman = 1;
            p.mnReflex = 9;
            p.mnEquipmentPoints = 0;
            p.mnCurrentTime = 100;
            p.meSkill = ESkillType.ST_Hiding;
            GameWatcher.Tick();
            TakeSpeech();
            return game;
        }

        /// <summary>A moment later, after the slower checks (equipment, choices) are due again.</summary>
        private void Step()
        {
            Wait(0.2f);
            GameWatcher.Tick();
        }

        /// <summary>A card of equipment as the player holds it.</summary>
        private static WeaponInfo Card(string name, int uses = 0)
        {
            return new WeaponInfo(new StatsEquipmentBase { Name = name, Uses = uses });
        }

        /// <summary>The stats of character creation as the game lists them (PlayerStats.CreatePlayer), in their order.</summary>
        private static List<Dictionary<string, string>> CreationStats()
        {
            var list = new List<Dictionary<string, string>>();
            string[] vars = { "Endurance", "InitialWoundsMax", "HtH", "InitialMarksman", "Reflex", "InitialSkill", "EquipmentPoints" };
            string[] titles = { "Endurance", "Wounds", "Hand-to-Hand", "Marksmanship", "Reflexes", "Skill", "Equipment" };
            for (int i = 0; i < vars.Length; i++) list.Add(new Dictionary<string, string> { ["var"] = vars[i], ["title"] = titles[i] });
            return list;
        }

        /// <summary>A new game in character creation, before the first roll, watched since the last tick.</summary>
        private CGame Creating()
        {
            CGame game = FakeGame.Start();
            game.meGameState = EGameState.GS_StatStart;
            game.mpPlayer.mlStats = CreationStats();
            game.mpPlayer.mnCurrentTime = 120;
            GameWatcher.Tick();
            TakeSpeech();
            return game;
        }

        /// <summary>The game finishes rolling the next stat, as CGame.Update does when the dice have stopped.</summary>
        private void Roll(CGame game, System.Action set)
        {
            game.meGameState = EGameState.GS_StatRolls;
            Step();
            set();
            game.mnStatVar++;
            game.meGameState = EGameState.GS_RollEnd;
            Step();
            // Next: the game shows the next stat to roll.
            game.meGameState = EGameState.GS_StatStart;
            Step();
        }

        [Fact]
        public void TheFirstLookAtAGameSaysNothingAndStartsAnEmptyLog()
        {
            GameLog.Add("from the last game");
            CGame game = FakeGame.Start();
            game.meGameState = EGameState.GS_PreAction;
            game.mpPlayer.mnWounds = 7;
            game.mpPlayer.mnCurrentTime = 100;
            GameWatcher.Tick();
            Assert.Empty(Spoken);
            Assert.Empty(Cues);
            Assert.Empty(GameLog.Entries);
        }

        [Fact]
        public void ALostWoundIsSaidWithTheChangeAndTheDamageCue()
        {
            CGame game = Playing();
            game.mpPlayer.mnWounds = 9;
            GameWatcher.Tick();
            Assert.Equal(new[] { "Wounds 9 of 12 (-1)" }, Spoken);
            Assert.Equal(new[] { Cue.Damage }, Cues);
            Assert.Equal("Wounds 9 of 12 (-1)", GameLog.Entries.Last());
        }

        [Fact]
        public void HealingPlaysTheHealCue()
        {
            CGame game = Playing();
            game.mpPlayer.mnWounds = 12;
            GameWatcher.Tick();
            Assert.Equal("Wounds 12 of 12 (+2)", LastSpoken);
            Assert.Equal(new[] { Cue.Heal }, Cues);
        }

        [Fact]
        public void EnduranceVenomAndRadiationAreSaidTogetherWithOneContaminationCue()
        {
            CGame game = Playing();
            game.mpPlayer.mnEndurance = 18;
            game.mpPlayer.mnPoison = 2;
            game.mpPlayer.mnRadiation = 3;
            GameWatcher.Tick();
            Assert.Equal("Endurance 18 (-2). Venom 2 of 18 (+2). Radiation 3 of 18 (+3)", LastSpoken);
            Assert.Equal(new[] { Cue.Contamination }, Cues);
        }

        [Fact]
        public void FightingValuesAndPointsAreSaid()
        {
            CGame game = Playing();
            game.mpPlayer.mnHtH = 11;
            game.mnHtHModifier = -1;
            game.mpPlayer.mnMarksman = 2;
            game.mpPlayer.mnReflex = 10;
            game.mpPlayer.mnEquipmentPoints = 4;
            GameWatcher.Tick();
            Assert.Equal("Hand-to-hand 11. Hand-to-hand modifier -1. Marksmanship +2. Reflexes 10. Equipment points 4", LastSpoken);
        }

        [Fact]
        public void ANewSkillIsSaid()
        {
            CGame game = Playing();
            game.mpPlayer.meSkill = ESkillType.ST_Climbing;
            GameWatcher.Tick();
            Assert.Equal(Loc.Get("stat_skill_change", Loc.Get("skill_ST_Climbing")), LastSpoken);
            Assert.Equal("Skill: Climbing", GameLog.Entries.Last());
        }

        [Fact]
        public void NothingChangedSaysNothing()
        {
            Playing();
            GameWatcher.Tick();
            Step();
            Assert.Empty(Spoken);
            Assert.Empty(Cues);
        }

        [Fact]
        public void TheWoundThatEndsTheGameIsSaidBeforeTheGameIsForgotten()
        {
            CGame game = Playing();
            // CGame.Wounds: the last wound ends the game in the same call (CGameManager.ExitGame forgets the game).
            game.mpPlayer.mnWounds = 0;
            game.meGameState = EGameState.GS_EndGame;
            CGameManager.mpGame = null;
            GameWatcher.Tick();
            Assert.Equal(new[] { "Wounds 0 of 12 (-10)" }, Spoken);
            Assert.Equal(new[] { Cue.Damage }, Cues);
            // The game is forgotten: nothing more is said for it.
            TakeSpeech();
            GameWatcher.Tick();
            Assert.Empty(Spoken);
        }

        [Fact]
        public void TheEndOfAGameIsSaidBeforeTheScreensAreLookedAt()
        {
            CGame game = Playing();
            // During a game the early look says nothing: changes wait for Tick, after the screens.
            game.mpPlayer.mnWounds = 1;
            GameWatcher.TickEnded();
            Assert.Empty(Spoken);
            game.mpPlayer.mnWounds = 0;
            game.meGameState = EGameState.GS_EndGame;
            CGameManager.mpGame = null;
            GameWatcher.TickEnded();
            Assert.Equal(new[] { "Wounds 0 of 12 (-10)" }, Spoken);
            // Said once: the later Tick of the same frame has nothing more to say.
            TakeSpeech();
            GameWatcher.Tick();
            Assert.Empty(Spoken);
        }

        [Fact]
        public void TheVenomThatEndsTheGameIsSaid()
        {
            CGame game = Playing();
            game.mpPlayer.mnPoison = 20;
            game.meGameState = EGameState.GS_EndGame;
            CGameManager.mpGame = null;
            GameWatcher.Tick();
            Assert.Equal(new[] { "Venom 20 of 20 (+20)" }, Spoken);
            Assert.Equal(new[] { Cue.Contamination }, Cues);
        }

        [Fact]
        public void QuittingAGameSaysNothing()
        {
            Playing();
            CGameManager.mpGame = null;
            GameWatcher.Tick();
            Assert.Empty(Spoken);
            Assert.Empty(Cues);
        }

        [Fact]
        public void WithStatAnnouncementsOffAChangeIsOnlyLoggedAndCued()
        {
            CGame game = Playing();
            Settings.AnnounceStats.Value = false;
            game.mpPlayer.mnWounds = 8;
            game.mpPlayer.mnRadiation = 1;
            GameWatcher.Tick();
            Assert.Empty(Spoken);
            Assert.Equal(new[] { Cue.Damage, Cue.Contamination }, Cues);
            Assert.Equal("Wounds 8 of 12 (-2). Radiation 1 of 20 (+1)", GameLog.Entries.Last());
        }

        [Fact]
        public void GainedAndLostEquipmentIsSaidWithItsCues()
        {
            CGame game = Playing();
            FakeGame.Texts("Item_Knife_Name", "Knife", "Item_Medikit_Name", "Medikit");
            Step();
            WeaponInfo knife = Card("Item_Knife_Name");
            game.Equipment.Add(knife);
            game.Equipment.Add(Card("Item_Medikit_Name", 2));
            Step();
            Assert.Equal("Gained Knife. Gained Medikit", LastSpoken);
            Assert.Equal(new[] { Cue.ItemGained, Cue.ItemGained }, Cues);
            TakeSpeech();
            game.Equipment.Remove(knife);
            game.Equipment[0].mnWeaponUses = 1;
            Step();
            Assert.Equal("Medikit: 1 of 2 uses left. Lost Knife", LastSpoken);
            Assert.Equal(new[] { Cue.ItemLost }, Cues);
            Assert.Equal("Medikit: 1 of 2 uses left. Lost Knife", GameLog.Entries.Last());
        }

        /// <summary>An electrical item that was scrambled is said when it works again, also one with nothing else to say.</summary>
        [Fact]
        public void AScrambledItemIsSaidWhenItWorksAgain()
        {
            CGame game = Playing();
            FakeGame.Texts("Item_Laser_Name", "Laser");
            WeaponInfo laser = Card("Item_Laser_Name");
            laser.mpEquipment.Electrical = true;
            game.Equipment.Add(laser);
            Step();
            TakeSpeech();
            laser.mnRoundsDisabled = 1;
            Step();
            Assert.Equal("Laser: scrambled for another 0:30 of game time", LastSpoken);
            laser.mnRoundsDisabled = 0;
            Step();
            Assert.Equal("Laser: works again", LastSpoken);
            Assert.Equal("Laser: works again", GameLog.Entries.Last());
            TakeSpeech();
            Step();
            Assert.Empty(Spoken);
        }

        /// <summary>Another language changes how the items are said, not the items: nothing is said or logged for them.</summary>
        [Fact]
        public void AnotherLanguageIsNoChangeOfTheEquipment()
        {
            string dir = TestPaths.NewTempDir();
            try
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.Combine(dir, "Languages"));
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "Languages", "xx.txt"), "# Language: Test\neq_uses = {0}/{1}\n");
                Loc.Init(dir, "en");
                CGame game = Playing();
                FakeGame.Texts("Item_Medikit_Name", "Medikit");
                game.Equipment.Add(Card("Item_Medikit_Name", 2));
                Step();
                TakeSpeech();
                int logged = GameLog.Entries.Count;
                Loc.Use("xx");
                Step();
                Assert.Empty(Spoken);
                Assert.Equal(logged, GameLog.Entries.Count);
                // A real change is still said, in the new language.
                game.Equipment[0].mnWeaponUses = 1;
                Step();
                Assert.Equal("Medikit: 1/2", LastSpoken);
            }
            finally
            {
                Loc.Init(null, "en");
                System.IO.Directory.Delete(dir, true);
            }
        }

        /// <summary>What D and R say of a game is forgotten with it, whether it ended or another one took its place.</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void TheLastRollAndTipAreForgottenWithTheirGame(bool ended)
        {
            Playing();
            Dice.LastRoll = "Dice: 6.";
            TutorialBoxPatch.Current = "An old tip.";
            GameWatcher.Tick();
            Assert.Equal("Dice: 6.", Dice.LastRoll);
            if (ended)
            {
                CGameManager.mpGame = null;
                GameWatcher.Tick();
                // The new game may show its first tip before it is looked at: that one stays.
                Assert.Equal(string.Empty, TutorialBoxPatch.Current);
                TutorialBoxPatch.Current = "A new tip.";
            }
            CGameManager.mpGame = new CGame { mpPlayer = new PlayerStats() };
            GameWatcher.Tick();
            Assert.Equal(string.Empty, Dice.LastRoll);
            Assert.Equal(ended ? "A new tip." : string.Empty, TutorialBoxPatch.Current);
        }

        [Fact]
        public void ASecondCopyOfACardIsAGain()
        {
            CGame game = Playing();
            FakeGame.Texts("Item_Grenade_Name", "Grenade");
            game.Equipment.Add(Card("Item_Grenade_Name"));
            Step();
            TakeSpeech();
            Wait(5f);
            game.Equipment.Add(new WeaponInfo(game.Equipment[0].mpEquipment));
            Step();
            Assert.Equal("Gained Grenade", LastSpoken);
            // The log has both: the same line again later is another event.
            Assert.Equal(new[] { "Gained Grenade", "Gained Grenade" }, GameLog.Entries);
        }

        [Fact]
        public void WithEquipmentAnnouncementsOffAChangeIsOnlyLoggedAndCued()
        {
            CGame game = Playing();
            Settings.AnnounceEquipment.Value = false;
            FakeGame.Texts("Item_Knife_Name", "Knife");
            game.Equipment.Add(Card("Item_Knife_Name"));
            Step();
            Assert.Empty(Spoken);
            Assert.Equal(new[] { Cue.ItemGained }, Cues);
            Assert.Equal("Gained Knife", GameLog.Entries.Last());
        }

        [Fact]
        public void TheTimeLeftIsSaidEveryTenMinutes()
        {
            CGame game = Playing();
            game.mpPlayer.mnCurrentTime = 99;
            GameWatcher.Tick();
            Assert.Empty(Spoken);
            game.mpPlayer.mnCurrentTime = 80;
            GameWatcher.Tick();
            Assert.Equal(new[] { "40:00 left" }, Spoken);
            Assert.Equal(new[] { Cue.Time }, Cues);
            Assert.Equal("40:00 left", GameLog.Entries.Last());
        }

        [Fact]
        public void TheTimeFollowsItsSetting()
        {
            CGame game = Playing();
            Settings.TimeEveryMinutes.Value = 5;
            game.mpPlayer.mnCurrentTime = 91;
            GameWatcher.Tick();
            Assert.Empty(Spoken);
            game.mpPlayer.mnCurrentTime = 89;
            GameWatcher.Tick();
            Assert.Equal(new[] { "44:30 left" }, Spoken);
            TakeSpeech();
            Settings.TimeEveryMinutes.Value = 0;
            game.mpPlayer.mnCurrentTime = 70;
            GameWatcher.Tick();
            Assert.Empty(Spoken);
            Assert.Empty(Cues);
        }

        [Fact]
        public void NightfallIsSaidOnceWithTheTimeLeft()
        {
            CGame game = Playing();
            game.mpPlayer.mnCurrentTime = 61;
            GameWatcher.Tick();
            TakeSpeech();
            game.mpPlayer.mnCurrentTime = 60;
            GameWatcher.Tick();
            Assert.Equal(new[] { "Night has fallen, 30:00 left" }, Spoken);
            Assert.Equal(new[] { Cue.Night, Cue.Time }, Cues);
            Assert.Equal("Night has fallen, 30:00 left", GameLog.Entries.Last());
            TakeSpeech();
            game.mpPlayer.mnCurrentTime = 59;
            GameWatcher.Tick();
            Assert.Empty(Spoken);
        }

        [Fact]
        public void NightfallIsSaidEvenWhenTheTimeIsNeverSaid()
        {
            CGame game = Playing();
            Settings.TimeEveryMinutes.Value = 0;
            game.mpPlayer.mnCurrentTime = 62;
            GameWatcher.Tick();
            game.mpPlayer.mnCurrentTime = 57;
            GameWatcher.Tick();
            Assert.Equal(new[] { "Night has fallen, 28:30 left" }, Spoken);
            Assert.Equal(new[] { Cue.Night }, Cues);
        }

        [Fact]
        public void TimeRunningOutIsLeftToTheEndScreen()
        {
            CGame game = Playing();
            game.mpPlayer.mnCurrentTime = 1;
            GameWatcher.Tick();
            TakeSpeech();
            game.mpPlayer.mnCurrentTime = 0;
            GameWatcher.Tick();
            Assert.Empty(Spoken);
        }

        [Fact]
        public void NewChoicesAreSaidWithTheChoicesCue()
        {
            FakeGame.Start();
            FakeGame.Texts("PlayerAction_HtH", "Hand-to-hand", "PlayerAction_Escape", "Escape", "PlayerAction_Shoot", "Shoot");
            CGameManager.mpGame.meGameState = EGameState.GS_Responce;
            CUIScreen hud = FakeGame.Hud(Unity, EActionType.AT_Ranged);
            Navigator.SetContext(new Board(null));
            GameWatcher.Tick();
            TakeSpeech();
            FakeGame.Actions(hud, EActionType.AT_Melee, EActionType.AT_Escape);
            Step();
            Assert.Equal(new[] { Loc.Get("choices", "1 Hand-to-hand, 2 Escape") }, Spoken);
            Assert.Equal(new[] { Cue.Choices }, Cues);
            // The same choices again are not said again.
            TakeSpeech();
            Step();
            Assert.Empty(Spoken);
        }

        [Fact]
        public void WithChoiceAnnouncementsOffOnlyTheCueSaysTheChoicesChanged()
        {
            FakeGame.Start();
            FakeGame.Texts("PlayerAction_Escape", "Escape");
            CUIScreen hud = FakeGame.Hud(Unity);
            Navigator.SetContext(new Board(null));
            GameWatcher.Tick();
            TakeSpeech();
            Settings.AnnounceActions.Value = false;
            FakeGame.Actions(hud, EActionType.AT_Escape);
            Step();
            Assert.Empty(Spoken);
            Assert.Equal(new[] { Cue.Choices }, Cues);
        }

        [Fact]
        public void EachRollOfCharacterCreationIsSaidOnceWithoutChanges()
        {
            CGame game = Creating();
            Roll(game, () => game.mpPlayer.mnEndurance = 22);
            Roll(game, () =>
            {
                game.mpPlayer.mnWoundsMax = 14;
                game.mpPlayer.mnWounds = 14;
            });
            Roll(game, () => game.mpPlayer.mnHtH = 11);
            Roll(game, () => game.mpPlayer.mnMarksman = -1);
            Roll(game, () => game.mpPlayer.mnReflex = 9);
            Assert.Equal(new[] { "Endurance: 22", "Wounds: 14", "Hand-to-Hand: 11", "Marksmanship: -1", "Reflexes: 9" }, Spoken);
            Assert.Empty(Cues);
        }

        [Fact]
        public void TheRolledSkillIsSaidOnceAndItsBonusAsAChange()
        {
            CGame game = Creating();
            game.mpPlayer.mnHtH = 10;
            game.mnStatVar = 5;
            GameWatcher.Tick();
            TakeSpeech();
            Roll(game, () =>
            {
                // CGame.InitialSkill and PlayerStats.AddSkill: Strength adds 1 to hand-to-hand.
                game.mpPlayer.meSkill = ESkillType.ST_Melee;
                game.mpPlayer.mnHtH = 11;
            });
            Assert.Equal(new[] { "Skill: Strength", "Hand-to-hand 11" }, Spoken);
        }

        [Fact]
        public void TheLastRollIsTheEquipmentPoints()
        {
            CGame game = Creating();
            game.mnStatVar = 6;
            GameWatcher.Tick();
            TakeSpeech();
            Roll(game, () => game.mpPlayer.mnEquipmentPoints = 9);
            Assert.Equal(new[] { "Equipment points: 9" }, Spoken);
        }

        [Fact]
        public void ChangesDuringCharacterCreationHaveNoPlusOrMinus()
        {
            CGame game = Creating();
            game.meGameState = EGameState.GS_StatEquipment;
            GameWatcher.Tick();
            game.mpPlayer.mnEquipmentPoints = 3;
            game.mpPlayer.mnEndurance = 20;
            GameWatcher.Tick();
            Assert.Equal(new[] { "Endurance 20. Equipment points 3" }, Spoken);
        }
    }
}
