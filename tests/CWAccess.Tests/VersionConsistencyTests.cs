using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using CWAccess.Installer;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// One version everywhere: the mod says Entry.Version when it starts, the setup compares the version of the installed
    /// CWAccess.dll with its own to offer an update, and the release files are named after Directory.Build.props. A
    /// version changed in one place only would make the setup offer the same version again, or never.
    /// </summary>
    public class VersionConsistencyTests
    {
        /// <summary>The &lt;Version&gt; of Directory.Build.props, "0.3.11".</summary>
        private static string PropsVersion
        {
            get
            {
                XDocument props = XDocument.Load(Path.Combine(TestPaths.Root, "Directory.Build.props"));
                return props.Descendants().Single(e => e.Name.LocalName == "Version").Value.Trim();
            }
        }

        /// <summary>The same version with four parts, as .NET writes it into a program: "0.3.11.0".</summary>
        private static Version Expected => Versions.Normalize(new Version(PropsVersion));

        private static string InTestFolder(string file)
        {
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, file);
            Assert.True(File.Exists(path), file + " is not built next to the tests");
            return path;
        }

        [Fact]
        public void EntryVersionIsTheVersionOfDirectoryBuildProps()
        {
            Assert.Equal(Entry.Version, PropsVersion);
            // package.ps1 and the setup's release names expect three numbers.
            Assert.Matches(@"^\d+\.\d+\.\d+$", Entry.Version);
        }

        /// <summary>package.ps1 refuses to package when Entry.cs does not say the version of Directory.Build.props.</summary>
        [Fact]
        public void TheVersionLineThatPackageChecksIsInEntry()
        {
            string entry = File.ReadAllText(Path.Combine(TestPaths.ModSource, "Entry.cs"));
            Assert.Contains("Version = \"" + PropsVersion + "\"", entry);
        }

        [Fact]
        public void TheBuiltModCarriesTheVersion()
        {
            Assembly mod = typeof(Entry).Assembly;
            Assert.Equal(Expected, mod.GetName().Version);
            FileVersionInfo info = FileVersionInfo.GetVersionInfo(mod.Location);
            Assert.Equal(Expected, new Version(info.FileVersion));
            // Newer SDKs add "+commit" to the product version.
            Assert.Equal(PropsVersion, info.ProductVersion.Split('+')[0]);
        }

        /// <summary>The setup reads the installed mod's file version and compares it with its own version.</summary>
        [Fact]
        public void TheSetupCarriesTheVersionOfTheModItInstalls()
        {
            string setup = InTestFolder("CWAccess-Setup.exe");
            Version own = Versions.Normalize(AssemblyName.GetAssemblyName(setup).Version);
            Assert.Equal(Expected, own);
            Assert.Equal(Expected, new Version(FileVersionInfo.GetVersionInfo(setup).FileVersion));
            Version installed = Versions.Normalize(new Version(FileVersionInfo.GetVersionInfo(InTestFolder("CWAccess.dll")).FileVersion));
            Assert.Equal(own, installed);
        }

        [Theory]
        [InlineData("CWAccess.Boot.dll")]
        [InlineData("CWAccess.SpeechHost.exe")]
        public void TheOtherProgramsOfTheReleaseCarryTheVersion(string file)
        {
            string path = InTestFolder(file);
            Assert.Equal(Expected, AssemblyName.GetAssemblyName(path).Version);
            Assert.Equal(Expected, new Version(FileVersionInfo.GetVersionInfo(path).FileVersion));
        }
    }
}
