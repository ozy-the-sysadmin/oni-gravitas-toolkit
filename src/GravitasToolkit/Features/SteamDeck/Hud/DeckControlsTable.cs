using static GravitasToolkit.Features.SteamDeck.Hud.DeckControlsText;

namespace GravitasToolkit.Features.SteamDeck.Hud
{
    /// <summary>
    /// What every Deck input does in each situation, as the controls page shows it: one row per input and situation
    /// (<c>DeckControlsTable.Rows.cs</c>, generated from the build spec's tables). Pink rows differ from In the world.
    /// </summary>
    internal static partial class DeckControlsTable
    {
        /// <summary>The Deck's inputs, left column then right column, in the page's order.</summary>
        internal enum Key
        {
            L2, L1, View, DPad, LStick, LPad, Steam, L4, L5,
            R2, R1, Menu, Y, X, B, A, RStick, RPad, Qam, R4, R5,
        }

        /// <summary>The situations; Table and Jump are the sub-blocks of Placing and Panels and lists.</summary>
        internal enum Tab
        {
            World, Placing, Table, Area, Selected, Focus, Copy, Wheel, Panels, Jump, Screen,
        }

        /// <summary>The tabs along the top, in order.</summary>
        internal static readonly Tab[] MainTabs =
        {
            Tab.World, Tab.Placing, Tab.Area, Tab.Selected, Tab.Focus, Tab.Copy, Tab.Wheel, Tab.Panels, Tab.Screen,
        };

        /// <summary>Inputs in the left column (the rest are in the right one).</summary>
        internal const int LeftCount = 9;

        internal readonly struct Row
        {
            public readonly Key Key;
            /// <summary>Differs from In the world.</summary>
            public readonly bool Pink;
            public readonly LocString Name;
            public readonly LocString Detail;

            public Row(Key key, bool pink, LocString name, LocString detail)
            {
                Key = key;
                Pink = pink;
                Name = name;
                Detail = detail;
            }

            /// <summary>Steam's own input (the trackpads, Steam, Quick access): drawn grey.</summary>
            public bool Grey => Key == Key.LPad || Key == Key.RPad || Key == Key.Steam || Key == Key.Qam;
        }

        public static Row Get(Tab tab, Key key)
        {
            if ((key == Key.R2 || key == Key.R4) && DeckInput.OverlayButton == global::Action.Overlay1)
            {
                return key == Key.R2 ? OverlaysOnR2(tab) : RotateOnR4(tab);
            }
            if (key == Key.L2 || key == Key.R2)
            {
                Key twin = TwinOf(key);
                if (twin != key)
                {
                    Row row = Get(tab, twin);
                    return new Row(key, row.Pink, row.Name, row.Detail);
                }
            }
            foreach (Row row in Rows[(int)tab])
            {
                if (row.Key == key)
                {
                    return row;
                }
            }
            return Get(Tab.World, key);
        }

        /// <summary>The mod's layout with R2 as the overlays button: R4's overlay rows, but no rotating while placing.</summary>
        private static Row OverlaysOnR2(Tab tab)
        {
            if (Parent(tab) == Tab.Placing)
            {
                return new Row(Key.R2, false, NAME_LAST_OVERLAY, DETAIL_HOLD_OVERLAYS_WHEEL);
            }
            Row row = Get(tab, Key.R4, true);
            return new Row(Key.R2, row.Pink, row.Name, row.Detail);
        }

        /// <summary>R4 when R2 gives the overlays: the game's Rotate only.</summary>
        private static Row RotateOnR4(Tab tab)
        {
            return Parent(tab) == Tab.Placing
                ? new Row(Key.R4, true, NAME_ROTATE_OR_FLIP_IF_IT_TURNS, DETAIL_WHILE_PLACING_OVERLAYS_ON_R2)
                : new Row(Key.R4, false, NAME_ROTATE, DETAIL_WHILE_PLACING_OVERLAYS_ON_R2);
        }

