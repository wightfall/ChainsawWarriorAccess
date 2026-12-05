using System;
using System.Collections.Generic;
using CWAccess.Audio;
using CWAccess.Nav;
using CWAccess.Speech;

namespace CWAccess
{
    /// <summary>
    /// F2: every option of the mod as a list (all but CommandFile, a developer switch). Enter or Space switches
    /// on/off or goes to the next value, Left/Right change numbers, volumes, the language and the speech output; on a
    /// volume Enter plays its sound. Everything is saved at once to CWAccess.ini.
    /// </summary>
    internal static class SettingsPanel
    {
        /// <summary>Until when a second Enter on Reset resets everything; -1: Reset was not pressed.</summary>
        private static float resetArmedUntil = -1f;

        public static void Open()
        {
            InfoPanel.Open(() => Loc.Get("panel_settings"), Build(), help: "help_panel_settings");
        }

        /// <summary>The items; every text is looked up when spoken, so a language change shows at once.</summary>
        internal static List<NavItem> Build()
        {
            var items = new List<NavItem>
            {
                Heading("set_group_speech"),
                LanguageItem(),
                Choice("set_speech", Settings.SpeechOutput, () => Speaker.Detect(announce: true), "auto", "helper"),
                Toggle("set_braille", Settings.Braille),
                Toggle("set_roles", Settings.SpeakRoles),
                Toggle("set_position", Settings.AnnouncePosition),
                Toggle("set_actions", Settings.AnnounceActions),
                Toggle("set_dice", Settings.AnnounceDice),
                Toggle("set_stats", Settings.AnnounceStats),
                Toggle("set_equipment", Settings.AnnounceEquipment),
                Toggle("set_room", Settings.AnnounceRoom),
                Toggle("set_fullcard", Settings.FullCardOnTurn),
                Toggle("set_turnhint", Settings.TurnCardHint),
                Toggle("set_tutorials", Settings.ReadTutorials),
                Toggle("set_repeat", Settings.RepeatMessageOnReturn),
                Toggle("set_comic", Settings.DescribeComic),
                Toggle("set_achprogress", Settings.AnnounceAchievementProgress),
                Number("set_time", Settings.TimeEveryMinutes, 5, null),
                Heading("set_group_sound"),
                Toggle("set_cues", Settings.SoundCues),
                Number("set_cue_volume", Settings.CueVolume, 10, Cue.Activate),
            };
            foreach (Cue c in Enum.GetValues(typeof(Cue)))
            {
                Cue cue = c;
                Setting<int> s = Settings.CueVolumes[c];
                NavItem item = Number("cue_" + c, s, 10, cue);
                // The cue's name is looked up each time: it must follow a change of language made in this list.
                item.Text = () => Loc.Get("set_cue_item", CueName(cue), s.Value);
                item.Details = () => Loc.TryGet("cuedesc_" + cue) ?? CueName(cue);
                items.Add(item);
            }
            items.Add(Heading("set_group_other"));
            items.Add(Toggle("set_log", Settings.LogSpeech));
            items.Add(new NavItem
            {
                Key = "reset",
                Text = () => Loc.Get("set_reset"),
                Activate = Reset,
            });
            // Page Up / Page Down go from heading to heading.
            Paging.GroupByHeadings(items, i => i.Key != null && i.Key.StartsWith("set_group_"));
            return items;
        }

        public static string CueName(Cue c)
        {
            return Loc.TryGet("cue_" + c) ?? c.ToString();
        }

        private static NavItem Heading(string key)
        {
            return NavItem.Label(key, () => Loc.Get(key));
        }

        private static NavItem Toggle(string key, Setting<bool> entry)
        {
            return new NavItem
            {
                Key = key,
                IsSwitch = true,
                Text = () => Loc.Role("role_checkbox", Loc.Get(key), Loc.Get(entry.Value ? "state_on" : "state_off")),
                Activate = () =>
                {
                    entry.Value = !entry.Value;
                    Log.LogSpeech = Settings.LogSpeech.Value;
                    // The sound cue setting's own cue plays after switching it on.
                    CuePlayer.Play(entry.Value ? Cue.ToggleOn : Cue.ToggleOff);
                    Speaker.Say(Loc.Get(entry.Value ? "state_on" : "state_off"));
                },
            };
        }

