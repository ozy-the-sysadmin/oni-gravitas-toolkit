using System.Collections.Generic;
using GravitasToolkit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>One choice on a wheel.</summary>
    internal sealed class WheelItem
    {
        public Sprite Icon;
        /// <summary>The hub's big line when the slot is aimed.</summary>
        public string Name;
        /// <summary>The name under the slot (default: <see cref="Name"/>).</summary>
        public string Label;
        public string Sub;
        public bool Locked;
        /// <summary>Marked with a star (All rings).</summary>
        public bool Favourite;
        /// <summary>A favourite removed while the wheel is open: drawn faint, kept in place.</summary>
        public bool Dimmed;
        /// <summary>The "All" slot: a grid drawn in place of an icon.</summary>
        public bool IsAll;
        /// <summary>A new thing to see there (Screens).</summary>
        public bool News;
        /// <summary>A button glyph drawn under the name (Dig carries X), or NumActions.</summary>
        public global::Action Key = global::Action.NumActions;
        /// <summary>A fixed angle in degrees (0 up, clockwise), or NaN for an even spread.</summary>
        public float Angle = float.NaN;
        /// <summary>What the slot stands for (an overlay mode, a tool's name): favourites are kept by it.</summary>
        public object Id;
        public System.Action Choose;
    }

    /// <summary>The five lines in the wheel's middle.</summary>
    internal struct WheelHub
    {
        public Sprite Icon;
        public string Crumb;
        public string Big;
        public string Sub;
        public string Tap;
        /// <summary>Glyphs drawn after the sub line (L1 R1 for a value, Y for favourites) and after the last line.</summary>
        public global::Action[] SubKeys;
        public global::Action[] TapKeys;

    }

    /// <summary>
    /// Draws a wheel: a dark disc over a light veil, slots on a ring with their names under them, a magenta wedge behind
    /// the aimed slot, and a hub of five lines in the middle. It shows and hit-tests; the wheel modes
    /// (<see cref="DeckWheels"/>) decide. Drawn at 1280 × 800 stage size whatever the game's interface scale, like the
    /// compact interface.
    /// </summary>
    internal sealed class DeckWheelView
    {
        public const float VeilAlpha = 0.32f;
        private const float SlotSize = 44f;
        private const float WedgeInner = 95f;
        private const float RimMargin = 8f;
        private const float CentreRing = 176f;
        private const float HubWidth = 260f;
        /// <summary>The stick must lean this far before it picks a slot; nearer the centre the pick stays.</summary>
        private const float PickThreshold = 0.35f;
        /// <summary>A touch nearer the centre than this does the centre.</summary>
        public const float CentreTouch = CentreRing / 2f;

        private static readonly Color DiscColour = new Color32(22, 24, 32, 255);
        private static readonly Color WedgeFill = new Color(133f / 255f, 69f / 255f, 100f / 255f, 0.30f);
        private static readonly Color HubGrey = UiPalette.Hex(0xaab0c2);

        private readonly GameObject root;
        private readonly RectTransform wheel;
        private readonly Image shadow;
        private readonly Image disc;
        private readonly Image rim;
        private readonly Image wedge;
        private readonly Image wedgeArc;
        private readonly Image centreRing;
        private readonly RectTransform slotLayer;
        private readonly Image hubIcon;
        private readonly LocText crumb, big, sub, tap;
        private readonly RectTransform lineKeys;
        private readonly WheelAnim anim;
        private readonly List<Slot> slots = new List<Slot>();
        private List<WheelItem> items;
        private float radius;
        private float discRadius;
        private bool small;
        private bool centreShown;

        /// <summary>A touch or click on the wheel's layer, in wheel units from the centre (y up).</summary>
        public System.Action<Vector2> Touched;

        public int Hot { get; private set; } = -1;

        public WheelItem HotItem => items != null && Hot >= 0 && Hot < items.Count ? items[Hot] : null;

        public IReadOnlyList<WheelItem> Items => items;

        public float DiscRadius => discRadius;

        /// <summary>Slot <paramref name="index"/>'s angle in degrees (0 up, clockwise).</summary>
        public float AngleOf(int index) => slots[index].Angle;

        private sealed class Slot
        {
            public RectTransform Box;
            public Image Icon;
            public RectTransform AllGrid;
            public Image HotRing;
            public RectTransform Pill;
            public LocText Label;
            public RectTransform Star;
            public RectTransform News;
            public Hud.GlyphBadge Key;
            public global::Action KeyAction = global::Action.NumActions;
            public float Angle;
            public float Radius;
            public float Start, Span;
        }

        public DeckWheelView(string id)
        {
            Transform canvas = GameScreenManager.Instance.ssOverlayCanvas.transform;
            root = new GameObject("GravitasToolkitDeckWheel" + id, typeof(RectTransform));
            root.SetActive(false);
            RectTransform layer = (RectTransform)root.transform;
            layer.SetParent(canvas, false);
            layer.SetAsLastSibling();
            root.layer = canvas.gameObject.layer;
            Hud.DeckHud.FitLayer(layer);

            Image veil = UiKit.Image(UiKit.Fill(layer, "Veil"), UiPalette.WithAlpha(Color.black, VeilAlpha), null, true);
            veil.gameObject.AddComponent<WheelTouch>().View = this;
            wheel = UiKit.Rect(layer, "Wheel");
            Centred(wheel, Vector2.zero, Vector2.zero);
            shadow = UiKit.Image(UiKit.Rect(wheel, "Shadow"), new Color(0f, 0f, 0f, 0.45f), UiGlyphs.Make("DeckWheelShadow", p => p.Disc(8f, 8f, 7.9f), 128));
            disc = UiKit.Image(UiKit.Rect(wheel, "Disc"), DiscColour, UiGlyphs.Make("DeckWheelDisc", p => p.Disc(8f, 8f, 7.96f), 512));
            rim = UiKit.Image(UiKit.Rect(wheel, "Rim"), new Color(1f, 1f, 1f, 0.10f));
            wedge = UiKit.Image(UiKit.Rect(wheel, "Wedge"), WedgeFill);
            wedgeArc = UiKit.Image(UiKit.Rect(wheel, "WedgeArc"), DeckLookMagenta);
            foreach (Image fill in new[] { wedge, wedgeArc })
            {
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Radial360;
                fill.fillOrigin = (int)Image.Origin360.Top;
                fill.fillClockwise = true;
            }
            centreRing = UiKit.Image(UiKit.Rect(wheel, "CentreRing"), Hud.DeckLook.Hold,
                UiGlyphs.Make("DeckWheelCentreRing", p => p.Ring(8f, 8f, 8f * 87f / 88f, 8f * 2f / 88f), 352));
            Centred(centreRing.rectTransform, Vector2.zero, new Vector2(CentreRing, CentreRing));
            slotLayer = UiKit.Rect(wheel, "Slots");
            Centred(slotLayer, Vector2.zero, Vector2.zero);

            RectTransform hub = UiKit.Rect(wheel, "Hub");
            Centred(hub, Vector2.zero, Vector2.zero);
            hubIcon = UiKit.Image(UiKit.Rect(hub, "Icon"), Color.white);
            hubIcon.preserveAspect = true;
            crumb = HubLine(hub, "Crumb", false, 14, HubGrey);
            big = HubLine(hub, "Big", true, 20, Color.white);
            sub = HubLine(hub, "Sub", false, 14, HubGrey);
            tap = HubLine(hub, "Tap", false, 14, Hud.DeckLook.Grey4);
            lineKeys = UiKit.Rect(hub, "Keys");
            Centred(lineKeys, Vector2.zero, Vector2.zero);
            anim = root.AddComponent<WheelAnim>();
        }

        private static readonly Color DeckLookMagenta = Hud.DeckLook.Magenta;

        private static void Centred(RectTransform rt, Vector2 position, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }

        private static LocText HubLine(RectTransform hub, string id, bool head, int size, Color colour)
        {
            RectTransform rt = UiKit.Rect(hub, id);
            Centred(rt, Vector2.zero, new Vector2(HubWidth, 26f));
            LocText label = Hud.DeckLook.Text(rt, string.Empty, head, size, colour, true, TextAlignmentOptions.Center);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return label;
        }

        /// <summary>Shows <paramref name="choices"/> on a ring of radius <paramref name="ringRadius"/> (0: by count); <paramref name="hot"/> -1: nothing aimed.</summary>
        public void Show(List<WheelItem> choices, float ringRadius, int hot)
        {
            items = choices;
            int n = items.Count;
            small = n <= 3;
            radius = ringRadius > 0f ? ringRadius : Mathf.Max(140f, Mathf.Round(n * (n > 10 ? 64f : 82f) / (2f * Mathf.PI)));
            discRadius = small ? 130f : radius + 48f;
            float d = discRadius * 2f;
            Centred(shadow.rectTransform, new Vector2(0f, -4f), new Vector2(d + 18f, d + 18f));
            Centred(disc.rectTransform, Vector2.zero, new Vector2(d, d));
            Centred(rim.rectTransform, Vector2.zero, new Vector2(d + 4f, d + 4f));
            float rr = discRadius + 2f;
            rim.sprite = UiGlyphs.Make("DeckWheelRim" + (int)rr, p => p.Ring(8f, 8f, 8f * (rr - 1f) / rr, 8f * 2f / rr), 512);
            float outer = discRadius - 2f;
            wedge.sprite = UiGlyphs.Make("DeckWheelWedge" + (int)discRadius,
                p => p.Ring(8f, 8f, 8f * (outer + WedgeInner) / 2f / discRadius, 8f * (outer - WedgeInner) / discRadius), 512);
            wedgeArc.sprite = UiGlyphs.Make("DeckWheelArc" + (int)discRadius, p => p.Ring(8f, 8f, 8f * (outer - 1.5f) / discRadius, 8f * 3f / discRadius), 512);
            Centred(wedge.rectTransform, Vector2.zero, new Vector2(d, d));
            Centred(wedgeArc.rectTransform, Vector2.zero, new Vector2(d, d));

            while (slots.Count < n)
            {
                slots.Add(NewSlot(slots.Count));
            }
            float iconSize = n > 10 ? 30f : 38f;
            for (int i = 0; i < slots.Count; i++)
            {
                Slot slot = slots[i];
                bool used = i < n;
                slot.Box.gameObject.SetActive(used);
                if (!used)
                {
                    continue;
                }
                WheelItem item = items[i];
                SlotPlace(i, n, out slot.Angle, out slot.Radius);
                slot.Icon.rectTransform.sizeDelta = new Vector2(iconSize, iconSize);
                slot.Icon.sprite = item.Icon;
                slot.Icon.enabled = !item.IsAll && item.Icon != null;
                slot.AllGrid.gameObject.SetActive(item.IsAll);
                slot.News.gameObject.SetActive(item.News);
                SetKey(slot, item.Key);
                UiKit.SetText(slot.Label, item.Label ?? item.Name ?? string.Empty);
            }
            Wedges(n);
            FitLabels(n);
            PlaceHub();
            Hot = -2;
            SetHot(hot);
            root.SetActive(true);
        }

        private Slot NewSlot(int index)
        {
            Slot slot = new Slot();
            slot.Box = UiKit.Rect(slotLayer, "Slot" + index);
            Centred(slot.Box, Vector2.zero, new Vector2(SlotSize, SlotSize));
            slot.HotRing = UiKit.Image(UiKit.Fill(slot.Box, "HotRing"), Hud.DeckLook.Hold,
                UiGlyphs.Make("DeckWheelSlotRing", p => p.Ring(8f, 8f, 8f * 21f / 22f, 8f * 2f / 22f), 128));
            slot.Icon = UiKit.Image(UiKit.Rect(slot.Box, "Icon"), Color.white);
            Centred(slot.Icon.rectTransform, Vector2.zero, new Vector2(38f, 38f));
            slot.Icon.preserveAspect = true;
            slot.AllGrid = UiKit.Rect(slot.Box, "All");
            Centred(slot.AllGrid, Vector2.zero, new Vector2(26f, 26f));
            float cell = (26f - 6f) / 3f;
            for (int y = 0; y < 3; y++)
            {
                for (int x = 0; x < 3; x++)
                {
                    UiKit.Image(Hud.DeckLook.Box(slot.AllGrid, "Sq", x * (cell + 3f), y * (cell + 3f), cell, cell), Hud.DeckLook.Soft);
                }
            }
            slot.Pill = Hud.DeckLook.Box(slot.Box, "Pill", 0f, 46f, SlotSize, 16f);
            Hud.DeckLook.Plate(slot.Pill, new Color(22f / 255f, 24f / 255f, 32f / 255f, 0.85f));
            RectTransform label = Hud.DeckLook.Box(slot.Box, "Label", -58f, 46f, SlotSize + 116f, 16f);
            slot.Label = Hud.DeckLook.Text(label, string.Empty, false, 12, Hud.DeckLook.Soft, true, TextAlignmentOptions.Top);
            slot.Label.lineSpacing = -8f;
            slot.Star = Hud.DeckLook.Box(slot.Box, "Star", SlotSize - 15f + 5f, -7f, 15f, 15f);
            UiKit.Image(Hud.DeckLook.Box(slot.Star, "Shadow", 0f, 1f, 15f, 15f), new Color(0f, 0f, 0f, 0.8f), StarSprite);
            UiKit.Image(UiKit.Fill(slot.Star, "Fill"), UiPalette.Hex(0xf4e6c0), StarSprite);
            slot.News = Hud.DeckLook.Box(slot.Box, "News", SlotSize - 12f + 2f, -2f, 12f, 12f);
            UiKit.Image(Hud.DeckLook.Box(slot.News, "Ring", -2f, -2f, 16f, 16f), UiPalette.Hex(0x2a3150), UiGlyphs.Dot);
            UiKit.Image(UiKit.Fill(slot.News, "Dot"), Color.white, UiGlyphs.Dot);
            return slot;
        }

        private static Sprite StarSprite => UiGlyphs.Make("DeckWheelStar", p =>
        {
            Vector2[] pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI * i / 5f;
                float r = i % 2 == 0 ? 7.8f : 3.2f;
                pts[i] = new Vector2(8f + r * Mathf.Sin(a), 8.6f - r * Mathf.Cos(a));
            }
            for (int i = 0; i < 10; i += 2)
            {
                Vector2 tip = pts[i];
                Vector2 left = pts[(i + 9) % 10];
                Vector2 right = pts[(i + 1) % 10];
                Both(p, tip, right, new Vector2(8f, 8.6f));
                Both(p, tip, left, new Vector2(8f, 8.6f));
            }
        }, 64);

        /// <summary>A triangle painted in both windings (the painter fills one winding only).</summary>
        private static void Both(UiGlyphs.Painter p, Vector2 a, Vector2 b, Vector2 c)
        {
            p.Fill(new[] { a.x, a.y, b.x, b.y, c.x, c.y });
            p.Fill(new[] { a.x, a.y, c.x, c.y, b.x, b.y });
        }

        private void SetKey(Slot slot, global::Action key)
        {
            if (slot.KeyAction == key)
            {
                return;
            }
            if (slot.Key != null)
            {
                Object.Destroy(slot.Key.gameObject);
                slot.Key = null;
            }
            slot.KeyAction = key;
            if (key != global::Action.NumActions)
            {
                slot.Key = Hud.DeckLook.Badge(slot.Box, key, SlotSize / 2f, 62f + 12f, false);
                slot.Key.transform.localScale = new Vector3(0.75f, 0.75f, 1f);
            }
        }

        /// <summary>Slot i's angle (degrees, 0 up, clockwise) and radius.</summary>
        private void SlotPlace(int i, int n, out float angle, out float r)
        {
            WheelItem item = items[i];
            if (small)
            {
                float[] angles = n == 1 ? new[] { 0f } : new[] { 315f, 45f, 180f };
                angle = float.IsNaN(item.Angle) ? angles[Mathf.Min(i, angles.Length - 1)] : item.Angle;
                r = n == 1 ? 80f : i == 2 ? 80f : 96f;
                return;
            }
            angle = float.IsNaN(item.Angle) ? i * 360f / n : item.Angle;
            r = radius;
        }

        private static Vector2 Polar(float angle, float r)
        {
            float a = angle * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(a) * r, Mathf.Cos(a) * r);
        }

        /// <summary>Each slot's wedge reaches half way to its neighbours.</summary>
        private void Wedges(int n)
        {
            for (int i = 0; i < n; i++)
            {
                if (n == 1)
                {
                    slots[i].Start = 0f;
                    slots[i].Span = 360f;
                    continue;
                }
                float a = slots[i].Angle;
                float before = Mathf.Repeat(a - slots[(i + n - 1) % n].Angle, 360f);
                float after = Mathf.Repeat(slots[(i + 1) % n].Angle - a, 360f);
                if (before <= 0f)
                {
                    before = 360f / n;
                }
                if (after <= 0f)
                {
                    after = 360f / n;
                }
                slots[i].Start = a - before / 2f;
                slots[i].Span = (before + after) / 2f;
            }
        }

        /// <summary>Every name stays 8 px inside the rim: a long one wraps at its middle space, a slot still out moves in.</summary>
        private void FitLabels(int n)
        {
            float limit = discRadius - RimMargin;
            for (int i = 0; i < n; i++)
            {
                Slot slot = slots[i];
                string text = slot.Label.text;
                float width = slot.Label.GetPreferredValues(text).x;
                int lines = 1;
                if (!Fits(slot.Angle, slot.Radius, width, lines, slot.Key != null, limit))
                {
                    int space = MiddleSpace(text);
                    if (space > 0)
                    {
                        string wrapped = text.Substring(0, space) + "\n" + text.Substring(space + 1);
                        UiKit.SetText(slot.Label, wrapped);
                        width = Mathf.Max(slot.Label.GetPreferredValues(text.Substring(0, space)).x, slot.Label.GetPreferredValues(text.Substring(space + 1)).x);
                        lines = 2;
                    }
                }
                while (slot.Radius > 64f && !Fits(slot.Angle, slot.Radius, width, lines, slot.Key != null, limit))
                {
                    slot.Radius -= 4f;
                }
                slot.Box.anchoredPosition = Polar(slot.Angle, slot.Radius);
                RectTransform label = (RectTransform)slot.Label.transform.parent;
                label.sizeDelta = new Vector2(label.sizeDelta.x, lines * 14f + 2f);
                slot.Pill.sizeDelta = new Vector2(width + 8f, lines * 14f + 2f);
                slot.Pill.anchoredPosition = new Vector2((SlotSize - width - 8f) / 2f, -46f);
                if (slot.Key != null)
                {
                    RectTransform key = (RectTransform)slot.Key.transform;
                    key.anchoredPosition = new Vector2(key.anchoredPosition.x, -(lines == 2 ? 74f : 62f));
                }
            }
        }

        private static int MiddleSpace(string text)
        {
            int best = -1;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == ' ' && (best < 0 || Mathf.Abs(i - text.Length / 2f) < Mathf.Abs(best - text.Length / 2f)))
                {
                    best = i;
                }
            }
            return best;
        }

        private static bool Fits(float angle, float r, float width, int lines, bool key, float limit)
        {
            // Wheel units, y up: the slot's square, then its name from 24 px under the slot's centre, then the glyph.
            Vector2 c = Polar(angle, r);
            float top = c.y - 24f;
            float bottom = top - lines * 14f - (key ? 20f : 0f);
            float half = width / 2f;
            foreach (Vector2 corner in new[]
            {
                new Vector2(c.x - half, top), new Vector2(c.x + half, top),
                new Vector2(c.x - half, bottom), new Vector2(c.x + half, bottom),
                new Vector2(c.x - 22f, c.y + 22f), new Vector2(c.x + 22f, c.y + 22f),
                new Vector2(c.x - 22f, c.y - 22f), new Vector2(c.x + 22f, c.y - 22f),
            })
            {
                if (corner.magnitude > limit)
                {
                    return false;
                }
            }
            return true;
        }

        private void PlaceHub()
        {
            // Tops from the centre, y down: icon, crumb, big line, sub, tap line.
            if (small)
            {
                Line(crumb.transform.parent, -124f, 20f);
                Line(hubIcon.transform, -28f, 34f);
                Line(big.transform.parent, 8f, 24f);
                Line(sub.transform.parent, 32f, 26f);
                Line(tap.transform.parent, 56f, 26f);
            }
            else
            {
                Line(hubIcon.transform, -84f, 34f);
                Line(crumb.transform.parent, -48f, 20f);
                Line(big.transform.parent, -26f, 24f);
                Line(sub.transform.parent, 0f, 26f);
                Line(tap.transform.parent, 28f, 26f);
            }
            hubIcon.rectTransform.sizeDelta = new Vector2(34f, 34f);
        }

        private static void Line(Transform t, float top, float height)
        {
            RectTransform rt = (RectTransform)t;
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, height);
            rt.anchoredPosition = new Vector2(0f, -(top + height / 2f));
        }

        public bool CentreShown
        {
            get => centreShown;
            set
            {
                centreShown = value;
                centreRing.enabled = value && Hot < 0;
            }
        }

        public void SetHub(WheelHub hub)
        {
            bool icon = hub.Icon != null;
            hubIcon.sprite = hub.Icon;
            hubIcon.enabled = icon;
            bool sameCrumb = string.IsNullOrEmpty(hub.Crumb) || hub.Crumb == hub.Big;
            UiKit.SetText(crumb, sameCrumb ? string.Empty : hub.Crumb);
            UiKit.SetText(big, hub.Big ?? string.Empty);
            sub.color = HubGrey;
            for (int i = lineKeys.childCount - 1; i >= 0; i--)
            {
                Object.Destroy(lineKeys.GetChild(i).gameObject);
            }
            LineWithKeys(sub, hub.Sub, hub.SubKeys);
            LineWithKeys(tap, hub.Tap, hub.TapKeys);
        }

        /// <summary>A hub line with glyphs after its text, the whole group centred.</summary>
        private void LineWithKeys(LocText label, string text, global::Action[] keys)
        {
            text = text ?? string.Empty;
            UiKit.SetText(label, text);
            RectTransform line = (RectTransform)label.transform.parent;
            if (keys == null || keys.Length == 0)
            {
                line.anchoredPosition = new Vector2(0f, line.anchoredPosition.y);
                line.sizeDelta = new Vector2(HubWidth, line.sizeDelta.y);
                return;
            }
            float width = text.Length == 0 ? 0f : label.GetPreferredValues(text).x + 6f;
            float left = -(width + keys.Length * 22f) / 2f;
            line.anchoredPosition = new Vector2(left + width / 2f, line.anchoredPosition.y);
            line.sizeDelta = new Vector2(Mathf.Max(width, 1f) + 40f, line.sizeDelta.y);
            RectTransform group = UiKit.Rect(lineKeys, "Keys");
            Centred(group, new Vector2(left + width, line.anchoredPosition.y + 12f), Vector2.zero);
            for (int i = 0; i < keys.Length; i++)
            {
                Hud.GlyphBadge badge = Hud.DeckLook.Badge(group, keys[i], i * 22f + 11f, 12f, false);
                badge.transform.localScale = new Vector3(0.8f, 0.8f, 1f);
            }
        }

        /// <summary>Redraws the marks (star, faint, locked) after a favourite changed.</summary>
        public void Refresh()
        {
            SetHot(Hot);
        }

        /// <summary>Aims at slot <paramref name="index"/> (-1: nothing, the centre).</summary>
        public void SetHot(int index)
        {
            int n = items != null ? items.Count : 0;
            Hot = index >= 0 && index < n ? index : -1;
            for (int i = 0; i < n; i++)
            {
                Slot slot = slots[i];
                WheelItem item = items[i];
                bool hot = i == Hot;
                slot.HotRing.enabled = hot;
                slot.Pill.gameObject.SetActive(hot);
                slot.Star.gameObject.SetActive(item.Favourite);
                Color tint = item.Locked ? new Color(0.55f, 0.55f, 0.55f, 0.5f)
                    : new Color(1f, 1f, 1f, item.Dimmed ? 0.38f : hot ? 1f : 0.95f);
                slot.Icon.color = tint;
                foreach (Image square in slot.AllGrid.GetComponentsInChildren<Image>())
                {
                    square.color = Hud.DeckLook.Soft * new Color(1f, 1f, 1f, hot ? 1f : 0.9f);
                }
                Vector3 scale = hot ? new Vector3(1.15f, 1.15f, 1f) : Vector3.one;
                slot.Icon.rectTransform.localScale = scale;
                slot.AllGrid.localScale = scale;
            }
            bool aimed = Hot >= 0;
            wedge.enabled = wedgeArc.enabled = aimed;
            if (aimed)
            {
                float fill = Mathf.Clamp01(slots[Hot].Span / 360f);
                Quaternion turn = Quaternion.Euler(0f, 0f, -slots[Hot].Start);
                wedge.fillAmount = wedgeArc.fillAmount = fill;
                wedge.rectTransform.localRotation = wedgeArc.rectTransform.localRotation = turn;
            }
            centreRing.enabled = centreShown && !aimed;
        }

        /// <summary>The slot nearest an angle (degrees, 0 up, clockwise).</summary>
        private int Nearest(float angle)
        {
            int best = -1;
            float bestGap = float.MaxValue;
            int n = items != null ? items.Count : 0;
            for (int i = 0; i < n; i++)
            {
                float gap = Mathf.Abs(Mathf.DeltaAngle(angle, slots[i].Angle));
                if (gap < bestGap)
                {
                    bestGap = gap;
                    best = i;
                }
            }
            return best;
        }

        /// <summary>Aims by an angle (stick, trackpad); rings of more than 8 slots move on only 60 % into the next wedge. True when it changed.</summary>
        public bool Aim(float angle)
        {
            int n = items != null ? items.Count : 0;
            if (n == 0)
            {
                return false;
            }
            int index = Nearest(angle);
            if (index == Hot || index < 0)
            {
                return false;
            }
            if (Hot >= 0 && n > 8)
            {
                float half = slots[Hot].Span / 2f;
                if (Mathf.Abs(Mathf.DeltaAngle(angle, slots[Hot].Angle)) <= 1.2f * half)
                {
                    return false;
                }
            }
            SetHot(index);
            return true;
        }

        /// <summary>Moves the highlight with the stick (screen directions); back near the centre the pick stays. True when it changed.</summary>
        public bool Steer(Vector2 stick)
        {
            if (stick.magnitude < PickThreshold)
            {
                return false;
            }
            return Aim(Mathf.Atan2(stick.x, stick.y) * Mathf.Rad2Deg);
        }

        /// <summary>
        /// A D-pad press: from the centre the slot nearest that direction; then the aimed slot's ring neighbour that lies
        /// further that way on screen (a tie goes clockwise), else the highlight stays. True when it changed.
        /// </summary>
        public bool Step(Vector2 direction)
        {
            int n = items != null ? items.Count : 0;
            if (n == 0)
            {
                return false;
            }
            if (Hot < 0)
            {
                SetHot(Nearest(Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg));
                return true;
            }
            if (n == 1)
            {
                return false;
            }
            Vector2 here = Polar(slots[Hot].Angle, slots[Hot].Radius);
            int clockwise = (Hot + 1) % n;
            int back = (Hot + n - 1) % n;
            float a = Vector2.Dot(Polar(slots[clockwise].Angle, slots[clockwise].Radius) - here, direction);
            float b = Vector2.Dot(Polar(slots[back].Angle, slots[back].Radius) - here, direction);
            int next = a >= b - 1f ? clockwise : back;
            if (Mathf.Max(a, b) <= 1f)
            {
                return false;
            }
            SetHot(next);
            return true;
        }

        /// <summary>What a touch at <paramref name="local"/> (wheel units, y up) hits: a slot's index, -1 the centre, -2 outside the disc.</summary>
        public int HitTest(Vector2 local)
        {
            float d = local.magnitude;
            if (d > discRadius + 4f)
            {
                return -2;
            }
            if (d < CentreTouch)
            {
                return -1;
            }
            return Nearest(Mathf.Atan2(local.x, local.y) * Mathf.Rad2Deg);
        }

        internal void OnTouched(Vector2 screen)
        {
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(wheel, screen, null, out Vector2 local))
            {
                Touched?.Invoke(local);
            }
        }

        /// <summary>The slot shakes (a refused favourite).</summary>
        public void Shake(int index)
        {
            if (index >= 0 && index < slots.Count)
            {
                anim.Shake(slots[index].Box);
            }
        }

        /// <summary>The sub line in red for a second.</summary>
        public void WarnSub()
        {
            sub.color = Hud.DeckLook.Red;
            anim.Restore(sub, HubGrey, 1f);
        }

        public void Destroy()
        {
            if (root != null)
            {
                Object.Destroy(root);
            }
        }

        /// <summary>A touch or click on the veil or the disc.</summary>
        private sealed class WheelTouch : MonoBehaviour, IPointerClickHandler
        {
            public DeckWheelView View;

            public void OnPointerClick(PointerEventData data)
            {
                View?.OnTouched(data.position);
            }
        }

        /// <summary>The shake of a refused slot and timed colour returns.</summary>
        private sealed class WheelAnim : MonoBehaviour
        {
            private RectTransform shaking;
            private Vector2 shakeHome;
            private float shakeAt = -1f;
            private LocText warned;
            private Color warnBack;
            private float warnUntil = -1f;

            public void Shake(RectTransform target)
            {
                if (shaking != null)
                {
                    shaking.anchoredPosition = shakeHome;
                }
                shaking = target;
                shakeHome = target.anchoredPosition;
                shakeAt = Time.unscaledTime;
            }

            public void Restore(LocText label, Color colour, float seconds)
            {
                warned = label;
                warnBack = colour;
                warnUntil = Time.unscaledTime + seconds;
            }

            private void Update()
            {
                float now = Time.unscaledTime;
                if (shaking != null)
                {
                    float t = (now - shakeAt) / 0.2f;
                    if (t >= 1f)
                    {
                        shaking.anchoredPosition = shakeHome;
                        shaking = null;
                    }
                    else
                    {
                        shaking.anchoredPosition = shakeHome + new Vector2(4f * Mathf.Sin(t * Mathf.PI * 4f), 0f);
                    }
                }
                if (warned != null && now >= warnUntil)
                {
                    warned.color = warnBack;
                    warned = null;
                }
            }
        }
    }
}
