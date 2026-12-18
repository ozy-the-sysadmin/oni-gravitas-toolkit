using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features.NewColony.Ui
{
    /// <summary>
    /// The starmap: the hex field of the setup's radius with every asteroid, point of interest and
    /// the Temporal Tear on its hex. Hover outlines empty hexes; a click (or right-click) on one opens "Add here" at the
    /// cursor; objects open on click, have a menu on right-click and can be dragged to another hex (ghost under the
    /// pointer, solid or dashed target outline, reason at the cursor; Esc cancels). Hex cells and object icons are pooled;
    /// the per-frame hover check runs only while the pointer is over the map and allocates nothing.
    /// </summary>
    internal sealed class NcStarmap : MonoBehaviour
    {
        private const float Sqrt3 = 1.7320508f;
        private NcWindow host;
        private RectTransform area;
        private RectTransform hexLayer;
        private RectTransform markLayer;
        private RectTransform objectLayer;
        private RectTransform topLayer;
        private readonly List<Image> hexes = new List<Image>();
        private readonly List<Image> marks = new List<Image>();
        private readonly List<NcMapItem> items = new List<NcMapItem>();
        private int hexUsed;
        private int itemUsed;
        private int markUsed;
        private Image hoverRing;
        private Image targetRing;
        private Image ghost;
        private LocText reason;
        private RectTransform reasonBack;
        private float scale;
        private int radius;
        private ColonySetup shown;
        private bool pointerInside;
        private HexPos? hovered;
        private Vector2 lastMouse = new Vector2(-1f, -1f);
        private NcMapItem dragging;
        private bool dragCancelled;
        private HexPos? dragTarget;
        private bool dragValid;
        private Image sun;
        private RectTransform blurLayer;
        private readonly List<Image> blurs = new List<Image>();
        private int blurUsed;
        private RectTransform veil;
        private readonly List<Image> marksOfSpace = new List<Image>();
        private int spaceUsed;
        private readonly HashSet<HexPos> spaceHexes = new HashSet<HexPos>();
        private readonly Dictionary<string, Sprite> spaceSprites = new Dictionary<string, Sprite>();
        private UiButton hideButton;
        private ColonyService service;
        private RectTransform content;
        private float zoom = 1f;
        private Vector2 pan;
        private bool panning;
        private UiButton zoomIn;
        private UiButton zoomOut;
        private LocText zoomText;
        private Image startGlow;
        private Image startRing;
        private RectTransform startTag;
        private RectTransform startArrow;
        private Image startArrowHead;

        public const float MaxZoom = 4f;
        private const float ZoomStep = 1.25f;
        private const float FindZoom = 2.5f;
        private static readonly Color StartGold = new Color(0.95f, 0.79f, 0.30f, 1f);

        /// <summary>Copies of an icon drawn around it while the map is hidden: the offsets (in icon sizes) make the blur.</summary>
        private static readonly Vector2[] BlurTaps = BuildTaps();
        private const float BlurAlpha = 0.11f;

        public bool Dragging => dragging != null;

        public float HexSize => scale;

        public float Zoom => zoom;

        /// <summary>Where the map's content sits in the map (the pan, in map units).</summary>
        public Vector2 Pan => pan;

        public static NcStarmap Create(NcWindow host, RectTransform parent, float x, float y, float w, float h)
        {
            RectTransform rt = UiKit.Rect(parent, "Starmap");
            UiKit.Place(rt, x, y, w, h);
            UiKit.Image(rt, NcColors.MapBack, UiGlyphs.Rounded, true);
            rt.gameObject.AddComponent<RectMask2D>();
            NcStarmap map = rt.gameObject.AddComponent<NcStarmap>();
            map.host = host;
            map.area = rt;
            // Every layer moves with the pan; the zoom redraws them at the zoomed size.
            map.content = Layer(rt, "Content");
            map.hexLayer = Layer(map.content, "Hexes");
            map.markLayer = Layer(map.content, "Marks");
            map.objectLayer = Layer(map.content, "Objects");
            map.blurLayer = Layer(map.content, "Blur");
            map.topLayer = Layer(map.content, "Top");
            map.hoverRing = map.Ring(map.topLayer, "Hover", NcGlyphs.HexRing, NcColors.HexHover);
            map.targetRing = map.Ring(map.topLayer, "Target", NcGlyphs.HexRing, Color.white);
            RectTransform g = UiKit.Rect(map.topLayer, "Ghost");
            map.ghost = UiKit.Image(g, NcColors.Ghost);
            map.ghost.preserveAspect = true;
            g.pivot = new Vector2(0.5f, 0.5f);
            g.gameObject.SetActive(false);
            map.reasonBack = UiKit.Rect(map.topLayer, "Reason");
            UiKit.Image(map.reasonBack, NcColors.Band, UiGlyphs.Rounded);
            map.reason = UiKit.Text(map.reasonBack, "Text", "", UiText.Body(12, UiPalette.Text));
            UiKit.Stretch(map.reason.rectTransform, 6f, 0f, 6f, 0f);
            map.reasonBack.gameObject.SetActive(false);
            map.BuildStartMarker();
            map.BuildZoom(rt);
            map.BuildVeil(rt);
            UiPointer pointer = rt.gameObject.AddComponent<UiPointer>();
            pointer.Enter = e => map.pointerInside = true;
            pointer.Exit = e => map.Leave();
            pointer.Click = map.ClickEmpty;
            pointer.BeginDrag = map.BeginPan;
            pointer.Dragging = map.PanBy;
            pointer.EndDrag = map.EndPan;
            pointer.Scroll = map.Wheel;
            return map;
        }

        /// <summary>The starting asteroid's mark, always on: a soft gold glow and a gold hex ring under it, a "Start" tag over it.</summary>
        private void BuildStartMarker()
        {
            startGlow = UiKit.Image(UiKit.Rect(markLayer, "StartGlow"), StartGold, NcGlyphs.Glow);
            startGlow.raycastTarget = false;
            startRing = UiKit.Image(UiKit.Rect(markLayer, "StartRing"), StartGold, NcGlyphs.HexRingBold);
            startRing.raycastTarget = false;
            startTag = UiKit.Rect(topLayer, "StartTag");
            Image back = UiKit.Image(startTag, new Color(0.08f, 0.09f, 0.12f, 0.85f), UiGlyphs.Rounded);
            back.raycastTarget = false;
            LocText text = UiKit.Text(startTag, "Text", NcText.StartMark, UiText.Body(11, StartGold, true));
            text.raycastTarget = false;
            text.alignment = TMPro.TextAlignmentOptions.Center;
            UiKit.Stretch(text.rectTransform, 0f, 0f, 0f, 0f);
            startTag.anchorMin = startTag.anchorMax = new Vector2(0.5f, 0.5f);
            startTag.pivot = new Vector2(0.5f, 1f);
            startTag.sizeDelta = new Vector2(40f, 16f);
        }

        /// <summary>Bottom left: zoom out, the zoom, zoom in, show the starting asteroid; and the arrow on the edge pointing to it.</summary>
        private void BuildZoom(RectTransform rt)
        {
            const float b = 30f;
            const float gap = 4f;
            RectTransform bar = UiKit.Rect(rt, "Zoom");
            bar.anchorMin = bar.anchorMax = bar.pivot = Vector2.zero;
            bar.anchoredPosition = new Vector2(8f, 8f);
            bar.sizeDelta = new Vector2(3f * b + 48f + 3f * gap, b);
            float x = 0f;
            zoomOut = UiButton.Create(bar, "ZoomOut", null, UiGlyphs.Minus, x, 0f, b, b, () => ZoomBy(1f / ZoomStep, null), NcText.ZoomOutTooltip);
            x += b + gap;
            RectTransform pct = UiKit.Rect(bar, "Percent");
            UiKit.Place(pct, x, 0f, 48f, b);
            UiKit.Image(pct, new Color(0.12f, 0.13f, 0.18f, 0.85f), UiGlyphs.Rounded);
            zoomText = UiKit.Text(pct, "Text", "100 %", UiText.Body(12, UiPalette.Text, true));
            zoomText.alignment = TMPro.TextAlignmentOptions.Center;
            UiKit.Stretch(zoomText.rectTransform, 0f, 0f, 0f, 0f);
            x += 48f + gap;
            zoomIn = UiButton.Create(bar, "ZoomIn", null, UiGlyphs.Plus, x, 0f, b, b, () => ZoomBy(ZoomStep, null), NcText.ZoomInTooltip);
            x += b + gap;
            UiButton.Create(bar, "FindStart", null, NcGlyphs.Target, x, 0f, b, b, FindStart, NcText.FindStartTooltip);

            startArrow = UiKit.Rect(rt, "StartArrow");
            startArrow.anchorMin = startArrow.anchorMax = startArrow.pivot = new Vector2(0.5f, 0.5f);
            startArrow.sizeDelta = new Vector2(26f, 26f);
            UiKit.Image(startArrow, new Color(0.08f, 0.09f, 0.12f, 0.9f), UiGlyphs.Dot, true);
            Image rim = UiKit.Image(UiKit.Rect(startArrow, "Rim"), StartGold, UiGlyphs.Ring);
            rim.raycastTarget = false;
            UiKit.Stretch(rim.rectTransform, 0f, 0f, 0f, 0f);
            RectTransform head = UiKit.Rect(startArrow, "Head");
            head.anchorMin = head.anchorMax = head.pivot = new Vector2(0.5f, 0.5f);
            head.sizeDelta = new Vector2(14f, 14f);
            startArrowHead = UiKit.Image(head, StartGold, UiGlyphs.ChevronRight);
            startArrowHead.raycastTarget = false;
            UiPointer press = startArrow.gameObject.AddComponent<UiPointer>();
            press.Clicked = FindStart;
            UiKit.Tip(startArrow.gameObject, NcText.FindStartTooltip);
            startArrow.gameObject.SetActive(false);
        }

        /// <summary>Over the blurred map: a shade that takes every click, and Show starmap in its middle; Hide in the corner once shown.</summary>
        private void BuildVeil(RectTransform rt)
        {
            veil = UiKit.Rect(rt, "Veil");
            UiKit.Stretch(veil, 0f, 0f, 0f, 0f);
            UiKit.Image(veil, new Color(NcColors.MapBack.r, NcColors.MapBack.g, NcColors.MapBack.b, 0.35f), null, true);
            const float bw = 170f;
            const float bh = 34f;
            UiButton show = UiButton.Create(veil, "Show", NcText.ShowStarmap, null, 0f, 0f, bw, bh, () => host.SetMapHidden(false), NcText.ShowStarmapTooltip, UiButtonKind.Blue, 14);
            RectTransform showRt = (RectTransform)show.transform;
            showRt.anchorMin = showRt.anchorMax = showRt.pivot = new Vector2(0.5f, 0.5f);
            showRt.anchoredPosition = Vector2.zero;
            veil.gameObject.SetActive(false);
            hideButton = UiButton.Create(rt, "Hide", NcText.HideStarmap, null, 0f, 0f, 64f, 24f, () => host.SetMapHidden(true), NcText.HideStarmapTooltip, UiButtonKind.Flat, 12);
            RectTransform hideRt = (RectTransform)hideButton.transform;
            hideRt.anchorMin = hideRt.anchorMax = hideRt.pivot = new Vector2(1f, 0f);
            hideRt.anchoredPosition = new Vector2(-8f, 8f);
            hideButton.gameObject.SetActive(false);
        }

        private static Vector2[] BuildTaps()
        {
            var taps = new List<Vector2> { Vector2.zero };
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                taps.Add(0.16f * new Vector2(Mathf.Cos(a), Mathf.Sin(a)));
                taps.Add(0.34f * new Vector2(Mathf.Cos(a + Mathf.PI / 6f), Mathf.Sin(a + Mathf.PI / 6f)));
            }
            return taps.ToArray();
        }

        private static RectTransform Layer(RectTransform parent, string name)
        {
            RectTransform rt = UiKit.Rect(parent, name);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = Vector2.zero;
            rt.anchoredPosition = Vector2.zero;
            return rt;
        }

        private Image Ring(RectTransform parent, string name, Sprite sprite, Color colour)
        {
            RectTransform rt = UiKit.Rect(parent, name);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            Image image = UiKit.Image(rt, colour, sprite);
            rt.gameObject.SetActive(false);
            return image;
        }

        // ------------------------------------------------------------------------------------------------
        // Geometry (pointy-top hexes as AxialUtil.AxialToWorld; y down)
        // ------------------------------------------------------------------------------------------------

        public Vector2 Centre(HexPos hex) => new Vector2(Sqrt3 * scale * (hex.R + hex.Q / 2f), -1.5f * scale * hex.Q);

        public HexPos HexAt(Vector2 local)
        {
            float q = -local.y / (1.5f * scale);
            float r = local.x / (Sqrt3 * scale) - q / 2f;
            float s = -r - q;
            float rr = Mathf.Round(r);
            float rq = Mathf.Round(q);
            float rs = Mathf.Round(s);
            float dr = Mathf.Abs(rr - r);
            float dq = Mathf.Abs(rq - q);
            float ds = Mathf.Abs(rs - s);
            if (dr > dq && dr > ds)
            {
                rr = -rq - rs;
            }
            else if (dq > ds)
            {
                rq = -rr - rs;
            }
            return new HexPos((int)rr, (int)rq);
        }

        private Vector2 LocalOf(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(hexLayer, screen, host.Cam, out Vector2 local);
            return local;
        }

        private static void PlaceCentred(RectTransform rt, Vector2 centre, float size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = centre;
            rt.sizeDelta = new Vector2(size, size);
        }

        private float HexImage => 2f * scale * 16f / 15.4f;

        // ------------------------------------------------------------------------------------------------
        // Drawing
        // ------------------------------------------------------------------------------------------------

        /// <summary>Redraws everything from the setup (on any change, never per frame).</summary>
        public void Show(ColonySetup setup, ColonyService service)
        {
            shown = setup;
            this.service = service;
            radius = Math.Max(1, setup.Radius);
            int n = radius - 1;
            Rect r = area.rect;
            scale = Mathf.Min((r.width - 16f) / (Sqrt3 * (2 * n + 1) + 0.9f), (r.height - 16f) / (3f * n + 2f + 0.9f));
            scale = Mathf.Max(2f, scale) * zoom;
            hexUsed = 0;
            float hexImage = HexImage;
            Sprite cellSprite = NcHexCells.For(scale);
            for (int ring = 0; ring <= n; ring++)
            {
                foreach (AxialI axial in AxialUtil.GetRing(AxialI.ZERO, ring))
                {
                    Image cell = NextHex();
                    cell.sprite = cellSprite;
                    PlaceCentred(cell.rectTransform, Centre(new HexPos(axial.r, axial.q)), hexImage);
                }
            }
            for (int i = hexUsed; i < hexes.Count; i++)
            {
                hexes[i].gameObject.SetActive(false);
            }
            ShowSun(setup);
            itemUsed = 0;
            float poiSize = Mathf.Clamp(scale * 1.7f, 10f, 44f);
            float asteroidSize = Mathf.Clamp(scale * 2.8f, 16f, 80f);
            for (int i = 0; i < setup.Pois.Count; i++)
            {
                PoiSetup poi = setup.Pois[i];
                if (!ColonyStarmap.OnMap(poi.Hex, radius))
                {
                    continue;
                }
                PoiTypeInfo info = service.PoiType(poi.Type);
                string name = info != null ? info.Name : poi.Type;
                NextItem().Bind(this, true, i, poi.Hex, NcArt.MapObject(poi.Type), Centre(poi.Hex), info != null && info.IsTear ? asteroidSize * 0.8f : poiSize,
                    poi.Pinned ? string.Format(NcText.PinnedTooltipFormat, name) : name);
            }
            for (int i = 0; i < setup.Asteroids.Count; i++)
            {
                AsteroidSetup asteroid = setup.Asteroids[i];
                string name = host.AsteroidName(setup, i);
                NextItem().Bind(this, false, i, asteroid.Hex, NcArt.World(service, asteroid.World), Centre(asteroid.Hex), asteroidSize,
                    asteroid.Pinned ? string.Format(NcText.PinnedTooltipFormat, name) : name);
            }
            for (int i = itemUsed; i < items.Count; i++)
            {
                items[i].gameObject.SetActive(false);
            }
            ShowSpace(setup, poiSize);
            ShowStart(setup, asteroidSize);
            ShowBlur();
            ClearHighlight();
            hovered = null;
            hoverRing.gameObject.SetActive(false);
            ApplyPan();
        }

        private void ShowStart(ColonySetup setup, float asteroidSize)
        {
            int start = setup.StartIndex;
            bool on = start >= 0 && ColonyStarmap.OnMap(setup.Asteroids[start].Hex, radius);
            startGlow.gameObject.SetActive(on);
            startRing.gameObject.SetActive(on);
            startTag.gameObject.SetActive(on);
            if (!on)
            {
                return;
            }
            Vector2 centre = Centre(setup.Asteroids[start].Hex);
            PlaceCentred(startGlow.rectTransform, centre, Mathf.Max(asteroidSize * 2.6f, 48f));
            PlaceCentred(startRing.rectTransform, centre, Mathf.Max(asteroidSize * 1.15f, 22f));
            startTag.anchoredPosition = centre + new Vector2(0f, -Mathf.Max(asteroidSize * 0.55f, 11f) - 2f);
        }

        // ------------------------------------------------------------------------------------------------
        // Zoom and pan
        // ------------------------------------------------------------------------------------------------

        /// <summary>Zooms by a factor around a screen point (null: the map's centre), keeping that point of the map under it.</summary>
        public void ZoomBy(float factor, Vector2? screen)
        {
            float next = Mathf.Clamp(zoom * factor, 1f, MaxZoom);
            if (Mathf.Approximately(next, zoom) || shown == null)
            {
                return;
            }
            // The anchor in content units; after the redraw the same map point is that far times the ratio from the centre.
            Vector2 anchor = screen.HasValue ? LocalOf(screen.Value) : -pan;
            float ratio = next / zoom;
            zoom = next;
            pan += anchor - anchor * ratio;
            Show(shown, service);
        }

        /// <summary>Zooms in on the starting asteroid.</summary>
        public void FindStart()
        {
            if (shown == null || shown.StartIndex < 0)
            {
                return;
            }
            UiKit.Click();
            zoom = Mathf.Max(zoom, FindZoom);
            Show(shown, service);
            pan = -Centre(shown.Asteroids[shown.StartIndex].Hex);
            ApplyPan();
        }

        /// <summary>The mouse wheel over the map zooms where the pointer is.</summary>
        private void Wheel(PointerEventData e)
        {
            if (host.MapHidden || dragging != null || e.scrollDelta.y == 0f)
            {
                return;
            }
            ZoomBy(e.scrollDelta.y > 0f ? ZoomStep : 1f / ZoomStep, e.position);
        }

        /// <summary>A left drag on empty space moves the zoomed map, with the closed hand as cursor.</summary>
        private void BeginPan(PointerEventData e)
        {
            if (zoom <= 1f || dragging != null || host.MapHidden || e.button != PointerEventData.InputButton.Left)
            {
                return;
            }
            panning = true;
            hoverRing.gameObject.SetActive(false);
            host.SetCursor(true, true);
        }

        private void PanBy(PointerEventData e)
        {
            if (!panning)
            {
                return;
            }
            pan += LocalOf(e.position) - LocalOf(e.position - e.delta);
            ApplyPan();
        }

        private void EndPan(PointerEventData e)
        {
            if (!panning)
            {
                return;
            }
            panning = false;
            hovered = null;
            host.SetCursor(pointerInside);
        }

        /// <summary>Keeps the hex field in view, moves every layer, and shows the arrow to the start when it is out of view.</summary>
        private void ApplyPan()
        {
            Rect r = area.rect;
            if (zoom <= 1f)
            {
                pan = Vector2.zero;
            }
            else
            {
                int n = radius - 1;
                float halfW = Sqrt3 * scale * (2 * n + 1) / 2f;
                float halfH = (3f * n + 2f) * scale / 2f;
                float roomX = Mathf.Max(0f, halfW - r.width / 2f + 40f);
                float roomY = Mathf.Max(0f, halfH - r.height / 2f + 40f);
                pan = new Vector2(Mathf.Clamp(pan.x, -roomX, roomX), Mathf.Clamp(pan.y, -roomY, roomY));
            }
            content.anchoredPosition = pan;
            lastMouse = new Vector2(-1f, -1f);
            UiKit.SetText(zoomText, string.Format(NcText.ZoomFormat, Mathf.RoundToInt(zoom * 100f)));
            zoomOut.Disabled = zoom <= 1f;
            zoomIn.Disabled = zoom >= MaxZoom;
            bool arrow = false;
            if (shown != null && shown.StartIndex >= 0 && startRing.gameObject.activeSelf && !host.MapHidden)
            {
                Vector2 at = Centre(shown.Asteroids[shown.StartIndex].Hex) + pan;
                float hw = r.width / 2f - 10f;
                float hh = r.height / 2f - 10f;
                arrow = Mathf.Abs(at.x) > hw || Mathf.Abs(at.y) > hh;
                if (arrow)
                {
                    float t = Mathf.Min((hw - 12f) / Mathf.Max(Mathf.Abs(at.x), 0.001f), (hh - 12f) / Mathf.Max(Mathf.Abs(at.y), 0.001f));
                    startArrow.anchoredPosition = at * t;
                    // The chevron glyph points down at rest.
                    startArrowHead.rectTransform.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(at.y, at.x) * Mathf.Rad2Deg + 90f);
                }
            }
            startArrow.gameObject.SetActive(arrow);
        }

        /// <summary>
        /// What space will place (derelicts, anomalies, the vault, the ark, wormholes), on the hexes the colony will give
        /// them: shown with their name on hover, not editable; they move when the map around them changes.
        /// </summary>
        private void ShowSpace(ColonySetup setup, float size)
        {
            spaceUsed = 0;
            spaceHexes.Clear();
            foreach (Space.SpacePreview.Mark mark in Space.SpacePreview.For(setup))
            {
                string key = mark.Kanim + "/" + mark.Anim;
                if (!spaceSprites.TryGetValue(key, out Sprite sprite))
                {
                    sprite = Space.SpacePreview.Sprite(mark);
                    spaceSprites[key] = sprite;
                }
                Image image;
                if (spaceUsed < marksOfSpace.Count)
                {
                    image = marksOfSpace[spaceUsed];
                    image.gameObject.SetActive(true);
                }
                else
                {
                    image = UiKit.Image(UiKit.Rect(objectLayer, "Space"), Color.white, null, true);
                    image.preserveAspect = true;
                    marksOfSpace.Add(image);
                }
                spaceUsed++;
                image.sprite = sprite;
                PlaceCentred(image.rectTransform, Centre(mark.Hex), size);
                UiKit.Tip(image.gameObject, mark.Name);
                spaceHexes.Add(mark.Hex);
            }
            for (int i = spaceUsed; i < marksOfSpace.Count; i++)
            {
                marksOfSpace[i].gameObject.SetActive(false);
            }
        }

        /// <summary>Hidden map: each icon drawn as soft overlapping copies instead of itself, under the shade.</summary>
        private void ShowBlur()
        {
            bool hidden = host.MapHidden;
            objectLayer.gameObject.SetActive(!hidden);
            veil.gameObject.SetActive(hidden);
            hideButton.gameObject.SetActive(!hidden && host.CanHideMap);
            blurUsed = 0;
            if (hidden)
            {
                for (int i = 0; i < itemUsed + spaceUsed; i++)
                {
                    Image icon = i < itemUsed ? items[i].Image : marksOfSpace[i - itemUsed];
                    RectTransform rt = icon.rectTransform;
                    float size = rt.sizeDelta.x * 1.3f;
                    foreach (Vector2 tap in BlurTaps)
                    {
                        Image copy = NextBlur();
                        copy.sprite = icon.sprite;
                        PlaceCentred(copy.rectTransform, rt.anchoredPosition + tap * size, size);
                    }
                }
            }
            for (int i = blurUsed; i < blurs.Count; i++)
            {
                blurs[i].gameObject.SetActive(false);
            }
        }

        private Image NextBlur()
        {
            Image copy;
            if (blurUsed < blurs.Count)
            {
                copy = blurs[blurUsed];
                copy.gameObject.SetActive(true);
            }
            else
            {
                copy = UiKit.Image(UiKit.Rect(blurLayer, "Blur"), new Color(1f, 1f, 1f, BlurAlpha));
                copy.preserveAspect = true;
                copy.raycastTarget = false;
                blurs.Add(copy);
            }
            blurUsed++;
            return copy;
        }

        private Image NextHex()
        {
            Image cell;
            if (hexUsed < hexes.Count)
            {
                cell = hexes[hexUsed];
                cell.gameObject.SetActive(true);
            }
            else
            {
                RectTransform rt = UiKit.Rect(hexLayer, "Hex");
                cell = UiKit.Image(rt, NcColors.Hex, NcGlyphs.Hex);
                hexes.Add(cell);
            }
            hexUsed++;
            return cell;
        }

        private NcMapItem NextItem()
        {
            NcMapItem item;
            if (itemUsed < items.Count)
            {
                item = items[itemUsed];
                item.gameObject.SetActive(true);
            }
            else
            {
                RectTransform rt = UiKit.Rect(objectLayer, "Object");
                item = rt.gameObject.AddComponent<NcMapItem>();
                item.Image = UiKit.Image(rt, Color.white, null, true);
                item.Image.preserveAspect = true;
                item.Image.alphaHitTestMinimumThreshold = 0f;
                items.Add(item);
            }
            itemUsed++;
            item.transform.SetAsLastSibling();
            return item;
        }

        /// <summary>Outlines every hex holding a point of interest of this type (null clears).</summary>
        public void Highlight(string poiType)
        {
            ClearHighlight();
            if (shown == null || poiType == null)
            {
                return;
            }
            float size = HexImage;
            foreach (PoiSetup poi in shown.Pois)
            {
                if (poi.Type != poiType)
                {
                    continue;
                }
                Image mark;
                if (markUsed < marks.Count)
                {
                    mark = marks[markUsed];
                    mark.gameObject.SetActive(true);
                }
                else
                {
                    RectTransform rt = UiKit.Rect(markLayer, "Mark");
                    mark = UiKit.Image(rt, NcColors.SelectedLine, NcGlyphs.HexRing);
                    marks.Add(mark);
                }
                markUsed++;
                PlaceCentred(mark.rectTransform, Centre(poi.Hex), size);
            }
        }

        private void ClearHighlight()
        {
            for (int i = 0; i < marks.Count; i++)
            {
                marks[i].gameObject.SetActive(false);
            }
            markUsed = 0;
        }

        /// <summary>The icon of an asteroid (kind false) or point of interest, for tests.</summary>
        public NcMapItem Item(bool poi, int index)
        {
            for (int i = 0; i < itemUsed; i++)
            {
                if (items[i].IsPoi == poi && items[i].Index == index)
                {
                    return items[i];
                }
            }
            return null;
        }

        public int VisibleHexes => hexUsed;

        // ------------------------------------------------------------------------------------------------
        // Hover and clicks on empty hexes
        // ------------------------------------------------------------------------------------------------

        private void Leave()
        {
            pointerInside = false;
            if (dragging == null && !panning)
            {
                hovered = null;
                hoverRing.gameObject.SetActive(false);
                host.SetCursor(false);
            }
        }

        /// <summary>The star on the centre hex, under the objects, at the size the game's starmap gives it.</summary>
        private void ShowSun(ColonySetup setup)
        {
            bool on = Space.SpaceSun.InSetup(setup);
            if (!on)
            {
                if (sun != null)
                {
                    sun.gameObject.SetActive(false);
                }
                return;
            }
            if (sun == null)
            {
                RectTransform rt = UiKit.Rect(markLayer, "Sun");
                sun = UiKit.Image(rt, Color.white);
                sun.preserveAspect = true;
                sun.raycastTarget = false;
                rt.pivot = new Vector2(0.5f, 0.5f);
            }
            sun.gameObject.SetActive(true);
            Sprite sprite = Space.SpaceArt.Sun(setup.Space.Star);
            sun.sprite = sprite;
            float d = 2.9f * scale * (sprite != null ? sprite.rect.width / 604f : 1f);
            PlaceCentred(sun.rectTransform, Centre(new HexPos(0, 0)), d);
        }

        private bool Occupied(HexPos hex)
        {
            if (shown == null)
            {
                return false;
            }
            if ((hex == Space.SpaceRules.Centre && Space.SpaceSun.InSetup(shown)) || spaceHexes.Contains(hex))
            {
                return true;
            }
            foreach (AsteroidSetup a in shown.Asteroids)
            {
                if (a.Hex == hex)
                {
                    return true;
                }
            }
            foreach (PoiSetup p in shown.Pois)
            {
                if (p.Hex == hex)
                {
                    return true;
                }
            }
            return false;
        }

        private void Update()
        {
            if (!pointerInside || dragging != null || panning || shown == null || host.MapHidden)
            {
                return;
            }
            Vector2 mouse = KInputManager.GetMousePos();
            if (mouse == lastMouse)
            {
                return;
            }
            lastMouse = mouse;
            HexPos hex = HexAt(LocalOf(mouse));
            bool onMap = ColonyStarmap.OnMap(hex, radius);
            HexPos? now = onMap ? hex : (HexPos?)null;
            if (now == hovered)
            {
                return;
            }
            hovered = now;
            bool empty = onMap && !Occupied(hex) && !host.ObjectHovered;
            hoverRing.gameObject.SetActive(empty);
            if (empty)
            {
                PlaceCentred(hoverRing.rectTransform, Centre(hex), HexImage);
            }
            host.SetCursor(onMap);
        }

        private void ClickEmpty(PointerEventData e)
        {
            if (shown == null || dragging != null || e.dragging || host.MapHidden)
            {
                return;
            }
            HexPos hex = HexAt(LocalOf(e.position));
            if (!ColonyStarmap.OnMap(hex, radius) || Occupied(hex))
            {
                return;
            }
            host.EmptyHexMenu(hex, e.position);
        }

        // ------------------------------------------------------------------------------------------------
        // Objects: hover, click, drag
        // ------------------------------------------------------------------------------------------------

        internal void ItemEnter(NcMapItem item)
        {
            host.ObjectHovered = true;
            hoverRing.gameObject.SetActive(false);
            host.SetCursor(true);
        }

        internal void ItemExit(NcMapItem item)
        {
            host.ObjectHovered = false;
            lastMouse = new Vector2(-1f, -1f);
            hovered = null;
        }

        internal void ItemClick(NcMapItem item, PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Right)
            {
                host.ObjectMenu(item.IsPoi, item.Index, e.position);
            }
            else if (e.button == PointerEventData.InputButton.Left)
            {
                UiKit.Click();
                if (item.IsPoi)
                {
                    host.OpenPoi(item.Index);
                }
                else
                {
                    host.OpenAsteroid(item.Index);
                }
            }
        }

        internal void BeginDrag(NcMapItem item, PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left)
            {
                return;
            }
            dragging = item;
            dragCancelled = false;
            dragTarget = null;
            item.Image.canvasRenderer.SetAlpha(0.35f);
            ghost.sprite = item.Image.sprite;
            RectTransform g = ghost.rectTransform;
            g.anchorMin = g.anchorMax = g.pivot = new Vector2(0.5f, 0.5f);
            g.sizeDelta = item.Size;
            ghost.gameObject.SetActive(true);
            hoverRing.gameObject.SetActive(false);
            host.SetCursor(true, true);
            DragTo(e.position);
        }

        internal void Drag(NcMapItem item, PointerEventData e)
        {
            if (dragging == item && !dragCancelled)
            {
                DragTo(e.position);
            }
        }

        /// <summary>Moves the ghost to a screen point and judges the hex under it (tests call it directly).</summary>
        public void DragTo(Vector2 screen)
        {
            if (dragging == null)
            {
                return;
            }
            Vector2 local = LocalOf(screen);
            ghost.rectTransform.anchoredPosition = local;
            HexPos hex = HexAt(local);
            string why = null;
            bool same = hex == dragging.Hex;
            if (!same)
            {
                why = ColonyStarmap.OnMap(hex, radius) ? host.Service.CanPlace(shown, hex, dragging.IsPoi, dragging.Index) : ColonyText.HexOffMap;
            }
            dragTarget = hex;
            dragValid = why == null && !same;
            bool show = ColonyStarmap.OnMap(hex, radius) && !same;
            targetRing.gameObject.SetActive(show);
            if (show)
            {
                targetRing.sprite = why == null ? NcGlyphs.HexRing : NcGlyphs.HexDashed;
                targetRing.color = why == null ? Color.white : UiPalette.Bad;
                PlaceCentred(targetRing.rectTransform, Centre(hex), HexImage);
            }
            reasonBack.gameObject.SetActive(why != null && !same);
            if (why != null && !same)
            {
                UiKit.SetText(reason, why);
                float w = Mathf.Min(320f, UiText.Width(reason) + 14f);
                reasonBack.anchorMin = reasonBack.anchorMax = new Vector2(0.5f, 0.5f);
                reasonBack.pivot = new Vector2(0f, 1f);
                reasonBack.sizeDelta = new Vector2(w, 20f);
                Rect r = area.rect;
                float x = Mathf.Min(local.x + 14f, r.xMax - w - 4f);
                float y = Mathf.Max(local.y - 14f, r.yMin + 24f);
                reasonBack.anchoredPosition = new Vector2(x, y);
            }
        }

        internal void EndDrag(NcMapItem item, PointerEventData e)
        {
            if (dragging != item)
            {
                return;
            }
            bool apply = !dragCancelled && dragValid && dragTarget.HasValue;
            HexPos target = dragTarget ?? item.Hex;
            FinishDrag();
            if (apply)
            {
                host.MoveObject(item.IsPoi, item.Index, target);
            }
        }

        /// <summary>Esc during a drag: the object stays.</summary>
        public void CancelDrag()
        {
            if (dragging != null)
            {
                dragCancelled = true;
                FinishDrag();
            }
        }

        /// <summary>Test entry: drags an object to a hex through the same judging and drop path.</summary>
        public bool TestDrag(bool poi, int index, HexPos hex)
        {
            NcMapItem item = Item(poi, index);
            if (item == null)
            {
                return false;
            }
            dragging = item;
            dragCancelled = false;
            Vector3 world = hexLayer.TransformPoint(Centre(hex));
            DragTo(RectTransformUtility.WorldToScreenPoint(host.Cam, world));
            bool valid = dragValid;
            HexPos target = dragTarget ?? item.Hex;
            FinishDrag();
            if (valid)
            {
                host.MoveObject(poi, index, target);
            }
            return valid;
        }

        private void FinishDrag()
        {
            if (dragging != null && dragging.Image != null)
            {
                dragging.Image.canvasRenderer.SetAlpha(1f);
            }
            dragging = null;
            dragTarget = null;
            ghost.gameObject.SetActive(false);
            targetRing.gameObject.SetActive(false);
            reasonBack.gameObject.SetActive(false);
            host.SetCursor(pointerInside, false);
        }

        private void OnDisable()
        {
            if (dragging != null)
            {
                CancelDrag();
            }
            panning = false;
        }
    }

    /// <summary>One object on the starmap (pooled).</summary>
    internal sealed class NcMapItem : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public Image Image;
        public bool IsPoi;
        public int Index;
        public HexPos Hex;
        private NcStarmap map;

        public Vector2 Size => ((RectTransform)transform).sizeDelta;

        public void Bind(NcStarmap owner, bool poi, int index, HexPos hex, Sprite sprite, Vector2 centre, float size, string tooltip)
        {
            map = owner;
            IsPoi = poi;
            Index = index;
            Hex = hex;
            Image.sprite = sprite;
            Image.color = Color.white;
            Image.canvasRenderer.SetAlpha(1f);
            RectTransform rt = (RectTransform)transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = centre;
            rt.sizeDelta = new Vector2(size, size);
            UiKit.Tip(gameObject, tooltip);
        }

        public void OnPointerEnter(PointerEventData e) => Safe(() => map.ItemEnter(this));

        public void OnPointerExit(PointerEventData e) => Safe(() => map.ItemExit(this));

        public void OnPointerClick(PointerEventData e)
        {
            if (!e.dragging)
            {
                Safe(() => map.ItemClick(this, e));
            }
        }

        public void OnBeginDrag(PointerEventData e) => Safe(() => map.BeginDrag(this, e));

        public void OnDrag(PointerEventData e) => Safe(() => map.Drag(this, e));

        public void OnEndDrag(PointerEventData e) => Safe(() => map.EndDrag(this, e));

        private static void Safe(System.Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Log.WarnOnce("NewColony.Ui.MapItem", ex);
            }
        }
    }
    /// <summary>
    /// Starmap cells with their border drawn in: a near-black rim (the sprite's dark pixels times the cell tint) around
    /// the cell colour, so the honeycomb reads like the game's own starmap. Neighbouring rims add up to the visible line,
    /// about 12 % of a cell's size, never thinner than 1.2 or thicker than 2.6 stage units (readable at radius 40, not
    /// heavy at radius 6). A few rim widths are made once and kept.
    /// </summary>
    internal static class NcHexCells
    {
        private const int Size = 128;
        private static readonly Dictionary<int, Sprite> cache = new Dictionary<int, Sprite>();

        /// <param name="scale">The cell's circumradius in stage units.</param>
        public static Sprite For(float scale)
        {
            float line = Mathf.Clamp(scale * 0.12f, 1.2f, 2.6f);
            // Each cell draws half the line; as a share of the circumradius, in steps of 1 %.
            int percent = Mathf.Clamp(Mathf.RoundToInt(100f * line / 2f / Mathf.Max(scale, 0.1f)), 2, 40);
            if (!cache.TryGetValue(percent, out Sprite sprite) || sprite == null)
            {
                sprite = Make(percent / 100f);
                cache[percent] = sprite;
            }
            return sprite;
        }

        private static Sprite Make(float rim)
        {
            // Same footprint as NcGlyphs.Hex: circumradius 7.7/16 of the image, pointy top.
            float outer = Size * 7.7f / 16f;
            float inRadius = outer * Mathf.Sqrt(3f) / 2f;
            float innerIn = inRadius - rim * outer;
            Color32[] pixels = new Color32[Size * Size];
            Color32 dark = new Color32(64, 64, 72, 255);
            for (int py = 0; py < Size; py++)
            {
                for (int px = 0; px < Size; px++)
                {
                    float x = px + 0.5f - Size / 2f;
                    float y = py + 0.5f - Size / 2f;
                    // Distance to the hexagon's sides along its three side normals (0°, 60°, 120°: flat left and right).
                    float d = Mathf.Max(Mathf.Abs(x), Mathf.Max(Mathf.Abs(0.5f * x + 0.8660254f * y), Mathf.Abs(-0.5f * x + 0.8660254f * y)));
                    float coverage = Mathf.Clamp01(inRadius - d + 0.5f);
                    float fill = Mathf.Clamp01(innerIn - d + 0.5f);
                    byte r = (byte)Mathf.RoundToInt(Mathf.Lerp(dark.r, 255f, fill));
                    byte g = (byte)Mathf.RoundToInt(Mathf.Lerp(dark.g, 255f, fill));
                    byte b = (byte)Mathf.RoundToInt(Mathf.Lerp(dark.b, 255f, fill));
                    pixels[py * Size + px] = new Color32(r, g, b, (byte)Mathf.RoundToInt(255f * coverage));
                }
            }
            Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
