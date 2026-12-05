using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using UnityEngine;

namespace CWAccess.Tests
{
    /// <summary>
    /// Unity objects for tests, made without the engine (it exists only inside the game). The test says which objects
    /// exist, which are hidden or greyed out and what is under what; it sees the buttons the mod clicked.
    /// <para>
    /// Unity's own ==, !=, Equals and GetHashCode are engine calls as well: in tests compare Unity objects only by
    /// reference (ReferenceEquals, Assert.Same, Assert.Null), never with ==, Assert.Equal or Assert.Contains.
    /// </para>
    /// </summary>
    public sealed class FakeUnity : IUnityFake
    {
        private sealed class ByReference : IEqualityComparer<object>
        {
            bool IEqualityComparer<object>.Equals(object a, object b)
            {
                return ReferenceEquals(a, b);
            }

            public int GetHashCode(object o)
            {
                return RuntimeHelpers.GetHashCode(o);
            }
        }

        private static readonly ByReference Ref = new ByReference();
        private readonly Dictionary<object, string> names = new Dictionary<object, string>(Ref);
        private readonly Dictionary<object, int> ids = new Dictionary<object, int>(Ref);

        // A game object's parent object, or the object a component is on.
        private readonly Dictionary<object, GameObject> above = new Dictionary<object, GameObject>(Ref);
        private readonly Dictionary<object, List<Component>> parts = new Dictionary<object, List<Component>>(Ref);
        private readonly List<GameObject> objects = new List<GameObject>();
        private readonly HashSet<object> destroyed = new HashSet<object>(Ref);
        private readonly HashSet<object> hidden = new HashSet<object>(Ref);
        private readonly HashSet<object> greyed = new HashSet<object>(Ref);
        private readonly Dictionary<object, Action> clickActions = new Dictionary<object, Action>(Ref);
        private int nextId = 1000;

        /// <summary>The buttons the mod clicked, in order.</summary>
        public readonly List<GameObject> Clicked = new List<GameObject>();

        /// <summary>A new object, shown, under parent when one is given.</summary>
        public GameObject Object(string name, GameObject parent = null)
        {
            var go = (GameObject)FormatterServices.GetUninitializedObject(typeof(GameObject));
            names[go] = name;
            ids[go] = nextId++;
            parts[go] = new List<Component>();
            if (!ReferenceEquals(parent, null)) above[go] = parent;
            objects.Add(go);
            return go;
        }

        /// <summary>A new component of type T (a screen, a checkbox...) on the object; its fields are all empty.</summary>
        public T Add<T>(GameObject go) where T : Component
        {
            var c = (T)FormatterServices.GetUninitializedObject(typeof(T));
            ids[c] = nextId++;
            above[c] = go;
            parts[go].Add(c);
            return c;
        }

        /// <summary>Destroyed: Unity's "== null" is true for it from now on.</summary>
        public void Destroy(UnityEngine.Object o)
        {
            destroyed.Add(o);
        }

        public void Hide(GameObject go)
        {
            hidden.Add(go);
        }

        public void Show(GameObject go)
        {
            hidden.Remove(go);
        }

        /// <summary>Greyed out (a button that cannot be pressed now), or not.</summary>
        public void Grey(GameObject go, bool on = true)
        {
            if (on) greyed.Add(go);
            else greyed.Remove(go);
        }

        /// <summary>What the game does when the button is clicked.</summary>
        public void OnClick(GameObject button, Action action)
        {
            clickActions[button] = action;
        }

        bool IUnityFake.Alive(UnityEngine.Object o)
        {
            return ids.ContainsKey(o) && !destroyed.Contains(o);
        }

        bool IUnityFake.Shown(GameObject go)
        {
            for (GameObject g = go; !ReferenceEquals(g, null); g = above.TryGetValue(g, out GameObject up) ? up : null)
            {
                if (hidden.Contains(g) || destroyed.Contains(g)) return false;
            }
            return true;
        }

        bool IUnityFake.Greyed(GameObject go)
        {
            return greyed.Contains(go);
        }

        GameObject IUnityFake.GameObjectOf(Component c)
        {
            return above.TryGetValue(c, out GameObject go) ? go : null;
        }

        T IUnityFake.Get<T>(GameObject go)
        {
            if (!parts.TryGetValue(go, out List<Component> list)) return null;
            foreach (Component c in list)
            {
                if (c is T t && !destroyed.Contains(c)) return t;
            }
            return null;
        }

        GameObject IUnityFake.FindChild(GameObject root, string name)
        {
            foreach (GameObject go in objects)
            {
                if (destroyed.Contains(go) || !names.TryGetValue(go, out string n) || n != name) continue;
                if (IsUnder(go, root)) return go;
            }
            return null;
        }

        string IUnityFake.Name(UnityEngine.Object o)
        {
            // A component has the name of its object, as in Unity.
            if (o is Component && above.TryGetValue(o, out GameObject go)) o = go;
            return names.TryGetValue(o, out string n) ? n : null;
        }

        int IUnityFake.Id(UnityEngine.Object o)
        {
            return ids.TryGetValue(o, out int id) ? id : 0;
        }

        bool IUnityFake.Click(GameObject button)
        {
            Clicked.Add(button);
            if (clickActions.TryGetValue(button, out Action action)) action();
            return true;
        }

        /// <summary>The object itself or anything under it.</summary>
        private bool IsUnder(GameObject go, GameObject root)
        {
            for (GameObject g = go; !ReferenceEquals(g, null); g = above.TryGetValue(g, out GameObject up) ? up : null)
            {
                if (ReferenceEquals(g, root)) return true;
            }
            return false;
        }
    }
}
