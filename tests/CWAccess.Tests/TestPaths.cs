using System;
using System.IO;
using System.Reflection;

// Several tests switch the mod's language and the game's text table, which are static: run them one at a time.
[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true)]

namespace CWAccess.Tests
{
    internal static class TestPaths
    {
        /// <summary>The repository root (the folder with ChainsawWarriorAccess.sln).</summary>
        public static string Root
        {
            get
            {
                string dir = AppDomain.CurrentDomain.BaseDirectory;
                while (dir != null && !File.Exists(Path.Combine(dir, "ChainsawWarriorAccess.sln"))) dir = Path.GetDirectoryName(dir);
                return dir ?? throw new InvalidOperationException("Repository root not found");
            }
        }

        public static string ModSource => Path.Combine(Root, "src", "CWAccess");

        public static string InstallerSource => Path.Combine(Root, "src", "CWAccess.Installer");

        public static string Thai => Path.Combine(ModSource, "Languages", "th.txt");

        /// <summary>Where Steam installs the game; Directory.Build.props uses the same folder when no other is given.</summary>
        public const string DefaultGameDir = @"C:\Program Files (x86)\Steam\steamapps\common\ChainsawWarrior";

        /// <summary>
        /// The game's Managed folder the tests were compiled against: Directory.Build.props's, or the one given with
        /// dotnet test -p:GameDir=... (the test project writes it into this assembly). The default Steam folder when an
        /// older build did not write it.
        /// </summary>
        public static string BuiltManaged
        {
            get
            {
                foreach (AssemblyMetadataAttribute a in typeof(TestPaths).Assembly.GetCustomAttributes(typeof(AssemblyMetadataAttribute), false))
                {
                    if (a.Key == "CWAccess.ManagedDir" && !string.IsNullOrEmpty(a.Value)) return a.Value;
                }
                return Path.Combine(DefaultGameDir, "CWSteamPC_Data", "Managed");
            }
        }

        /// <summary>
        /// The game's Managed folder the tests read: CWACCESS_GAME_DIR's when it is set (older instructions; GameFolderTests
        /// fails when it is not the folder of the build), otherwise the one the tests were compiled against.
        /// </summary>
        public static string Managed
        {
            get
            {
                string game = Environment.GetEnvironmentVariable("CWACCESS_GAME_DIR");
                return string.IsNullOrEmpty(game) ? BuiltManaged : Path.Combine(game, "CWSteamPC_Data", "Managed");
            }
        }

        /// <summary>The game's own Assembly-CSharp.dll: the installer's backup when the game is set up for the mod.</summary>
        public static string OriginalAssembly
        {
            get
            {
                string backup = Path.Combine(Managed, "Assembly-CSharp.dll.cwaccess-original");
                return File.Exists(backup) ? backup : Path.Combine(Managed, "Assembly-CSharp.dll");
            }
        }

        public static string NewTempDir()
        {
            string d = Path.Combine(Path.GetTempPath(), "cwaccess-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(d);
            return d;
        }
    }
}
