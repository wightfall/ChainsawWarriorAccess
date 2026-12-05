using System;
using System.Runtime.CompilerServices;
using UnityEngine;

// Unity's engine exists only inside the game. In the test process a method that calls into it directly cannot even be
// compiled, and that includes Unity's own "obj == null", which the compiler copies into the caller. Every such call the
// mod's logic needs lives here in a method of its own that is never copied into its caller, so the logic around it can
// be tested; tests answer instead of the engine. Changing this file changes every unit's tests: keep it small.
namespace CWAccess
{
    /// <summary>The game's clock (Time.realtimeSinceStartup). Game thread only.</summary>
    internal static class Clock
    {
        /// <summary>Tests only: the time to report instead of Unity's.</summary>
        internal static Func<float> Override;

        /// <summary>Seconds since the game started.</summary>
        public static float Now => Override != null ? Override() : Native();

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static float Native()
        {
            return Time.realtimeSinceStartup;
        }
    }

    /// <summary>What the tests put in the engine's place for UnityObj: objects made without Unity, and what is true of them.</summary>
    internal interface IUnityFake
    {
        bool Alive(UnityEngine.Object o);

        bool Shown(GameObject go);

        bool Greyed(GameObject go);

        GameObject GameObjectOf(Component c);

        T Get<T>(GameObject go) where T : Component;

        GameObject FindChild(GameObject root, string name);

        string Name(UnityEngine.Object o);

        int Id(UnityEngine.Object o);

        bool Click(GameObject button);
    }

    /// <summary>
    /// Questions about the game's objects (exists, shown, greyed out, its parts and name). Use these instead of
    /// "obj == null", .gameObject, .name, GetComponent and activeInHierarchy in code the tests run.
    /// </summary>
    internal static class UnityObj
    {
        /// <summary>Tests only: answers instead of the engine.</summary>
        internal static IUnityFake Fake;

        /// <summary>Not null and not destroyed (Unity's "o != null").</summary>
        public static bool Alive(UnityEngine.Object o)
        {
            if ((object)o == null) return false;
            return Fake != null ? Fake.Alive(o) : NativeAlive(o);
        }

        /// <summary>Unity's "a == b": the same object, or both missing or destroyed.</summary>
        public static bool Same(UnityEngine.Object a, UnityEngine.Object b)
        {
            if ((object)a == (object)b) return true;
            return Fake != null ? !Alive(a) && !Alive(b) : NativeSame(a, b);
        }

        /// <summary>Exists and is shown with everything above it (activeInHierarchy).</summary>
        public static bool Shown(GameObject go)
        {
            return Alive(go) && (Fake != null ? Fake.Shown(go) : NativeShown(go));
        }

        /// <summary>Shown and takes clicks: a button the player can press now.</summary>
        public static bool Pressable(GameObject go)
        {
            return Shown(go) && (Fake != null ? !Fake.Greyed(go) : NativeTakesClicks(go));
        }

        /// <summary>Greyed out: its button or its collider is switched off.</summary>
        public static bool Greyed(GameObject go)
        {
            return Alive(go) && (Fake != null ? Fake.Greyed(go) : NativeGreyed(go));
        }

        /// <summary>The object a component (a screen, a card...) is on; null for a missing one.</summary>
        public static GameObject GameObjectOf(Component c)
        {
            if (!Alive(c)) return null;
            return Fake != null ? Fake.GameObjectOf(c) : NativeGameObject(c);
        }

        /// <summary>The component of type T on the object, or null.</summary>
        public static T Get<T>(GameObject go) where T : Component
        {
            if (!Alive(go)) return null;
            return Fake != null ? Fake.Get<T>(go) : NativeGet<T>(go);
        }

        /// <summary>The object or the first one anywhere under it with this name, shown or not; null when there is none.</summary>
        public static GameObject FindChild(GameObject root, string name)
        {
            if (!Alive(root)) return null;
            return Fake != null ? Fake.FindChild(root, name) : NativeFindChild(root, name);
        }

        /// <summary>The object's name; null for a missing one.</summary>
        public static string Name(UnityEngine.Object o)
        {
            if (!Alive(o)) return null;
            return Fake != null ? Fake.Name(o) : NativeName(o);
        }

        /// <summary>Unity's instance id: different for every object; 0 for a missing one.</summary>
        public static int Id(UnityEngine.Object o)
        {
            if (!Alive(o)) return 0;
            return Fake != null ? Fake.Id(o) : NativeId(o);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool NativeAlive(UnityEngine.Object o)
        {
            return o != null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool NativeSame(UnityEngine.Object a, UnityEngine.Object b)
        {
            return a == b;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool NativeShown(GameObject go)
        {
            return go.activeInHierarchy;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool NativeTakesClicks(GameObject go)
        {
            Collider c = go.collider;
            return c == null || c.enabled;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool NativeGreyed(GameObject go)
        {
            Collider c = go.collider;
            UIButton b = go.GetComponent<UIButton>();
            return (b != null && !b.isEnabled) || (c != null && !c.enabled);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static GameObject NativeGameObject(Component c)
        {
            return c.gameObject;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static T NativeGet<T>(GameObject go) where T : Component
        {
            return go.GetComponent<T>();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static GameObject NativeFindChild(GameObject root, string name)
        {
            foreach (Transform t in root.transform.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name) return t.gameObject;
            }
            return null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string NativeName(UnityEngine.Object o)
        {
            return o.name;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int NativeId(UnityEngine.Object o)
        {
            return o.GetInstanceID();
        }
    }
}
