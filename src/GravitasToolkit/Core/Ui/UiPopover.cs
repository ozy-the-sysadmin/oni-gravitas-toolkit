using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Core.Ui
{
    /// <summary>
    /// The hover rule of a popover opened by pointing at its "?" (ui-guidelines.md): it stays while the pointer is over the
    /// "?" or the popover, and closes <see cref="Grace"/> seconds after the pointer has left both; a click pins it.
    /// Call <see cref="ShouldClose"/> each frame while such a popover is open.
    /// </summary>
    internal sealed class UiHoverGrace
    {
        public const float Grace = 0.15f;
        private float leftAt = -1f;

        /// <summary>True once an unpinned popover has had the pointer away from it and its "?" for the grace time.</summary>
        public bool ShouldClose(bool pinned, bool over)
        {
            if (pinned || over)
            {
                leftAt = -1f;
                return false;
            }
            if (leftAt < 0f)
            {
                leftAt = Time.unscaledTime;
                return false;
            }
            return Time.unscaledTime - leftAt > Grace;
        }

        public void Reset() => leftAt = -1f;
    }

    /// <summary>
    /// The "?" help popover: anchored below (or above) its "?", one at a time, closed by the "?" again, Esc or a click
    /// elsewhere; never resizes what is under it. One sentence and every level with its real effect, the current one
    /// highlighted. Opened by pointing it follows <see cref="UiHoverGrace"/>; a click pins it.
    /// </summary>
    internal sealed class UiPopover : MonoBehaviour
    {
        private const float PanelWidth = 400f;
        private readonly UiHoverGrace grace = new UiHoverGrace();
        private RectTransform space;
        private bool staged;
        private RectTransform panel;
        private RectTransform anchor;
        private Image catcher;
        private bool overAnchor;
        private bool overPanel;
        private bool hoverRequest;

        public bool IsOpen => panel != null;

        /// <summary>Opened by a click (stays until a click elsewhere, Esc or the "?" again); else it follows the pointer.</summary>
        public bool Pinned { get; private set; }

        public RectTransform Anchor => anchor;

        public static UiPopover Create(RectTransform parent, bool staged)
        {
            RectTransform rt = UiKit.Fill(parent, "Popover");
            UiPopover pop = rt.gameObject.AddComponent<UiPopover>();
            pop.catcher = UiKit.Image(rt, Color.clear, null, true);
            rt.gameObject.AddComponent<UiPointer>().Down = e => pop.Close();
            pop.staged = staged;
            pop.space = staged ? UiStage.Create(rt, "Stage") : rt;
            rt.gameObject.SetActive(false);
            return pop;
        }

        public void Refit()
        {
            if (staged)
            {
                UiStage.Fit(space);
            }
        }

        /// <summary>
        /// A "?" (a round question mark in a 20-unit hit area, no tooltip: pointing at it shows the explanation itself). Pointing
        /// opens this popover through <paramref name="open"/>, a click pins it, a click on a pinned one closes it.
        /// </summary>
        public UiInline HelpButton(Transform parent, float x, float y, System.Action<RectTransform> open)
        {
            UiInline inline = null;
            inline = UiInline.Help(parent, x, y, () => open((RectTransform)inline.transform), over =>
            {
                RectTransform rt = (RectTransform)inline.transform;
                if (!over)
                {
                    if (anchor == rt)
                    {
                        overAnchor = false;
                    }
                    return;
                }
                hoverRequest = true;
                try
                {
                    open(rt);
                }
                finally
                {
                    hoverRequest = false;
                }
                overAnchor = anchor == rt;
            });
            return inline;
        }

        /// <summary>
        /// Opens (or pins, or closes) the popover of <paramref name="button"/>. rows: [id, effect]; the current and the marked
        /// row by id; <paramref name="markText"/> is written after the marked row's name.
        /// </summary>
        public void Toggle(RectTransform button, string intro, string[][] rows, string currentId = null, string markedId = null,
            Func<string, string> levelName = null, string markText = null)
        {
            if (panel != null && anchor == button)
            {
                if (hoverRequest)
                {
                    return;
                }
                if (!Pinned)
                {
                    Pin();
                    return;
                }
                Close();
                return;
            }
            Close();
            anchor = button;
            overAnchor = hoverRequest;
            overPanel = false;
            grace.Reset();
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            if (hoverRequest)
            {
                // Following the pointer: no full-screen catcher, which would take the pointer off the "?" at once.
                Pinned = false;
                catcher.raycastTarget = false;
            }
            else
            {
                Pin();
            }
            const float width = PanelWidth;
            panel = UiKit.Rect(space, "Panel");
            UiKit.Panel(panel, UiPalette.Border, true);
            UiPointer hover = panel.gameObject.AddComponent<UiPointer>();
            hover.Hovered = over => overPanel = over;
            RectTransform inner = UiKit.Fill(panel, "Inner", 1f, 1f, 1f, 1f);
            UiKit.Panel(inner, UiPalette.MenuBack, true);
            float y = 10f;
            LocText introText = UiKit.Text(inner, "Intro", intro, UiText.Body(12, UiPalette.Soft), TextAlignmentOptions.TopLeft, true);
            float h = UiText.WrappedHeight(introText, width - 24f);
            UiKit.Place(introText.rectTransform, 12f, y, width - 24f, h);
            y += h + 6f;
            float labelW = 0f;
            foreach (string[] row in rows)
            {
                labelW = Mathf.Max(labelW, UiText.Width(levelName != null ? levelName(row[0]) : row[0], UiText.Body(12, UiPalette.Text, true)));
            }
            labelW = Mathf.Min(labelW + 8f, 170f);
            bool markColumn = markedId != null && markText != null;
            float markW = markColumn ? UiText.Width(markText, UiText.Body(10, UiPalette.Faint)) + 8f : 0f;
            foreach (string[] row in rows)
            {
                bool current = currentId != null && row[0] == currentId;
                string name = levelName != null ? levelName(row[0]) : row[0];
                float effectX = 12f + labelW + markW;
                LocText effect = UiKit.Text(inner, "Effect", row[1], UiText.Body(12, UiPalette.Dim), TextAlignmentOptions.TopLeft, true);
                float eh = Mathf.Max(18f, UiText.WrappedHeight(effect, width - effectX - 12f));
                if (current)
                {
                    RectTransform band = UiKit.Rect(inner, "Current");
                    UiKit.Place(band, 6f, y - 1f, width - 14f, eh + 2f);
                    UiKit.Panel(band, UiPalette.Selected);
                    effect.transform.SetAsLastSibling();
                    effect.color = UiPalette.Text;
                }
                UiKit.Place(effect.rectTransform, effectX, y + 1f, width - effectX - 12f, eh);
                LocText label = UiKit.Text(inner, "Level", name, UiText.Body(12, UiPalette.Text, current));
                UiKit.Place(label.rectTransform, 12f, y, labelW, 18f);
                if (markColumn && row[0] == markedId)
                {
                    LocText mark = UiKit.Text(inner, "Mark", markText, UiText.Body(10, UiPalette.Faint));
                    UiKit.Place(mark.rectTransform, 12f + labelW, y, markW, 18f);
                }
                y += eh + 3f;
            }
            float height = y + 8f;
            Rect r = UiStage.RectOf(space, button);
            float spaceW = space.rect.width;
            float spaceH = space.rect.height;
            float x = Mathf.Clamp(r.center.x - width / 2f, 6f, spaceW - width - 6f);
            float py = r.yMax + 6f;
            if (py + height > spaceH - 6f)
            {
                py = Mathf.Max(6f, r.yMin - height - 6f);
            }
            UiKit.Place(panel, x, py, width, height);
        }

        private void Pin()
        {
            Pinned = true;
            catcher.raycastTarget = true;
        }

        public void Close()
        {
            if (panel != null)
            {
                UiKit.Destroy(panel);
                panel = null;
            }
            anchor = null;
            Pinned = false;
            overAnchor = false;
            overPanel = false;
            gameObject.SetActive(false);
        }

        private void Update()
        {
            if (panel != null && grace.ShouldClose(Pinned, overAnchor || overPanel))
            {
                Close();
            }
        }
    }
}
