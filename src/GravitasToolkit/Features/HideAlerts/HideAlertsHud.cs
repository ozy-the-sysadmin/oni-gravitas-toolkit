using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The desktop side of <see cref="HideAlerts"/>: on the game's alert list, the hovered entry shows a crossed eye
    /// (hide always) and a × (dismiss; a message keeps the game's own ×), and a faint "N hidden" line under the list
    /// opens a small window listing the hidden kinds, each with Show. Built into the game's own list objects.
    /// </summary>
    internal static class HideAlertsHud
    {
        private const float IconSize = 20f;
        private const float WindowWidth = 300f;
        private const float RowHeight = 30f;
        private const float HeaderHeight = 26f;

        private static RectTransform line;
        private static LocText lineText;
        private static RectTransform window;

        /// <summary>Adds the two buttons to the list entry of this title, once.</summary>
        internal static void Decorate(NotificationScreen screen, string title)
        {
            if (title == null || !screen.entriesByMessage.TryGetValue(title, out NotificationScreen.Entry entry) || entry == null || entry.label == null)
            {
                return;
            }
            HierarchyReferences refs = entry.label.GetComponent<HierarchyReferences>();
            if (refs == null || entry.label.GetComponent<HoverButtons>() != null)
            {
                return;
            }
            Button main = refs.GetReference<Button>("MainButton");
            Button gameDismiss = refs.GetReference<Button>("DismissButton");
            if (main == null)
            {
                return;
            }
            bool ownDismiss = gameDismiss == null || !gameDismiss.gameObject.activeSelf;
            // Just past the list's right edge, on a dark plate: a long title fills the entry to its end. A message keeps the
            // game's ×, whose tooltip opens to its right: the eye goes just before it.
            RectTransform group = UiKit.Rect(ownDismiss ? main.transform : gameDismiss.transform, "GtHideAlerts");
            group.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            float width = IconSize * (ownDismiss ? 2f : 1f) + (ownDismiss ? 2f : 0f) + 4f;
            group.anchorMin = group.anchorMax = new Vector2(ownDismiss ? 1f : 0f, 0.5f);
            group.pivot = new Vector2(ownDismiss ? 0f : 1f, 0.5f);
            group.sizeDelta = new Vector2(width, IconSize + 4f);
            group.anchoredPosition = Vector2.zero;
            UiKit.Image(group, new Color(0.1f, 0.11f, 0.15f, 0.92f), UiGlyphs.Rounded, true);
            IconButton(group, "Hide", HideAlerts.EyeSlash, 2f, HideAlerts.HideTip(UiText.Plain(title)), () => HideAlerts.Hide(title));
            if (ownDismiss)
            {
                IconButton(group, "Dismiss", UiGlyphs.Close, IconSize + 4f, HideAlerts.DismissTip, () => HideAlerts.Dismiss(title));
            }
            group.gameObject.SetActive(false);
            entry.label.AddComponent<HoverButtons>().Group = group.gameObject;
            EnsureLine(screen);
        }

        private static void IconButton(RectTransform parent, string name, Sprite sprite, float x, string tip, System.Action click)
        {
            RectTransform rt = UiKit.Rect(parent, name);
            UiKit.Place(rt, x, 2f, IconSize, IconSize);
            Image back = UiKit.Image(rt, new Color(1f, 1f, 1f, 0f), UiGlyphs.Rounded, true);
            Image icon = UiKit.Image(UiKit.Fill(rt, "Icon", 2f, 2f, 2f, 2f), UiPalette.Soft, sprite);
            icon.preserveAspect = true;
            Button button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = back;
            button.transition = Selectable.Transition.ColorTint;
            button.colors = new ColorBlock
            {
                normalColor = new Color(1f, 1f, 1f, 0f),
                highlightedColor = new Color(1f, 1f, 1f, 0.25f),
                pressedColor = new Color(1f, 1f, 1f, 0.4f),
                selectedColor = new Color(1f, 1f, 1f, 0f),
                disabledColor = new Color(1f, 1f, 1f, 0f),
                colorMultiplier = 1f,
                fadeDuration = 0.05f,
            };
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() =>
            {
                try
                {
                    UiKit.Click();
                    click();
                }
                catch (Exception e)
                {
                    Log.WarnOnce("HideAlerts.Button." + name, e);
                }
            });
            UiKit.Tip(rt.gameObject, tip);
        }

        /// <summary>Shows the buttons while the pointer is over the entry (or the buttons, its children).</summary>
        private sealed class HoverButtons : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            public GameObject Group;

            public void OnPointerEnter(PointerEventData data)
            {
                if (Group != null)
                {
                    Group.SetActive(HideAlerts.On);
                }
            }

            public void OnPointerExit(PointerEventData data)
            {
                if (Group != null)
                {
                    Group.SetActive(false);
                }
            }

            private void OnDisable() => OnPointerExit(null);
        }

        // ---- "N hidden" and its window ----------------------------------------------------------

        private static void EnsureLine(NotificationScreen screen)
        {
            if (line != null)
            {
                return;
            }
            line = UiKit.Rect(screen.transform, "GtHiddenAlerts");
            // As wide as the game's entries: the list's layout does not set its children's widths.
            float width = ((RectTransform)screen.LabelsFolder.transform).rect.width;
            width = width > 50f ? width : 253f;
            line.sizeDelta = new Vector2(width, 22f);
            LayoutElement layout = line.gameObject.AddComponent<LayoutElement>();
            layout.minHeight = layout.preferredHeight = 22f;
            layout.minWidth = layout.preferredWidth = width;
            // The plate of the game's own entries, so the faint text reads over the world.
            UiKit.Image(line, GlobalAssets.Instance != null ? (Color)GlobalAssets.Instance.colorSet.NotificationNormalBG : new Color(0f, 0f, 0f, 0.5f), null, true);
            lineText = UiKit.Text(line, "Text", string.Empty, UiText.Body(13, UiPalette.Caption));
            UiKit.Stretch(lineText.rectTransform, 20f, 0f, 0f, 0f);
            Button button = line.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() =>
            {
                try
                {
                    UiKit.Click();
                    ToggleWindow();
                }
                catch (Exception e)
                {
                    Log.WarnOnce("HideAlerts.Line", e);
                }
            });
            HideAlerts.Changed -= Refresh;
            HideAlerts.Changed += Refresh;
            Refresh();
        }

        /// <summary>Redraws the line (and the window, if open) after the hidden kinds changed.</summary>
        internal static void Refresh()
        {
            if (line == null)
            {
                return;
            }
            int count = HideAlerts.On ? HideAlerts.Hidden.Count : 0;
            line.gameObject.SetActive(count > 0);
            line.SetAsLastSibling();
            UiKit.SetText(lineText, HideAlerts.HiddenCount(count));
            if (window != null)
            {
                if (count == 0)
                {
                    CloseWindow();
                }
                else
                {
                    BuildWindow();
                }
            }
        }

        private static void ToggleWindow()
        {
            if (window != null)
            {
                CloseWindow();
                return;
            }
            BuildWindow();
        }

        private static void CloseWindow()
        {
            if (window != null)
            {
                UnityEngine.Object.Destroy(window.gameObject);
                window = null;
            }
        }

        private static void BuildWindow()
        {
            CloseWindow();
            IReadOnlyList<string> titles = HideAlerts.Hidden;
            float height = HeaderHeight + RowHeight * titles.Count;
            window = UiKit.Rect(line, "Window");
            window.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            window.anchorMin = window.anchorMax = new Vector2(0f, 1f);
            window.pivot = new Vector2(0f, 1f);
            window.sizeDelta = new Vector2(WindowWidth, height);
            // Right of the line and down from it: nothing of the list above is covered.
            window.anchoredPosition = new Vector2(line.rect.width + 8f, 0f);
            UiKit.Image(window, UiPalette.Win, UiGlyphs.Rounded, true);
            RectTransform head = UiKit.Rect(window, "Header");
            UiKit.Place(head, 0f, 0f, WindowWidth, HeaderHeight);
            UiKit.Image(head, UiPalette.Pink);
            LocText title = UiKit.Text(head, "Title", HideAlerts.HiddenTitle.ToUpperInvariant(), UiText.Head(13, Color.white, true));
            UiKit.Stretch(title.rectTransform, 10f, 0f, 30f, 0f);
            UiButton.Create(head, "Close", null, UiGlyphs.Close, WindowWidth - 24f, 4f, 18f, 18f, CloseWindow, null, UiButtonKind.Flat);
            WindowMove.On(head.gameObject, window, "HiddenAlerts");
            for (int i = 0; i < titles.Count; i++)
            {
                string kind = titles[i];
                float y = HeaderHeight + RowHeight * i;
                if (i > 0)
                {
                    UiKit.Rule(window, "Rule" + i, 0f, y, WindowWidth, 1f, UiPalette.Separator);
                }
                LocText name = UiKit.Text(window, "Name" + i, UiText.Plain(kind), UiText.Body(13, UiPalette.Text));
                UiKit.Place(name.rectTransform, 10f, y, WindowWidth - 90f, RowHeight);
                name.alignment = TextAlignmentOptions.Left;
                name.verticalAlignment = VerticalAlignmentOptions.Middle;
                float w = UiButton.WidthFor(HideAlerts.ShowText, 12, 56f);
                UiButton.Create(window, "Show" + i, HideAlerts.ShowText, null, WindowWidth - w - 8f, y + 4f, w, RowHeight - 8f,
                    () => HideAlerts.Show(kind), null, UiButtonKind.Blue, 12);
            }
        }
    }
}
