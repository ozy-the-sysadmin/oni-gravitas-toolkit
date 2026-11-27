using System;
using PeterHan.PLib.UI;
using GravitasToolkit.Core;
using GravitasToolkit.Core.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features.Blueprints.Ui
{
    /// <summary>Colours only the Blueprints windows draw (the shared ones are in <see cref="UiPalette"/>).</summary>
    internal static class BpColors
    {
        public static readonly Color Panel = UiPalette.Hex(0x2c303f);
        public static readonly Color Header = UiPalette.Hex(0x3a3f52);
        public static readonly Color Line = UiPalette.Hex(0x0e0f13);
        public static readonly Color WarnText = UiPalette.Hex(0xe9dcae);
        public static readonly Color WarnBar = UiPalette.Hex(0x4a4126);
        public static readonly Color WarnBarText = UiPalette.Hex(0xffe08a);
        public static readonly Color BadText = UiPalette.Hex(0xff8f8c);
        public static readonly Color Link = UiPalette.Hex(0x9fc6f5);
        public static readonly Color RowHover = UiPalette.Hex(0x2e3242);
        public static readonly Color RowSelected = UiPalette.Hex(0x3a3346);
        public static readonly Color RowDrop = UiPalette.Hex(0x4a3346);
        public static readonly Color RowMenuOpen = UiPalette.Hex(0x3b4053);
        public static readonly Color Canvas = UiPalette.Hex(0x101116);
        public static readonly Color Board = UiPalette.Hex(0x14151b);
        public static readonly Color CardBorder = UiPalette.Hex(0x23262f);
        public static readonly Color SelCardBorder = UiPalette.Hex(0x4b3d58);
        public static readonly Color Rule = new Color(1f, 1f, 1f, 0.06f);
        public static readonly Color BlueDim = UiPalette.Hex(0x2a2d39);
        public static readonly Color TextLight = UiPalette.Hex(0xdfe2ee);
        public static readonly Color TextMid = UiPalette.Hex(0xc9ccd8);
        public static readonly Color Value = UiPalette.Hex(0xe6e8f0);
        public static readonly Color Muted = UiPalette.Hex(0x8d91a3);
        public static readonly Color HandleArrow = UiPalette.Hex(0xc9cdd9);
        public static readonly Color Edge = UiPalette.Hex(0x3a3e4c);
        public static readonly Color HeadHover = UiPalette.Hex(0x474d63);
        public static readonly Color RowRule = UiPalette.Hex(0x22252e);
        public static readonly Color NoSwatch = UiPalette.Hex(0x444444);
        public static readonly Color OkNote = UiPalette.Hex(0xcfe3c8);
        public static readonly Color CheckMark = UiPalette.Hex(0x10301c);
        public static readonly Color EmptyDot = UiPalette.Hex(0x999999);
        public static readonly Color BoardOverlay = UiPalette.Hex(0x14151b, 0.92f);
        public static readonly Color LegendBack = UiPalette.Hex(0x14151b, 0.86f);
        public static readonly Color PillShade = new Color(0f, 0f, 0f, 0.35f);
        public static readonly Color BadgeShade = new Color(0f, 0f, 0f, 0.3f);
        public static readonly Color NoteShade = new Color(0f, 0f, 0f, 0.28f);
        public static readonly Color FaintHover = new Color(1f, 1f, 1f, 0.04f);
        public static readonly Color GridLine = new Color(1f, 1f, 1f, 0.045f);

        // Layer colours (swatches, port stubs, pipe-contents markers' legend).
        public static readonly Color[] Layer =
        {
            UiPalette.Hex(0xc9a466), UiPalette.Hex(0x8c8070), UiPalette.Hex(0xcfd5ef), UiPalette.Hex(0x4ea3ea), UiPalette.Hex(0xb38be0), UiPalette.Hex(0xd69a5a), UiPalette.Hex(0xf0be4a), UiPalette.Hex(0x54d27c),
        };
    }
}
