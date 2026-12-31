using System;
using System.Collections.Generic;
using CWAccess.Speech;
using UnityEngine;

namespace CWAccess.Nav
{
    /// <summary>Moves a virtual focus through the items of the active screen and speaks them.</summary>
    internal static class Navigator
    {
        private static ScreenContext context;
        private static List<NavItem> items = new List<NavItem>();
        private static int index;
        private static float nextRefresh;
        private static string watchKey;
        private static string watchText;
        private static float watchUntil;

        public static ScreenContext Context => context;

        public static NavItem Focused => index >= 0 && index < items.Count ? items[index] : null;

        public static IList<NavItem> Items => items;

        /// <summary>Switches to a screen. Announces it unless quiet.</summary>
        public static void SetContext(ScreenContext ctx, bool announce = true)
        {
            SetContext(ctx, announce, null);
        }

        /// <summary>
        /// Switches to a screen. When it is the screen the mark was taken on (a list over it closed), the focus goes back
        /// to the marked item instead of the screen's first one.
        /// </summary>
        public static void SetContext(ScreenContext ctx, bool announce, FocusMark back)
        {
            if (announce && ctx != null && !(ctx is InfoPanel)) Audio.CuePlayer.Play(Audio.Cue.Screen);
            if (context != null) context.OnLeave();
            context = ctx;
            items = new List<NavItem>();
            index = 0;
            // A press on the screen that was left is not followed on the next one.
            watchUntil = 0f;
            if (context == null) return;
            context.OnEnter();
            // Any screen that opened ends it, the board too; a list over the box does not.
            if (!(context is InfoPanel)) Screens.GenericScreen.QuestionIsOver();
            Rebuild(keepFocus: false);
            int first = back != null && back.ContextId == context.Id ? back.IndexIn(items) : context.InitialFocus(items);
            index = Mathf.Clamp(first, 0, Mathf.Max(0, items.Count - 1));
            nextRefresh = Clock.Now + context.RefreshInterval;
            if (announce) AnnounceScreen(interrupt: false);
        }

        /// <summary>Where the focus is now, to put it back with SetContext later; null without a screen.</summary>
        public static FocusMark MarkFocus()
        {
            if (context == null) return null;
            NavItem f = Focused;
            return new FocusMark(context.Id, f != null ? f.Key : null, index);
        }

        public static void AnnounceScreen(bool interrupt)
        {
            if (context == null) return;
            var parts = new List<string> { context.Title(), context.Intro() };
            NavItem f = Focused;
            if (f != null && context.AnnounceFocusOnEnter) parts.Add(Spoken(f));
            Speaker.Output(TextUtil.Join(parts), interrupt);
        }

        /// <summary>Rebuild the item list now (after something changed on screen).</summary>
        public static void Rebuild(bool keepFocus = true)
        {
            if (context == null) return;
            string key = keepFocus && Focused != null ? Focused.Key : null;
            int oldIndex = index;
            List<NavItem> fresh;
            try
            {
                fresh = context.Build() ?? new List<NavItem>();
            }
            catch (Exception e)
            {
                Log.Error("Building items for " + context.Id + " failed: " + e);
                fresh = new List<NavItem>();
            }
            // A gap (null) in a screen's list must not stop the keys working.
            fresh.RemoveAll(i => i == null);
            items = fresh;
            if (key != null)
            {
                int found = items.FindIndex(i => i.Key == key);
                index = found >= 0 ? found : Mathf.Clamp(oldIndex, 0, Mathf.Max(0, items.Count - 1));
            }
            else
            {
                index = Mathf.Clamp(index, 0, Mathf.Max(0, items.Count - 1));
            }
        }

        public static void Tick()
        {
            if (context == null) return;
            context.Tick();
            if (Clock.Now >= nextRefresh)
            {
                nextRefresh = Clock.Now + context.RefreshInterval;
                Rebuild();
                CheckWatched();
            }
        }

        /// <summary>Says the pressed item again if its text changed because of the press.</summary>
        private static void CheckWatched()
        {
            if (watchUntil <= 0f) return;
            if (Clock.Now > watchUntil)
            {
                watchUntil = 0f;
                return;
            }
            NavItem f = Focused;
            if (f != null && f.Key == watchKey)
            {
                string now = f.Speak();
                if (now != watchText)
                {
                    watchUntil = 0f;
                    Speaker.Queue(now);
                    return;
                }
            }
            nextRefresh = Clock.Now + 0.1f;
        }

        /// <summary>Focus an item by key and say it.</summary>
        public static bool FocusKey(string key, bool speak = true)
        {
            int found = items.FindIndex(i => i.Key == key);
            if (found < 0) return false;
            index = found;
            if (speak) SayFocused();
            return true;
        }

        public static void FocusIndex(int i, bool speak = true)
        {
            if (items.Count == 0) return;
            index = Mathf.Clamp(i, 0, items.Count - 1);
            if (speak) SayFocused();
        }

        public static void SayFocused()
        {
            Speaker.Say(FocusedText());
        }

        /// <summary>What SayFocused says: the focused item with its place, or that the list is empty.</summary>
        public static string FocusedText()
        {
            NavItem f = Focused;
            return f != null ? Spoken(f) : Loc.Get("nothing_here");
        }

        /// <summary>The item's text with its place in the list of the screen ("1 of 10") when that setting is on.</summary>
        private static string Spoken(NavItem f)
        {
            return Position.Add(f.Speak(), items.IndexOf(f), items.Count, f.OwnPosition, Settings.AnnouncePosition.Value);
        }

