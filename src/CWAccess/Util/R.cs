using System;
using System.Collections.Generic;
using System.Reflection;

namespace CWAccess
{
    /// <summary>
    /// Cached reflection for the game's private fields and methods. Nothing here throws for a missing object or member:
    /// a missing object (a screen not open yet) quietly gives the default; a missing member (a typo, or a game update)
    /// gives the default too and is logged once as a warning; so is a field whose value is not of the type asked for.
    /// </summary>
    internal static class R
    {
        private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        // By type, then by name: looking a field up builds no text (it runs many times a frame).
        private static readonly Dictionary<Type, Dictionary<string, FieldInfo>> fields = new Dictionary<Type, Dictionary<string, FieldInfo>>();
        private static readonly Dictionary<string, MethodInfo> methods = new Dictionary<string, MethodInfo>();
        // Fields already reported for a value of another type (once each: they are read every frame).
        private static readonly HashSet<FieldInfo> wrongType = new HashSet<FieldInfo>();

        public static FieldInfo Field(Type t, string name)
        {
            if (!fields.TryGetValue(t, out Dictionary<string, FieldInfo> byName))
            {
                byName = new Dictionary<string, FieldInfo>();
                fields[t] = byName;
            }
            if (!byName.TryGetValue(name, out FieldInfo f))
            {
                for (Type cur = t; cur != null && f == null; cur = cur.BaseType) f = cur.GetField(name, All);
                byName[name] = f;
                if (f == null) Log.Warn("Field not found: " + t.FullName + "." + name);
            }
            return f;
        }

        public static T Get<T>(object obj, string name)
        {
            if (obj == null) return default(T);
            FieldInfo f = Field(obj.GetType(), name);
            return f == null ? default(T) : As<T>(f, f.GetValue(obj));
        }

        public static T GetStatic<T>(Type type, string name)
        {
            FieldInfo f = Field(type, name);
            return f == null ? default(T) : As<T>(f, f.GetValue(null));
        }

        /// <summary>
        /// Sets the field: true when done. A missing object or field, or a value the field cannot hold, changes nothing
        /// (false); a caller whose next steps count on the change checks the answer.
        /// </summary>
        public static bool Set(object obj, string name, object value)
        {
            if (obj == null) return false;
            FieldInfo f = Field(obj.GetType(), name);
            if (f == null) return false;
            try
            {
                // Reflection's own rules: an int fits a long field; null empties the field (0 for a number).
                f.SetValue(obj, value);
                return true;
            }
            catch (ArgumentException)
            {
                WrongType(f, value.GetType().Name);
                return false;
            }
        }

        /// <summary>Calls the first method of that name taking that many arguments; null when there is none.</summary>
        public static object Call(object obj, string name, params object[] args)
        {
            if (obj == null) return null;
            // R.Call(obj, "M", null) passes no array at all: the caller meant one argument that is null.
            if (args == null) args = new object[] { null };
            Type t = obj.GetType();
            string key = t.FullName + "." + name + "/" + args.Length;
            if (!methods.TryGetValue(key, out MethodInfo m))
            {
                for (Type cur = t; cur != null && m == null; cur = cur.BaseType)
                {
                    foreach (MethodInfo cand in cur.GetMethods(All))
                    {
                        if (cand.Name == name && cand.GetParameters().Length == args.Length)
                        {
                            m = cand;
                            break;
                        }
                    }
                }
                methods[key] = m;
                if (m == null) Log.Warn("Method not found: " + key);
            }
            return m == null ? null : m.Invoke(obj, args);
        }

        /// <summary>Tests: nothing looked up or reported yet.</summary>
        internal static void ResetForTests()
        {
            fields.Clear();
            methods.Clear();
            wrongType.Clear();
        }

        private static T As<T>(FieldInfo f, object v)
        {
            if (v is T t) return t;
            // An empty field is normal (nothing chosen yet); a value of another type means the mod asks for the wrong type.
            if (v != null) WrongType(f, typeof(T).Name);
            return default(T);
        }

        private static void WrongType(FieldInfo f, string asked)
        {
            if (wrongType.Add(f)) Log.Warn("Field " + f.DeclaringType.FullName + "." + f.Name + " is " + f.FieldType.Name + ", not " + asked);
        }
    }
}