        /// <summary>
        /// A number between the setting's Min and Max, the same range as in the file: Left/Right step down or up and
        /// stop at the ends. preview: the cue a volume plays when changed and on Enter; a number without one (the
        /// time) goes up one step on Enter instead, and from its highest value back to its lowest.
        /// </summary>
        private static NavItem Number(string key, Setting<int> entry, int step, Cue? preview)
        {
            // 0 minutes means never: said as "off". A volume of 0 is just 0.
            Func<int, string> valueText = v => v == 0 && !preview.HasValue ? Loc.Get("state_off") : v.ToString();
            Action<int> set = v =>
            {
                entry.Value = Math.Max(entry.Min, Math.Min(entry.Max, v));
                if (preview.HasValue) CuePlayer.Preview(preview.Value);
                Speaker.Say(valueText(entry.Value));
            };
            return new NavItem
            {
                Key = key,
                Text = () => Loc.Role("role_number", Loc.Get(key), valueText(entry.Value)),
                Adjust = dir => set(entry.Value + dir * step),
                Activate = () =>
                {
                    if (preview.HasValue) CuePlayer.Preview(preview.Value);
                    else set(entry.Value >= entry.Max ? entry.Min : entry.Value + step);
                },
            };
        }

        /// <summary>
        /// A setting with a few named values (text key_value each): Enter, Space and Left/Right go through them; changed
        /// runs after a change.
        /// </summary>
        private static NavItem Choice(string key, Setting<string> entry, Action changed, params string[] values)
        {
            Func<string> valueText = () => Loc.Get(key + "_" + entry.Value);
            Action<int> change = dir =>
            {
                int i = Array.FindIndex(values, v => string.Equals(v, entry.Value, StringComparison.OrdinalIgnoreCase));
                i = (i < 0 ? 0 : i + dir + values.Length) % values.Length;
                entry.Value = values[i];
                Speaker.Say(valueText());
                if (changed != null) changed();
            };
            return new NavItem
            {
                Key = key,
                Text = () => Loc.Role("role_number", Loc.Get(key), valueText()),
                Adjust = change,
                Activate = () => change(1),
            };
        }

        /// <summary>Left/Right or Enter go through English and every language file; the change is immediate.</summary>
        private static NavItem LanguageItem()
        {
            Action<int> change = dir =>
            {
                List<Loc.Choice> list = Loc.Available();
                var codes = new List<string> { "auto" };
                foreach (Loc.Choice c in list) codes.Add(c.Code);
                int i = codes.FindIndex(c => string.Equals(c, Settings.Language.Value, StringComparison.OrdinalIgnoreCase));
                i = (i < 0 ? 0 : i + dir + codes.Count) % codes.Count;
                Settings.Language.Value = codes[i];
                Loc.Use(codes[i]);
                Speaker.Say(LanguageText());
            };
            return new NavItem
            {
                Key = "language",
                Text = () => Loc.Role("role_number", Loc.Get("set_language"), LanguageText()),
                Adjust = change,
                Activate = () => change(1),
            };
        }

        private static string LanguageText()
        {
            string setting = Settings.Language.Value;
            if (string.Equals(setting, "auto", StringComparison.OrdinalIgnoreCase)) return Loc.Get("set_language_auto", Loc.LanguageName);
            return Loc.LanguageName;
        }

        /// <summary>Tests: the reset is not armed.</summary>
        internal static void ResetForTests()
        {
            resetArmedUntil = -1f;
        }

        /// <summary>Enter twice within 3 seconds puts every option back to its default.</summary>
        private static void Reset()
        {
            float now = Clock.Now;
            if (now > resetArmedUntil)
            {
                resetArmedUntil = now + 3f;
                Speaker.Say(Loc.Get("set_reset_confirm"));
                return;
            }
            resetArmedUntil = -1f;
            Settings.ResetAll();
            Loc.Use(Settings.Language.Value);
            // The speech output may have gone back from the helper to automatic: choose the voice again now rather
            // than at the speech thread's next check.
            Speaker.Detect();
            Speaker.Say(Loc.Get("set_reset_done"));
        }
    }
}
