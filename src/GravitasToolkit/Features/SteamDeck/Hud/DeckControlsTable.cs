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
            /// <summary>The button also has a hold here: its glyph is underlined.</summary>
            public readonly bool Hold;
            /// <summary>Differs from In the world.</summary>
            public readonly bool Pink;
            public readonly LocString Name;
            public readonly LocString Detail;

            public Row(Key key, bool hold, bool pink, LocString name, LocString detail)
            {
                Key = key;
                Hold = hold;
                Pink = pink;
                Name = name;
                Detail = detail;
            }

            /// <summary>Steam's own input (the trackpads, Steam, Quick access): drawn grey.</summary>
            public bool Grey => Key == Key.LPad || Key == Key.RPad || Key == Key.Steam || Key == Key.Qam;
        }

        public static Row Get(Tab tab, Key key)
        {
            foreach (Row row in Rows[(int)tab])
            {
                if (row.Key == key)
                {
                    return row;
                }
            }
            return Get(Tab.World, key);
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

        /// <summary>The game action an input sends in Klei's layout (its glyph follows a Steam rebind), or NumActions.</summary>
        public static global::Action ActionOf(Key key)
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
