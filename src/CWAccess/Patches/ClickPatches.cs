using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace CWAccess.Patches
{
    /// <summary>
    /// The game's buttons all work the same way: NGUI sends OnClick to the button, the button forwards
    /// "OnButtonPress" to its screen, and the screen raycasts from the mouse position to find out which
    /// button was hit. To press a button from the keyboard we send OnClick ourselves and, for the duration
    /// of that call, make the raycast report the button we chose.
    /// </summary>
    [HarmonyPatch(typeof(Physics), nameof(Physics.Raycast), new[] { typeof(Ray), typeof(RaycastHit), typeof(float) },
        new[] { ArgumentType.Normal, ArgumentType.Out, ArgumentType.Normal })]
    internal static class ClickPatches
    {
        private static readonly FieldInfo ColliderField = typeof(RaycastHit).GetField("m_Collider", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo PointField = typeof(RaycastHit).GetField("m_Point", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>When set, Physics.Raycast(ray, out hit, distance) returns this collider.</summary>
        public static Collider Forced;

        private static bool Prefix(ref RaycastHit hitInfo, ref bool __result)
        {
            if (Forced == null) return true;
            object boxed = new RaycastHit();
            ColliderField.SetValue(boxed, Forced);
            PointField.SetValue(boxed, Forced.transform.position);
            hitInfo = (RaycastHit)boxed;
            __result = true;
            return false;
        }

        /// <summary>
        /// Clicks a button exactly as a mouse click would; false when the button is gone. Throws when the game's own code
        /// for the button failed: every click comes from a key press, and AccessController then says it did not work.
        /// </summary>
        public static bool Click(GameObject button)
        {
            if (!UnityObj.Alive(button)) return false;
            // Tests record the click instead.
            if (UnityObj.Fake != null) return UnityObj.Fake.Click(button);
            return ClickNative(button);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool ClickNative(GameObject button)
        {
            // Asked first: the click may destroy the button.
            string name = button.name;
            var errors = new ClickErrors();
            Forced = button.collider;
            // Nothing else in the game or the mod uses this callback.
            Application.RegisterLogCallback(errors.OnLog);
            try
            {
                // Same sequence as a real mouse click; button messages and sounds may listen to any of them.
                button.SendMessage("OnPress", true, SendMessageOptions.DontRequireReceiver);
                button.SendMessage("OnPress", false, SendMessageOptions.DontRequireReceiver);
                button.SendMessage("OnClick", SendMessageOptions.DontRequireReceiver);
            }
            finally
            {
                Application.RegisterLogCallback(null);
                Forced = null;
            }
            errors.ThrowIfAny(name);
            return true;
        }

        /// <summary>Runs an action while raycasts report the given collider (for game code that raycasts on its own).</summary>
        public static void WithForcedHit(Collider col, Action action)
        {
            Forced = col;
            try
            {
                action();
            }
            finally
            {
                Forced = null;
            }
        }
    }

    /// <summary>
    /// Notices an error in the game's own code for a button while it is clicked. The error does not come out of
    /// SendMessage: Unity writes it to its own log (output_log.txt) and goes on, as if the press had worked.
    /// </summary>
    internal sealed class ClickErrors
    {
        private string first;

        /// <summary>Unity's log callback (Application.RegisterLogCallback), called for every line of its log.</summary>
        public void OnLog(string message, string stackTrace, LogType type)
        {
            if (type == LogType.Exception && first == null) first = message + "\n" + stackTrace;
        }

        public void ThrowIfAny(string button)
        {
            if (first != null) throw new InvalidOperationException("the game's own code for " + button + " failed: " + first);
        }
    }
}
