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

        /// <summary>The gap that holds a group's modifier mark.</summary>
        public static float ModGap => PcLayout.Tight ? 10f : 14f;

        /// <summary>Big main tools: width and pitch, and the gap between the tools' sections.</summary>
        public const float BigWidth = 68f;
        public const float BigPitch = 72f;
        public static float SectionGap => PcLayout.Tight ? 8f : 14f;
        public static float BlueprintsGap => PcLayout.Tight ? 7f : 10f;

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
    /// The game's overlay legend is moved to stand above this block while an overlay shows it (its own layout element is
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
            float p = PcBarMetrics.Pitch, w = PcBarMetrics.Square, mg = PcBarMetrics.ModGap;
            float rowRight = 10f + 8f * p - (p - w);
            int count = scratch.Count;
            float[] xs = new float[count];
            int[] rows = new int[count];
            string[] keys = new string[count];
            Modifier[] mods = new Modifier[count];
            bool[] marked = new bool[count];
            for (int i = 0; i < count; i++)
            {
                keys[i] = PcBarKeys.Short(scratch[i].hotKey, out mods[i]);
            }
            // Two rows of up to eight (a modifier group starts after a gap holding its mark); then columns of two.
            float x = 10f, maxRight = 10f;
            int row = 0, inRow = 0, extra = 0;
            float extraLeft = rowRight + 12f;
            List<KeyValuePair<float, int>> markAt = new List<KeyValuePair<float, int>>();
            for (int i = 0; i < count; i++)
            {
                if (row < 2)
                {
                    bool newGroup = inRow > 0 && mods[i] != Modifier.None && mods[i] != mods[i - 1];
                    float bx = x + (newGroup ? mg : 0f);
                    if (inRow >= 8 || bx + w > rowRight + 0.5f)
                    {
                        row++;
                        inRow = 0;
                        x = 10f;
                        newGroup = false;
                        bx = x;
                    }
                    if (row < 2)
                    {
                        if (newGroup)
                        {
                            markAt.Add(new KeyValuePair<float, int>(bx - mg, row));
                            marked[i] = true;
                        }
                        xs[i] = bx;
                        rows[i] = row;
                        x = bx + p;
                        inRow++;
                        maxRight = Mathf.Max(maxRight, bx + w);
                        continue;
                    }
                }
                xs[i] = extraLeft + (extra / 2) * p;
                rows[i] = extra % 2;
                maxRight = Mathf.Max(maxRight, xs[i] + w);
                extra++;
            }
            // A group's mark covers the keys after it in the same row while they share its modifier.
            bool[] groupShift = new bool[count];
            for (int i = 0; i < count; i++)
            {
                groupShift[i] = mods[i] == Modifier.Shift && (marked[i] || (i > 0 && groupShift[i - 1] && rows[i] == rows[i - 1] && mods[i - 1] == Modifier.Shift));
            }
            float left = PcLayout.BuildRight + PcLayout.Gap;
            float width = Mathf.Max(maxRight + 10f, 10f + 8f * p - (p - w) + 10f);
            panel = PcKit.Panel(root, "Overlays", left, PcLayout.BarTop, width, PcLayout.BarHeight);
            float iconSize = PcLayout.Tight ? 24f : 26f;
            foreach (KeyValuePair<float, int> mark in markAt)
            {
                PcBarKeys.GroupMark(panel, Modifier.Shift, mark.Key, RowY(mark.Value), mg, PcLayout.RowHeight);
            }
            for (int i = 0; i < count; i++)
            {
                OverlayMenu.OverlayToggleInfo overlay = scratch[i];
                Sprite icon = string.IsNullOrEmpty(overlay.icon) ? null : Assets.GetSprite(overlay.icon);
                string name = OniKit.Ui.UiText.Plain(overlay.text);
                PcButton button = PcKit.Button(panel, "Overlay" + i, xs[i], RowY(rows[i]), w, PcLayout.RowHeight, icon, iconSize, null,
                    name, () => Toggle(overlay));
                PcBarKeys.Corner(button.transform, keys[i], mods[i], w, false, groupShift[i]);
                ToolTip gameTip = overlay.toggle != null ? overlay.toggle.GetComponent<ToolTip>() : null;
                if (gameTip != null)
                {
                    PcMirror.Tip(button.gameObject, gameTip);
                }
                entries.Add(new Entry { Overlay = overlay, Button = button });
            }
            scratch.Clear();
            PcLayout.OverlaysLeft = left;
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
        /// Moves the game's legend so its bottom-left corner sits 12 units above this block's top-left (the mock's
        /// place_2560 picture), while it is shown.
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
            Vector3 bottomLeft = root.InverseTransformPoint(corners[0]);
            // On narrow screens a wide legend reaches over the priority row: it then stands above that row.
            float legendWidth = rt.rect.width * rt.lossyScale.x / root.lossyScale.x;
            float bottom = PcLayout.OverlaysLeft + legendWidth > PcLayout.RightStackLeft - PcLayout.Gap ? PcLayout.RightStackTop : PcLayout.BarTop;
            Vector2 target = new Vector2(root.rect.xMin + PcLayout.OverlaysLeft, root.rect.yMax - (bottom - PcLayout.Gap));
            Vector2 shift = target - new Vector2(bottomLeft.x, bottomLeft.y);
            if (shift.sqrMagnitude > 0.25f)
            {
                rt.position += root.TransformVector(shift);
            }
            PcLegendSkin.Apply(rt);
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
