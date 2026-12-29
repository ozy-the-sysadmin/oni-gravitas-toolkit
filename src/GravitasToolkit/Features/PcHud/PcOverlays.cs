using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>The bar's shared pitches (mock sf.js): normal and Steam Deck class (<see cref="PcLayout.Tight"/>) screens.</summary>
    internal static class PcBarMetrics
    {
        /// <summary>Pitch and width of a square button (overlays, small tools).</summary>
        public static float Pitch => PcLayout.Tight ? 44f : 53f;
        public static float Square => PcLayout.Tight ? 41f : 50f;

        /// <summary>Big main tools: width and pitch, and the gap between the tools' sections.</summary>
        public const float BigWidth = 68f;
        public const float BigPitch = 72f;
        public static float SectionGap => PcLayout.Tight ? 8f : 14f;

        /// <summary>Height of a full-height button in the bar (big tools, Blueprints): the bar less its padding.</summary>
        public const float TallHeight = PcLayout.BarHeight - 16f;

        /// <summary>
        /// Hides <paramref name="piece"/>, unless <paramref name="keep"/> is inside it: then its other children, so the kept
        /// object (the overlay legend) stays drawn wherever the game put it.
        /// </summary>
        public static void HideExcept(Action<Component> hide, Transform piece, Transform keep)
        {
            if (piece == null)
            {
                return;
            }
            if (keep == null || !keep.IsChildOf(piece))
            {
                hide(piece);
                return;
            }
            if (keep == piece)
            {
                return;
            }
            foreach (Transform child in piece)
            {
                HideExcept(hide, child, keep);
            }
        }
    }

    /// <summary>
    /// Bottom, right after the build block: the overlays (mock sf.js consoleBar, "overlays"). One square per overlay
    /// the game's overlay menu offers now (its live list: a modded overlay joins at the end, a locked one stays out as
    /// it does in the game), in the game's order: the first eight on the top row, the rest below, with the modifier
    /// drawn once in the gap before a group of keys that share it (Shift + F1-F4); more than sixteen go on in columns of
    /// two. Icon, key in the corner, the active overlay lit. A click does what the game's overlay button does.
    /// The game's overlay legend is moved to the top right, beside the column, while an overlay shows it (its own layout element is
    /// told to ignore layout; both are given back).
    /// Replaces: the game's overlay menu (shrunk; the legend is kept if it lives inside it).
    /// </summary>
    internal sealed class PcOverlays : PcPart
    {
        private const float RefreshSeconds = 0.1f;
        private const float StructureSeconds = 1f;

        private RectTransform panel;
        private readonly List<Entry> entries = new List<Entry>();
        private float nextRefresh;
        private float nextStructure;
        private int structure;
        private HashedString shownMode;

        // The legend as the game had it.
        private RectTransform movedLegend;
        private Vector2 legendPosition;
        private Vector3 legendScale;
        private LayoutElement legendElement;
        private bool legendIgnored;
        private bool legendAddedElement;

        private sealed class Entry
        {
            public OverlayMenu.OverlayToggleInfo Overlay;
            public PcButton Button;
        }

        public override string Name => "Overlays";

        public override bool Stands => !PcLayout.StarmapOpen;

        public override void HideGameParts(Action<Component> hide)
        {
            if (OverlayMenu.Instance != null)
            {
                PcBarMetrics.HideExcept(hide, OverlayMenu.Instance.transform, LegendTransform());
            }
        }

        private static Transform LegendTransform() => OverlayLegend.Instance != null ? OverlayLegend.Instance.transform : null;

        /// <summary>The overlays the game's menu shows now (a group gives the member it shows), in its order.</summary>
        private static void Offered(List<OverlayMenu.OverlayToggleInfo> into)
        {
            OverlayMenu menu = OverlayMenu.Instance;
            if (menu == null || menu.overlayToggleInfos == null)
            {
                return;
            }
            foreach (KIconToggleMenu.ToggleInfo info in menu.overlayToggleInfos)
            {
                OverlayMenu.OverlayToggleInfo overlay = info is OverlayMenu.OverlayToggleGroup group ? group.GetActiveToggleInfo() : info as OverlayMenu.OverlayToggleInfo;
                if (overlay == null)
                {
                    continue;
                }
                bool shown = info.toggle != null ? info.toggle.gameObject.activeSelf : overlay.IsUnlocked();
                if (shown)
                {
                    into.Add(overlay);
                }
            }
        }

        private readonly List<OverlayMenu.OverlayToggleInfo> scratch = new List<OverlayMenu.OverlayToggleInfo>();

        private int Structure()
        {
            scratch.Clear();
            Offered(scratch);
            int n = scratch.Count;
            foreach (OverlayMenu.OverlayToggleInfo overlay in scratch)
            {
                n = n * 31 + overlay.simView.HashValue;
            }
            scratch.Clear();
            return n;
        }

        public override void Build(RectTransform root)
        {
            entries.Clear();
            scratch.Clear();
            Offered(scratch);
            float p = PcBarMetrics.Pitch, w = PcBarMetrics.Square;
            float rowRight = 10f + 8f * p - (p - w);
            int count = scratch.Count;
            float[] xs = new float[count];
            int[] rows = new int[count];
            string[] keys = new string[count];
            Modifier[] mods = new Modifier[count];
            for (int i = 0; i < count; i++)
            {
                keys[i] = PcBarKeys.Short(scratch[i].hotKey, out mods[i]);
            }
            // Two rows of eight, then columns of two.
            float maxRight = 10f, extraLeft = rowRight + 12f;
            for (int i = 0; i < count; i++)
            {
                bool extra = i >= 16;
                rows[i] = extra ? i % 2 : i / 8;
                xs[i] = extra ? extraLeft + (i - 16) / 2 * p : 10f + i % 8 * p;
                maxRight = Mathf.Max(maxRight, xs[i] + w);
            }
            // The last of an odd number, alone in the last column, is as tall as both rows.
            int tall = count > 16 && count % 2 == 1 ? count - 1 : count == 15 ? 7 : -1;
            float left = PcLayout.BuildRight + PcLayout.Gap;
            float width = Mathf.Max(maxRight + 10f, 10f + 8f * p - (p - w) + 10f);
            panel = PcKit.Panel(root, "Overlays", left, PcLayout.BarTop, width, PcLayout.BarHeight);
            float iconSize = (PcLayout.Tight ? 24f : 26f) * PcKit.T.BarIcon;
            for (int i = 0; i < count; i++)
            {
                OverlayMenu.OverlayToggleInfo overlay = scratch[i];
                Sprite icon = string.IsNullOrEmpty(overlay.icon) ? null : Assets.GetSprite(overlay.icon);
                string name = OniKit.Ui.UiText.Plain(overlay.text);
                PcButton button = PcKit.Button(panel, "Overlay" + i, xs[i], RowY(rows[i]), w, i == tall ? PcBarMetrics.TallHeight : PcLayout.RowHeight, icon, iconSize, null,
                    name, () => Toggle(overlay));
                // Shift + F1-F4 would not fit on the button: the game's tooltip names it.
                PcBarKeys.Corner(button.transform, mods[i] == Modifier.Shift ? null : keys[i], mods[i], w, false);
                ToolTip gameTip = overlay.toggle != null ? overlay.toggle.GetComponent<ToolTip>() : null;
                if (gameTip != null)
                {
                    PcMirror.Tip(button.gameObject, gameTip);
                }
                entries.Add(new Entry { Overlay = overlay, Button = button });
            }
            scratch.Clear();
            PcLayout.OverlaysRight = left + width;
            structure = Structure();
            nextStructure = Time.unscaledTime + StructureSeconds;
            shownMode = HashedString.Invalid;
            nextRefresh = 0f;
            Refresh();
        }

        private static float RowY(int row) => row == 0 ? PcLayout.Row1 : PcLayout.Row2;

        /// <summary>As the game's overlay button: the shown overlay turns off, another turns on (if unlocked).</summary>
        private static void Toggle(OverlayMenu.OverlayToggleInfo overlay)
        {
            if (OverlayMenu.Instance != null)
            {
                OverlayMenu.Instance.OnToggleSelect(overlay);
            }
        }

        public override void Tick()
        {
            if (panel == null)
            {
                return;
            }
            float now = Time.unscaledTime;
            if (now >= nextStructure)
            {
                nextStructure = now + StructureSeconds;
                if (Structure() != structure)
                {
                    PcHudLayer.RebuildSoon();
                    return;
                }
            }
            if (now < nextRefresh)
            {
                return;
            }
            nextRefresh = now + RefreshSeconds;
            Refresh();
            PlaceLegend();
        }

        private void Refresh()
        {
            HashedString mode = OverlayScreen.Instance != null ? OverlayScreen.Instance.GetMode() : OverlayModes.None.ID;
            if (mode == shownMode)
            {
                return;
            }
            shownMode = mode;
            foreach (Entry entry in entries)
            {
                entry.Button.On = entry.Overlay.simView == mode;
            }
        }

        private static readonly Vector3[] corners = new Vector3[4];

        /// <summary>
        /// Moves the game's legend beside the right column, their tops level, while it is shown: the one place at an edge
        /// that neither the building card, the alerts nor the details panel takes (owner's decision, 2026-12-23). A tall
        /// side screen reaches up to it: the legend then stands left of the side screen. Where the time panel is in its way
        /// (small screens), it starts below that.
        /// </summary>
        private void PlaceLegend()
        {
            OverlayLegend legend = OverlayLegend.Instance;
            RectTransform root = PcHudLayer.Root;
            if (legend == null || root == null || !legend.gameObject.activeInHierarchy || !(legend.transform is RectTransform rt))
            {
                return;
            }
            if (movedLegend != rt)
            {
                RestoreLegend();
                movedLegend = rt;
                legendPosition = rt.anchoredPosition;
                legendScale = rt.localScale;
                legendAddedElement = !rt.TryGetComponent(out legendElement);
                if (legendAddedElement)
                {
                    legendElement = rt.gameObject.AddComponent<LayoutElement>();
                }
                legendIgnored = legendElement.ignoreLayout;
                legendElement.ignoreLayout = true;
            }
            Vector3 scale = legendScale * PcLayout.GameShrink;
            if (rt.localScale != scale)
            {
                rt.localScale = scale;
            }
            rt.GetWorldCorners(corners);
            Vector3 topRight = root.InverseTransformPoint(corners[2]);
            Vector2 size = topRight - root.InverseTransformPoint(corners[0]);
            float right = root.rect.xMin + PcLayout.ColumnLeft - PcLayout.Gap;
            DetailsScreen details = DetailsScreen.Instance;
            if (details != null && details.gameObject.activeInHierarchy)
            {
                float bottom = LegendTop(root, right - size.x) - size.y;
                right = LeftOf(root, details.sideScreen, right, size.x, bottom);
                right = LeftOf(root, details.sideScreen2, right, size.x, bottom);
            }
            if (root.rect.yMax - (LegendTop(root, right - size.x) - size.y) > PcSelection.DockTop - PcLayout.Gap)
            {
                right = Mathf.Min(right, root.rect.xMin + PcSelection.DockLeft - PcLayout.Gap);
            }
            Vector2 target = new Vector2(right, LegendTop(root, right - size.x));
            Vector2 shift = target - new Vector2(topRight.x, topRight.y);
            if (shift.sqrMagnitude > 0.25f)
            {
                rt.position += root.TransformVector(shift);
            }
            if (!PcKit.T.GameLegend)
            {
                PcLegendSkin.Apply(rt);
            }
        }

        private static float LegendTop(RectTransform root, float left)
        {
            bool underTime = left - root.rect.xMin < PcLayout.TimeRight + PcLayout.Gap;
            return root.rect.yMax - (underTime ? PcLayout.TopRowBottom + PcLayout.Gap : PcColumn.Top);
        }

        /// <summary>The legend's right edge, moved left of <paramref name="screen"/> if that would cover the legend.</summary>
        private static float LeftOf(RectTransform root, GameObject screen, float right, float width, float bottom)
        {
            if (screen == null || !screen.activeInHierarchy)
            {
                return right;
            }
            ((RectTransform)screen.transform).GetWorldCorners(corners);
            Vector3 topRight = root.InverseTransformPoint(corners[2]);
            float left = root.InverseTransformPoint(corners[0]).x;
            bool covers = topRight.y > bottom && left < right && topRight.x > right - width;
            return covers ? left - PcLayout.Gap : right;
        }

        private void RestoreLegend()
        {
            PcLegendSkin.Restore();
            if (movedLegend != null)
            {
                movedLegend.anchoredPosition = legendPosition;
                movedLegend.localScale = legendScale;
                if (legendElement != null)
                {
                    if (legendAddedElement)
                    {
                        UnityEngine.Object.Destroy(legendElement);
                    }
                    else
                    {
                        legendElement.ignoreLayout = legendIgnored;
                    }
                }
            }
            movedLegend = null;
            legendElement = null;
        }

        public override void Forget()
        {
            RestoreLegend();
            panel = null;
            entries.Clear();
        }
    }
}
