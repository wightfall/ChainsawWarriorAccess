using System;
using System.Collections.Generic;
using System.Reflection;
using CWAccess.Speech;
using HarmonyLib;

namespace CWAccess.Patches
{
    /// <summary>
    /// Puts the mod's Harmony patches into the game one class at a time. Harmony's PatchAll stops at the first class
    /// that fails (a game method renamed by an update, say), which would leave every class after it unpatched; here a
    /// failing class costs only its own feature.
    /// </summary>
    internal static class Patcher
    {
        /// <summary>Patches every [HarmonyPatch] class of the mod (Entry.Init).</summary>
        public static void ApplyAll()
        {
            try
            {
                var harmony = new Harmony("cwaccess.chainsawwarrior");
                Apply(PatchClasses(typeof(Patcher).Assembly), t => harmony.CreateClassProcessor(t).Patch());
            }
            catch (Exception e)
            {
                // Harmony itself could not start: nothing is patched.
                Log.Error("Patching failed: " + e);
                Speaker.Queue(Loc.Get("mod_patches_failed"));
            }
        }

        /// <summary>
        /// Patches each class on its own and logs each failure; when any failed, the player is told once that some
        /// features are missing. Returns the names of the classes that failed.
        /// </summary>
        internal static List<string> Apply(IEnumerable<Type> classes, Action<Type> patch)
        {
            var failed = new List<string>();
            int done = 0;
            foreach (Type t in classes)
            {
                try
                {
                    patch(t);
                    done++;
                }
                catch (Exception e)
                {
                    failed.Add(t.Name);
                    Log.Error("Patch " + t.Name + " failed: " + e);
                }
            }
            Log.Info("Harmony patches applied: " + done + " of " + (done + failed.Count)
                + (failed.Count > 0 ? "; failed: " + string.Join(", ", failed.ToArray()) : string.Empty));
            if (failed.Count > 0) Speaker.Queue(Loc.Get("mod_patches_failed"));
            return failed;
        }

        /// <summary>The classes of the assembly marked [HarmonyPatch], in the order PatchAll takes them.</summary>
        internal static List<Type> PatchClasses(Assembly assembly)
        {
            var list = new List<Type>();
            foreach (Type t in AccessTools.GetTypesFromAssembly(assembly))
            {
                if (t != null && t.GetCustomAttributes(typeof(HarmonyPatch), false).Length > 0) list.Add(t);
            }
            return list;
        }
    }
}
