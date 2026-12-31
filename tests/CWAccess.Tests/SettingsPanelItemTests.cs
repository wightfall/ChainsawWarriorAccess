using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CWAccess.Audio;
using CWAccess.Nav;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// The F2 list: every item does what it says, says the result, plays its cue and is saved at once; every setting
    /// but the developer switch is in it, and every number goes exactly as far as in CWAccess.ini.
    /// </summary>
    public class SettingsPanelItemTests : ModTest
    {
        /// <summary>Settings loaded from a new folder (saved to its CWAccess.ini at every change), deleted afterwards.</summary>
        private static void InTempIni(Action<string> test, Action<string> prepare = null)
        {
            string dir = TestPaths.NewTempDir();
            try
            {
                if (prepare != null) prepare(dir);
                Settings.Load(dir);
                test(Path.Combine(dir, "CWAccess.ini"));
            }
            finally
            {
                // No more saving into the folder that is deleted.
                Settings.ResetForTests();
                Directory.Delete(dir, true);
            }
        }

        /// <summary>The line of the setting in the file ("AnnounceDice = False"), or null.</summary>
        private static string IniLine(string ini, string key)
        {
            return File.ReadAllLines(ini, Encoding.UTF8).SingleOrDefault(l => l.StartsWith(key + " = ", StringComparison.Ordinal));
        }

        /// <summary>The keys of the settings the press changed.</summary>
        private static List<string> Changed(Action press)
        {
            Dictionary<string, string> before = Settings.All.ToDictionary(s => s.Key, s => s.Text);
            press();
            return Settings.All.Where(s => s.Text != before[s.Key]).Select(s => s.Key).ToList();
        }

        private static NavItem Item(string key)
        {
            return SettingsPanel.Build().Single(i => i.Key == key);
        }

        /// <summary>Left (-1) or Right (+1) until the number stops changing; its value then.</summary>
        private static int PressUntilItStops(NavItem item, int dir, Setting<int> setting)
        {
            for (int presses = 0; presses < 1000; presses++)
            {
                int before = setting.Value;
                item.Adjust(dir);
                if (setting.Value == before) return before;
            }
            throw new InvalidOperationException(setting.Key + " never stops");
        }

        /// <summary>The value the file gives the number when it says this (brought into range as the mod reads it).</summary>
        private static int FromFile(string ini, Setting<int> setting, string written)
        {
            File.WriteAllText(ini, setting.Key + " = " + written + "\n", Encoding.UTF8);
            Settings.Load(Path.GetDirectoryName(ini));
            return setting.Value;
        }

        /// <summary>Every switch goes off and on again: it says its new state, plays its cue and is saved at once.</summary>
        [Fact]
        public void EverySwitchGoesOffAndOnSaysItPlaysItsCueAndIsSavedAtOnce()
        {
            InTempIni(ini =>
            {
                List<NavItem> switches = SettingsPanel.Build().Where(i => i.IsSwitch).ToList();
                // Every on/off setting but the developer switch.
                Assert.Equal(Settings.All.Count(s => s is Setting<bool>) - 1, switches.Count);
                foreach (NavItem item in switches)
                {
                    TakeSpeech();
                    string key = Assert.Single(Changed(item.Activate));
                    Assert.Equal(key + " = False", IniLine(ini, key));
                    Assert.Equal(Loc.Get("state_off"), LastSpoken);
                    Assert.EndsWith(", " + Loc.Get("state_off"), item.Speak());
                    // Switching the sound cues off silences their own cue too.
                    Assert.Equal(key == "SoundCues" ? new Cue[0] : new[] { Cue.ToggleOff }, Cues);
                    if (key == "LogSpeech") Assert.False(Log.LogSpeech);

                    TakeSpeech();
                    Assert.Equal(key, Assert.Single(Changed(item.Activate)));
                    Assert.Equal(key + " = True", IniLine(ini, key));
                    Assert.Equal(Loc.Get("state_on"), LastSpoken);
                    Assert.EndsWith(", " + Loc.Get("state_on"), item.Speak());
                    Assert.Equal(new[] { Cue.ToggleOn }, Cues);
                    Assert.True(Log.LogSpeech);
                }
            });
        }

        /// <summary>Left and Right change the time by 5 minutes, stop at off and at 60, and every change is saved.</summary>
        [Fact]
        public void TheTimeGoesUpAndDownByFiveMinutesAndStopsAtOffAndSixty()
        {
            InTempIni(ini =>
            {
                NavItem time = Item("set_time");
                Assert.Equal(Loc.Role("role_number", Loc.Get("set_time"), "10"), time.Speak());
                time.Adjust(1);
                Assert.Equal(15, Settings.TimeEveryMinutes.Value);
                Assert.Equal("15", LastSpoken);
                Assert.Equal("TimeEveryMinutes = 15", IniLine(ini, "TimeEveryMinutes"));

                for (int i = 0; i < 3; i++) time.Adjust(-1);
                Assert.Equal(0, Settings.TimeEveryMinutes.Value);
                // 0 minutes means never: said as off.
                Assert.Equal(Loc.Get("state_off"), LastSpoken);
                Assert.Equal(Loc.Role("role_number", Loc.Get("set_time"), Loc.Get("state_off")), time.Speak());
                time.Adjust(-1);
                Assert.Equal(0, Settings.TimeEveryMinutes.Value);
                Assert.Equal(Loc.Get("state_off"), LastSpoken);

                for (int i = 0; i < 20; i++) time.Adjust(1);
                Assert.Equal(60, Settings.TimeEveryMinutes.Value);
                Assert.Equal("60", LastSpoken);
                Assert.Equal("TimeEveryMinutes = 60", IniLine(ini, "TimeEveryMinutes"));
                // The time is no sound: nothing to play.
                Assert.Empty(Cues);
            });
        }

        /// <summary>Enter on the time goes up 5 minutes, and from 60 back to off.</summary>
        [Fact]
        public void EnterOnTheTimeGoesUpAndFromSixtyBackToOff()
        {
            NavItem time = Item("set_time");
            var said = new List<string>();
            for (int i = 0; i < 13; i++)
            {
                time.Activate();
                said.Add(LastSpoken);
            }
            Assert.Equal(new[] { "15", "20", "25", "30", "35", "40", "45", "50", "55", "60", Loc.Get("state_off"), "5", "10" }, said);
        }

        /// <summary>A time typed in the file between two steps still reaches both ends.</summary>
        [Fact]
        public void ATimeBetweenTheStepsStillReachesBothEnds()
        {
            InTempIni(ini =>
            {
                NavItem time = Item("set_time");
                Assert.Equal(58, FromFile(ini, Settings.TimeEveryMinutes, "58"));
                time.Adjust(1);
                Assert.Equal(60, Settings.TimeEveryMinutes.Value);
                Assert.Equal(3, FromFile(ini, Settings.TimeEveryMinutes, "3"));
                time.Adjust(-1);
                Assert.Equal(0, Settings.TimeEveryMinutes.Value);
                Assert.Equal(58, FromFile(ini, Settings.TimeEveryMinutes, "58"));
                time.Activate();
                Assert.Equal(60, Settings.TimeEveryMinutes.Value);
                time.Activate();
                Assert.Equal(0, Settings.TimeEveryMinutes.Value);
            });
        }

        /// <summary>The bug E3#18: a time of 45 from the file went down to 30 on Right.</summary>
        [Fact]
        public void RightOnATimeOfFortyFiveFromTheFileGoesUp()
        {
            InTempIni(ini =>
            {
                Assert.Equal(45, FromFile(ini, Settings.TimeEveryMinutes, "45"));
                Item("set_time").Adjust(1);
                Assert.Equal(50, Settings.TimeEveryMinutes.Value);
            });
        }

        /// <summary>
        /// Every number goes exactly as far in F2 as CWAccess.ini allows, no further and no less (E3#18: the time
        /// stopped at 30 in F2 while the file allowed 60).
        /// </summary>
        [Fact]
        public void EveryNumberGoesAsFarInF2AsInTheFile()
        {
            InTempIni(ini =>
            {
                var numbers = new List<KeyValuePair<NavItem, Setting<int>>>();
                foreach (NavItem item in SettingsPanel.Build().Where(i => i.Adjust != null))
                {
                    NavItem it = item;
                    List<string> changed = Changed(() => it.Adjust(-1));
                    if (changed.Count == 0) changed = Changed(() => it.Adjust(1));
                    string key = Assert.Single(changed);
                    if (Settings.All.Single(s => s.Key == key) is Setting<int> number) numbers.Add(new KeyValuePair<NavItem, Setting<int>>(item, number));
                }
                // The time, the overall volume and the volume of every cue.
                Assert.Equal(2 + Enum.GetValues(typeof(Cue)).Length, numbers.Count);
                foreach (KeyValuePair<NavItem, Setting<int>> n in numbers)
                {
                    int top = FromFile(ini, n.Value, "1000000");
                    int bottom = FromFile(ini, n.Value, "-1000000");
                    Assert.True(top > bottom, n.Value.Key);
                    Assert.Equal(top, PressUntilItStops(n.Key, 1, n.Value));
                    Assert.Equal(bottom, PressUntilItStops(n.Key, -1, n.Value));
                }
                Assert.Equal(60, FromFile(ini, Settings.TimeEveryMinutes, "1000000"));
                Assert.Equal(100, FromFile(ini, Settings.CueVolume, "1000000"));
            });
        }

        /// <summary>
        /// The overall volume goes by 10 and plays the Press cue as a sample, even with the cues off; 0 is a volume,
        /// said as 0; Enter only plays the sample.
        /// </summary>
        [Fact]
        public void TheOverallVolumeGoesByTenAndPlaysASampleEvenWithTheCuesOff()
        {
            InTempIni(ini =>
            {
                Settings.SoundCues.Value = false;
                NavItem volume = Item("set_cue_volume");
                TakeSpeech();
                volume.Adjust(1);
                Assert.Equal(80, Settings.CueVolume.Value);
                Assert.Equal("80", LastSpoken);
                Assert.Equal(new[] { Cue.Activate }, Cues);
                Assert.Equal("CueVolume = 80", IniLine(ini, "CueVolume"));

                for (int i = 0; i < 12; i++) volume.Adjust(-1);
                Assert.Equal(0, Settings.CueVolume.Value);
                Assert.Equal("0", LastSpoken);
                Assert.Equal(Loc.Role("role_number", Loc.Get("set_cue_volume"), "0"), volume.Speak());

                TakeSpeech();
                volume.Activate();
                Assert.Equal(0, Settings.CueVolume.Value);
                Assert.Equal(new[] { Cue.Activate }, Cues);
            });
        }

        /// <summary>
        /// A cue's volume: Enter plays the cue even with the cues off and changes nothing; Left and Right change the
        /// volume by 10, stop at 100 and play the cue; I says what the cue means.
        /// </summary>
        [Fact]
        public void ACuesVolumePlaysItOnEnterEvenWithTheCuesOffAndLeftRightChangeIt()
        {
            InTempIni(ini =>
            {
                Settings.SoundCues.Value = false;
                NavItem night = Item("cue_Night");
                TakeSpeech();
                night.Activate();
                Assert.Equal(new[] { Cue.Night }, Cues);
                Assert.Equal(100, Settings.CueVolumes[Cue.Night].Value);
                Assert.Empty(Spoken);

                TakeSpeech();
                night.Adjust(1);
                Assert.Equal(100, Settings.CueVolumes[Cue.Night].Value);
                Assert.Equal("100", LastSpoken);
                Assert.Equal(new[] { Cue.Night }, Cues);

                TakeSpeech();
                night.Adjust(-1);
                Assert.Equal(90, Settings.CueVolumes[Cue.Night].Value);
                Assert.Equal("90", LastSpoken);
                Assert.Equal(new[] { Cue.Night }, Cues);
                Assert.Equal("Cue.Night = 90", IniLine(ini, "Cue.Night"));
                Assert.Equal("Night sound volume, 90", night.Speak());
                Assert.Equal(Loc.Get("cuedesc_Night"), night.Details());
            });
        }

        /// <summary>The speech output goes round its two values both ways, says the new one and is saved.</summary>
        [Fact]
        public void TheSpeechOutputGoesRoundBothWaysSaysItsValueAndIsSaved()
        {
            InTempIni(ini =>
            {
                NavItem speech = Item("set_speech");
                speech.Activate();
                Assert.Equal("helper", Settings.SpeechOutput.Value);
                Assert.Equal(Loc.Get("set_speech_helper"), LastSpoken);
                Assert.Equal("SpeechOutput = helper", IniLine(ini, "SpeechOutput"));
                Assert.Equal(Loc.Role("role_number", Loc.Get("set_speech"), Loc.Get("set_speech_helper")), speech.Speak());
                speech.Activate();
                Assert.Equal("auto", Settings.SpeechOutput.Value);
                Assert.Equal(Loc.Get("set_speech_auto"), LastSpoken);
                speech.Adjust(-1);
                Assert.Equal("helper", Settings.SpeechOutput.Value);
                speech.Adjust(-1);
                Assert.Equal("auto", Settings.SpeechOutput.Value);
                speech.Adjust(1);
                Assert.Equal("helper", Settings.SpeechOutput.Value);
                Assert.Equal("SpeechOutput = helper", IniLine(ini, "SpeechOutput"));
            });
        }

        /// <summary>
        /// A language file that another program holds does not hide the languages after it: the language in use stays in the
        /// list under its name, and Right goes on from it. One that was never read is only left out.
        /// </summary>
        [Fact]
        public void AHeldLanguageFileDoesNotHideTheOthers()
        {
            InTempIni(ini =>
            {
                string dir = Path.GetDirectoryName(ini), langs = Path.Combine(dir, "Languages");
                Directory.CreateDirectory(langs);
                foreach (string code in new[] { "aa", "bb", "cc" }) File.WriteAllText(Path.Combine(langs, code + ".txt"), "# Language: Name " + code + "\n", Encoding.UTF8);
                Settings.Language.Value = "bb";
                Loc.Init(dir, "bb");
                using (new FileStream(Path.Combine(langs, "aa.txt"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                using (new FileStream(Path.Combine(langs, "bb.txt"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    Assert.Equal(new[] { "Name bb", "Name cc" }, Loc.Available().Select(c => c.Name).Where(n => n != "English").OrderBy(n => n, StringComparer.Ordinal));
                    List<string> after = Loc.Available().Select(c => c.Code).SkipWhile(c => c != "bb").Skip(1).ToList();
                    Item("language").Adjust(1);
                    Assert.Equal(after.Count > 0 ? after[0] : "auto", Settings.Language.Value);
                }
                Loc.Init(null, "en");
            });
        }

        /// <summary>
        /// The language goes through automatic, English and each language file (not the template), both ways; the
        /// change is heard at once and saved.
        /// </summary>
        [Fact]
        public void TheLanguageGoesThroughAutomaticEnglishAndEachLanguageFile()
        {
            InTempIni(ini =>
            {
                Loc.Init(Path.GetDirectoryName(ini), Settings.Language.Value);
                NavItem language = Item("language");
                Assert.Equal(Loc.Role("role_number", Loc.Get("set_language"), Loc.Get("set_language_auto", "English")), language.Speak());
                var codes = new List<string>();
                var said = new List<string>();
                for (int i = 0; i < 4; i++)
                {
                    language.Activate();
                    codes.Add(Settings.Language.Value);
                    said.Add(LastSpoken);
                    if (Settings.Language.Value == "th")
                    {
                        Assert.Equal("th", Loc.Code);
                        // The list itself is spoken in the new language at once.
                        Assert.Equal("ภาษา, ไทย (Thai)", language.Speak());
                    }
                }
                Assert.Equal(new[] { "en", "th", "xx", "auto" }, codes);
                Assert.Equal(new[] { "English", "ไทย (Thai)", "Testish", Loc.Get("set_language_auto", "English") }, said);

                language.Adjust(-1);
                Assert.Equal("xx", Settings.Language.Value);
                Assert.Equal("xx", Loc.Code);
                Assert.Equal("Language = xx", IniLine(ini, "Language"));
                language.Adjust(1);
                Assert.Equal("auto", Settings.Language.Value);
                Assert.Equal("en", Loc.Code);
            }, dir =>
            {
                Directory.CreateDirectory(Path.Combine(dir, "Languages"));
                File.Copy(TestPaths.Thai, Path.Combine(dir, "Languages", "th.txt"));
                File.WriteAllText(Path.Combine(dir, "Languages", "xx.txt"), "# Language: Testish\nstate_on = ON!\n", Encoding.UTF8);
                File.WriteAllText(Path.Combine(dir, "Languages", "template.txt"), TemplateTests.Expected(), Encoding.UTF8);
            });
        }

        /// <summary>
        /// Reset needs Enter twice within 3 seconds: then every setting is back to its default, the mod speaks the
        /// automatic language at once, and the file is saved.
        /// </summary>
        [Fact]
        public void ResetNeedsEnterTwiceWithinThreeSeconds()
        {
            InTempIni(ini =>
            {
                Loc.Init(Path.GetDirectoryName(ini), "th");
                Settings.Language.Value = "th";
                Settings.AnnounceDice.Value = false;
                Settings.TimeEveryMinutes.Value = 30;
                Settings.CueVolumes[Cue.Move].Value = 20;
                Settings.SpeechOutput.Value = "helper";
                NavItem reset = Item("reset");
                Assert.Equal(Loc.Get("set_reset"), reset.Speak());

                reset.Activate();
                Assert.Equal(Loc.Get("set_reset_confirm"), LastSpoken);
                Assert.False(Settings.AnnounceDice.Value);
                Wait(2.9f);
                reset.Activate();
                Assert.True(Settings.AnnounceDice.Value);
                Assert.Equal(10, Settings.TimeEveryMinutes.Value);
                Assert.Equal(100, Settings.CueVolumes[Cue.Move].Value);
                Assert.Equal("auto", Settings.SpeechOutput.Value);
                Assert.Equal("auto", Settings.Language.Value);
                // Automatic is English in the tests: the confirmation is already in it.
                Assert.Equal("en", Loc.Code);
                Assert.Equal("All settings are back to their defaults.", LastSpoken);
                Assert.Equal("AnnounceDice = True", IniLine(ini, "AnnounceDice"));
                Assert.Equal("Language = auto", IniLine(ini, "Language"));

                // The next Enter asks again.
                reset.Activate();
                Assert.Equal(Loc.Get("set_reset_confirm"), LastSpoken);
            }, dir =>
            {
                Directory.CreateDirectory(Path.Combine(dir, "Languages"));
                File.Copy(TestPaths.Thai, Path.Combine(dir, "Languages", "th.txt"));
            });
        }

        /// <summary>A second Enter more than 3 seconds later only asks again; a third one at once resets.</summary>
        [Fact]
        public void AfterThreeSecondsResetAsksAgain()
        {
            Settings.AnnounceDice.Value = false;
            NavItem reset = Item("reset");
            reset.Activate();
            Wait(3.1f);
            reset.Activate();
            Assert.Equal(Loc.Get("set_reset_confirm"), LastSpoken);
            Assert.False(Settings.AnnounceDice.Value);
            Wait(1f);
            reset.Activate();
            Assert.Equal(Loc.Get("set_reset_done"), LastSpoken);
            Assert.True(Settings.AnnounceDice.Value);
        }

        /// <summary>Every setting but the developer switch CommandFile can be changed in F2.</summary>
        [Fact]
        public void EverySettingButTheDeveloperSwitchCanBeChangedInF2()
        {
            var reached = new HashSet<string>();
            foreach (NavItem item in SettingsPanel.Build().Where(i => i.Key != "reset"))
            {
                NavItem it = item;
                var presses = new List<Action>();
                if (it.Adjust != null)
                {
                    presses.Add(() => it.Adjust(1));
                    presses.Add(() => it.Adjust(-1));
                }
                if (it.Activate != null) presses.Add(it.Activate);
                foreach (Action press in presses) reached.UnionWith(Changed(press));
            }
            List<string> missing = Settings.All.Select(s => s.Key).Where(k => k != "CommandFile" && !reached.Contains(k)).ToList();
            Assert.True(missing.Count == 0, "Not in F2: " + string.Join(", ", missing));
            Assert.DoesNotContain("CommandFile", reached);
        }

        /// <summary>
        /// F2 opens the list; there Enter and Space both switch, Escape and Backspace both close it (E3#5, E3#6), and
        /// F1 says the keys of the settings with Page Up and Page Down for the groups.
        /// </summary>
        [Fact]
        public void F2OpensTheListWhereSpaceSwitchesBackspaceClosesAndF1SaysTheKeys()
        {
            AccessController.InjectKey(UnityEngine.KeyCode.F2, false, false);
            Assert.NotNull(InfoPanel.Current);
            Assert.StartsWith(Loc.Get("panel_title", Loc.Get("panel_settings"), Navigator.Items.Count), LastSpoken);

            string f1 = KeyHelp.ScreenText(Navigator.Context, Navigator.Items);
            foreach (string line in KeyHelp.Lines("help_panel_settings")) Assert.Contains(line, f1);
            Assert.Contains(Loc.Get("keys_page_groups"), f1);
            Assert.EndsWith(Loc.Get("keys_more"), f1);

            Assert.True(Navigator.FocusKey("set_dice", speak: false));
            AccessController.InjectKey(UnityEngine.KeyCode.Space, false, false);
            Assert.False(Settings.AnnounceDice.Value);
            AccessController.InjectKey(UnityEngine.KeyCode.Return, false, false);
            Assert.True(Settings.AnnounceDice.Value);

            AccessController.InjectKey(UnityEngine.KeyCode.Backspace, false, false);
            Assert.Null(InfoPanel.Current);
            Assert.Contains(Loc.Get("panel_closed"), Spoken);
            AccessController.InjectKey(UnityEngine.KeyCode.F2, false, false);
            Assert.NotNull(InfoPanel.Current);
            AccessController.InjectKey(UnityEngine.KeyCode.Escape, false, false);
            Assert.Null(InfoPanel.Current);
        }

        /// <summary>
        /// The keys of the open settings (F1) and their section of Shift+F1 name the same keys in the same words, in
        /// English and in Thai: "Enter or Space", "Escape or Backspace" (E3#5, E3#6).
        /// </summary>
        [Fact]
        public void TheSettingsKeysAreNamedTheSameInF1AndShiftF1()
        {
            SameKeysInBothHelps("Enter or Space", "Escape or Backspace");
            string dir = TestPaths.NewTempDir();
            try
            {
                Directory.CreateDirectory(Path.Combine(dir, "Languages"));
                File.Copy(TestPaths.Thai, Path.Combine(dir, "Languages", "th.txt"));
                Loc.Init(dir, "th");
                SameKeysInBothHelps("Enter หรือ Spacebar", "Escape หรือ Backspace");
            }
            finally
            {
                Loc.Use("en");
                Directory.Delete(dir, true);
            }
        }

        private static void SameKeysInBothHelps(params string[] keys)
        {
            List<string> panel = KeyHelp.Lines("help_panel_settings");
            List<string> section = KeyHelp.Lines("help_settings");
            // Shift+F1 first says how to open the settings; then the same keys follow in the same order.
            Assert.DoesNotContain(":", section[0]);
            Assert.Equal(panel.Select(KeysOf), section.Skip(1).Select(KeysOf));
            // "Escape or Backspace, or F2 again" names Escape or Backspace too.
            foreach (string k in keys) Assert.Contains(panel.Select(KeysOf), p => p.StartsWith(k, StringComparison.Ordinal));
        }

        private static string KeysOf(string line)
        {
            int colon = line.IndexOf(':');
            return colon > 0 ? line.Substring(0, colon) : line;
        }
    }
}
