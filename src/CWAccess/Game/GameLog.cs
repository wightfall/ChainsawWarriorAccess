using System.Collections.Generic;

namespace CWAccess.Game
{
    /// <summary>Everything that happened in the game (messages, cards, dice, stat changes, achievements), for review with L.</summary>
    internal static class GameLog
    {
        public const int Max = 300;
        public static readonly List<string> Entries = new List<string>();

        /// <summary>The same line again within this many seconds is one event written twice (the game often sets a text twice in a frame).</summary>
        private const float SameEventSeconds = 0.3f;

        private static float lastTime = float.MinValue;

        public static void Add(string text)
        {
            text = TextUtil.Clean(text);
            if (text.Length == 0) return;
            float now = Clock.Now;
            // The same line later is another event (a second copy of a card, the same dice again): it is kept.
            if (Entries.Count > 0 && Entries[Entries.Count - 1] == text && now - lastTime < SameEventSeconds) return;
            lastTime = now;
            Entries.Add(text);
            if (Entries.Count > Max) Entries.RemoveAt(0);
        }

        public static void Clear()
        {
            Entries.Clear();
            lastTime = float.MinValue;
        }
    }
}
