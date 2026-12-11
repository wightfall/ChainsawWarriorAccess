using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using CWAccess.Game;
using CWAccess.Nav;
using CWAccess.Patches;
using CWAccess.Speech;
using UnityEngine;

namespace CWAccess.Screens
{
    /// <summary>
    /// The game's options: two volume sliders and three on/off switches. Their captions are separate labels
    /// on screen, so the items are built from the screen's own fields instead of the generic scan.
    /// </summary>
    internal sealed class OptionsScreen : GenericScreen
    {
        private readonly COptionsScreen screen;

        public OptionsScreen(GameObject root) : base("Options", root)
        {
            screen = UnityObj.Get<COptionsScreen>(root);
        }

        public override List<NavItem> Build()
        {
            if (!UnityObj.Alive(screen)) return base.Build();
            var items = new List<NavItem>
            {
                Slider("music", screen.mpMusicSlider, screen.mpMusicTitle, screen.mpMusicText, "opt_music"),
                Slider("sfx", screen.mpSFXSlider, screen.mpSFXTitle, screen.mpSFXText, "opt_sfx"),
                // The captions are the scene's own labels ("Dice Animations", "New Equipment"; the game's text table has
                // "Dice Animation" and "Extra Equipment", which the screen never shows): found by object name.
                Switch("dice", screen.mpDiceEnabledButton, "Text_DiceAnimations", "opt_dice", () => CGameManager.mbDiceEnabled),
                Switch("tutorial", screen.mpTutorialReplayButton, "Text_ReplayTutorial", "opt_tutorial", () => CGameManager.mbReplayTutorial),
                Switch("newequipment", screen.mpNewEquipmentButton, "Text_New_Equipment", "opt_new_equipment", () => CGameManager.mbNewEquipment),
            };
            GameObject back = BackButton();
            if (UnityObj.Alive(back))
            {
                items.Add(NavItem.Button("back", () => Loc.Role("role_button", UIScan.Fallback(Caption(UnityObj.FindChild(back, "Text_Back")), back)),
                    () => ClickPatches.Click(back)));
            }
            items.RemoveAll(i => i == null);
            return items;
        }

        /// <summary>Escape presses the screen's own Back button (it saves the options).</summary>
        protected override GameObject BackButton()
        {
            GameObject go = UnityObj.Alive(screen) ? UnityObj.GameObjectOf(screen.mpBack) : null;
            return UIScan.IsEnabled(go) ? go : base.BackButton();
        }

        private static string Caption(GameObject labelObject)
        {
            return G.LabelText(UnityObj.Get<UILabel>(labelObject));
        }

        private NavItem Slider(string key, UISlider slider, UILabel title, UILabel number, string fallback)
        {
            if (!UnityObj.Alive(slider)) return null;
            Func<string> name = () =>
            {
                string t = G.LabelText(title);
                return t.Length > 0 ? t : Loc.Get(fallback);
            };
            return new NavItem
            {
                Key = key,
                Go = UnityObj.GameObjectOf(slider),
                Text = () => Loc.Role("role_slider", name(), VolumeText(G.LabelText(number), slider.sliderValue)),
                Adjust = dir =>
                {
                    SetSlider(slider, NextVolume(slider.sliderValue, dir, slider.numberOfSteps));
                    Speaker.Say(VolumeText(G.LabelText(number), slider.sliderValue) + "%");
                },
            };
        }

        /// <summary>
        /// The volume as the screen shows it: the number next to the slider, which the game writes as the value times
        /// 100 rounded down (54 for 0.549); worked out the same way when that number is missing.
        /// </summary>
        internal static string VolumeText(string shown, float value)
        {
            int n;
            if (!string.IsNullOrEmpty(shown) && int.TryParse(shown.Trim(), out n)) return n.ToString();
            return Mathf.FloorToInt(Mathf.Clamp01(value) * 100f).ToString();
        }

        /// <summary>
        /// The next volume for Left (-1) or Right (+1): the slider's own step when it has steps, otherwise the next
        /// multiple of 5 shown on screen (54 goes to 55 or 50). The value is put in the middle of its whole number, so
        /// the screen shows exactly that number however the game rounds.
        /// </summary>
        internal static float NextVolume(float value, int dir, int steps)
        {
            value = Mathf.Clamp01(value);
            if (steps > 1)
            {
                int step = Mathf.RoundToInt(value * (steps - 1)) + dir;
                return Mathf.Clamp01(step / (float)(steps - 1));
            }
            int shown = Mathf.FloorToInt(value * 100f + 0.0001f);
            int target = dir > 0 ? (shown / 5 + 1) * 5 : ((shown + 4) / 5 - 1) * 5;
            if (target <= 0) return 0f;
            if (target >= 100) return 1f;
            return (target + 0.5f) / 100f;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SetSlider(UISlider slider, float value)
        {
            // Calls the game's own handler, which sets the volume and the number on screen.
            slider.sliderValue = value;
        }

        /// <summary>A switch; its caption is the game's label of that name if found, else the mod's own name.</summary>
        private NavItem Switch(string key, UICheckbox box, string captionObject, string fallback, Func<bool> state)
        {
            if (!UnityObj.Alive(box)) return null;
            GameObject go = UnityObj.GameObjectOf(box);
            return new NavItem
            {
                Key = key,
                Go = go,
                IsSwitch = true,
                Text = () =>
                {
                    string caption = Caption(UnityObj.FindChild(root, captionObject));
                    return Loc.Role("role_checkbox", !string.IsNullOrEmpty(caption) ? caption : Loc.Get(fallback), Loc.Get(state() ? "state_on" : "state_off"));
                },
                Activate = () => ClickPatches.Click(go),
            };
        }

        public override int InitialFocus(List<NavItem> items)
        {
            return 0;
        }
    }
}
