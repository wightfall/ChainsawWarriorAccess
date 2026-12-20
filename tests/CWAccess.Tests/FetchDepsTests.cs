using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// tools\fetch-deps.ps1 downloads Harmony inside the BepInEx zip, and the mod ships those DLLs: the zip is extracted
    /// only when its SHA-256 is the one written in the script for that version, as the NVDA client is used only when
    /// NV Access signed it.
    /// </summary>
    public class FetchDepsTests
    {
        private static string Script => File.ReadAllText(Path.Combine(TestPaths.Root, "tools", "fetch-deps.ps1"));

        [Fact]
        public void TheDefaultBepInExVersionHasAHash()
        {
            string script = Script;
            string version = Regex.Match(script, @"\[string\]\$BepInExVersion = ""([^""]+)""").Groups[1].Value;
            Assert.NotEmpty(version);
            Assert.Matches(new Regex(@"""" + Regex.Escape(version) + @""" = ""[0-9a-f]{64}"""), script);
        }

        [Fact]
        public void TheZipIsCheckedBeforeAnythingIsExtracted()
        {
            string script = Script;
            int download = script.IndexOf("BepInEx_win_x86_$BepInExVersion.zip\" \"BepInEx_win_x86_");
            int hash = script.IndexOf("Get-FileHash -Algorithm SHA256", download);
            int compare = script.IndexOf("if ($actual -ne $expected)", hash);
            int extract = script.IndexOf("Extract $zip $map");
            Assert.True(download > 0 && hash > download && compare > hash && extract > compare);
        }

        /// <summary>
        /// Each Harmony file of the default version has its own SHA-256, and the files in lib\harmony are checked on every
        /// run, also when they were already there: package.ps1 runs the script before each release and ships those files.
        /// </summary>
        [Fact]
        public void TheHarmonyFilesAreCheckedOnEveryRun()
        {
            string script = Script.Replace("\r\n", "\n");
            string version = Regex.Match(script, @"\[string\]\$BepInExVersion = ""([^""]+)""").Groups[1].Value;
            int table = script.IndexOf("$harmonyFileHashes = @{");
            Assert.True(table > 0 && script.IndexOf("\"" + version + "\" = @{", table) > table);
            foreach (string f in new[] { "0Harmony.dll", "MonoMod.RuntimeDetour.dll", "MonoMod.Utils.dll", "Mono.Cecil.dll" })
            {
                Assert.Matches(new Regex(@"""" + Regex.Escape(f) + @"""\s*=\s*""[0-9a-f]{64}"""), script);
            }
            Assert.Contains("\nTest-HarmonyFiles $harmony\n", script);
        }

        /// <summary>The NVDA client is checked before it is put into lib\nvda, and a client already there is checked again.</summary>
        [Fact]
        public void TheNvdaClientIsCheckedBeforeItReachesLibAndOnEveryRun()
        {
            string script = Script.Replace("\r\n", "\n");
            int check = script.IndexOf("Test-NvdaSignature (Join-Path $staging");
            int move = script.IndexOf("Move-Item -Force (Join-Path $staging \"nvdaControllerClient32.dll\") $nvdaDll");
            Assert.True(check > 0 && move > check);
            Assert.Contains("\nTest-NvdaSignature $nvdaDll\n", script);
        }

        /// <summary>
        /// The release ships HarmonyX, MonoMod and Mono.Cecil, whose MIT licenses ask for their copyright notice and license
        /// text to go with every copy: THIRD-PARTY-NOTICES.md, which package.ps1 puts into the release, holds them.
        /// </summary>
        [Fact]
        public void TheNoticesHoldTheLicenseTextOfEveryShippedLibrary()
        {
            string notices = File.ReadAllText(Path.Combine(TestPaths.Root, "THIRD-PARTY-NOTICES.md"));
            foreach (string notice in new[] { "Copyright (c) 2020 BepInEx", "Copyright (c) 2017 Andreas Pardeike", "Copyright (c) 2015 - 2020 0x0ade", "Copyright (c) 2008 - 2015 Jb Evain" })
            {
                Assert.Contains(notice, notices);
            }
            Assert.Equal(4, Regex.Matches(notices, "Permission is hereby granted, free of charge").Count);
            Assert.Contains("THIRD-PARTY-NOTICES.md", File.ReadAllText(Path.Combine(TestPaths.Root, "tools", "package.ps1")));
        }
    }
}
