using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CWAccess.Audio;
using CWAccess.Game;
using CWAccess.Nav;
using CWAccess.Speech;
using UnityEngine;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// What lets the mod's own code run in the tests (outside the game, where Unity's engine is missing): speech, the
    /// clock, sound cues, Unity objects and a game in progress. If these fail, most other tests cannot be trusted.
    /// </summary>
    public class BaseSeamTests : ModTest
    {
        /// <summary>A screen of plain buttons.</summary>
        private sealed class ButtonList : ScreenContext
        {
            private readonly string title;
            private readonly string[] names;

            public ButtonList(string title, params string[] names)
            {
                this.title = title;
                this.names = names;
            }

            public override string Id => "test:" + title;

            public override string Title()
            {
                return title;
            }

            public override List<NavItem> Build()
            {
                var items = new List<NavItem>();
                foreach (string n in names)
                {
                    string name = n;
                    items.Add(NavItem.Button(name, () => name, () => Speaker.Say("pressed " + name)));
                }
                return items;
            }
        }

        /// <summary>A screen that notes the key it was given.</summary>
        private sealed class KeyCatcher : ScreenContext
        {
            public KeyCode Seen = KeyCode.None;

            public override string Id => "test:keys";

            public override string Title()
            {
                return "Keys";
            }

            public override List<NavItem> Build()
            {
                return new List<NavItem>();
            }

            public override bool HandleKey(KeyCode key, bool shift, bool ctrl)
            {
                Seen = AccessController.CurrentKey;
                return true;
            }
        }

        [Fact]
        public void WhatTheModSaysIsHeardByTheTest()
        {
            Speaker.Say("hello");
            Speaker.Queue("world");
            Assert.Equal(new[] { "hello", "world" }, Spoken);
        }

        [Fact]
        public void TheSameLineQueuedTwiceInAMomentIsSaidOnce()
        {
            Speaker.Queue("Zombie");
            Speaker.Queue("Zombie");
            Wait(0.5f);
            Speaker.Queue("Zombie");
            Assert.Equal(new[] { "Zombie", "Zombie" }, Spoken);
        }

        [Fact]
        public void SoundCuesPlayWithTheDefaultSettingsAndPreviewsEvenWhenOff()
        {
            CuePlayer.Play(Cue.Move);
            Settings.SoundCues.Value = false;
            CuePlayer.Play(Cue.Edge);
            CuePlayer.Preview(Cue.Dice);
            Assert.Equal(new[] { Cue.Move, Cue.Dice }, Cues);
        }

        [Fact]
        public void AListSaysTopAndTheItemAtItsFirstItem()
        {
            Navigator.SetContext(new ButtonList("Things", "One", "Two"));
            Assert.Equal(Cue.Screen, Cues.Single());
            TakeSpeech();
            Navigator.Move(-1);
            Assert.StartsWith(Loc.Get("edge_top") + " One", LastSpoken);
            Assert.Equal(Cue.Edge, Cues.Single());
            Navigator.Activate();
            Assert.Equal("pressed One", LastSpoken);
        }

        [Fact]
        public void ChoosingTheLanguageAutomaticallyWorksOutsideTheGame()
        {
            Loc.Use("auto");
            Assert.Equal("en", Loc.Code);
        }

        [Fact]
        public void ADestroyedObjectCountsAsMissing()
        {
            GameObject a = Unity.Object("A");
            Assert.True(UnityObj.Alive(a));
            Assert.NotEqual(0, UnityObj.Id(a));
            Unity.Destroy(a);
            Assert.False(UnityObj.Alive(a));
            Assert.True(UnityObj.Same(a, null));
            Assert.Equal(0, UnityObj.Id(a));
        }

        [Fact]
        public void ObjectsAreFoundByNameUnderTheirParentAndHideWithIt()
        {
            GameObject screen = Unity.Object("Screen");
            GameObject button = Unity.Object("Button_Back", Unity.Object("Panel", screen));
            Assert.Same(button, UnityObj.FindChild(screen, "Button_Back"));
            Assert.Null(UnityObj.FindChild(Unity.Object("Other"), "Button_Back"));
            Assert.True(UIScan.IsEnabled(button));
            Unity.Grey(button);
            Assert.False(UIScan.IsEnabled(button));
            Assert.Equal(", " + Loc.Get("state_unavailable"), UIScan.Disabled(button));
            Unity.Grey(button, false);
            Unity.Hide(screen);
            Assert.False(UnityObj.Shown(button));
        }

        [Fact]
        public void TheBoardOffersTheChoicesOfAGameAndPressesTheirButtons()
        {
            FakeGame.Start();
            FakeGame.Texts("PlayerAction_Escape", "Escape");
            CUIScreen hud = FakeGame.Hud(Unity, EActionType.AT_Escape);
            Navigator.SetContext(new Board(null));
            Assert.Contains(Loc.Get("choices", "1 Escape"), LastSpoken);
            Assert.Equal("action0AT_Escape", Navigator.Focused.Key);
            Navigator.Activate();
            Assert.Same(FakeGame.Buttons(hud)[0], Unity.Clicked.Single());
        }

        [Fact]
        public void AnOpenDialogIsSeenAsOpen()
        {
            FakeGame.Start();
            FakeGame.Overlay(Unity, "Confirm");
            FakeGame.Overlay(Unity, "MessageBox", open: false);
            Assert.True(G.IsOverlayActive("Confirm"));
            Assert.False(G.IsOverlayActive("MessageBox"));
            Assert.False(G.IsOverlayActive("Pause"));
        }

        [Fact]
        public void TheScreenShownIsKnownByItsName()
        {
            FakeGame.Start();
            FakeGame.Screen(Unity, "MainMenu");
            Assert.Equal("MainMenu", G.CurrentScreenName);
            Assert.False(G.Transitioning);
        }

        [Fact]
        public void TheKeyBeingHandledIsKnownWhileItIsHandled()
        {
            var screen = new KeyCatcher();
            Navigator.SetContext(screen, announce: false);
            AccessController.InjectKey(KeyCode.E, false, false);
            Assert.Equal(KeyCode.E, screen.Seen);
            Assert.Equal(KeyCode.None, AccessController.CurrentKey);
        }

        [Fact]
        public void SettingsLoadWithTheDeveloperSwitchOn()
        {
            string dir = TestPaths.NewTempDir();
            try
            {
                File.WriteAllText(Path.Combine(dir, "CWAccess.ini"), "CommandFile = True\nSpeechOutput = sapi\n");
                Settings.Load(dir);
                Assert.True(Settings.CommandFile.Value);
                // An unknown voice is the automatic choice.
                Assert.Equal("auto", Settings.SpeechOutput.Value);
            }
            finally
            {
                Settings.ResetForTests();
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void TheSpeechOutputSettingGoesThroughItsValues()
        {
            NavItem item = SettingsPanel.Build().Single(i => i.Key == "set_speech");
            Assert.Equal(Loc.Role("role_number", Loc.Get("set_speech"), Loc.Get("set_speech_auto")), item.Text());
            item.Activate();
            Assert.Equal("helper", Settings.SpeechOutput.Value);
            Assert.Equal(Loc.Get("set_speech_helper"), LastSpoken);
            item.Adjust(1);
            Assert.Equal("auto", Settings.SpeechOutput.Value);
            item.Adjust(-1);
            Assert.Equal("helper", Settings.SpeechOutput.Value);
        }

        [Fact]
        public void TheNewSwitchesAreInTheSettings()
        {
            var keys = SettingsPanel.Build().Select(i => i.Key).ToList();
            foreach (string k in new[] { "set_speech", "set_braille", "set_turnhint", "set_achprogress" }) Assert.Contains(k, keys);
        }
    }
}
