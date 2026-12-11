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
        /// <summary>A fixed angle in degrees (0 up, clockwise), or NaN: the slots between two fixed ones share the gap evenly.</summary>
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
    /// Draws a wheel: a dark disc over a light veil, slots on a ring with their names under them, a magenta disc behind
    /// the aimed slot, and a hub of five lines in the middle. It shows and hit-tests; the wheel modes
    /// (<see cref="DeckWheels"/>) decide. Drawn at 1280 × 800 stage size whatever the game's interface scale, like the
    /// compact interface.
    /// </summary>
    internal sealed class DeckWheelView
    {
        public const float VeilAlpha = 0.32f;
        private const float SlotSize = 44f;
        private const float IconHalf = 22f;
        private const int LabelSize = 13;
        /// <summary>A name's top, under its slot's centre.</summary>
        private const float LabelTop = 27f;
        private const float LineHeight = 15f;
        /// <summary>The least room between two slots (icon or name).</summary>
        private const float LabelGap = 6f;
        private const float RimMargin = 14f;
        /// <summary>The largest disc the Deck's 800 px high screen takes.</summary>
        private const float MaxDisc = 384f;
        private const float CentreRing = 176f;
        private const float HubWidth = 260f;
        private const float KeyWidth = 22f;
        private const float KeySpace = 6f;
        /// <summary>The stick must lean this far before it picks a slot; nearer the centre the pick stays.</summary>
        private const float PickThreshold = 0.35f;

        private static readonly Color DiscColour = new Color32(22, 24, 32, 255);
        private static readonly Color GreyedTint = new Color(0.5f, 0.5f, 0.5f, 0.55f);
        /// <summary>The aimed slot's disc, a little larger than its icon.</summary>
        private const float HaloSize = 62f;
        private static readonly Color HubGrey = UiPalette.Hex(0xaab0c2);

        private readonly GameObject root;
        private readonly RectTransform wheel;
        private readonly Image shadow;
        private readonly Image disc;
        private readonly Image rim;
        private readonly Image halo;
        private readonly Image centreRing;
        private readonly RectTransform slotLayer;
        private readonly Image hubIcon;
        private readonly LocText crumb, big, sub, tap;
        private readonly RectTransform lineKeys;
        private readonly List<Slot> slots = new List<Slot>();
        private List<WheelItem> items;
        private float radius;
        private float discRadius;
        /// <summary>Where the wheel's centre is asked to be, from the screen's centre; it is kept inside the screen.</summary>
        private Vector2 asked;
        /// <summary>The hub's circle: inside every slot; a touch nearer the centre than this does the centre.</summary>
        private float hubRadius = CentreRing / 2f;
        private bool centreShown;

        /// <summary>A touch or click on the wheel's layer, in wheel units from the centre (y up).</summary>
        public System.Action<Vector2> Touched;

        public int Hot { get; private set; } = -1;

        public WheelItem HotItem => items != null && Hot >= 0 && Hot < items.Count ? items[Hot] : null;

        public IReadOnlyList<WheelItem> Items => items;

        /// <summary>Slot <paramref name="index"/>'s angle in degrees (0 up, clockwise).</summary>
        public float AngleOf(int index) => slots[index].Angle;

        private sealed class Slot
        {
            public RectTransform Box;
            public Image Icon;
            public RectTransform AllGrid;
            public RectTransform Pill;
            public LocText Label;
            public string Text;
            public int Lines;
            public float Width;
            public RectTransform Star;
            public RectTransform News;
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
            centreRing = UiKit.Image(UiKit.Rect(wheel, "CentreRing"), UiPalette.WithAlpha(Hud.DeckLook.Hold, 0.55f),
                UiGlyphs.Make("DeckWheelCentreRing", p => p.Ring(8f, 8f, 8f * 87f / 88f, 8f * 1.5f / 88f), 352));
            Centred(centreRing.rectTransform, Vector2.zero, new Vector2(CentreRing, CentreRing));
            slotLayer = UiKit.Rect(wheel, "Slots");
            Centred(slotLayer, Vector2.zero, Vector2.zero);
            halo = UiKit.Image(UiKit.Rect(slotLayer, "Halo"), UiPalette.WithAlpha(Hud.DeckLook.Magenta, 0.9f), UiGlyphs.Dot);
            Centred(halo.rectTransform, Vector2.zero, new Vector2(HaloSize, HaloSize));

            RectTransform hub = UiKit.Rect(wheel, "Hub");
            Centred(hub, Vector2.zero, Vector2.zero);
            hubIcon = UiKit.Image(UiKit.Rect(hub, "Icon"), Color.white);
            Centred(hubIcon.rectTransform, Vector2.zero, Vector2.zero);
            hubIcon.preserveAspect = true;
            crumb = HubLine(hub, "Crumb", false, 13, Hud.DeckLook.Grey4);
            big = HubLine(hub, "Big", true, 20, Color.white);
            sub = HubLine(hub, "Sub", false, 14, HubGrey);
            tap = HubLine(hub, "Tap", false, 13, Hud.DeckLook.Grey4);
            lineKeys = UiKit.Rect(hub, "Keys");
            Centred(lineKeys, Vector2.zero, Vector2.zero);
        }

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
            LocText label = Hud.DeckLook.Text(rt, string.Empty, head, size, colour, head, TextAlignmentOptions.Center);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = true;
            label.fontSizeMax = size;
            label.fontSizeMin = size - 4;
            label.overflowMode = TextOverflowModes.Ellipsis;
            return label;
        }

        /// <summary>Shows <paramref name="choices"/> on a ring of radius <paramref name="ringRadius"/> (0: by count); <paramref name="hot"/> -1: nothing aimed.</summary>
        public void Show(List<WheelItem> choices, float ringRadius, int hot)
        {
            items = choices;
            int n = items.Count;
            // Names are measured live: an inactive text has no size.
            root.SetActive(true);
            radius = ringRadius > 0f ? ringRadius : Mathf.Max(140f, Mathf.Round(n * (n > 10 ? 64f : 82f) / (2f * Mathf.PI)));

            while (slots.Count < n)
            {
                slots.Add(NewSlot(slots.Count));
            }
            float iconSize = n > 10 ? 32f : 38f;
            float[] angles = Angles();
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
                slot.Angle = angles[i];
                slot.Radius = radius;
                slot.Icon.rectTransform.sizeDelta = new Vector2(iconSize, iconSize);
                slot.Icon.sprite = item.Icon;
                slot.Icon.enabled = !item.IsAll && item.Icon != null;
                slot.AllGrid.gameObject.SetActive(item.IsAll);
                slot.News.gameObject.SetActive(item.News);
                slot.Text = item.Label ?? item.Name ?? string.Empty;
                slot.Lines = 1;
                UiKit.SetText(slot.Label, slot.Text);
                slot.Width = slot.Text.Length == 0 ? 0f : slot.Label.GetPreferredValues(slot.Text).x;
            }
            Spread(n);
            discRadius = Mathf.Max(radius + 48f, Extent(n) + RimMargin);
            for (int i = 0; i < n; i++)
            {
                PlaceSlot(slots[i]);
            }
            hubRadius = Mathf.Clamp(Inner(n) - 10f, 70f, radius - 30f);

            float d = discRadius * 2f;
            Centred(shadow.rectTransform, new Vector2(0f, -4f), new Vector2(d + 18f, d + 18f));
            Centred(disc.rectTransform, Vector2.zero, new Vector2(d, d));
            Centred(rim.rectTransform, Vector2.zero, new Vector2(d + 4f, d + 4f));
            float rr = discRadius + 2f;
            rim.sprite = UiGlyphs.Make("DeckWheelRim" + (int)rr, p => p.Ring(8f, 8f, 8f * (rr - 1f) / rr, 8f * 2f / rr), 512);
            Centred(centreRing.rectTransform, Vector2.zero, new Vector2(hubRadius * 2f, hubRadius * 2f));

            Wedges(n);
            Clamp();
            PlaceHub();
            Hot = -2;
            SetHot(hot);
            root.SetActive(true);
        }

        /// <summary>Puts the wheel's centre at <paramref name="centre"/> (stage units from the screen's centre), inside the screen.</summary>
        public void Place(Vector2 centre)
        {
            asked = centre;
            Clamp();
        }

        /// <summary>Half the stage's width and height.</summary>
        public Vector2 HalfStage => ((RectTransform)root.transform).rect.size / 2f;

        /// <summary>A screen point in stage units from the screen's centre.</summary>
        public Vector2 StagePoint(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)root.transform, screen, null, out Vector2 local);
            return local;
        }

        public float DiscRadius => discRadius;

        /// <summary>The wheel's centre x in stage units from the screen's centre.</summary>
        public float DiscCentreX => wheel.anchoredPosition.x;

        private void Clamp()
        {
            Vector2 half = HalfStage;
            float room = discRadius + 8f;
            float x = half.x > room ? Mathf.Clamp(asked.x, room - half.x, half.x - room) : 0f;
            float y = half.y > room ? Mathf.Clamp(asked.y, room - half.y, half.y - room) : 0f;
            wheel.anchoredPosition = new Vector2(x, y);
        }

        private Slot NewSlot(int index)
        {
            Slot slot = new Slot();
            slot.Box = UiKit.Rect(slotLayer, "Slot" + index);
            Centred(slot.Box, Vector2.zero, new Vector2(SlotSize, SlotSize));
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
            slot.Pill = UiKit.Rect(slot.Box, "Pill");
            Hud.DeckLook.Plate(slot.Pill, Hud.DeckLook.Magenta);
            RectTransform label = UiKit.Rect(slot.Box, "Label");
            slot.Label = Hud.DeckLook.Text(label, string.Empty, false, LabelSize, Hud.DeckLook.Soft, false, TextAlignmentOptions.Top);
            slot.Label.textWrappingMode = TextWrappingModes.NoWrap;
            slot.Label.lineSpacing = -6f;
            slot.Star = Hud.DeckLook.Box(slot.Box, "Star", SlotSize - 15f + 5f, -7f, 15f, 15f);
            UiKit.Image(Hud.DeckLook.Box(slot.Star, "Shadow", 0f, 1f, 15f, 15f), new Color(0f, 0f, 0f, 0.8f), StarSprite);
            UiKit.Image(UiKit.Fill(slot.Star, "Fill"), UiPalette.Hex(0xf4e6c0), StarSprite);
            slot.News = Hud.DeckLook.Box(slot.Box, "News", SlotSize - 12f, -4f, 14f, 14f);
            UiKit.Image(Hud.DeckLook.Box(slot.News, "Ring", -2f, -2f, 18f, 18f), DiscColour, UiGlyphs.Dot);
            UiKit.Image(UiKit.Fill(slot.News, "Dot"), Hud.DeckLook.Amber, UiGlyphs.Dot);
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

        /// <summary>
        /// Every slot's angle (degrees, 0 up, clockwise): a slot with its own angle keeps it, the slots between two such
        /// anchors share the gap evenly, and with no anchor the ring is split evenly from the top.
        /// </summary>
        private float[] Angles()
        {
            int n = items.Count;
            float[] angles = new float[n];
            List<int> anchors = new List<int>();
            for (int i = 0; i < n; i++)
            {
                if (!float.IsNaN(items[i].Angle))
                {
                    anchors.Add(i);
                }
            }
            if (anchors.Count == 0)
            {
                // Two slots sit left and right, where their names have room.
                float first = n == 2 ? 270f : 0f;
                for (int i = 0; i < n; i++)
                {
                    angles[i] = Mathf.Repeat(first + i * 360f / n, 360f);
                }
                return angles;
            }
            for (int k = 0; k < anchors.Count; k++)
            {
                int from = anchors[k];
                int to = anchors[(k + 1) % anchors.Count];
                float start = items[from].Angle;
                float gap = Mathf.Repeat(items[to].Angle - start, 360f);
                if (gap <= 0f)
                {
                    gap = 360f;
                }
                int between = Mathf.RoundToInt(Mathf.Repeat(to - from, n));
                if (between == 0)
                {
                    between = n;
                }
                for (int m = 0; m < between; m++)
                {
                    angles[(from + m) % n] = Mathf.Repeat(start + gap * m / between, 360f);
                }
            }
            return angles;
        }

        /// <summary>
        /// Grows the ring until no two slots (icon and name) touch, within the screen; names that still touch wrap at their
        /// middle space and the ring is tried again from its own size.
        /// </summary>
        private void Spread(int n)
        {
            float start = radius;
            for (int pass = 0; pass < 2; pass++)
            {
                for (float r = start; ; r += 6f)
                {
                    SetRadius(n, r);
                    if (Clashes(n, null) == null || Extent(n) + RimMargin + 6f > Mathf.Min(MaxDisc, HalfStage.y - 8f))
                    {
                        break;
                    }
                }
                List<int> clashing = new List<int>();
                if (Clashes(n, clashing) == null || pass == 1)
                {
                    return;
                }
                bool wrapped = false;
                foreach (int i in clashing)
                {
                    wrapped |= Wrap(slots[i]);
                }
                if (!wrapped)
                {
                    return;
                }
            }
        }

        private void SetRadius(int n, float r)
        {
            radius = r;
            for (int i = 0; i < n; i++)
            {
                slots[i].Radius = r;
            }
        }

        private bool Wrap(Slot slot)
        {
            int space = slot.Lines == 1 ? MiddleSpace(slot.Text) : -1;
            if (space <= 0)
            {
                return false;
            }
            string first = slot.Text.Substring(0, space);
            string second = slot.Text.Substring(space + 1);
            slot.Text = first + "\n" + second;
            slot.Lines = 2;
            slot.Width = Mathf.Max(slot.Label.GetPreferredValues(first).x, slot.Label.GetPreferredValues(second).x);
            UiKit.SetText(slot.Label, slot.Text);
            return true;
        }

        /// <summary>A slot's icon and name, as a rectangle in wheel units (y up).</summary>
        private static Rect Bounds(Slot slot)
        {
            Vector2 c = Polar(slot.Angle, slot.Radius);
            float half = Mathf.Max(IconHalf, slot.Width / 2f + 4f);
            float bottom = slot.Width > 0f ? c.y - LabelTop - slot.Lines * LineHeight - 2f : c.y - IconHalf;
            return Rect.MinMaxRect(c.x - half, bottom, c.x + half, c.y + IconHalf);
        }

        /// <summary>A pair of slots that touch, or null; <paramref name="into"/> collects every slot that does.</summary>
        private int[] Clashes(int n, List<int> into)
        {
            int[] first = null;
            for (int i = 0; i < n; i++)
            {
                Rect a = Bounds(slots[i]);
                for (int j = i + 1; j < n; j++)
                {
                    Rect b = Bounds(slots[j]);
                    if (a.xMin < b.xMax + LabelGap && b.xMin < a.xMax + LabelGap && a.yMin < b.yMax + LabelGap && b.yMin < a.yMax + LabelGap)
                    {
                        if (first == null)
                        {
                            first = new[] { i, j };
                        }
                        if (into == null)
                        {
                            return first;
                        }
                        foreach (int k in new[] { i, j })
                        {
                            if (!into.Contains(k))
                            {
                                into.Add(k);
                            }
                        }
                    }
                }
            }
            return first;
        }

        /// <summary>The farthest any slot (its aimed, larger icon included) reaches from the centre.</summary>
        private float Extent(int n)
        {
            float far = 0f;
            for (int i = 0; i < n; i++)
            {
                Rect b = Bounds(slots[i]);
                Vector2 c = Polar(slots[i].Angle, slots[i].Radius);
                far = Mathf.Max(far, Corner(b.xMin, b.yMin), Corner(b.xMax, b.yMin), Corner(b.xMin, b.yMax), Corner(b.xMax, b.yMax));
                far = Mathf.Max(far, c.magnitude + IconHalf * 1.2f);
            }
            return far;
        }

        private static float Corner(float x, float y) => Mathf.Sqrt(x * x + y * y);

        /// <summary>The nearest any slot comes to the centre: the hub stays inside it.</summary>
        private float Inner(int n)
        {
            float near = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                Rect b = Bounds(slots[i]);
                float dx = Mathf.Max(b.xMin, 0f, -b.xMax);
                float dy = Mathf.Max(b.yMin, 0f, -b.yMax);
                near = Mathf.Min(near, Mathf.Sqrt(dx * dx + dy * dy));
            }
            return near;
        }

        private void PlaceSlot(Slot slot)
        {
            slot.Box.anchoredPosition = Polar(slot.Angle, slot.Radius);
            float h = slot.Lines * LineHeight + 4f;
            RectTransform label = (RectTransform)slot.Label.transform.parent;
            Centred(label, new Vector2(0f, -LabelTop - h / 2f + 2f), new Vector2(Mathf.Max(slot.Width, 1f) + 40f, h));
            Centred(slot.Pill, new Vector2(0f, -LabelTop - h / 2f), new Vector2(slot.Width + 12f, h + 2f));
            slot.Pill.gameObject.SetActive(false);
            slot.Label.gameObject.SetActive(slot.Width > 0f);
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

        private static Vector2 Polar(float angle, float r)
        {
            float a = angle * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(a) * r, Mathf.Cos(a) * r);
        }

        /// <summary>Each slot's share of the ring reaches half way to its neighbours (the aim's hysteresis).</summary>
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

        private void PlaceHub()
        {
            // Centres from the middle, y up: icon, crumb, the big name, the value line, the centre's line.
            Line(hubIcon.transform, 50f, 30f, 30f);
            Line(crumb.transform.parent, 22f, 20f, Chord(22f, 20f));
            Line(big.transform.parent, -2f, 30f, Chord(-2f, 30f));
            Line(sub.transform.parent, -28f, 24f, Chord(-28f, 24f));
            Line(tap.transform.parent, -51f, 22f, Chord(-51f, 22f));
        }

        /// <summary>The width a hub line centred at <paramref name="y"/> has inside the hub's circle.</summary>
        private float Chord(float y, float height)
        {
            float edge = Mathf.Abs(y) + height / 2f;
            float r = hubRadius - 6f;
            return Mathf.Max(90f, 2f * Mathf.Sqrt(Mathf.Max(0f, r * r - edge * edge)));
        }

        private static void Line(Transform t, float y, float height, float width)
        {
            RectTransform rt = (RectTransform)t;
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = new Vector2(0f, y);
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
            for (int i = lineKeys.childCount - 1; i >= 0; i--)
            {
                Object.Destroy(lineKeys.GetChild(i).gameObject);
            }
            LineWithKeys(sub, hub.Sub, hub.SubKeys);
            LineWithKeys(tap, hub.Tap, hub.TapKeys);
        }

        /// <summary>
        /// A hub line with its buttons: two (L1 R1, a value stepped down and up) flank the text, one goes before it; the
        /// text shrinks to leave them room.
        /// </summary>
        private void LineWithKeys(LocText label, string text, global::Action[] keys)
        {
            text = text ?? string.Empty;
            UiKit.SetText(label, text);
            RectTransform line = (RectTransform)label.transform.parent;
            float width = line.sizeDelta.x;
            int count = keys != null ? keys.Length : 0;
            label.margin = Vector4.zero;
            if (count == 0)
            {
                return;
            }
            float keyWidth = KeyWidth + KeySpace;
            bool flank = count == 2;
            float textWidth = Mathf.Min(label.GetPreferredValues(text).x, width - count * keyWidth);
            float total = textWidth + count * keyWidth;
            float left = -total / 2f;
            RectTransform group = UiKit.Rect(lineKeys, "Keys");
            Centred(group, line.anchoredPosition, Vector2.zero);
            float textLeft = left + keyWidth;
            Badge(group, keys[0], left + KeyWidth / 2f);
            if (flank)
            {
                Badge(group, keys[1], left + total - KeyWidth / 2f);
            }
            // The text's room, a little wider than it needs (no ellipsis for a hair).
            float textCentre = textLeft + textWidth / 2f;
            float half = textWidth / 2f + 4f;
            label.margin = new Vector4(Mathf.Max(0f, width / 2f + textCentre - half), 0f, Mathf.Max(0f, width / 2f - textCentre - half), 0f);
        }

        private static void Badge(RectTransform group, global::Action key, float x)
        {
            Hud.GlyphBadge badge = Hud.DeckLook.Badge(group, key, x, 0f);
            RectTransform rt = (RectTransform)badge.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, 0f);
            badge.transform.localScale = new Vector3(0.8f, 0.8f, 1f);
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
                slot.Pill.gameObject.SetActive(hot && slot.Width > 0f);
                bool greyed = item.Locked || item.Dimmed;
                slot.Label.color = greyed ? hot ? Hud.DeckLook.Grey : Hud.DeckLook.Grey4 : hot ? Color.white : Hud.DeckLook.Soft;
                slot.Star.gameObject.SetActive(item.Favourite);
                slot.Icon.color = greyed ? GreyedTint : Color.white;
                foreach (Image square in slot.AllGrid.GetComponentsInChildren<Image>())
                {
                    square.color = Hud.DeckLook.Soft;
                }
                Vector3 scale = hot ? new Vector3(1.15f, 1.15f, 1f) : Vector3.one;
                slot.Icon.rectTransform.localScale = scale;
                slot.AllGrid.localScale = scale;
            }
            bool aimed = Hot >= 0;
            halo.enabled = aimed;
            if (aimed)
            {
                halo.rectTransform.anchoredPosition = slots[Hot].Box.anchoredPosition;
                halo.color = UiPalette.WithAlpha(Hud.DeckLook.Magenta, items[Hot].Locked || items[Hot].Dimmed ? 0.45f : 0.9f);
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
        public bool Steer(Vector2 stick, out bool pushed)
        {
            pushed = stick.magnitude >= PickThreshold;
            return pushed && Aim(Mathf.Atan2(stick.x, stick.y) * Mathf.Rad2Deg);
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
            if (d < hubRadius)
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

        public void Destroy()
        {
            if (root != null)
            {
                Object.Destroy(root);
            }
        }

        /// <summary>
        /// A touch or left click on the veil or the disc (B arrives as a right click and steps back through the pad). A
        /// touch on a corner tile under the veil goes to the tile.
        /// </summary>
        private sealed class WheelTouch : MonoBehaviour, IPointerClickHandler
        {
            public DeckWheelView View;

            public void OnPointerClick(PointerEventData data)
            {
                DeckInputLog.Pointer("wheel click", this, data);
                if (data.button != PointerEventData.InputButton.Left || Hud.DeckTiles.TapThrough(data.position))
                {
                    return;
                }
                View?.OnTouched(data.position);
            }
        }
    }
}
