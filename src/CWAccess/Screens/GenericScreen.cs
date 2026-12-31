using System.Collections.Generic;
using System.Runtime.CompilerServices;
using CWAccess.Game;
using CWAccess.Nav;
using CWAccess.Patches;
using UnityEngine;

namespace CWAccess.Screens
{
    /// <summary>
    /// Any menu page of the game, read straight from its NGUI objects: buttons, checkboxes, sliders and texts.
    /// </summary>
    internal class GenericScreen : ScreenContext
    {
        protected readonly string name;
        protected readonly GameObject root;
        protected readonly UIScan.Options options = new UIScan.Options();

        /// <summary>Buttons Escape presses, first found wins.</summary>
        protected string[] backButtons = { "Button_Back", "Button_Cancel", "Button_No" };

        /// <summary>What F1 says Escape does while one of the back buttons shows.</summary>
        protected string backHelp = "keys_back";

        /// <summary>Items under objects whose names start with this form Page Up / Page Down groups (the help pages).</summary>
        protected string groupPrefix;

        /// <summary>Start on the first item (texts included) instead of the first button.</summary>
        protected bool focusFirstItem;

        // Where the focus was when this screen was last left, and, after the game's question box over it closed, the
        // place to go back to (main menu, Quit, No comes back on Quit).
        private FocusMark leftAt;
        private FocusMark returnTo;
        private FocusMark pendingReturn;

        // The screen the last question box was over, until a screen opens: an answer that leads elsewhere (Yes to Quit) must
        // not move the focus when this one opens again later.
        private static GenericScreen questionWasOver;

        public GenericScreen(string name, GameObject root)
        {
            this.name = name;
            this.root = root;
            switch (name)
            {
                case "Help":
                    focusFirstItem = true;
                    groupPrefix = "Page_";
                    break;
                case "Credits":
                case "Achievement":
                case "EndGame":
                case "SteamError":
                    focusFirstItem = true;
                    break;
                case "MotionComic":
                    backButtons = new[] { "Button_SkipComic" };
                    backHelp = "keys_back_skip";
                    break;
                case "Difficulty":
                    options.Descriptions["Button_Easy"] = "Text_Easy";
                    options.Descriptions["Button_Medium"] = "Text_Medium";
                    options.Descriptions["Button_Hard"] = "Text_Hard";
                    // The buttons say "Easy", "Medium" and "hard": the names the mod uses everywhere else instead.
                    options.Captions["Button_Easy"] = "difficulty_GD_Easy";
                    options.Captions["Button_Medium"] = "difficulty_GD_Medium";
                    options.Captions["Button_Hard"] = "difficulty_GD_Classic";
                    break;
            }
        }

        public override string Id => "screen:" + name + ":" + UnityObj.Id(root);

        public override string Title()
        {
            return Loc.TryGet("screen_" + name) ?? TextUtil.FromObjectName(name);
        }

        public override List<NavItem> Build()
        {
            List<NavItem> items = UIScan.Scan(root, options);
            if (groupPrefix != null) GroupByAncestor(items, groupPrefix);
            return items;
        }

        /// <summary>Each item goes into the group of the object above it whose name starts with prefix.</summary>
        private static void GroupByAncestor(List<NavItem> items, string prefix)
        {
            foreach (NavItem item in items) item.Group = UnityObj.Alive(item.Go) ? AncestorStartingWith(item.Go, prefix) ?? "screen" : "screen";
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string AncestorStartingWith(GameObject go, string prefix)
        {
            for (Transform t = go.transform; t != null; t = t.parent)
            {
                if (t.name.StartsWith(prefix)) return t.name;
            }
            return null;
        }

        public override void OnEnter()
        {
            pendingReturn = ReferenceEquals(questionWasOver, this) ? returnTo : null;
            returnTo = null;
        }

        /// <summary>A screen opened after the last question box: a screen that opens later was not under it.</summary>
        internal static void QuestionIsOver()
        {
            questionWasOver = null;
        }

        public override void OnLeave()
        {
            leftAt = Navigator.MarkFocus();
        }

        /// <summary>Every frame: a load started from this menu that failed with an error is said.</summary>
        public override void Tick()
        {
            SaveLoad.CheckLoad();
        }

        /// <summary>The game's question box over this screen closed: the focus goes back where it was.</summary>
        internal void BackFromQuestion()
        {
            returnTo = leftAt;
            questionWasOver = this;
        }

        public override int InitialFocus(List<NavItem> items)
        {
            FocusMark back = pendingReturn;
            pendingReturn = null;
            // Only to an item that is still there (a button the answer removed is not looked for).
            if (back != null && back.Key != null)
            {
                int i = items.FindIndex(x => x != null && x.Key == back.Key);
                if (i >= 0) return i;
            }
            if (focusFirstItem) return 0;
            return base.InitialFocus(items);
        }

        /// <summary>The back button Escape presses now, or null.</summary>
        protected virtual GameObject BackButton()
        {
            foreach (string b in backButtons)
            {
                GameObject go = UnityObj.FindChild(root, b);
                if (UIScan.IsEnabled(go)) return go;
            }
            return null;
        }

        public override bool Back()
        {
            GameObject go = BackButton();
            if (!UnityObj.Alive(go)) return false;
            ClickPatches.Click(go);
            return true;
        }

        public override string BackHelp()
        {
            return UnityObj.Alive(BackButton()) ? Loc.Get(backHelp) : null;
        }

        /// <summary>The item of the object with this name, or -1.</summary>
        protected static int IndexOfObject(List<NavItem> items, string objectName)
        {
            return items.FindIndex(x => x != null && UnityObj.Alive(x.Go) && UnityObj.Name(x.Go) == objectName);
        }
    }

    /// <summary>
    /// The game's yes / no question box (quit, overwrite a save, reveal the shop's cards). The focus starts on No, so
    /// Enter pressed once too often cannot quit, overwrite or spend anything.
    /// </summary>
    internal sealed class ConfirmDialog : GenericScreen
    {
        private GenericScreen under;

        public ConfirmDialog(GameObject root) : base("Confirm", root)
        {
            backButtons = new[] { "Button_No" };
            backHelp = "keys_back_no";
            options.NoTexts = true;
        }

        public override string Title()
        {
            return Loc.Get("screen_Confirm");
        }

        public override string Intro()
        {
            CConfirmOverlay c = UnityObj.Get<CConfirmOverlay>(root);
            return UnityObj.Alive(c) ? G.LabelText(R.Get<UILabel>(c, "mpText")) : null;
        }

        public override List<NavItem> Build()
        {
            List<NavItem> items = base.Build();
            items.Insert(0, NavItem.Label("question", () => Intro()));
            return items;
        }

        public override void OnEnter()
        {
            base.OnEnter();
            // The box opens over the game's current screen, which stays current under it.
            under = ScreenTracker.ForScreen(G.CurrentScreen) as GenericScreen;
        }

        public override void OnLeave()
        {
            base.OnLeave();
            if (under != null) under.BackFromQuestion();
            under = null;
        }

        public override int InitialFocus(List<NavItem> items)
        {
            int no = IndexOfObject(items, "Button_No");
            if (no >= 0) return no;
            return items.Count > 1 ? 1 : 0;
        }
    }
}
