using CWAccess.Patches;
using UnityEngine;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// A button of the game that clicks itself on a key (NGUI's UIButtonKeyBinding) stays quiet on the keys the mod
    /// handles, so Enter, Escape or a letter acts once, through the mod. On other keys it works as before.
    /// </summary>
    public class KeyBindingPatchTests : ModTest
    {
        private UIButtonKeyBinding Binding(KeyCode key)
        {
            UIButtonKeyBinding binding = Unity.Add<UIButtonKeyBinding>(Unity.Object("Button_Bound"));
            binding.keyCode = key;
            return binding;
        }

        /// <summary>A binding on a key the mod handles does not click its button.</summary>
        [Fact]
        public void ABindingOnAKeyTheModHandlesStaysQuiet()
        {
            KeyCode[] keys =
            {
                KeyCode.Return, KeyCode.KeypadEnter, KeyCode.Space, KeyCode.Escape, KeyCode.Backspace, KeyCode.Tab,
                KeyCode.UpArrow, KeyCode.F1, KeyCode.Alpha1, KeyCode.Keypad4, KeyCode.A, KeyCode.I, KeyCode.Z,
                KeyCode.LeftControl, KeyCode.RightControl,
            };
            foreach (KeyCode key in keys)
            {
                Assert.True(AccessController.Handles(key), key.ToString());
                Assert.False(KeyBindingPatch.Prefix(Binding(key)), key.ToString());
            }
        }

        /// <summary>A binding on a key the mod leaves alone works as before; so does one without a key.</summary>
        [Fact]
        public void ABindingOnAnotherKeyWorksAsBefore()
        {
            foreach (KeyCode key in new[] { KeyCode.F3, KeyCode.F10, KeyCode.Alpha5, KeyCode.Keypad9, KeyCode.Insert, KeyCode.None })
            {
                Assert.False(AccessController.Handles(key), key.ToString());
                Assert.True(KeyBindingPatch.Prefix(Binding(key)), key.ToString());
            }
        }
    }
}
