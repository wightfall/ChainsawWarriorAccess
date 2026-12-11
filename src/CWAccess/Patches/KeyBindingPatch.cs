using HarmonyLib;

namespace CWAccess.Patches
{
    /// <summary>
    /// NGUI's UIButtonKeyBinding clicks the button it sits on by itself when its key is let go. On a key the mod handles
    /// (Enter, Escape, a letter...) that key would act twice: once through the mod, and once more on that button, which
    /// may not even be on the screen the player hears. Such a binding stays quiet; bindings on other keys work as before.
    /// </summary>
    [HarmonyPatch(typeof(UIButtonKeyBinding), "Update")]
    internal static class KeyBindingPatch
    {
        internal static bool Prefix(UIButtonKeyBinding __instance)
        {
            return !AccessController.Handles(__instance.keyCode);
        }
    }
}
