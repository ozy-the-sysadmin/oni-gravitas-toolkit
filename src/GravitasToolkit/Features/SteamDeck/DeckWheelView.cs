using System.Collections.Generic;
using GravitasToolkit.Core;
using GravitasToolkit.Core.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>One choice on a wheel.</summary>
    internal sealed class WheelItem
    {
        public Sprite Icon;
        public string Name;
        public string Sub;
        public bool Locked;
        public System.Action Choose;
    }

    /// <summary>
    /// Draws a wheel: a ring of icons around a centre that names the highlighted one, over a dimmed screen. It shows;
    /// the wheel modes (<see cref="DeckWheels"/>) decide. Drawn on the game's overlay canvas, which follows the UI scale.
    /// </summary>
    internal sealed class DeckWheelView
    {
        private const float Size = 460f;
        private const float Radius = 172f;
        private const float Slot = 58f;
        private const float IconSize = 42f;
        private const float HubSize = 236f;
        public const float VeilAlpha = 0.55f;
        /// <summary>The stick must lean this far before it picks a slice; nearer the centre the pick stays.</summary>
        private const float PickThreshold = 0.35f;

        private static readonly Color SliceHot = UiPalette.Hex(0x5a6487);
        private static readonly Color RingColour = UiPalette.WithAlpha(UiPalette.Win, 0.97f);

        private readonly GameObject root;
        private readonly List<Image> slots = new List<Image>();
        private readonly List<Image> icons = new List<Image>();
        private readonly RectTransform pointer;
        private readonly LocText name;
        private readonly LocText sub;
        private readonly LocText extra;
        private List<WheelItem> items;

        public int Hot { get; private set; }

        public WheelItem HotItem => items != null && Hot >= 0 && Hot < items.Count ? items[Hot] : null;

        public DeckWheelView(string id)
        {
            Transform canvas = GameScreenManager.Instance.ssOverlayCanvas.transform;
            root = new GameObject("GravitasToolkitDeckWheel" + id, typeof(RectTransform));
            root.SetActive(false);
            RectTransform layer = (RectTransform)root.transform;
            layer.SetParent(canvas, false);
            layer.SetAsLastSibling();
            UiKit.Stretch(layer);
            root.layer = canvas.gameObject.layer;

            UiKit.Image(UiKit.Fill(layer, "Veil"), UiPalette.WithAlpha(Color.black, VeilAlpha));
            RectTransform wheel = UiKit.Rect(layer, "Wheel");
            wheel.anchorMin = wheel.anchorMax = wheel.pivot = new Vector2(0.5f, 0.5f);
            wheel.sizeDelta = new Vector2(Size, Size);
            wheel.anchoredPosition = Vector2.zero;
            UiKit.Image(UiKit.Fill(wheel, "Ring"), RingColour, UiGlyphs.Make("DeckWheelRing", p => p.Ring(8f, 8f, 5.85f, 3.6f), 256));
            RectTransform hub = UiKit.Rect(wheel, "Hub");
            hub.anchorMin = hub.anchorMax = hub.pivot = new Vector2(0.5f, 0.5f);
            hub.sizeDelta = new Vector2(HubSize, HubSize);
            hub.anchoredPosition = Vector2.zero;
            UiKit.Image(hub, UiPalette.WithAlpha(UiPalette.Win, 0.9f), UiGlyphs.Make("DeckWheelHub", p => p.Disc(8f, 8f, 7.8f), 256));

            pointer = UiKit.Rect(wheel, "Pointer");
            pointer.anchorMin = pointer.anchorMax = new Vector2(0.5f, 0.5f);
            pointer.pivot = new Vector2(0.5f, 0.5f);
            pointer.sizeDelta = new Vector2(Size, Size);
            pointer.anchoredPosition = Vector2.zero;
            RectTransform tip = UiKit.Rect(pointer, "Tip");
            UiKit.Place(tip, Size / 2f - 8f, Size / 2f - 124f, 16f, 12f);
            UiKit.Image(tip, UiPalette.BlueActive, UiGlyphs.Make("DeckWheelTip", p => p.Triangle(8f, 2f, 15f, 14f, 1f, 14f)));

            name = Centre(wheel, "Name", UiText.Head(17, UiPalette.Text), -14f);
            sub = Centre(wheel, "Sub", UiText.Body(13, UiPalette.Dim), 12f);
            extra = Centre(wheel, "Extra", UiText.Body(13, UiPalette.Soft), 34f);
        }

        private static LocText Centre(RectTransform wheel, string id, TextStyleSetting style, float y)
        {
            LocText label = UiKit.Text(wheel, id, string.Empty, style, TextAlignmentOptions.Center);
            RectTransform rt = label.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(200f, 22f);
            rt.anchoredPosition = new Vector2(0f, -y);
            return label;
        }

        public void Show(List<WheelItem> choices, int hot)
        {
            items = choices;
            RectTransform wheel = (RectTransform)root.transform.Find("Wheel");
            while (slots.Count < items.Count)
            {
                RectTransform slot = UiKit.Rect(wheel, "Slot" + slots.Count);
                slot.anchorMin = slot.anchorMax = slot.pivot = new Vector2(0.5f, 0.5f);
                slot.sizeDelta = new Vector2(Slot, Slot);
                slots.Add(UiKit.Panel(slot, SliceHot));
                RectTransform icon = UiKit.Rect(slot, "Icon");
                icon.anchorMin = icon.anchorMax = icon.pivot = new Vector2(0.5f, 0.5f);
                icon.sizeDelta = new Vector2(IconSize, IconSize);
                icon.anchoredPosition = Vector2.zero;
                Image image = UiKit.Image(icon, Color.white);
                image.preserveAspect = true;
                icons.Add(image);
            }
            for (int i = 0; i < slots.Count; i++)
            {
                bool used = i < items.Count;
                slots[i].gameObject.SetActive(used);
                if (!used)
                {
                    continue;
                }
                float a = i * 2f * Mathf.PI / items.Count;
                slots[i].rectTransform.anchoredPosition = new Vector2(Mathf.Sin(a) * Radius, Mathf.Cos(a) * Radius);
                icons[i].sprite = items[i].Icon;
            }
            Hot = -1;
            SetHot(Mathf.Clamp(hot, 0, items.Count - 1));
            root.SetActive(true);
        }

        /// <summary>Moves the highlight with the stick (screen directions); true when it changed.</summary>
        public bool Steer(Vector2 stick)
        {
            if (items == null || items.Count == 0 || stick.magnitude < PickThreshold)
            {
                return false;
            }
            float angle = Mathf.Atan2(stick.x, stick.y);
            if (angle < 0f)
            {
                angle += 2f * Mathf.PI;
            }
            int index = Mathf.RoundToInt(angle / (2f * Mathf.PI) * items.Count) % items.Count;
            if (index == Hot)
            {
                return false;
            }
            SetHot(index);
            return true;
        }

        public void SetHot(int index)
        {
            if (items == null || items.Count == 0)
            {
                Hot = -1;
                UiKit.SetText(name, string.Empty);
                UiKit.SetText(sub, string.Empty);
                return;
            }
            Hot = index;
            for (int i = 0; i < items.Count; i++)
            {
                bool hot = i == index;
                slots[i].color = hot ? SliceHot : Color.clear;
                icons[i].color = items[i].Locked ? new Color(1f, 1f, 1f, 0.3f) : new Color(1f, 1f, 1f, hot ? 1f : 0.82f);
                icons[i].rectTransform.localScale = hot ? new Vector3(1.12f, 1.12f, 1f) : Vector3.one;
            }
            pointer.localRotation = Quaternion.Euler(0f, 0f, -360f * index / items.Count);
            WheelItem item = items[index];
            UiKit.SetText(name, item.Name);
            UiKit.SetText(sub, item.Sub);
        }

        /// <summary>A third line under the name (the tool wheel's priority).</summary>
        public void SetExtra(string text)
        {
            UiKit.SetText(extra, text);
        }

        public void Destroy()
        {
            if (root != null)
            {
                Object.Destroy(root);
            }
        }
    }
}