        /// <summary>The row the table holds for an input, without the layout's changes.</summary>
        private static Row Get(Tab tab, Key key, bool fromTable)
        {
            foreach (Row row in Rows[(int)tab])
            {
                if (row.Key == key)
                {
                    return row;
                }
            }
            return Get(Tab.World, key, fromTable);
        }

        /// <summary>The tab a sub-block belongs to (itself for a main tab).</summary>
        public static Tab Parent(Tab tab) => tab == Tab.Table ? Tab.Placing : tab == Tab.Jump ? Tab.Panels : tab;

        /// <summary>The sub-block drawn in the Deck's screen on this tab, or the tab itself when it has none.</summary>
        public static Tab Block(Tab tab) => tab == Tab.Placing ? Tab.Table : tab == Tab.Panels ? Tab.Jump : tab;

        public static string Title(Tab tab)
        {
            switch (Parent(tab))
            {
                case Tab.Placing: return DeckText.TAB_PLACING;
                case Tab.Area: return DeckText.TAB_AREA;
                case Tab.Selected: return DeckText.TAB_SELECTED;
                case Tab.Focus: return DeckText.TAB_FOCUS;
                case Tab.Copy: return DeckText.TAB_COPY;
                case Tab.Wheel: return DeckText.TAB_WHEEL;
                case Tab.Panels: return DeckText.TAB_PANELS;
                case Tab.Screen: return DeckText.TAB_SCREEN;
                default: return DeckText.TAB_WORLD;
            }
        }

        /// <summary>
        /// The input a trigger does the job of when the layout gives it a game action of its own (the mod's layout: R2 is
        /// L4's Copy Building, L2 is R5's Actions), else the trigger itself (Klei's layout: a second A and B).
        /// </summary>
        public static Key TwinOf(Key trigger)
        {
            global::Action action = DeckLayout.TriggerAction(trigger == Key.R2);
            if (action == global::Action.NumActions)
            {
                return trigger;
            }
            for (Key key = Key.L1; key <= Key.R5; key++)
            {
                if (key != Key.R2 && KleiAction(key) == action)
                {
                    return key;
                }
            }
            return trigger;
        }

        /// <summary>
        /// The game action whose glyph an input's badge shows, or NumActions for a name badge: the triggers, and a back
        /// button whose action a trigger also sends (its glyph would be the trigger's).
        /// </summary>
        public static global::Action ActionOf(Key key)
        {
            if (key == Key.L2 || key == Key.R2)
            {
                return global::Action.NumActions;
            }
            global::Action action = KleiAction(key);
            bool backButton = key == Key.L4 || key == Key.L5 || key == Key.R4 || key == Key.R5;
            return backButton && (TwinOf(Key.L2) == key || TwinOf(Key.R2) == key) ? global::Action.NumActions : action;
        }

        /// <summary>The game action an input sends in Klei's layout (its glyph follows a Steam rebind), or NumActions.</summary>
        private static global::Action KleiAction(Key key)
        {
            switch (key)
            {
                case Key.L1: return global::Action.ZoomOut;
                case Key.R1: return global::Action.ZoomIn;
                case Key.View: return global::Action.TogglePause;
                case Key.Menu: return global::Action.Escape;
                case Key.DPad: return global::Action.ManageSkills;
                case Key.L4: return global::Action.CopyBuilding;
                case Key.R4: return global::Action.RotateBuilding;
                case Key.L5: return global::Action.ManageResources;
                case Key.R5: return global::Action.ManageDiagnostics;
                case Key.Y: return global::Action.BuildingCancel;
                case Key.X: return global::Action.Dig;
                case Key.B: return global::Action.MouseRight;
                case Key.A: return global::Action.MouseLeft;
                default: return global::Action.NumActions;
            }
        }

        /// <summary>The input's short name, drawn in its badge when it has no action of its own.</summary>
        public static string ShortName(Key key)
        {
            switch (key)
            {
                case Key.LStick: return "LS";
                case Key.RStick: return "RS";
                case Key.LPad: return "LT";
                case Key.RPad: return "RT";
                case Key.Steam: return "S";
                case Key.Qam: return "···";
                case Key.DPad: return "✚";
                default: return key.ToString();
            }
        }
    }
}
