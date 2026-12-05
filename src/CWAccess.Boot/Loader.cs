using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;

// The tests run the loader on a fake game folder through StartIn.
[assembly: InternalsVisibleTo("CWAccess.Tests")]

namespace CWAccess.Boot
{
    /// <summary>
    /// The only code the installer adds a call to: the first line of CUIManager.Initialise, which the game runs
    /// at the start of every scene. Loads the mod from the CWAccess folder next to the game, once.
    /// Any failure is written to CWAccess\boot.log and the game carries on without the mod.
    /// </summary>
    public static class Loader
    {
        private static bool started;
        private static string modDir;

        /// <summary>What the game calls. The setup looks for exactly this: public, static, no parameters.</summary>
        public static void Start()
        {
            StartIn(null);
        }

        /// <summary>Start for a given game folder; null asks Unity where the game is (tests give a fake folder).</summary>
        internal static void StartIn(string gameDir)
        {
            if (started) return;
            started = true;
            try
            {
                modDir = Path.Combine(gameDir ?? GameFolder(), "CWAccess");
                AppDomain.CurrentDomain.AssemblyResolve += Resolve;
                Assembly mod = Assembly.LoadFrom(Path.Combine(modDir, "CWAccess.dll"));
                Type entry = mod.GetType("CWAccess.Entry", true);
                MethodInfo init = entry.GetMethod("Init", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
                if (init == null) throw new MissingMethodException("CWAccess.Entry", "Init(string)");
                init.Invoke(null, new object[] { modDir });
            }
            catch (Exception e)
            {
                Write("CWAccess failed to start: " + e);
            }
        }

        /// <summary>The game folder, above ...\ChainsawWarrior\CWSteamPC_Data. Unity's call is in a method of its own:
        /// outside the game a method calling into the engine cannot even be compiled.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string GameFolder()
        {
            return Path.GetDirectoryName(UnityEngine.Application.dataPath);
        }

        private static Assembly Resolve(object sender, ResolveEventArgs args)
        {
            try
            {
                string name = new AssemblyName(args.Name).Name;
                string path = Path.Combine(modDir, name + ".dll");
                return File.Exists(path) ? Assembly.LoadFrom(path) : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static void Write(string text)
        {
            try
            {
                if (modDir != null && Directory.Exists(modDir)) File.AppendAllText(Path.Combine(modDir, "boot.log"), DateTime.Now + " " + text + Environment.NewLine);
            }
            catch (Exception)
            {
                // Unity's log below still has it.
            }
            try
            {
                UnityLog(text);
            }
            catch (Exception)
            {
                // Nowhere left to report to.
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void UnityLog(string text)
        {
            UnityEngine.Debug.LogError(text);
        }
    }
}
