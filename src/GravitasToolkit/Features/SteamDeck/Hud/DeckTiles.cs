using GravitasToolkit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features.SteamDeck.Hud
{
    /// <summary>
    /// The three buttons in the bottom corners, close to the screen's edges: Build (Y) on the left, Overlays (R4) and
    /// Tools (X) on the right. Each shows what its tap brings back, by its own icon and name: the last building, the
    /// last overlay, the last tool (the button's own icon and name before any was used); a magenta plate when that
    /// overlay or tool is on now. The glyph sits on the top corner (underlined: it also has a hold). Dimmed while a
    /// management screen is open, gone under the Starmap. Touch does what the button does: a tap its tap, a hold its wheel
    /// (left open for the finger). Sized for a finger.
    /// </summary>
    internal static class DeckTiles
    {
        /// <summary>The room kept to the screen's edges.</summary>
        private const float Edge = 8f;
        private const float TileSize = 80f;
        private const float LabelHeight = 22f;
        private const float Gap = 12f;
        private const float IconSize = 50f;
        private const float HoldSeconds = 0.35f;

        private static CanvasGroup group;
        private static RectTransform layer;
        private static RectTransform buildTile;
        private static GlyphBadge buildBadge, overlayBadge, toolBadge;
        private static Image buildIcon, overlayFill, overlayIcon, toolFill, toolIcon;
        private static LocText buildLabel, overlayLabel, toolLabel;
        private static RectTransform buildPill, overlayPill, toolPill;
        private static Sprite buildArt, layersArt, digArt;
        private static readonly Vector3[] corners = new Vector3[4];

        private static HashedString shownMode = HashedString.Invalid;
        private static HashedString shownLast = HashedString.Invalid;
        private static InterfaceTool shownTool;
        private static ToolMenu.ToolInfo shownLastTool;
        private static BuildingDef shownBuilding;
        private static bool shownAny;
        private static float shownAlpha = -1f;

        /// <summary>The tiles' top edge in screen pixels (0: not shown), for a panel that must stay clear of them.</summary>
        internal static float TopOnScreen
        {
            get
            {
                if (buildTile == null || group == null || group.alpha <= 0f)
                {
                    return 0f;
                }
                buildTile.GetWorldCorners(corners);
                return corners[1].y;
            }
        }

        internal static void Build(RectTransform root)
        {
            layer = UiKit.Fill(root, "Tiles");
            group = layer.gameObject.AddComponent<CanvasGroup>();
            // Two corner bands anchored to the bottom: the tiles stay in the corners whatever the layer's size.
            RectTransform left = Corner(layer, "Left", 0f);
            RectTransform right = Corner(layer, "Right", 1f);
            float labelTop = BandHeight - Edge - LabelHeight;
            float tileTop = labelTop - 2f - TileSize;
            buildArt = UiArt.Named("icon_archetype_build|icon_errand_build");
            layersArt = LayersSprite;
            digArt = UiArt.Named("icon_action_dig");

            float buildX = Edge;
            buildTile = Tile(left, "Build", buildX, tileTop, global::Action.BuildingCancel);
            buildIcon = Icon(buildTile);
            buildBadge = DeckLook.Badge(left, global::Action.BuildingCancel, buildX + TileSize - 6f, tileTop + 4f);
            buildPill = Label(left, DeckText.HOLD_BUILD, buildX + TileSize / 2f, labelTop, out buildLabel);

            float toolX = BandWidth - Edge - TileSize;
            float overlayX = toolX - Gap - TileSize;
            RectTransform overlays = Tile(right, "Overlays", overlayX, tileTop, global::Action.RotateBuilding);
            overlayFill = DeckLook.Plate(DeckLook.Box(overlays, "Fill", 6f, 6f, TileSize - 12f, TileSize - 12f), DeckLook.Magenta);
            overlayIcon = Icon(overlays);
            overlayBadge = DeckLook.Badge(right, global::Action.RotateBuilding, overlayX + TileSize - 6f, tileTop + 4f);
            overlayPill = Label(right, DeckText.HOLD_OVERLAYS, overlayX + TileSize / 2f, labelTop, out overlayLabel);

            RectTransform tools = Tile(right, "Tools", toolX, tileTop, global::Action.Dig);
            toolFill = UiKit.Image(DeckLook.Box(tools, "Fill", 4f, 4f, TileSize - 8f, TileSize - 8f), DeckLook.Magenta, Diamond);
            toolIcon = Icon(tools);
            toolBadge = DeckLook.Badge(right, global::Action.Dig, toolX + TileSize - 6f, tileTop + 4f);
            toolPill = Label(right, DeckText.HOLD_TOOLS, toolX + TileSize / 2f, labelTop, out toolLabel);

            shownMode = shownLast = HashedString.Invalid;
            shownTool = null;
            shownLastTool = null;
            shownBuilding = null;
            shownAny = false;
            shownAlpha = -1f;
            Refresh();
        }

        private const float BandWidth = 460f;
        private const float BandHeight = Edge + LabelHeight + 2f + TileSize;

        /// <summary>A band at the layer's bottom-left (<paramref name="side"/> 0) or bottom-right (1) corner.</summary>
        private static RectTransform Corner(RectTransform parent, string name, float side)
        {
            RectTransform band = UiKit.Rect(parent, name);
            band.anchorMin = band.anchorMax = band.pivot = new Vector2(side, 0f);
            band.anchoredPosition = Vector2.zero;
            band.sizeDelta = new Vector2(BandWidth, BandHeight);
            return band;
        }

        private static Image Icon(RectTransform tile)
        {
            float inset = (TileSize - IconSize) / 2f;
            Image icon = UiKit.Image(DeckLook.Box(tile, "Icon", inset, inset, IconSize, IconSize), Color.white);
            icon.preserveAspect = true;
            return icon;
        }

        private static RectTransform Tile(Transform parent, string name, float x, float y, global::Action button)
        {
            RectTransform rt = DeckLook.Box(parent, name, x, y, TileSize, TileSize);
            DeckLook.Plate(rt, UiPalette.Hex(0x3e4352), true);
            Image rim = UiKit.Image(UiKit.Fill(rt, "Rim"), new Color(0f, 0f, 0f, 0.6f), UiGlyphs.Outline);
            rim.type = Image.Type.Sliced;
            rt.gameObject.AddComponent<TileTouch>().Button = button;
            return rt;
        }

        /// <summary>A touch on a tile: a tap or, once held <see cref="HoldSeconds"/>, a hold of its button.</summary>
        private sealed class TileTouch : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
        {
            public global::Action Button;
            private float downAt = -1f;

            public void OnPointerDown(PointerEventData data)
            {
                downAt = Time.unscaledTime;
            }

            public void OnPointerUp(PointerEventData data)
            {
                if (downAt >= 0f)
                {
                    downAt = -1f;
                    Run(false);
                }
            }

            public void OnPointerExit(PointerEventData data)
            {
                downAt = -1f;
            }

            private void Update()
            {
                if (downAt >= 0f && Time.unscaledTime - downAt >= HoldSeconds)
                {
                    downAt = -1f;
                    Run(true);
                }
            }

            private void Run(bool held)
            {
                try
                {
                    Pressed(Button);
                    DeckInput.Touched(Button, held);
                }
                catch (System.Exception e)
                {
                    Log.WarnOnce("SteamDeck.TileTouch." + Button, e);
                }
            }
        }

        /// <summary>The label pill under a button, centred on <paramref name="cx"/>, kept on the screen.</summary>
        private static RectTransform Label(Transform parent, string text, float cx, float top, out LocText label)
        {
            RectTransform pill = DeckLook.Box(parent, "Label", cx - 40f, top, 80f, LabelHeight);
            DeckLook.Plate(pill, DeckLook.LabelPill);
            label = DeckLook.Text(UiKit.Fill(pill, "Text"), text, true, 16, Color.white, false, TextAlignmentOptions.Center);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            Fit(pill, label, cx);
            return pill;
        }

        /// <summary>The pill fits its name (at most 150 wide, the rest cut), centred on the button but never past the screen's edge.</summary>
        private static void Fit(RectTransform pill, LocText label, float cx)
        {
            float w = Mathf.Clamp(UiText.Width(label) + 20f, 56f, 150f);
            float x = Mathf.Clamp(cx - w / 2f, Edge, BandWidth - Edge - w);
            pill.anchoredPosition = new Vector2(x, pill.anchoredPosition.y);
            pill.sizeDelta = new Vector2(w, LabelHeight);
        }

        private static readonly float[] LayerTop = { 8f, 1.5f, 14.5f, 5f, 8f, 8.5f, 1.5f, 5f };
        private static readonly float[] DiamondShape = { 8f, 0.5f, 15.5f, 8f, 8f, 15.5f, 0.5f, 8f };

        /// <summary>Three stacked layers: the Overlays button when none is on.</summary>
        private static Sprite LayersSprite => UiGlyphs.Make("DeckLayers", p =>
        {
            p.Fill(LayerTop);
            p.Poly(1.4f, 1.5f, 8.5f, 8f, 12f, 14.5f, 8.5f);
            p.Poly(1.4f, 1.5f, 11.5f, 8f, 15f, 14.5f, 11.5f);
        });

        private static Sprite Diamond => UiGlyphs.Make("DeckDiamond", p => p.Fill(DiamondShape));

        // ---- Each frame ----

        public static void Tick()
        {
            if (layer == null)
            {
                return;
            }
            Refresh();
        }

        private static void Refresh()
        {
            ManagementMenu menu = ManagementMenu.Instance;
            bool starmap = menu != null && (menu.IsScreenOpen(menu.clusterMapScreen) || menu.IsScreenOpen(menu.starmapScreen));
            float alpha = starmap ? 0f : DeckHud.ScreenOpen ? 0.55f : 1f;
            if (!Mathf.Approximately(alpha, shownAlpha))
            {
                shownAlpha = alpha;
                group.alpha = alpha;
                group.blocksRaycasts = alpha > 0f;
            }

            HashedString mode = OverlayScreen.Instance != null ? OverlayScreen.Instance.mode : OverlayModes.None.ID;
            HashedString last = DeckOverlays.HasLast ? DeckOverlays.Last : HashedString.Invalid;
            InterfaceTool tool = DeckHud.ToolInHand;
            ToolMenu.ToolInfo lastTool = DeckOverlays.HasLastTool ? DeckOverlays.LastTool : null;
            // The building in hand even when the menu does not offer it (an L4 copy of one not researched yet).
            BuildingDef building = DeckHud.DefInHand ?? DeckWheels.LastShown();
            if (shownAny && mode == shownMode && last == shownLast && tool == shownTool && lastTool == shownLastTool && building == shownBuilding)
            {
                return;
            }
            shownAny = true;
            shownMode = mode;
            shownLast = last;
            shownTool = tool;
            shownLastTool = lastTool;
            shownBuilding = building;

            buildIcon.sprite = building != null ? DeckWheels.BuildingSprite(building) : buildArt;
            Show(buildPill, buildLabel, building != null ? UiText.Plain(building.Name) : (string)DeckText.HOLD_BUILD);

            // A tool that brings its own overlay (Priorities, Germs, Harvest) shows on the Tools button alone.
            bool on = DeckOverlays.Usable(mode) && !DeckOverlays.ToolBrought(tool, mode);
            HashedString overlay = on ? mode : last;
            bool any = DeckOverlays.Usable(overlay);
            overlayFill.enabled = on;
            Sprite overlaySprite = any ? DeckOverlays.Icon(overlay) : null;
            overlayIcon.sprite = overlaySprite ?? layersArt;
            overlayIcon.color = overlaySprite != null ? Color.white : DeckLook.Soft;
            Show(overlayPill, overlayLabel, any ? DeckOverlays.Name(overlay) : (string)DeckText.HOLD_OVERLAYS);

            toolFill.enabled = tool != null;
            Sprite toolSprite = tool != null ? DeckOverlays.ToolIcon(tool) : lastTool != null ? Assets.GetSprite(lastTool.icon) : null;
            toolIcon.sprite = toolSprite ?? digArt;
            string toolName = tool != null ? DeckOverlays.ToolName(tool) : lastTool != null ? UiText.Plain(lastTool.text) : (string)DeckText.HOLD_TOOLS;
            Show(toolPill, toolLabel, toolName);
        }

        private static void Show(RectTransform pill, LocText label, string text)
        {
            UiKit.SetText(label, text);
            Fit(pill, label, Centre(pill));
        }

        /// <summary>The centre of the button a pill belongs to.</summary>
        private static float Centre(RectTransform pill)
        {
            if (pill == buildPill)
            {
                return Edge + TileSize / 2f;
            }
            float toolX = BandWidth - Edge - TileSize;
            return pill == toolPill ? toolX + TileSize / 2f : toolX - Gap - TileSize / 2f;
        }

        /// <summary>A button a tile names was pressed: its badge swells.</summary>
        public static void Pressed(global::Action action)
        {
            foreach (GlyphBadge badge in new[] { buildBadge, overlayBadge, toolBadge })
            {
                if (badge != null && badge.Action == action)
                {
                    badge.Pressed();
                }
            }
        }

        public static void Forget()
        {
            layer = null;
            group = null;
            buildTile = null;
            buildBadge = overlayBadge = toolBadge = null;
        }
    }
}
