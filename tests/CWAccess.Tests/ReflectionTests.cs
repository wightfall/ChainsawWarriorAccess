using System;
using System.IO;
using System.Linq;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// R: the cached lookups of the game's private fields and methods (used many times a frame). A missing object gives
    /// the default quietly; a missing member, or a field of another type, gives the default and is logged once, so a typo
    /// or a game update shows in the log without flooding it.
    /// </summary>
    public class ReflectionTests : IDisposable
    {
        private class Base
        {
#pragma warning disable 414, 169
            private int hidden = 7;
            private static string shared = "base static";
#pragma warning restore 414, 169

            private int Twice(int x)
            {
                return x * 2;
            }
        }

        private sealed class Derived : Base
        {
            public string Name = "card";
            public long Big = 0;
#pragma warning disable 414
            private static int counter = 3;
#pragma warning restore 414
            public string Seen;

            private string Join(string a, string b)
            {
                return a + "+" + b;
            }

            private void Remember(string s)
            {
                Seen = s ?? "(null)";
            }

            private string Hello()
            {
                return "hello";
            }
        }

        private readonly string dir = TestPaths.NewTempDir();

        public ReflectionTests()
        {
            Log.ResetForTests();
            R.ResetForTests();
            Log.Init(dir);
        }

        public void Dispose()
        {
            R.ResetForTests();
            Log.ResetForTests();
            Directory.Delete(dir, true);
        }

        private string[] Warnings => LogTests.ReadLines(Log.Path).Where(l => l.Contains("[Warn]")).ToArray();

        [Fact]
        public void FindsFieldsOfTheTypeAndItsBaseTypesOnce()
        {
            var d = new Derived();
            Assert.Equal("card", R.Get<string>(d, "Name"));
            Assert.Equal(7, R.Get<int>(d, "hidden"));
            Assert.Same(R.Field(typeof(Derived), "hidden"), R.Field(typeof(Derived), "hidden"));
            R.Set(d, "Name", "enemy");
            Assert.Equal("enemy", d.Name);
            Assert.Empty(Warnings);
        }

        [Fact]
        public void MissingFieldsAndObjectsGiveDefaults()
        {
            Assert.Null(R.Field(typeof(Derived), "noSuchField"));
            Assert.Equal(0, R.Get<int>(new Derived(), "noSuchField"));
            Assert.Null(R.Get<string>(null, "Name"));
            // The same name on another type is looked up separately.
            Assert.Null(R.Field(typeof(ReflectionTests), "Name"));
            Assert.NotNull(R.Field(typeof(Derived), "Name"));
        }

        [Fact]
        public void AMissingFieldIsLoggedOnceAndAMissingObjectNotAtAll()
        {
            var d = new Derived();
            for (int i = 0; i < 3; i++)
            {
                Assert.Null(R.Get<string>(d, "mpNoSuchLabel"));
                Assert.Null(R.Get<string>(null, "mpOther"));
                R.Set(null, "mpOther", 1);
            }
            Assert.EndsWith("Field not found: " + typeof(Derived).FullName + ".mpNoSuchLabel", Warnings.Single());
        }

        [Fact]
        public void StaticFieldsAreReadFromTheTypeOrItsBaseTypes()
        {
            Assert.Equal(3, R.GetStatic<int>(typeof(Derived), "counter"));
            Assert.Equal("base static", R.GetStatic<string>(typeof(Derived), "shared"));
            Assert.Null(R.GetStatic<string>(typeof(Derived), "mNoSuchStatic"));
            Assert.Contains("Field not found: " + typeof(Derived).FullName + ".mNoSuchStatic", Warnings.Single());
        }

        [Fact]
        public void AFieldOfAnotherTypeGivesTheDefaultAndIsLoggedOnce()
        {
            var d = new Derived();
            Assert.Equal(0, R.Get<int>(d, "Name"));
            Assert.Equal(0, R.Get<int>(d, "Name"));
            Assert.EndsWith("Field " + typeof(Derived).FullName + ".Name is String, not Int32", Warnings.Single());
        }

        [Fact]
        public void AnEmptyFieldIsNotAWrongType()
        {
            var d = new Derived { Name = null };
            Assert.Null(R.Get<string>(d, "Name"));
            Assert.Empty(Warnings);
        }

        [Fact]
        public void SetKeepsReflectionsRulesAndRefusesValuesTheFieldCannotHold()
        {
            var d = new Derived();
            Assert.True(R.Set(d, "Big", 5));
            Assert.Equal(5L, d.Big);
            Assert.True(R.Set(d, "Name", null));
            Assert.Null(d.Name);
            Assert.False(R.Set(d, "Name", 42));
            Assert.Null(d.Name);
            Assert.False(R.Set(d, "Name", 43));
            Assert.EndsWith("Field " + typeof(Derived).FullName + ".Name is String, not Int32", Warnings.Single());
            Assert.False(R.Set(d, "mpNoSuchField", 1));
            Assert.False(R.Set(null, "Name", "x"));
            Assert.Equal(2, Warnings.Length);
        }

        [Fact]
        public void CallFindsPrivateMethodsOfTheTypeAndItsBaseTypesByTheirNumberOfArguments()
        {
            var d = new Derived();
            Assert.Equal("hello", R.Call(d, "Hello"));
            Assert.Equal("a+b", R.Call(d, "Join", "a", "b"));
            Assert.Equal(8, R.Call(d, "Twice", 4));
            Assert.Empty(Warnings);
        }

        [Fact]
        public void CallingAMissingMethodGivesNullAndIsLoggedOnce()
        {
            var d = new Derived();
            Assert.Null(R.Call(d, "NoSuchMethod"));
            Assert.Null(R.Call(d, "NoSuchMethod"));
            Assert.Null(R.Call(null, "Hello"));
            // Hello takes no arguments: with one it is not the same method.
            Assert.Null(R.Call(d, "Hello", 1));
            string[] w = Warnings;
            Assert.Equal(2, w.Length);
            Assert.EndsWith("Method not found: " + typeof(Derived).FullName + ".NoSuchMethod/0", w[0]);
            Assert.EndsWith("Method not found: " + typeof(Derived).FullName + ".Hello/1", w[1]);
        }

        [Fact]
        public void CallWithASingleNullPassesOneEmptyArgument()
        {
            var d = new Derived();
            R.Call(d, "Remember", null);
            Assert.Equal("(null)", d.Seen);
        }
    }
}
