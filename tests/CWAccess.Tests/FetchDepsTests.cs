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
    }
}
