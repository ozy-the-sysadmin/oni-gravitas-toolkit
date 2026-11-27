using System;
using System.Collections;
using System.Collections.Generic;
using GravitasToolkit.Core;
using GravitasToolkit.Core.Ui;
using GravitasToolkit.Features.Blueprints.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features.NewColony.Ui
{
    /// <summary>
    /// The window's reference space: a 1260 × 700 rect centred on the screen and scaled to fit it. Every
    /// layer (window, modal, menus, popovers) has one, so they all share one coordinate system
    /// (x right, y down from the stage's top-left).
    /// </summary>
    internal static class NcStage
    {
        public const float Width = 1260f;
        public const float Height = 700f;

        public static RectTransform Create(Transform layer, string name)
        {
            RectTransform rt = UiKit.Rect(layer, name);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(Width, Height);
            rt.anchoredPosition = Vector2.zero;
            Fit(rt);
            return rt;
        }

        public static void Fit(RectTransform stage)
        {
            RectTransform layer = stage.parent as RectTransform;
            if (layer == null)
            {
                return;
            }
            Rect r = layer.rect;
            float scale = Mathf.Min(r.width / Width, r.height / Height);
            scale = Mathf.Clamp(scale, 0.4f, 3f);
            stage.localScale = new Vector3(scale, scale, 1f);
        }

        /// <summary>Screen point to stage coordinates (x right, y down from the top-left).</summary>
        public static Vector2 FromScreen(RectTransform stage, Vector2 screen, Camera cam)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(stage, screen, cam, out Vector2 local);
            return new Vector2(local.x - stage.rect.xMin, stage.rect.yMax - local.y);
        }

        /// <summary>A RectTransform's rect in stage coordinates.</summary>
        public static Rect RectOf(RectTransform stage, RectTransform rt)
        {
            Vector3[] corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            Vector3 a = stage.InverseTransformPoint(corners[1]);
            Vector3 b = stage.InverseTransformPoint(corners[3]);
            float left = a.x - stage.rect.xMin;
            float top = stage.rect.yMax - a.y;
            float right = b.x - stage.rect.xMin;
            float bottom = stage.rect.yMax - b.y;
            return Rect.MinMaxRect(left, top, right, bottom);
        }
    }

    internal sealed class NcMenuItem
    {
        public string Label;
        public Sprite Icon;
        public bool? Radio;
        public bool Danger;
        public bool Disabled;
        public string Tooltip;
        public System.Action OnClick;

        /// <summary>For an action whose result cannot be seen (copy): runs; on true the item shows "✓ Copied" briefly.</summary>
        public System.Func<bool> Confirm;
        public bool Header;

        public static NcMenuItem Of(string label, System.Action onClick, Sprite icon = null, bool danger = false)
        {
            return new NcMenuItem { Label = label, OnClick = onClick, Icon = icon, Danger = danger };
        }

        public static NcMenuItem Title(string label) => new NcMenuItem { Label = label, Header = true };
    }

    /// <summary>Context menus at the cursor (or dropping from a button), closed by a click anywhere else or Esc.</summary>
    internal sealed class NcMenu : MonoBehaviour
    {
        private const float ItemH = 24f;
        private RectTransform stage;
        private RectTransform panel;
        private System.Action closed;
        private int serial;

        public bool IsOpen => panel != null;

        /// <summary>Items of the open menu, for tests.</summary>
        public readonly List<NcMenuItem> Items = new List<NcMenuItem>();

        public static NcMenu Create(RectTransform layer)
        {
            RectTransform rt = UiKit.Fill(layer, "MenuLayer");
            NcMenu menu = rt.gameObject.AddComponent<NcMenu>();
            Image catcher = UiKit.Image(rt, Color.clear, null, true);
            UiPointer pointer = rt.gameObject.AddComponent<UiPointer>();
            pointer.Down = e => menu.Close();
            menu.stage = NcStage.Create(rt, "Stage");
            rt.gameObject.SetActive(false);
            return menu;
        }

        public void Refit() => NcStage.Fit(stage);

        public void ShowAt(Vector2 stagePoint, List<NcMenuItem> items, System.Action onClosed = null)
        {
            Close();
            Build(items, onClosed);
            Vector2 size = panel.sizeDelta;
            float x = stagePoint.x;
            float y = stagePoint.y;
            if (x + size.x > NcStage.Width - 4f)
            {
                x -= size.x;
            }
            if (y + size.y > NcStage.Height - 4f)
            {
                y -= size.y;
            }
            UiKit.Place(panel, Mathf.Max(4f, x), Mathf.Max(4f, y), size.x, size.y);
        }

        /// <summary>Drops from a button, right-aligned to it.</summary>
        public void ShowBelow(RectTransform anchor, List<NcMenuItem> items, bool alignLeft = false, System.Action onClosed = null)
        {
            Close();
            Build(items, onClosed);
            Rect r = NcStage.RectOf(stage, anchor);
            Vector2 size = panel.sizeDelta;
            float x = alignLeft ? r.xMin : r.xMax - size.x;
            float y = r.yMax + 3f;
            if (y + size.y > NcStage.Height - 4f)
            {
                y = r.yMin - size.y - 3f;
            }
            UiKit.Place(panel, Mathf.Clamp(x, 4f, NcStage.Width - 4f - size.x), y, size.x, size.y);
        }

        public Vector2 StagePoint(Vector2 screen, Camera cam) => NcStage.FromScreen(stage, screen, cam);

        private void Build(List<NcMenuItem> items, System.Action onClosed)
        {
            serial++;
            closed = onClosed;
            Items.Clear();
            Items.AddRange(items);
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            panel = UiKit.Rect(stage, "Menu");
            UiKit.Image(panel, UiPalette.Border, UiGlyphs.Rounded, true);
            RectTransform inner = UiKit.Fill(panel, "Inner", 1f, 1f, 1f, 1f);
            UiKit.Image(inner, UiPalette.MenuBack, UiGlyphs.Rounded, true);
            bool icons = false;
            float maxW = 0f;
            foreach (NcMenuItem item in items)
            {
                icons |= item.Icon != null || item.Radio.HasValue;
                if (item.Label != null)
                {
                    maxW = Mathf.Max(maxW, UiText.Width(item.Label, UiText.Body(12, UiPalette.Text)));
                }
            }
            float textX = icons ? 28f : 12f;
            float width = Mathf.Max(150f, textX + maxW + 16f);
            float y = 3f;
            foreach (NcMenuItem item in items)
            {
                if (item.Label == null)
                {
                    UiKit.Rule(inner, "Separator", 6f, y + 3f, width - 14f, 1f, UiPalette.Separator);
                    y += 7f;
                    continue;
                }
                if (item.Header)
                {
                    NcUi.Label(inner, item.Label.ToUpperInvariant(), 10f, y, width - 20f, 20f, 10, UiPalette.Caption, true);
                    y += 20f;
                    continue;
                }
                RectTransform row = UiKit.Rect(inner, "Item");
                UiKit.Place(row, 3f, y, width - 8f, ItemH);
                UiButton button = row.gameObject.AddComponent<UiButton>();
                button.Background = UiKit.Image(row, Color.clear, UiGlyphs.Rounded, true);
                button.Kind = UiButtonKind.Flat;
                NcMenuItem captured = item;
                button.OnClick = () => Choose(captured, row);
                if (item.Icon != null)
                {
                    UiKit.Icon(row, "Icon", item.Icon, UiPalette.Soft, 7f, (ItemH - 13f) / 2f, 13f);
                }
                else if (item.Radio.HasValue)
                {
                    RectTransform dot = UiKit.Rect(row, "Radio");
                    UiKit.Place(dot, 8f, (ItemH - 11f) / 2f, 11f, 11f);
                    UiKit.Image(dot, UiPalette.Dim, UiGlyphs.Ring);
                    if (item.Radio.Value)
                    {
                        RectTransform fill = UiKit.Rect(dot, "On");
                        UiKit.Place(fill, 3f, 3f, 5f, 5f);
                        UiKit.Image(fill, UiPalette.Fill, UiGlyphs.Dot);
                    }
                }
                LocText label = NcUi.Text(row, "Label", item.Label, UiText.Body(12, item.Danger ? UiPalette.DangerText : UiPalette.Text));
                UiKit.Place(label.rectTransform, textX - 3f, 0f, maxW + 4f, ItemH);
                button.Disabled = item.Disabled;
                UiKit.Tip(row.gameObject, item.Tooltip);
                button.Refresh();
                y += ItemH;
            }
            panel.sizeDelta = new Vector2(width, y + 5f);
        }

        /// <summary>Runs the item with this label (tests).</summary>
        public bool Choose(string label)
        {
            NcMenuItem item = Items.Find(i => i.Label == label && !i.Header);
            if (item == null || item.Disabled)
            {
                return false;
            }
            Choose(item, null);
            return true;
        }

        private void Choose(NcMenuItem item, RectTransform row)
        {
            try
            {
                if (item.Confirm != null)
                {
                    if (item.Confirm() && row != null)
                    {
                        Confirmed(row);
                    }
                    else
                    {
                        Close();
                    }
                    return;
                }
                Close();
                item.OnClick?.Invoke();
            }
            catch (Exception e)
            {
                Log.WarnOnce("NewColony.Ui.Menu", e);
            }
        }

        private void Confirmed(RectTransform row)
        {
            if (row.TryGetComponent(out UiButton button))
            {
                button.OnClick = null;
            }
            for (int i = row.childCount - 1; i >= 0; i--)
            {
                Transform child = row.GetChild(i);
                if (child.name == "Icon")
                {
                    child.gameObject.SetActive(false);
                }
                else if (child.name == "Label" && child.TryGetComponent(out LocText text))
                {
                    UiKit.SetText(text, NcText.Copied);
                    text.color = UiPalette.Ok;
                }
            }
            UiKit.Icon(row, "Done", NcGlyphs.Check, UiPalette.Ok, 7f, (ItemH - 13f) / 2f, 13f);
            StartCoroutine(CloseSoon(serial));
        }

        private IEnumerator CloseSoon(int at)
        {
            float until = Time.unscaledTime + 0.8f;
            while (Time.unscaledTime < until)
            {
                yield return null;
            }
            if (at == serial)
            {
                Close();
            }
        }

        public void Close()
        {
            if (panel != null)
            {
                UiKit.Destroy(panel);
                panel = null;
            }
            Items.Clear();
            gameObject.SetActive(false);
            System.Action action = closed;
            closed = null;
            action?.Invoke();
        }
    }

    /// <summary>
    /// The "?" popover: anchored to its button, one at a time, closed by the button again, Esc or a click
    /// elsewhere; never resizes what is under it. One sentence and every level with its real effect.
    /// </summary>
    internal sealed class NcPopover : MonoBehaviour
    {
        private const float HoverGrace = 0.15f;
        private RectTransform stage;
        private RectTransform panel;
        private RectTransform anchor;
        private Image catcher;
        private float leftAt = -1f;

        /// <summary>Set while a "?" opens its popover because the pointer entered it (not a click).</summary>
        internal static bool HoverRequest;

        /// <summary>The open window's popover layer (one New colony window at a time).</summary>
        internal static NcPopover Current;

        public bool IsOpen => panel != null;

        /// <summary>Opened by a click (stays until a click elsewhere, Esc or the "?" again); else it follows the pointer.</summary>
        public bool Pinned { get; private set; }

        public RectTransform Anchor => anchor;

        internal bool OverAnchor;
        internal bool OverPanel;

        public static NcPopover Create(RectTransform layer)
        {
            RectTransform rt = UiKit.Fill(layer, "PopLayer");
            NcPopover pop = rt.gameObject.AddComponent<NcPopover>();
            Current = pop;
            pop.catcher = UiKit.Image(rt, Color.clear, null, true);
            UiPointer pointer = rt.gameObject.AddComponent<UiPointer>();
            pointer.Down = e => pop.Close();
            pop.stage = NcStage.Create(rt, "Stage");
            rt.gameObject.SetActive(false);
            return pop;
        }

        public void Refit() => NcStage.Fit(stage);

        /// <summary>
        /// A "?" popover. Pointing at the "?" opens it (it stays while the pointer is over the "?" or the popover); a click pins
        /// it; a click on the "?" of a pinned one closes it. rows: [label, effect]; current/marked by label id.
        /// </summary>
        public void Toggle(RectTransform button, string intro, string[][] rows, string currentId = null, string markedId = null, Func<string, string> levelName = null)
        {
            if (panel != null && anchor == button)
            {
                if (HoverRequest)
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
            OverAnchor = HoverRequest;
            OverPanel = false;
            leftAt = -1f;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            if (HoverRequest)
            {
                // Following the pointer: no full-screen catcher, which would take the pointer off the "?" at once.
                Pinned = false;
                catcher.raycastTarget = false;
            }
            else
            {
                Pin();
            }
            const float width = 400f;
            panel = UiKit.Rect(stage, "Popover");
            UiKit.Image(panel, UiPalette.Border, UiGlyphs.Rounded, true);
            panel.gameObject.AddComponent<NcPopoverHover>().Panel = true;
            RectTransform inner = UiKit.Fill(panel, "Inner", 1f, 1f, 1f, 1f);
            UiKit.Image(inner, UiPalette.MenuBack, UiGlyphs.Rounded, true);
            float y = 10f;
            NcUi.Wrapped(inner, intro, 12f, y, width - 24f, 12, UiPalette.Soft, out float h);
            y += h + 6f;
            float labelW = 0f;
            foreach (string[] row in rows)
            {
                string name = levelName != null ? levelName(row[0]) : row[0];
                labelW = Mathf.Max(labelW, UiText.Width(name, UiText.Body(12, UiPalette.Text, true)));
            }
            labelW = Mathf.Min(labelW + 8f, 170f);
            bool markColumn = markedId != null;
            float markW = markColumn ? UiText.Width(NcText.SurvivalMark, UiText.Body(10, UiPalette.Faint)) + 8f : 0f;
            foreach (string[] row in rows)
            {
                bool current = currentId != null && row[0] == currentId;
                string name = levelName != null ? levelName(row[0]) : row[0];
                float effectX = 12f + labelW + markW;
                LocText effect = NcUi.Text(inner, "Effect", row[1], UiText.Body(12, UiPalette.Dim), TextAlignmentOptions.TopLeft, true);
                float eh = Mathf.Max(18f, UiText.WrappedHeight(effect, width - effectX - 12f));
                if (current)
                {
                    NcUi.Panel(inner, "Current", 6f, y - 1f, width - 14f, eh + 2f, UiPalette.Selected);
                    effect.transform.SetAsLastSibling();
                    effect.color = UiPalette.Text;
                }
                UiKit.Place(effect.rectTransform, effectX, y + 1f, width - effectX - 12f, eh);
                NcUi.Label(inner, name, 12f, y, labelW, 18f, 12, UiPalette.Text, current);
                if (markColumn && row[0] == markedId)
                {
                    NcUi.Label(inner, NcText.SurvivalMark, 12f + labelW, y, markW, 18f, 10, UiPalette.Faint);
                }
                y += eh + 3f;
            }
            float height = y + 8f;
            Rect r = NcStage.RectOf(stage, button);
            float x = Mathf.Clamp(r.center.x - width / 2f, 6f, NcStage.Width - width - 6f);
            float py = r.yMax + 6f;
            if (py + height > NcStage.Height - 6f)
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
            OverAnchor = false;
            OverPanel = false;
            gameObject.SetActive(false);
        }

        /// <summary>A popover opened by pointing closes shortly after the pointer has left both the "?" and the popover.</summary>
        private void Update()
        {
            if (panel == null || Pinned || OverAnchor || OverPanel)
            {
                leftAt = -1f;
                return;
            }
            if (leftAt < 0f)
            {
                leftAt = Time.unscaledTime;
            }
            else if (Time.unscaledTime - leftAt > HoverGrace)
            {
                Close();
            }
        }
    }

    /// <summary>Tracks the pointer over a "?" (opens its popover on entry) or over the popover itself.</summary>
    internal sealed class NcPopoverHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public bool Panel;
        public System.Action<RectTransform> Open;

        private NcPopover Target => Panel ? GetComponentInParent<NcPopover>() : NcPopover.Current;

        public void OnPointerEnter(PointerEventData e)
        {
            NcPopover pop = Target;
            if (Panel)
            {
                if (pop != null)
                {
                    pop.OverPanel = true;
                }
                return;
            }
            if (pop == null || Open == null)
            {
                return;
            }
            pop.OverAnchor = true;
            NcPopover.HoverRequest = true;
            try
            {
                Open((RectTransform)transform);
            }
            catch (Exception ex)
            {
                Log.WarnOnce("NewColony.Ui.HelpHover", ex);
            }
            finally
            {
                NcPopover.HoverRequest = false;
            }
            pop.OverAnchor = pop.Anchor == (RectTransform)transform;
        }

        public void OnPointerExit(PointerEventData e)
        {
            NcPopover pop = Target;
            if (pop == null)
            {
                return;
            }
            if (Panel)
            {
                pop.OverPanel = false;
            }
            else if (pop.Anchor == (RectTransform)transform)
            {
                pop.OverAnchor = false;
            }
        }
    }

    /// <summary>
    /// A modal sheet over the window: dims everything, a pink title bar with ✕, a body filled by the caller, a footer
    /// with buttons left (reset, destructive) and right (Cancel/Back, then the pink primary). Esc runs the escape
    /// action; a click outside cancels. Content is rebuilt by the caller (<see cref="Clear"/>, fill, <see cref="Finish"/>).
    /// </summary>
    internal sealed class NcModal : MonoBehaviour
    {
        public const float TitleH = 28f;
        public const float FootH = 46f;
        public const float Pad = 14f;
        private RectTransform stage;
        private RectTransform window;
        private LocText title;
        private LocText message;
        private float leftCursor;
        private float rightCursor;
        public System.Action Escape;
        public System.Action Outside;

        public RectTransform Body { get; private set; }

        public RectTransform Footer { get; private set; }

        public float Width { get; private set; }

        public float BodyWidth => Width - 2f * Pad;

        public string TitleText => title != null ? title.text : null;

        /// <summary>Footer buttons by label, for tests.</summary>
        public readonly Dictionary<string, UiButton> Buttons = new Dictionary<string, UiButton>();

        public static NcModal Create(RectTransform layer, string name)
        {
            RectTransform rt = UiKit.Fill(layer, name);
            UiKit.Image(rt, UiPalette.Veil, null, true);
            NcModal modal = rt.gameObject.AddComponent<NcModal>();
            UiPointer pointer = rt.gameObject.AddComponent<UiPointer>();
            pointer.Click = e =>
            {
                if (e.pointerPressRaycast.gameObject == rt.gameObject || e.pointerCurrentRaycast.gameObject == rt.gameObject)
                {
                    modal.Outside?.Invoke();
                }
            };
            modal.stage = NcStage.Create(rt, "Stage");
            modal.window = UiKit.Rect(modal.stage, "Window");
            UiKit.Image(modal.window, UiPalette.Border, UiGlyphs.Rounded, true);
            RectTransform inner = UiKit.Fill(modal.window, "Inner", 1f, 1f, 1f, 1f);
            UiKit.Image(inner, UiPalette.Win, UiGlyphs.Rounded, true);
            RectTransform bar = UiKit.Rect(inner, "Title");
            bar.anchorMin = new Vector2(0f, 1f);
            bar.anchorMax = new Vector2(1f, 1f);
            bar.pivot = new Vector2(0f, 1f);
            bar.offsetMin = new Vector2(0f, -TitleH);
            bar.offsetMax = Vector2.zero;
            UiKit.Image(bar, UiPalette.Pink);
            modal.title = NcUi.Text(bar, "Text", "", UiText.Head(15, UiPalette.Text, true));
            // No ✕ in the title: every sheet has Cancel or Back in its footer (and Esc).
            UiKit.Stretch(modal.title.rectTransform, 12f, 0f, 12f, 0f);
            modal.Body = UiKit.Rect(inner, "Body");
            // The footer's background is a sibling, so clearing the footer's buttons never removes it.
            RectTransform footBack = UiKit.Rect(inner, "FooterBack");
            footBack.anchorMin = new Vector2(0f, 0f);
            footBack.anchorMax = new Vector2(1f, 0f);
            footBack.pivot = new Vector2(0f, 0f);
            footBack.offsetMin = Vector2.zero;
            footBack.offsetMax = new Vector2(0f, FootH);
            UiKit.Image(footBack, UiPalette.Footer);
            RectTransform footRule = UiKit.Rect(footBack, "Rule");
            footRule.anchorMin = new Vector2(0f, 1f);
            footRule.anchorMax = new Vector2(1f, 1f);
            footRule.pivot = new Vector2(0f, 1f);
            footRule.offsetMin = new Vector2(0f, -1f);
            footRule.offsetMax = Vector2.zero;
            UiKit.Image(footRule, UiPalette.Border);
            modal.Footer = UiKit.Rect(inner, "Footer");
            rt.gameObject.SetActive(false);
            return modal;
        }

        public bool IsOpen => gameObject.activeSelf;

        public void Refit() => NcStage.Fit(stage);

        public void Open(string titleText, float width)
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Begin(titleText, width);
        }

        /// <summary>Starts a new content: title, width, empty body and footer.</summary>
        public void Begin(string titleText, float width)
        {
            Width = width;
            UiKit.SetText(title, (titleText ?? "").ToUpperInvariant());
            UiKit.DestroyChildren(Body);
            UiKit.DestroyChildren(Footer);
            Buttons.Clear();
            message = null;
            leftCursor = Pad;
            rightCursor = Pad;
        }

        public void Close()
        {
            UiKit.DestroyChildren(Body);
            UiKit.DestroyChildren(Footer);
            Buttons.Clear();
            Escape = null;
            Outside = null;
            gameObject.SetActive(false);
        }

        /// <summary>Sizes and centres the window around a body of this height.</summary>
        public void Finish(float bodyHeight)
        {
            float height = TitleH + Pad + bodyHeight + 10f + FootH;
            UiKit.Place(window, (NcStage.Width - Width) / 2f, Mathf.Max(8f, (NcStage.Height - height) / 2f), Width, height);
            UiKit.Place(Body, Pad, TitleH + Pad, Width - 2f * Pad - 2f, bodyHeight);
            Footer.anchorMin = new Vector2(0f, 0f);
            Footer.anchorMax = new Vector2(1f, 0f);
            Footer.pivot = new Vector2(0f, 0f);
            Footer.offsetMin = Vector2.zero;
            Footer.offsetMax = new Vector2(0f, FootH);

        }

        public UiButton FooterButton(string label, UiButtonKind kind, System.Action onClick, bool left, string tooltip = null)
        {
            float w = Mathf.Max(72f, UiText.Width(label, UiText.Body(13, UiPalette.Text, true)) + 28f);
            float x = left ? leftCursor : Width - 2f - rightCursor - w;
            UiButton button = UiButton.Create(Footer, label, label, null, x, (FootH - 30f) / 2f, w, 30f, onClick, tooltip, kind, 13);
            if (left)
            {
                leftCursor += w + 8f;
            }
            else
            {
                rightCursor += w + 8f;
            }
            Buttons[label] = button;
            return button;
        }

        /// <summary>One plain line at the left of the footer (reserved space: never moves anything).</summary>
        public void SetMessage(string text)
        {
            if (message == null)
            {
                message = NcUi.Text(Footer, "Message", "", UiText.Body(12, UiPalette.Soft));
                UiKit.Place(message.rectTransform, leftCursor, 0f, Mathf.Max(40f, Width - leftCursor - rightCursor - 8f), FootH);
            }
            UiKit.SetText(message, text ?? string.Empty);
            UiKit.Tip(message.gameObject, text);
        }

        public string Message => message != null ? message.text : null;
    }
}
