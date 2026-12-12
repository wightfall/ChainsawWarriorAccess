using System.Collections.Generic;
using System.Reflection;

namespace CWAccess.Tests
{
    /// <summary>The game's text table is a private static field; the tests give it a few texts of their own.</summary>
    internal static class FakeGameTable
    {
        private static readonly FieldInfo Field = typeof(CLocalisationManager).GetField("mpCurrentLanguage", BindingFlags.Static | BindingFlags.NonPublic);

        public static void Set(Dictionary<string, string> table)
        {
            Field.SetValue(null, table);
        }

        /// <summary>The table in use (null before a test sets one).</summary>
        public static Dictionary<string, string> Current => (Dictionary<string, string>)Field.GetValue(null);
    }
}
