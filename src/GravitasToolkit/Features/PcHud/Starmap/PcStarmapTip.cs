using System.Collections.Generic;
using OniKit.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// What is under the mouse on the starmap, in place of the game's hover card and hex tooltips: names with what matters
    /// of each, or while a destination is chosen how far it is. What the game says of an unknown hex is shown as it says it.
    /// </summary>
    internal sealed class PcStarmapTip
    {
        private const float RefreshSeconds = 0.5f;
        private const float MaxWidth = 380f;
        private const int MaxPlaces = 4;
        private const int MaxContents = 3;

        private struct Line
        {
            public string Text;
            public bool Title;
            public bool Bad;
        }

        private readonly List<Line> lines = new List<Line>();
        private readonly List<string> said = new List<string>();
        private RectTransform root;
        private RectTransform box;
        private ClusterMapHex over;
        private bool choosing;
        private float nextRefresh;
        private int drawn;
        private Vector2 size;

        private static PcTheme T => PcTheme.Current;

        public void Build(RectTransform holder) => root = holder;

        public void Clear()
        {
            UiKit.Destroy(box);
            box = null;
            over = null;
            said.Clear();
            drawn = 0;
        }

        public void Tick(ClusterMapScreen map)
        {
            ClusterMapHex now = map.m_hoveredHex;
            ClusterDestinationSelector selector = PcStarmap.Choosing;
            if (now == null || map.mapScrollRect.isDragging || PcStarmap.CoversMouse)
            {
                if (now != null)
                {
                    Hush(now);
                }
                if (box != null)
                {
                    Clear();
                }
                return;
            }
            bool again = Time.unscaledTime >= nextRefresh;
            if (now != over)
            {
                over = now;
                said.Clear();
                again = true;
            }
            again |= Hush(now) || choosing != (selector != null);
            if (again)
            {
                nextRefresh = Time.unscaledTime + RefreshSeconds;
                choosing = selector != null;
                lines.Clear();
                if (choosing)
                {
                    Trip(selector, now.location);
                }
                else
                {
                    Describe(now.location);
                }
                Draw();
            }
            if (box != null)
            {
                Move();
            }
        }

        /// <summary>Takes the game's tooltip of a hex over: its words are kept, its box does not show.</summary>
        private bool Hush(ClusterMapHex hex)
        {
            ToolTip tip = hex.m_tooltip;
            if (tip == null || tip.multiStringCount == 0)
            {
                return false;
            }
            said.Clear();
            for (int i = 0; i < tip.multiStringCount; i++)
            {
                said.Add(UiText.Plain(tip.GetMultiString(i)));
            }
            tip.ClearMultiStringTooltip();
            if (ToolTipScreen.Instance != null)
            {
                ToolTipScreen.Instance.ClearToolTip(tip);
            }
            return true;
        }

        // ---- Words ----

        private void Add(string text, bool title = false, bool bad = false)
        {
            if (!string.IsNullOrEmpty(text))
            {
                lines.Add(new Line { Text = text, Title = title, Bad = bad });
            }
        }

        private void Describe(AxialI hex)
        {
            int places = 0;
            foreach (ClusterGridEntity entity in ClusterGrid.Instance.GetVisibleEntitiesAtCell(hex))
            {
                if (!PcStarmapData.Known(entity) || !PcStarmapData.Listed(entity) || places++ >= MaxPlaces)
                {
                    continue;
                }
                Add(PcStarmapData.NameOf(entity), true);
                if (entity is Clustercraft craft)
                {
                    Add(PcStarmapData.Status(craft));
                    Add(PcStarmapData.Arrival(craft));
                }
                else if (entity is AsteroidGridEntity)
                {
                    Add(PcStarmapData.Duplicants(entity));
                }
                else
                {
                    List<KeyValuePair<string, float>> contents = PcStarmapData.Contents(entity);
                    for (int i = 0; contents != null && i < contents.Count && i < MaxContents; i++)
                    {
                        Add(PcStarmapData.Share(contents[i]));
                    }
                }
            }
            if (lines.Count == 0)
            {
                foreach (string text in said)
                {
                    Add(text);
                }
            }
        }

        private void Trip(ClusterDestinationSelector selector, AxialI hex)
        {
            Add(PcStarmapData.Place(hex), true);
            int hexes = PcStarmapData.Way(selector, hex, out string reason);
            int range = PcStarmapData.Range(selector);
            if (hexes < 0)
            {
                // The game's reason, without its advice on what to build.
                string why = UiText.Plain(reason ?? PcStarmapText.NoWay);
                int end = why.IndexOf('\n');
                Add(end > 0 ? why.Substring(0, end) : why, false, true);
            }
            else if (range >= 0 && hexes > range)
            {
                Add(string.Format(PcStarmapText.TooFarBy, PcStarmapData.Hexes(hexes)), false, true);
            }
            else if (hexes > 0)
            {
                Add(PcStarmapData.Trip(selector, hex, hexes));
            }
        }

        // ---- Drawing ----

        private void Draw()
        {
            int n = 17;
            foreach (Line line in lines)
            {
                n = (n * 31 + line.Text.GetHashCode()) * 31 + (line.Bad ? 1 : 0);
            }
            if (n == drawn && box != null)
            {
                return;
            }
            drawn = n;
            UiKit.Destroy(box);
            box = null;
            if (lines.Count == 0)
            {
                return;
            }
            const float pad = 13f;
            box = PcKit.Panel(root, "Tip", 0f, 0f, 10f, 10f, PcPanelKind.Solid, out Image fill);
            fill.color = PcTheme.A(T.PanelBase, 1f);
            fill.raycastTarget = false;
            float w = 0f;
            float y = 9f;
            foreach (Line line in lines)
            {
                if (line.Title && y > 9f)
                {
                    y += 6f;
                }
                LocText label = PcKit.Label(box, "Line", string.Empty, pad, y, MaxWidth, 22f, line.Title ? 16.5f : 15f, line.Bad ? T.Bad : line.Title ? T.T0 : T.T1, line.Title || line.Bad);
                label.textWrappingMode = TextWrappingModes.Normal;
                label.overflowMode = TextOverflowModes.Overflow;
                label.alignment = TextAlignmentOptions.TopLeft;
                UiKit.SetText(label, line.Text);
                Vector2 needs = label.GetPreferredValues(line.Text, MaxWidth, 0f);
                float h = Mathf.Ceil(needs.y);
                UiKit.Place(label.rectTransform, pad, y, MaxWidth, h);
                w = Mathf.Max(w, Mathf.Min(needs.x, MaxWidth));
                y += h + 1f;
            }
            size = new Vector2(Mathf.Ceil(w) + 2f * pad, y + 9f);
            box.sizeDelta = size;
        }

        /// <summary>Beside the mouse, clear of the panel and of the screen's edges.</summary>
        private void Move()
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, KInputManager.GetMousePos(), null, out Vector2 at))
            {
                return;
            }
            float mouseX = at.x - root.rect.xMin, mouseY = root.rect.yMax - at.y;
            float x = mouseX + 22f, y = mouseY + 18f;
            if (y + size.y > PcLayout.Height - 10f)
            {
                y = mouseY - size.y - 12f;
            }
            // Left of the pointer where the right has the screen's edge or the panel.
            Rect panel = PcStarmap.PanelRect;
            bool under = x + size.x > panel.xMin - 8f && mouseX < panel.xMax && y + size.y > panel.yMin && y < panel.yMax;
            if (under || x + size.x > PcLayout.Width - 8f)
            {
                x = Mathf.Max(8f, mouseX - size.x - 14f);
            }
            box.anchoredPosition = new Vector2(x, -y);
        }
    }
}
