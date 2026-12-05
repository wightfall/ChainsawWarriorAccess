using System;
using System.IO;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// The tests read the game's DLLs from the folder their build compiled against (Directory.Build.props, or
    /// dotnet test -p:GameDir=...), so a developer with the game outside the default Steam folder sets it once.
    /// </summary>
    public class GameFolderTests
    {
        private static string Full(string dir)
        {
            return Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }

        [Fact]
        public void TheBuildWritesItsGameFolderIntoTheTests()
        {
            Assert.EndsWith(Path.Combine("CWSteamPC_Data", "Managed"), Full(TestPaths.BuiltManaged), StringComparison.OrdinalIgnoreCase);
            Assert.True(File.Exists(Path.Combine(TestPaths.BuiltManaged, "Assembly-CSharp.dll")), "No game in " + TestPaths.BuiltManaged);
        }

        /// <summary>CWACCESS_GAME_DIR (older instructions) may only name the folder the tests were built against.</summary>
        [Fact]
        public void TheTestsReadTheGameFolderTheyWereBuiltAgainst()
        {
            string env = Environment.GetEnvironmentVariable("CWACCESS_GAME_DIR");
            Assert.True(string.Equals(Full(TestPaths.Managed), Full(TestPaths.BuiltManaged), StringComparison.OrdinalIgnoreCase),
                "CWACCESS_GAME_DIR is " + env + ", but the tests were built against " + TestPaths.BuiltManaged
                + ". Build and test with -p:GameDir=\"" + env + "\" (or clear CWACCESS_GAME_DIR).");
        }
    }
}
