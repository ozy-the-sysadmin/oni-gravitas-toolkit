using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Where the PC interface's blocks go, in design units: px at 2560x1440 at 100 %, the size the mock-ups were drawn
    /// at. The layer is the overlay canvas scaled so that one design unit is what the game's own canvas scale makes of it
    /// (<see cref="KCanvasScaler"/>: 0.86 up to 720p, 1 at 1080p, 1.33 at 2160p, times the player's interface scale),
    /// divided by its value at 1440p (1.11): 0.80 on a Steam Deck screen, 0.90 at 1080p, 1.80 at 4K at 150 %.
    /// Anchors: time and alerts top-left, screens and the right column top-right, build block bottom-left, tools
    /// bottom-right, 22 units from the edges; the bar never stretches on an ultrawide screen.
    /// The parts publish the edges others must clear (the time panel's right edge for the screens bar, the bar's top
    /// for the right column and the card...).
    /// </summary>
    internal static class PcLayout
    {
        /// <summary>The game's canvas scale at 2560x1440 (the mock's reference): 1 + 0.33 x (1440 - 1080) / 1080.</summary>
        public const float ReferenceCanvasScale = 1f + 0.33f * (1440f - 1080f) / 1080f;

        /// <summary>The room of 1280x800 at 100 %, in design units: a larger UI scale on a smaller screen stops growing there.</summary>
        private static readonly Vector2 MinUnits = new Vector2(1652f, 1032f);

        public const float Margin = 22f;
        public const float Gap = 12f;

        /// <summary>Height of the bottom bar's blocks.</summary>
        public const float BarHeight = 104f;

        /// <summary>The bar's two rows of buttons (y inside a block) and their height.</summary>
        public const float Row1 = 8f;
        public const float Row2 = 54f;
        public const float RowHeight = 42f;

        /// <summary>Design width and height of the screen.</summary>
        public static float Width { get; private set; } = 2560f;
        public static float Height { get; private set; } = 1440f;

        /// <summary>The right edge everything lines up on.</summary>
        public static float Right => Width - Margin;

        /// <summary>A Steam Deck class screen (1280x800): smaller pitches in the bar.</summary>
        public static bool Tight => Width < 1800f;

        /// <summary>The top of the bottom bar.</summary>
        public static float BarTop => Height - Margin - BarHeight;

        // ---- Edges the parts publish for one another (design units; reset on every build) ----

        /// <summary>Right edge of the time panel (the screens bar keeps clear of it).</summary>
        public static float TimeRight;

        /// <summary>Bottom of the top row (time panel, screens bar).</summary>
        public const float TopRowBottom = Margin + 118f;

        /// <summary>Left edge of the screens bar (top right).</summary>
        public static float ScreensLeft;

        /// <summary>Bottom of the alerts list (the card never rises above it).</summary>
        public static float AlertsBottom;

        /// <summary>Width of the build block's search field.</summary>
        public static float SearchWidth;

        /// <summary>The build menu's category or the search's list is open above the bar.</summary>
        public static bool BuildOpen;

        /// <summary>Right edge of the build block (the overlays block starts after it).</summary>
        public static float BuildRight;

        /// <summary>Right edge of the overlays block.</summary>
        public static float OverlaysRight;

        /// <summary>Left edge of the tools block.</summary>
        public static float ToolsLeft;

        /// <summary>Top and left of the sandbox tools' row while sandbox mode is on, else the bar's top and <see cref="Right"/>.</summary>
        public static float SandboxTop, SandboxLeft;

        /// <summary>Top of what stands above the bar on the right (the sandbox tools, the priority row while a tool is active), else the bar's top.</summary>
        public static float RightStackTop;

        /// <summary>Top of the game's details panel while something is selected, else the bottom of the screen: the column ends above it.</summary>
        public static float DetailsTop;

        /// <summary>The selection card stands in the column's place (small screen): the column steps aside.</summary>
        public static bool SelectionOverColumn;

        /// <summary>A window (Priorities, Consumables) is open: the selection card is not drawn.</summary>
        public static bool WindowOpen;

        /// <summary>That window covers the column, which is not drawn under it.</summary>
        public static bool WindowOverColumn;

        /// <summary>The list of blueprints stands in the column's place.</summary>
        public static bool ListInColumn => Blueprints.Ui.BpHost.SelectorVisible;

        /// <summary>
        /// Top of a notice in the middle of the screen: level with the top row when it fits between the time panel and the
        /// screens bar, else under that row.
        /// </summary>
        public static float NoticeTop(float left, float right) => left >= TimeRight + Gap && right <= ScreensLeft - Gap ? Margin : TopRowBottom + Gap;

        /// <summary>The game's starmap (Spaced Out) is open: the game puts its build, overlay and tool bars away, and so do we.</summary>
        public static bool StarmapOpen => ClusterMapScreen.Instance != null && ClusterMapScreen.Instance.gameObject.activeInHierarchy;

        /// <summary>Set by the card when it does not fit under the alerts: the alerts list keeps its top 2 rows.</summary>
        public static bool AlertsShort;

        /// <summary>
        /// Below 1 when the interface stopped growing with the UI scale (small screen, large scale): the game's pieces placed
        /// among ours (overlay legend, details panel, tool filter) are shrunk by it too.
        /// </summary>
        public static float GameShrink = 1f;

        /// <summary>Top of what stands above the bar on the left (the category row, the card), else the bar's top.</summary>
        public static float LeftStackTop;

        /// <summary>Left edge of the right column (tips at the ghost keep clear of it).</summary>
        public static float ColumnLeft;

        /// <summary>
        /// Canvas units per design unit on a canvas of this size (in canvas units): the 1440p canvas scale, or more where
        /// the screen has less room than 1280x800 at 100 %.
        /// </summary>
        public static float CanvasUnitsPerDesign(Vector2 canvasSize)
        {
            return Mathf.Max(ReferenceCanvasScale, Mathf.Max(MinUnits.x / canvasSize.x, MinUnits.y / canvasSize.y));
        }

        internal static void Set(Vector2 size)
        {
            Width = size.x;
            Height = size.y;
            TimeRight = Margin + 744f;
            ScreensLeft = Right;
            AlertsBottom = 400f;
            SearchWidth = 0f;
            BuildOpen = false;
            BuildRight = Margin;
            OverlaysRight = Margin;
            ToolsLeft = Right;
            SandboxTop = BarTop;
            SandboxLeft = Right;
            RightStackTop = BarTop;
            DetailsTop = Height;
            SelectionOverColumn = false;
            WindowOpen = WindowOverColumn = false;
            LeftStackTop = BarTop;
            ColumnLeft = Right - 392f;
        }
    }
}
