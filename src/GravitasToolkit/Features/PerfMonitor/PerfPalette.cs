using GravitasToolkit.Core.Ui;
using UnityEngine;

namespace GravitasToolkit.Features.PerfMonitor
{
    /// <summary>Colours only the frame rate meter and the Performance window draw (the shared ones are in <see cref="UiPalette"/>).</summary>
    internal static class PerfPalette
    {
        /// <summary>The fill colour of the game's meter icons, for the white clock sprite.</summary>
        public static readonly Color MeterIcon = new Color(0.78f, 0.8f, 0.87f, 1f);

        public static readonly Color Good = UiPalette.Hex(0x7fd66b);
        public static readonly Color Warn = UiPalette.Hex(0xf0c64a);
        public static readonly Color Bad = UiPalette.Hex(0xef6b5b);
        public static readonly Color Muted = UiPalette.Hex(0xa3a9bd);
        public static readonly Color Ink = UiPalette.Hex(0xe9ebf2);

        public static readonly Color Border = UiPalette.Hex(0x232632);
        public static readonly Color Panel = UiPalette.Hex(0x3a3f52);
        public static readonly Color Panel2 = UiPalette.Hex(0x2f3445);
        public static readonly Color PanelRule = UiPalette.Hex(0x555b73);
        public static readonly Color Title = UiPalette.Hex(0x7b3b5e);
        public static readonly Color Accent = UiPalette.Hex(0x62c8e8);
        public static readonly Color TabHover = UiPalette.Hex(0x454b62);
        public static readonly Color TabOn = UiPalette.Hex(0x3e4459);

        /// <summary>Lines between rows, under column heads and above a page's footer.</summary>
        public static readonly Color RowRule = UiPalette.WithAlpha(Color.white, 0.06f);
        public static readonly Color ListRule = UiPalette.WithAlpha(Color.white, 0.05f);
        public static readonly Color HeadRule = UiPalette.WithAlpha(Color.white, 0.12f);
        public static readonly Color FootRule = UiPalette.WithAlpha(Color.white, 0.08f);
        public static readonly Color RowHover = UiPalette.WithAlpha(Color.white, 0.05f);

        /// <summary>Colony tab: the bar of a group the colony has, and of a row that is not split by what it has.</summary>
        public static readonly Color CostBar = Accent;
        public static readonly Color CostBarRest = UiPalette.Hex(0x6d7183);

        /// <summary>Frame tab: one colour per row (<see cref="PerfFrame"/>.Row*).</summary>
        public static readonly Color[] FrameRows =
        {
            UiPalette.Hex(0x62c8e8),
            UiPalette.Hex(0x3f86c9),
            UiPalette.Hex(0xb58cf0),
            UiPalette.Hex(0xe07fbf),
            UiPalette.Hex(0xf0a24a),
            UiPalette.Hex(0x8087a0),
            UiPalette.Hex(0x50566c),
        };

        public static readonly Color Recording = UiPalette.Hex(0x3f7a3a);

        /// <summary>Hitches tab: the graph and its range buttons.</summary>
        public static readonly Color GraphBack = UiPalette.Hex(0x2a2e3d);
        public static readonly Color GraphLabelBack = UiPalette.Hex(0x2a2e3d, 0.85f);
        public static readonly Color GraphGuide = UiPalette.Hex(0x4a5068);
        public static readonly Color GraphPlay = UiPalette.Hex(0x4f9fbe);
        public static readonly Color GraphOther = UiPalette.Hex(0x666b80);
        public static readonly Color RangeOn = UiPalette.Hex(0x3f7f99);
    }
}
