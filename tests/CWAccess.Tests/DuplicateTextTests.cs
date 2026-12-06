using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// A text defined twice is silently lost: in Loc.cs the later line wins, in a language file the last one. Texts
    /// are added in many places at once, and merging those changes can bring the same key in twice.
    /// </summary>
    public class DuplicateTextTests
    {
        [Fact]
        public void NoTextOfTheModIsDefinedTwice()
        {
            string src = File.ReadAllText(Path.Combine(TestPaths.ModSource, "Loc.cs"));
            List<string> twice = Regex.Matches(src, "^\\s*\\[\"([^\"]+)\"\\]\\s*=", RegexOptions.Multiline).Cast<Match>()
                .GroupBy(m => m.Groups[1].Value).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            Assert.True(twice.Count == 0, "Defined twice in Loc.cs: " + string.Join(", ", twice));
        }

        [Fact]
        public void NoTextIsTranslatedTwiceInALanguageFile()
        {
            foreach (string path in Directory.GetFiles(Path.Combine(TestPaths.ModSource, "Languages"), "*.txt"))
            {
                var seen = new HashSet<string>();
                var twice = new List<string>();
                string section = string.Empty;
                foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string line = raw.Trim().TrimStart('﻿');
                    if (line.StartsWith("[") && line.EndsWith("]"))
                    {
                        section = line;
                        continue;
                    }
                    int eq = line.IndexOf('=');
                    if (line.Length == 0 || line.StartsWith("#") || eq <= 0) continue;
                    string key = section + line.Substring(0, eq).Trim();
                    if (!seen.Add(key)) twice.Add(key);
                }
                Assert.True(twice.Count == 0, Path.GetFileName(path) + " has these twice: " + string.Join(", ", twice));
            }
        }
    }
}
