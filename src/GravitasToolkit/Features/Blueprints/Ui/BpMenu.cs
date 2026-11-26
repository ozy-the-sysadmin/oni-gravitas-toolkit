using System;
using System.Collections;
using System.Collections.Generic;
using GravitasToolkit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GravitasToolkit.Features.Blueprints.Ui
{
    /// <summary>One entry of a context menu. A null label is a separator.</summary>
    internal sealed class BpMenuItem
    {
        public string Label;
        public Sprite Icon;
        public string Key;
        public bool Danger;
        /// <summary>Null: no check column; true/false: a check mark column (the sort menu).</summary>
        public bool? Checked;
        public bool Submenu;
        public System.Action OnClick;

        /// <summary>In place of <see cref="OnClick"/> for an action whose result cannot be seen (Copy as text): runs,
        /// and on true the item itself briefly shows ✓ <see cref="ConfirmLabel"/> before the menu closes. On false the
        /// menu closes at once (the action reported the refusal in its panel).</summary>
        public System.Func<bool> Confirm;
        public string ConfirmLabel;

        public static readonly BpMenuItem Separator = new BpMenuItem();

        public static BpMenuItem Of(string label, System.Action onClick, Sprite icon = null, string key = null, bool danger = false)
        {
            return new BpMenuItem { Label = label, OnClick = onClick, Icon = icon, Key = key, Danger = danger };
        }
    }

    /// <summary>
    /// Context menus (revisions 9 to 11): at the cursor for right-clicks (flipped to stay on screen), dropping from a
    /// button for the row's ⋯ and the Sort button, with an icon column and key hints. A transparent catcher behind it
    /// closes it on any click outside. One submenu level (Sort in the empty-space menu).
    /// </summary>
    internal sealed class BpMenu : MonoBehaviour
    {
        private const float ItemHeight = 22f;
        private const float SeparatorHeight = 7f;
        private const float Pad = 3f;
        private const float ConfirmSeconds = 0.8f;
        private int openSerial;
        private RectTransform rootRt;
        private RectTransform catcher;
        private readonly List<RectTransform> panels = new List<RectTransform>();
        private System.Action onClosed;

        public bool IsOpen => panels.Count > 0;

        public static BpMenu Create(RectTransform root)
        {
            RectTransform rt = W.Fill(root, "Menu");
            BpMenu menu = rt.gameObject.AddComponent<BpMenu>();
            menu.rootRt = root;
            rt.gameObject.SetActive(false);
            return menu;
        }

        /// <summary>Opens at a root-local point (top-left of the menu at the point, flipped at the edges).</summary>
        public void ShowAt(Vector2 rootPoint, List<BpMenuItem> items, System.Action closed = null)
        {
            Close();
            Open(closed);
            RectTransform panel = BuildPanel(items);
            PlaceAt(panel, rootPoint.x, rootPoint.y, true);
        }

        /// <summary>Drops down from a button, right-aligned to it; above it when there is no room below.</summary>
        public void ShowBelow(RectTransform anchor, List<BpMenuItem> items, System.Action closed = null)
        {
            Close();
            Open(closed);
            RectTransform panel = BuildPanel(items);
            Rect r = RectIn(anchor);
            Vector2 size = panel.sizeDelta;
            float x = r.xMax - size.x;
            float y = r.yMax + 2f;
            if (y + size.y > Height() - 4f)
            {
                y = r.yMin - size.y - 2f;
            }
            PlaceAt(panel, x, y, false);
        }

        public void Close()
        {
            if (panels.Count == 0 && (catcher == null || !gameObject.activeSelf))
            {
                return;
            }
            foreach (RectTransform panel in panels)
            {
                if (panel != null)
                {
                    Destroy(panel.gameObject);
                }
            }
            panels.Clear();
            if (catcher != null)
            {
                Destroy(catcher.gameObject);
                catcher = null;
            }
            gameObject.SetActive(false);
            System.Action closed = onClosed;
            onClosed = null;
            closed?.Invoke();
            KScreenManager.Instance?.RefreshStack();
        }

        private void Open(System.Action closed)
        {
            openSerial++;
            onClosed = closed;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            catcher = W.Fill(transform, "Catcher");
            W.Image(catcher, Color.clear, null, true);
            BpPointer pointer = catcher.gameObject.AddComponent<BpPointer>();
            pointer.Down = e => Close();
            KScreenManager.Instance?.RefreshStack();
        }

        /// <summary>Root-local rect (x right, y down from the top) of any RectTransform.</summary>
        private Rect RectIn(RectTransform rt)
        {
            Vector3[] corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            Vector2 a = W.Local(rootRt, RectTransformUtility.WorldToScreenPoint(null, corners[1]));
            Vector2 b = W.Local(rootRt, RectTransformUtility.WorldToScreenPoint(null, corners[3]));
            float top = -(a.y - rootRt.rect.yMax);
            float bottom = -(b.y - rootRt.rect.yMax);
            float left = a.x - rootRt.rect.xMin;
            float right = b.x - rootRt.rect.xMin;
            return Rect.MinMaxRect(left, top, right, bottom);
        }

        private float Width() => rootRt.rect.width;

        private float Height() => rootRt.rect.height;

        private void PlaceAt(RectTransform panel, float x, float y, bool flip)
        {
            Vector2 size = panel.sizeDelta;
            if (flip)
            {
                if (x + size.x > Width() - 4f)
                {
                    x -= size.x;
                }
                if (y + size.y > Height() - 4f)
                {
                    y -= size.y;
                }
            }
            x = Mathf.Max(4f, Mathf.Min(Width() - 4f - size.x, x));
            y = Mathf.Max(4f, Mathf.Min(Height() - 4f - size.y, y));
            W.Place(panel, x, y, size.x, size.y);
        }

        private RectTransform BuildPanel(List<BpMenuItem> items)
        {
            RectTransform panel = W.Rect(transform, "MenuPanel");
            W.Panel(panel, BpColors.Hex(0x000000), true);
            RectTransform inner = W.Fill(panel, "Inner", 1f, 1f, 1f, 1f);
            W.Panel(inner, BpColors.MenuBack, true);
            bool checks = false;
            foreach (BpMenuItem item in items)
            {
                checks |= item.Checked.HasValue;
            }
            // Measure labels first.
            float maxLabel = 0f;
            float maxKey = 0f;
            List<LocText> labels = new List<LocText>(items.Count);
            List<LocText> keys = new List<LocText>(items.Count);
            foreach (BpMenuItem item in items)
            {
                if (item.Label == null)
                {
                    labels.Add(null);
                    keys.Add(null);
                    continue;
                }
                LocText label = W.Text(inner, "Label", item.Label, BpStyle.Body(12, item.Danger ? BpColors.Hex(0xff9e9b) : BpColors.Text));
                labels.Add(label);
                maxLabel = Mathf.Max(maxLabel, W.TextWidth(label));
                LocText key = null;
                if (!string.IsNullOrEmpty(item.Key) || item.Submenu)
                {
                    key = W.Text(inner, "Key", item.Submenu ? "›" : item.Key, BpStyle.Body(11, BpColors.Faint), TextAlignmentOptions.MidlineRight);
                    maxKey = Mathf.Max(maxKey, W.TextWidth(key));
                }
                keys.Add(key);
            }
            float width = Mathf.Max(140f, 28f + maxLabel + (maxKey > 0f ? 14f + maxKey : 0f) + 12f);
            float y = Pad;
            for (int i = 0; i < items.Count; i++)
            {
                BpMenuItem item = items[i];
                if (item.Label == null)
                {
                    W.Rule(inner, "Separator", 2f, y + 3f, width - 6f, 1f, BpColors.Header);
                    y += SeparatorHeight;
                    continue;
                }
                RectTransform row = W.Rect(inner, "Item");
                W.Place(row, Pad, y, width - 2f * Pad - 2f, ItemHeight);
                BpButton button = row.gameObject.AddComponent<BpButton>();
                button.Background = W.Panel(row, Color.clear, true);
                button.Flat = true;
                BpMenuItem captured = item;
                button.OnClick = () => Choose(captured, row);
                if (item.Icon != null)
                {
                    W.Icon(row, "Icon", item.Icon, BpColors.Hex(0xdfe2ee), 7f, (ItemHeight - 12f) / 2f, 12f);
                }
                else if (checks && item.Checked == true)
                {
                    W.Icon(row, "Check", BpGlyphs.Check, BpColors.PinkActive, 7f, (ItemHeight - 12f) / 2f, 12f);
                }
                LocText label = labels[i];
                label.rectTransform.SetParent(row, false);
                W.Place(label.rectTransform, 25f, 0f, maxLabel + 2f, ItemHeight);
                LocText key = keys[i];
                if (key != null)
                {
                    key.rectTransform.SetParent(row, false);
                    W.Place(key.rectTransform, width - 2f * Pad - 2f - 8f - maxKey, 0f, maxKey, ItemHeight);
                }
                button.Refresh();
                y += ItemHeight;
            }
            float height = y + Pad + 2f;
            panel.sizeDelta = new Vector2(width, height);
            panels.Add(panel);
            return panel;
        }

        private void Choose(BpMenuItem item, RectTransform row)
        {
            try
            {
                if (item.Submenu)
                {
                    // The submenu opens beside its row; OnClick fills it through OpenSubmenu.
                    item.OnClick?.Invoke();
                    return;
                }
                if (item.Confirm != null)
                {
                    if (item.Confirm() && row != null && gameObject.activeSelf)
                    {
                        ShowConfirmed(row, item.ConfirmLabel);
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
                Log.WarnOnce("Blueprints.Ui.MenuChoose", e);
            }
        }

        /// <summary>The chosen row turns into "✓ Copied" for a moment, then the menu closes (unless it closed or was
        /// replaced meanwhile). Same row, same size: nothing else moves.</summary>
        private void ShowConfirmed(RectTransform row, string label)
        {
            if (row.TryGetComponent(out BpButton button))
            {
                button.OnClick = null;
            }
            for (int i = row.childCount - 1; i >= 0; i--)
            {
                Transform child = row.GetChild(i);
                if (child.name == "Icon" || child.name == "Check" || child.name == "Key")
                {
                    child.gameObject.SetActive(false);
                }
                else if (child.name == "Label" && child.TryGetComponent(out LocText text))
                {
                    W.SetText(text, label);
                    text.color = BpColors.Ok;
                }
            }
            W.Icon(row, "Confirmed", BpGlyphs.Check, BpColors.Ok, 7f, (ItemHeight - 12f) / 2f, 12f);
            StartCoroutine(CloseSoon(openSerial));
        }

        private IEnumerator CloseSoon(int serial)
        {
            float until = Time.unscaledTime + ConfirmSeconds;
            while (Time.unscaledTime < until)
            {
                yield return null;
            }
            if (serial == openSerial)
            {
                Close();
            }
        }

        /// <summary>Opens a submenu beside the last row clicked in the top panel (one level).</summary>
        public void OpenSubmenu(RectTransform besideRow, List<BpMenuItem> items)
        {
            while (panels.Count > 1)
            {
                Destroy(panels[panels.Count - 1].gameObject);
                panels.RemoveAt(panels.Count - 1);
            }
            RectTransform panel = BuildPanel(items);
            Rect r = RectIn(besideRow);
            PlaceAt(panel, r.xMax - 2f, r.yMin, true);
        }

        /// <summary>The top panel's rows, for anchoring a submenu.</summary>
        public RectTransform LastRow(int index)
        {
            if (panels.Count == 0)
            {
                return null;
            }
            Transform inner = panels[0].Find("Inner");
            int found = -1;
            for (int i = 0; inner != null && i < inner.childCount; i++)
            {
                if (inner.GetChild(i).name == "Item")
                {
                    found++;
                    if (found == index)
                    {
                        return inner.GetChild(i) as RectTransform;
                    }
                }
            }
            return null;
        }
    }
}
