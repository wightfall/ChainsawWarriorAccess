using System;
using System.CodeDom.Compiler;
using System.IO;
using System.Threading;
using CWAccess.Boot;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// CWAccess.Boot, the code the game calls at the start of every scene: it starts the mod in the game's CWAccess
    /// folder once, and when the mod cannot start, the game carries on and CWAccess\boot.log says why. The game folder is
    /// a temporary one with a small fake mod; each run is in an AppDomain of its own, so the fake mod can be deleted
    /// afterwards and "once" starts afresh.
    /// </summary>
    public sealed class LoaderTests : IDisposable
    {
        private readonly string game = TestPaths.NewTempDir();

        private string ModDir => Path.Combine(game, "CWAccess");

        private string BootLog => Path.Combine(ModDir, "boot.log");

        public void Dispose()
        {
            for (int i = 0; i < 30 && Directory.Exists(game); i++)
            {
                try
                {
                    Directory.Delete(game, true);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    Thread.Sleep(100);
                }
            }
        }

        [Fact]
        public void TheModInTheGamesFolderStartsOnceWithItsFolder()
        {
            Directory.CreateDirectory(ModDir);
            FakeMod(ModDir, "public static void Init(string modDir) { System.IO.File.AppendAllText(System.IO.Path.Combine(modDir, \"started.txt\"), modDir + \"\\n\"); }");
            Run(times: 3);
            Assert.Equal(new[] { ModDir }, File.ReadAllLines(Path.Combine(ModDir, "started.txt")));
            Assert.False(File.Exists(BootLog));
        }

        [Fact]
        public void AModThatFailsToStartIsWrittenToBootLogAndTheGameCarriesOn()
        {
            Directory.CreateDirectory(ModDir);
            FakeMod(ModDir, "public static void Init(string modDir) { throw new System.InvalidOperationException(\"the mod broke\"); }");
            Run();
            string log = File.ReadAllText(BootLog);
            Assert.Contains("CWAccess failed to start", log);
            Assert.Contains("the mod broke", log);
        }

        [Fact]
        public void AMissingModIsWrittenToBootLog()
        {
            Directory.CreateDirectory(ModDir);
            Run();
            Assert.Contains("CWAccess.dll", File.ReadAllText(BootLog));
        }

        [Fact]
        public void AModWithoutItsInitIsWrittenToBootLog()
        {
            Directory.CreateDirectory(ModDir);
            FakeMod(ModDir, "public static void Start() { }");
            Run();
            Assert.Contains("Init(string)", File.ReadAllText(BootLog));
        }

        /// <summary>The mod folder was deleted but the game still calls the loader: the game carries on, nothing is created.</summary>
        [Fact]
        public void WithoutTheModsFolderTheGameCarriesOn()
        {
            Run();
            Assert.False(Directory.Exists(ModDir));
        }

        /// <summary>The libraries the mod brings (Harmony and its helpers) are found in the mod's folder.</summary>
        [Fact]
        public void TheModsOwnLibrariesAreFoundInItsFolder()
        {
            Directory.CreateDirectory(ModDir);
            FakeMod(ModDir, "public static void Init(string modDir) { }");
            string library = Compile(ModDir, "public static class Helper { }");
            Assert.Equal(library, Run(load: Path.GetFileNameWithoutExtension(library)));
        }

        /// <summary>
        /// Starts the loader for the game folder, the given number of times, in an AppDomain of its own; returns where the
        /// library named by load was found by name afterwards (null when not asked).
        /// </summary>
        private string Run(int times = 1, string load = null)
        {
            AppDomain domain = AppDomain.CreateDomain("loader-test", null, new AppDomainSetup { ApplicationBase = AppDomain.CurrentDomain.BaseDirectory });
            try
            {
                domain.SetData("game", game);
                domain.SetData("times", times);
                domain.SetData("load", load);
                domain.DoCallBack(InDomain.Start);
                return (string)domain.GetData("found");
            }
            finally
            {
                AppDomain.Unload(domain);
            }
        }

        /// <summary>Runs inside the test's AppDomain.</summary>
        private static class InDomain
        {
            public static void Start()
            {
                AppDomain d = AppDomain.CurrentDomain;
                for (int i = 0; i < (int)d.GetData("times"); i++) Loader.StartIn((string)d.GetData("game"));
                if (d.GetData("load") is string name) d.SetData("found", System.Reflection.Assembly.Load(name).Location);
            }
        }

        /// <summary>A CWAccess.dll whose CWAccess.Entry has the given members (its assembly name is new, so it never clashes with the real mod).</summary>
        private static void FakeMod(string dir, string members)
        {
            string dll = Compile(dir, "namespace CWAccess { public static class Entry { " + members + " } }");
            File.Move(dll, Path.Combine(dir, "CWAccess.dll"));
        }

        /// <summary>Compiles a library into the folder under a new name and returns its path.</summary>
        private static string Compile(string dir, string source)
        {
            string dll = Path.Combine(dir, "Fake" + Guid.NewGuid().ToString("N") + ".dll");
            using (var csc = new Microsoft.CSharp.CSharpCodeProvider())
            {
                var options = new CompilerParameters { GenerateExecutable = false, OutputAssembly = dll };
                options.ReferencedAssemblies.Add("System.dll");
                CompilerResults result = csc.CompileAssemblyFromSource(options, source);
                result.TempFiles.Delete();
                Assert.False(result.Errors.HasErrors, result.Errors.Count > 0 ? result.Errors[0].ToString() : null);
            }
            return dll;
        }
    }
}
