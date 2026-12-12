using System;
using System.IO;
using System.Linq;
using System.Text;
using CWAccess.Audio;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// CWAccess.ini as people edit it by hand: what is read, what is brought into range, what keeps its default and
    /// what is left out, and what the file says about itself.
    /// </summary>
    public class SettingsFileTests : ModTest
    {
        /// <summary>Loads the settings from a file with this text; returns the file as the mod saved it again.</summary>
        private static string LoadFile(string dir, string text)
        {
            string ini = Path.Combine(dir, "CWAccess.ini");
            File.WriteAllText(ini, text, new UTF8Encoding(false));
            Settings.Load(dir);
            return File.ReadAllText(ini, Encoding.UTF8);
        }

        /// <summary>A new folder for the file, deleted afterwards.</summary>
        private static void InTempDir(Action<string> test)
        {
            string dir = TestPaths.NewTempDir();
            try
            {
                test(dir);
            }
            finally
            {
                // No more saving into the folder that is deleted.
                Settings.ResetForTests();
                Directory.Delete(dir, true);
            }
        }

        /// <summary>
        /// A switch is read from True or False as the mod writes them, and from 1 and 0, yes and no, on and off, in
        /// any case; the file then says it the mod's way.
        /// </summary>
        [Theory]
        [InlineData("True", true)]
        [InlineData("true", true)]
        [InlineData("TRUE", true)]
        [InlineData("1", true)]
        [InlineData("yes", true)]
        [InlineData("On", true)]
        [InlineData("False", false)]
        [InlineData("false", false)]
        [InlineData("0", false)]
        [InlineData("No", false)]
        [InlineData("off", false)]
        public void ASwitchIsReadFromTrueOneYesOrOnAndTheirOpposites(string written, bool expected)
        {
            InTempDir(dir =>
            {
                // Each against its default: the developer switch is off by default, the dice on.
                Setting<bool> setting = expected ? Settings.CommandFile : Settings.AnnounceDice;
                string saved = LoadFile(dir, setting.Key + " = " + written + "\n");
                Assert.Equal(expected, setting.Value);
                Assert.Contains(setting.Key + " = " + (expected ? "True" : "False") + Environment.NewLine, saved);
            });
        }

        /// <summary>Anything else is a bad value: the switch keeps its default.</summary>
        [Theory]
        [InlineData("maybe")]
        [InlineData("2")]
        [InlineData("y")]
        [InlineData("")]
        public void AnyOtherSwitchValueKeepsTheDefault(string written)
        {
            InTempDir(dir =>
            {
                LoadFile(dir, "AnnounceDice = " + written + "\nCommandFile = " + written + "\n");
                Assert.True(Settings.AnnounceDice.Value);
                Assert.False(Settings.CommandFile.Value);
            });
        }

        /// <summary>
        /// A value that cannot be read is the default, even when the setting had another value before the file was
        /// read; the file then holds the default.
        /// </summary>
        [Fact]
        public void ABadValueIsTheDefaultEvenAfterAnotherValue()
        {
            InTempDir(dir =>
            {
                Settings.TimeEveryMinutes.Value = 30;
                Settings.CueVolume.Value = 20;
                string saved = LoadFile(dir, "TimeEveryMinutes = lots\nCueVolume = 50.5\nCue.Night = 99999999999\n");
                Assert.Equal(10, Settings.TimeEveryMinutes.Value);
                Assert.Equal(70, Settings.CueVolume.Value);
                Assert.Equal(100, Settings.CueVolumes[Cue.Night].Value);
                Assert.Contains("TimeEveryMinutes = 10" + Environment.NewLine, saved);
            });
        }

        /// <summary>A setting the file does not have is the default, whatever it was before.</summary>
        [Fact]
        public void ASettingTheFileLacksIsTheDefault()
        {
            InTempDir(dir =>
            {
                Settings.AnnounceDice.Value = false;
                LoadFile(dir, "AnnounceRoom = False\n");
                Assert.True(Settings.AnnounceDice.Value);
                Assert.False(Settings.AnnounceRoom.Value);
            });
        }

        /// <summary>Values out of range are brought into it when read (Fix), and the file then says the value used.</summary>
        [Fact]
        public void ValuesAreBroughtIntoRangeWhenRead()
        {
            InTempDir(dir =>
            {
                string saved = LoadFile(dir, "TimeEveryMinutes = 75\nCueVolume = -3\nCue.Move = 250\nSpeechOutput = HELPER\nLanguage =\n");
                Assert.Equal(60, Settings.TimeEveryMinutes.Value);
                Assert.Equal(0, Settings.CueVolume.Value);
                Assert.Equal(100, Settings.CueVolumes[Cue.Move].Value);
                Assert.Equal("helper", Settings.SpeechOutput.Value);
                // An empty language is the automatic one.
                Assert.Equal("auto", Settings.Language.Value);
                Assert.Contains("TimeEveryMinutes = 60" + Environment.NewLine, saved);
                Assert.Contains("Language = auto" + Environment.NewLine, saved);

                LoadFile(dir, "SpeechOutput = sapi\nTimeEveryMinutes = -5\n");
                Assert.Equal("auto", Settings.SpeechOutput.Value);
                Assert.Equal(0, Settings.TimeEveryMinutes.Value);
            });
        }

        /// <summary>A value set by the mod is brought into range too.</summary>
        [Fact]
        public void ValuesSetAreBroughtIntoRange()
        {
            Settings.TimeEveryMinutes.Value = 500;
            Assert.Equal(60, Settings.TimeEveryMinutes.Value);
            Settings.CueVolumes[Cue.Dice].Value = -1;
            Assert.Equal(0, Settings.CueVolumes[Cue.Dice].Value);
            Settings.Language.Value = string.Empty;
            Assert.Equal("auto", Settings.Language.Value);
        }

        /// <summary>Names are read whatever their case; the file is written again with the mod's spelling.</summary>
        [Fact]
        public void NamesAreReadWhateverTheirCase()
        {
            InTempDir(dir =>
            {
                string saved = LoadFile(dir, "announcedice = false\nTIMEEVERYMINUTES = 20\ncue.night = 50\n");
                Assert.False(Settings.AnnounceDice.Value);
                Assert.Equal(20, Settings.TimeEveryMinutes.Value);
                Assert.Equal(50, Settings.CueVolumes[Cue.Night].Value);
                Assert.Contains("AnnounceDice = False" + Environment.NewLine, saved);
                Assert.DoesNotContain("announcedice", saved);
            });
        }

        /// <summary>
        /// A name the mod does not know (a misspelling, a setting of another version) changes nothing and is left out
        /// when the file is written again.
        /// </summary>
        [Fact]
        public void UnknownNamesAreLeftOut()
        {
            InTempDir(dir =>
            {
                string saved = LoadFile(dir, "AnounceDice = False\nSomethingNew = 5\n");
                Assert.True(Settings.AnnounceDice.Value);
                Assert.DoesNotContain("AnounceDice", saved);
                Assert.DoesNotContain("SomethingNew", saved);
                Assert.Equal(Settings.All.Count, saved.Split('\n').Count(l => l.Contains(" = ") && !l.StartsWith("#")));
            });
        }

        /// <summary>Comments (# and ;), [sections], blank lines and spaces around names and values are ignored.</summary>
        [Fact]
        public void CommentsSectionsAndSpacesAreIgnored()
        {
            InTempDir(dir =>
            {
                LoadFile(dir, "# AnnounceDice = False\n; AnnounceRoom = False\n[Speech]\n\n   AnnounceStats   =   False   \nLanguage = a=b\n");
                Assert.True(Settings.AnnounceDice.Value);
                Assert.True(Settings.AnnounceRoom.Value);
                Assert.False(Settings.AnnounceStats.Value);
                // Only the first = divides the name from the value.
                Assert.Equal("a=b", Settings.Language.Value);
            });
        }

        /// <summary>
        /// The file says what F2 changes (all but the developer switch, E3#22) and how values are written, and has
        /// every setting with its description.
        /// </summary>
        [Fact]
        public void TheFileExplainsItselfAndHasEverySettingWithItsDescription()
        {
            InTempDir(dir =>
            {
                Settings.Load(dir);
                string saved = File.ReadAllText(Path.Combine(dir, "CWAccess.ini"), Encoding.UTF8);
                Assert.StartsWith("# Chainsaw Warrior Access settings. F2 in the game changes all of them except CommandFile", saved);
                Assert.DoesNotContain("All of them can be changed", saved);
                Assert.Contains("1 and 0, yes and no, on and off", saved);
                foreach (ISetting s in Settings.All)
                {
                    Assert.Contains(Environment.NewLine + "# " + s.Description + Environment.NewLine + s.Key + " = " + s.Text + Environment.NewLine, saved);
                }
            });
        }

        /// <summary>Reset all settings keeps the developer switch, and the file says so.</summary>
        [Fact]
        public void ResetAllKeepsTheDeveloperSwitch()
        {
            InTempDir(dir =>
            {
                LoadFile(dir, "CommandFile = True\nAnnounceDice = False\nLogSpeech = False\n");
                Assert.False(Log.LogSpeech);
                Settings.ResetAll();
                Assert.True(Settings.CommandFile.Value);
                Assert.True(Settings.AnnounceDice.Value);
                Assert.True(Log.LogSpeech);
                string saved = File.ReadAllText(Path.Combine(dir, "CWAccess.ini"), Encoding.UTF8);
                Assert.Contains("CommandFile = True" + Environment.NewLine, saved);
                Assert.Contains("AnnounceDice = True" + Environment.NewLine, saved);
            });
        }

        /// <summary>
        /// A file that cannot be read (held by another program) is never replaced by the defaults: not when the mod
        /// starts, and not when a setting changes afterwards.
        /// </summary>
        [Fact]
        public void AFileThatCannotBeReadIsNotOverwritten()
        {
            InTempDir(dir =>
            {
                string ini = Path.Combine(dir, "CWAccess.ini");
                File.WriteAllText(ini, "AnnounceDice = False\n", new UTF8Encoding(false));
                int tries = 0;
                Settings.ReadFile = p =>
                {
                    tries++;
                    throw new IOException("in use");
                };
                Settings.Load(dir);
                Assert.Equal(Settings.ReadTries, tries);
                Assert.True(Settings.AnnounceDice.Value);
                Settings.AnnounceRoom.Value = false;
                Assert.Equal("AnnounceDice = False\n", File.ReadAllText(ini, Encoding.UTF8));
            });
        }

        /// <summary>A file held for a moment (a virus scanner) is read on a later try.</summary>
        [Fact]
        public void AFileHeldForAMomentIsStillRead()
        {
            InTempDir(dir =>
            {
                string ini = Path.Combine(dir, "CWAccess.ini");
                File.WriteAllText(ini, "AnnounceDice = False\n", new UTF8Encoding(false));
                int tries = 0;
                Settings.ReadFile = p =>
                {
                    if (++tries == 1) throw new IOException("in use");
                    return File.ReadAllLines(p, Encoding.UTF8);
                };
                Settings.Load(dir);
                Assert.False(Settings.AnnounceDice.Value);
                Assert.Contains("AnnounceDice = False" + Environment.NewLine, File.ReadAllText(ini, Encoding.UTF8));
            });
        }

        /// <summary>Saving goes through a new file that then takes the old one's place, and leaves nothing beside it.</summary>
        [Fact]
        public void SavingReplacesTheFileWhole()
        {
            InTempDir(dir =>
            {
                string ini = Path.Combine(dir, "CWAccess.ini");
                LoadFile(dir, "AnnounceDice = False\n");
                Settings.AnnounceDice.Value = true;
                Assert.Contains("AnnounceDice = True" + Environment.NewLine, File.ReadAllText(ini, Encoding.UTF8));
                Assert.Equal(new[] { ini }, Directory.GetFiles(dir));
            });
        }

        /// <summary>A file written for the first time (there was none) leaves nothing beside it either.</summary>
        [Fact]
        public void AFileWrittenForTheFirstTimeLeavesNothingBesideIt()
        {
            InTempDir(dir =>
            {
                string ini = Path.Combine(dir, "CWAccess.ini");
                Settings.Load(dir);
                Assert.Contains("AnnounceDice = True" + Environment.NewLine, File.ReadAllText(ini, Encoding.UTF8));
                Assert.Equal(new[] { ini }, Directory.GetFiles(dir));
            });
        }

        /// <summary>
        /// A CWAccess.ini made read-only (to keep the settings as they are) is not changed, as before, and no
        /// CWAccess.ini.new is left beside it.
        /// </summary>
        [Fact]
        public void AReadOnlyFileIsNotChangedAndNothingIsLeftBesideIt()
        {
            InTempDir(dir =>
            {
                string ini = Path.Combine(dir, "CWAccess.ini");
                string before = LoadFile(dir, "AnnounceDice = False\n");
                File.SetAttributes(ini, FileAttributes.ReadOnly);
                try
                {
                    Settings.AnnounceDice.Value = true;
                    Assert.Equal(before, File.ReadAllText(ini, Encoding.UTF8));
                    Assert.Equal(new[] { ini }, Directory.GetFiles(dir));
                }
                finally
                {
                    File.SetAttributes(ini, FileAttributes.Normal);
                }
            });
        }
    }
}
