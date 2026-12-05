using System.Collections.Generic;

namespace CWAccess
{
    /// <summary>Differences between two lists that may hold the same thing more than once.</summary>
    internal static class Changes
    {
        /// <summary>
        /// What "after" has more of than "before" (each extra copy once), in the order of "after". A missing list counts
        /// as empty; empty entries (null) are counted like any other.
        /// </summary>
        public static List<T> Added<T>(IEnumerable<T> before, IEnumerable<T> after)
        {
            var left = new Dictionary<T, int>();
            // A dictionary takes no null key: empty entries are counted here.
            int nulls = 0;
            if (before != null)
            {
                foreach (T x in before)
                {
                    if (x == null)
                    {
                        nulls++;
                        continue;
                    }
                    left.TryGetValue(x, out int n);
                    left[x] = n + 1;
                }
            }
            var added = new List<T>();
            if (after == null) return added;
            foreach (T x in after)
            {
                if (x == null)
                {
                    if (nulls > 0) nulls--;
                    else added.Add(x);
                }
                else if (left.TryGetValue(x, out int n) && n > 0) left[x] = n - 1;
                else added.Add(x);
            }
            return added;
        }
    }
}