        public static void Move(int delta)
        {
            if (items.Count == 0)
            {
                Speaker.Say(Loc.Get("nothing_here"));
                return;
            }
            int next = index + delta;
            if (next < 0 || next >= items.Count)
            {
                // Stay at the edge and say the item again so the user knows where they are.
                Audio.CuePlayer.Play(Audio.Cue.Edge);
                Speaker.Say(Loc.Get(next < 0 ? "edge_top" : "edge_bottom") + " " + Spoken(Focused));
                return;
            }
            index = next;
            Audio.CuePlayer.Play(Audio.Cue.Move);
            SayFocused();
        }

        public static void Home()
        {
            Jump(0);
        }

        public static void End()
        {
            Jump(items.Count - 1);
        }

        /// <summary>Home, End and letters: to that item, with the Move cue when the focus goes to another item.</summary>
        private static void Jump(int i)
        {
            if (items.Count == 0)
            {
                Speaker.Say(Loc.Get("nothing_here"));
                return;
            }
            i = Mathf.Clamp(i, 0, items.Count - 1);
            if (i != index) Audio.CuePlayer.Play(Audio.Cue.Move);
            index = i;
            SayFocused();
        }

        /// <summary>Page Up / Page Down: the previous or next group of items; ten items in a long list without groups.</summary>
        public static void Page(int dir)
        {
            if (items.Count == 0)
            {
                Speaker.Say(Loc.Get("nothing_here"));
                return;
            }
            int next = Paging.Target(items, index, dir);
            if (next < 0)
            {
                Audio.CuePlayer.Play(Audio.Cue.Edge);
                Speaker.Say(Loc.Get(dir < 0 ? "edge_top" : "edge_bottom") + " " + Spoken(Focused));
                return;
            }
            index = next;
            Audio.CuePlayer.Play(Audio.Cue.Move);
            SayFocused();
        }

        /// <summary>Jump to the next item whose text starts with the letter.</summary>
        public static bool TypeAhead(char c)
        {
            if (items.Count == 0) return false;
            c = char.ToLowerInvariant(c);
            for (int step = 1; step <= items.Count; step++)
            {
                int i = (index + step) % items.Count;
                if (Letters.Matches(items[i], c))
                {
                    Jump(i);
                    return true;
                }
            }
            return false;
        }

        public static void Activate()
        {
            NavItem f = Focused;
            if (f == null)
            {
                Speaker.Say(Loc.Get("nothing_here"));
                return;
            }
            if (f.Activate == null)
            {
                Speaker.Say(f.Speak());
                return;
            }
            if (UnityObj.Alive(f.Go) && !UIScan.IsEnabled(f.Go))
            {
                Audio.CuePlayer.Play(Audio.Cue.Unavailable);
                Speaker.Say(Loc.Get("state_unavailable"));
                return;
            }
            Speaker.Stop();
            ScreenContext before = context;
            watchKey = f.Key;
            watchText = f.Speak();
            UICheckbox box = UnityObj.Get<UICheckbox>(f.Go);
            // The mod's own switches (F2) play their on or off cue themselves: a press cue as well would blur it.
            bool ownSwitch = f.IsSwitch && !UnityObj.Alive(f.Go);
            if (!UnityObj.Alive(box) && !ownSwitch) Audio.CuePlayer.Play(Audio.Cue.Activate);
            f.Activate();
            if (UnityObj.Alive(box)) Audio.CuePlayer.Play(box.isChecked ? Audio.Cue.ToggleOn : Audio.Cue.ToggleOff);
            // If the item still exists and reads differently right after the press (checkbox state, a save
            // slot's name...), say it again so the result is heard.
            nextRefresh = Clock.Now + 0.1f;
            // Only game controls: the mod's own items say their result themselves, and so do some game controls.
            watchUntil = context == before && UnityObj.Alive(f.Go) && !f.SaysItsPress ? Clock.Now + 0.6f : 0f;
        }

        /// <summary>Space: the item's toggle if it has one, else the same as Enter.</summary>
        public static void ToggleFocused()
        {
            NavItem f = Focused;
            if (f != null && f.Toggle != null)
            {
                Speaker.Stop();
                f.Toggle();
                return;
            }
            Activate();
        }

        public static void Adjust(int dir)
        {
            NavItem f = Focused;
            if (f == null || f.Adjust == null) return;
            f.Adjust(dir);
        }

        /// <summary>Tests: no screen, no items.</summary>
        internal static void ResetForTests()
        {
            context = null;
            items = new List<NavItem>();
            index = 0;
            nextRefresh = 0f;
            watchKey = null;
            watchText = null;
            watchUntil = 0f;
        }

        public static void Details()
        {
            NavItem f = Focused;
            if (f == null)
            {
                Speaker.Say(Loc.Get("nothing_here"));
                return;
            }
            string d = null;
            try
            {
                if (f.Details != null) d = f.Details();
            }
            catch (Exception e)
            {
                // A card or text that cannot be read now: its name is still said.
                Log.Error("Item details failed: " + e.Message);
            }
            Speaker.Say(string.IsNullOrEmpty(d) ? f.Speak() : d);
        }
    }

    /// <summary>Where the focus was on a screen or list, so it can go back there after a list over it closed.</summary>
    internal sealed class FocusMark
    {
        public FocusMark(string contextId, string key, int index)
        {
            ContextId = contextId;
            Key = key;
            Index = index;
        }

        /// <summary>The Id of the screen or list the mark was taken on.</summary>
        public string ContextId { get; }

        /// <summary>The focused item's key (null when it had none).</summary>
        public string Key { get; }

        /// <summary>The focused item's place, used when no item has the key any more.</summary>
        public int Index { get; }

        /// <summary>The place of the marked item in these items: by its key, else where it was.</summary>
        public int IndexIn(IList<NavItem> list)
        {
            if (Key != null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] != null && list[i].Key == Key) return i;
                }
            }
            return Index;
        }
    }
}
