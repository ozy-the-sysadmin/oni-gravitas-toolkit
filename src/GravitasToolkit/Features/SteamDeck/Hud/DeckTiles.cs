using GravitasToolkit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.SteamDeck.Hud
{
    /// <summary>
    /// The three buttons in the bottom corners: Build (L5) on the left, Overlays (R4) and Tools (X) on the right. Each
    /// has its glyph (underlined: it also has a hold) and a label naming what is on (the overlay, the tool in hand); the
    /// small corner badge says where the next tap goes (R4: the overlay it swaps to; X: the last tool picked). Dimmed
    /// while a management screen is open, gone under the Starmap. Touch: Build and Tools open their wheels, Overlays
    /// does what an R4 tap does.
    /// </summary>
    internal static class DeckTiles
    {
        private const float LabelTop = 762f;

        private static CanvasGroup group;
        private static RectTransform layer;
        private static GlyphBadge buildBadge, overlayBadge, toolBadge;
        private static Image overlayInner, overlayIcon, overlaySwap, toolFill, toolIcon, toolLast;
        private static Image layersIcon;
        private static LocText overlayLabel, toolLabel;
        private static RectTransform overlayPill, toolPill;

        private static HashedString shownMode = HashedString.Invalid;
        private static InterfaceTool shownTool;
        private static bool shownAny;
        private static float shownAlpha = -1f;

        internal static void Build(RectTransform root)
        {
            layer = UiKit.Fill(root, "Tiles");
            group = layer.gameObject.AddComponent<CanvasGroup>();
            Vector2 size = DeckHud.Size;
            float bottom = size.y;

            // Build, bottom left.
            RectTransform build = Tile(layer, "Build", 20f, bottom - 92f, 64f, 62f, OpenBuildWheel);
            Image buildArt = UiKit.Image(DeckLook.Box(build, "Icon", 12f, 9f, 40f, 40f), Color.white,
                UiArt.Named("icon_archetype_build|icon_errand_build"));
            buildArt.preserveAspect = true;
            buildBadge = DeckLook.Badge(layer, global::Action.ManageResources, 72f, bottom - 88f, true);
            Label(layer, DeckText.HOLD_BUILD, 52f, bottom, out _);

            // Overlays and Tools, bottom right.
            RectTransform overlays = Tile(layer, "Overlays", size.x - 188f, bottom - 94f, 62f, 58f, OverlayTap);
            overlayInner = DeckLook.Plate(DeckLook.Box(overlays, "Inner", 11f, 8f, 40f, 40f), new Color(0f, 0f, 0f, 0f));
            layersIcon = UiKit.Image(DeckLook.Box(overlays, "Layers", 16f, 13f, 30f, 30f), DeckLook.Soft, LayersSprite);
            overlayIcon = UiKit.Image(DeckLook.Box(overlays, "Icon", 15f, 12f, 32f, 32f), Color.white);
            overlayIcon.preserveAspect = true;
            overlaySwap = SmallBadge(overlays, "Swap", 1f, 31f);
            overlayBadge = DeckLook.Badge(layer, global::Action.RotateBuilding, size.x - 134f, bottom - 90f, true);
            overlayPill = Label(layer, DeckText.HOLD_OVERLAYS, size.x - 157f, bottom, out overlayLabel);

            RectTransform tools = Tile(layer, "Tools", size.x - 94f, bottom - 98f, 76f, 70f, OpenToolsWheel);
            toolFill = UiKit.Image(DeckLook.Box(tools, "Fill", 9f, 6f, 58f, 58f), DeckLook.Magenta, Diamond);
            toolFill.enabled = false;
            Image dig = UiKit.Image(DeckLook.Box(tools, "Art", 8f, 5f, 60f, 60f), Color.white, UiArt.Named("icon_action_dig"));
            dig.preserveAspect = true;
            toolIcon = UiKit.Image(DeckLook.Box(tools, "Icon", 24f, 21f, 28f, 28f), Color.white);
            toolIcon.preserveAspect = true;
            toolIcon.enabled = false;
            toolLast = SmallBadge(tools, "Last", 1f, 39f);
            toolBadge = DeckLook.Badge(layer, global::Action.Dig, size.x - 28f, bottom - 96f, true);
            toolPill = Label(layer, DeckText.HOLD_TOOLS, size.x - 61f, bottom, out toolLabel);

            shownMode = HashedString.Invalid;
            shownTool = null;
            shownAny = false;
            shownAlpha = -1f;
            Refresh();
        }

        private static RectTransform Tile(Transform parent, string name, float x, float y, float w, float h, System.Action click)
        {
            RectTransform rt = DeckLook.Box(parent, name, x, y, w, h);
            Image frame = DeckLook.Plate(rt, UiPalette.Hex(0x3e4352), true);
            Image rim = UiKit.Image(UiKit.Fill(rt, "Rim"), new Color(0f, 0f, 0f, 0.6f), UiGlyphs.Outline);
            rim.type = Image.Type.Sliced;
            Button button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = frame;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() =>
            {
                try
                {
                    click();
                }
                catch (System.Exception e)
                {
                    Log.WarnOnce("SteamDeck.TileClick." + name, e);
                }
            });
            return rt;
        }

        /// <summary>The label pill under a button, centred on <paramref name="cx"/>.</summary>
        private static RectTransform Label(Transform parent, string text, float cx, float bottom, out LocText label)
        {
            RectTransform pill = DeckLook.Box(parent, "Label", cx - 40f, bottom - 38f, 80f, 22f);
            DeckLook.Plate(pill, DeckLook.LabelPill);
            label = DeckLook.Text(UiKit.Fill(pill, "Text"), text, true, 16, Color.white, false, TextAlignmentOptions.Center);
            Fit(pill, label);
            return pill;
        }

        private static void Fit(RectTransform pill, LocText label)
        {
            float centre = pill.anchoredPosition.x + pill.sizeDelta.x / 2f;
            float w = Mathf.Max(56f, UiText.Width(label) + 20f);
            pill.anchoredPosition = new Vector2(centre - w / 2f, pill.anchoredPosition.y);
            pill.sizeDelta = new Vector2(w, 22f);
        }

        private static Image SmallBadge(Transform parent, string name, float x, float y)
        {
            RectTransform rt = DeckLook.Box(parent, name, x, y, 18f, 18f);
            DeckLook.Plate(rt, DeckLook.BadgeFill);
            Image icon = UiKit.Image(DeckLook.Box(rt, "Icon", 2f, 2f, 14f, 14f), Color.white);
            icon.preserveAspect = true;
            rt.gameObject.SetActive(false);
            return icon;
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

        /// <summary>A crossed-out eye: the next R4 tap turns the overlay off.</summary>
        private static Sprite EyeOff => UiGlyphs.Make("DeckEyeOff", p =>
        {
            p.Arc(8f, 11f, 6.5f, 200f, 340f, 1.4f);
            p.Arc(8f, 5f, 6.5f, 20f, 160f, 1.4f);
            p.Disc(8f, 8f, 2.2f);
            p.Line(2.5f, 13.5f, 13.5f, 2.5f, 1.6f);
        });

        // ---- What touch does ----

        private static void OpenBuildWheel()
        {
            if (DeckInput.Mode == null)
            {
                IDeckMode wheel = DeckWheels.ForButton(global::Action.ManageResources, tapped: true);
                if (wheel != null)
                {
                    DeckInput.Open(wheel);
                }
            }
        }

        private static void OpenToolsWheel()
        {
            if (DeckInput.Mode == null)
            {
                IDeckMode wheel = DeckWheels.ForButton(global::Action.Dig, tapped: true);
                if (wheel != null)
                {
                    DeckInput.Open(wheel);
                }
            }
        }

        private static void OverlayTap()
        {
            DeckOverlays.Tap();
        }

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
            InterfaceTool tool = DeckHud.ToolInHand;
            if (mode == shownMode && tool == shownTool && shownAny)
            {
                return;
            }
            shownAny = true;
            shownMode = mode;
            shownTool = tool;

            bool on = mode != OverlayModes.None.ID;
            bool toolsOverlay = on && tool != null && DeckOverlays.ToolBrought(tool, mode);
            Sprite icon = on ? DeckOverlays.Icon(mode) : null;
            overlayInner.color = on && !toolsOverlay ? DeckLook.Magenta : new Color(0f, 0f, 0f, 0f);
            overlayIcon.sprite = icon;
            overlayIcon.enabled = on && !toolsOverlay && icon != null;
            layersIcon.enabled = !overlayIcon.enabled;
            string overlayName = on ? DeckOverlays.Name(mode) : (string)DeckText.HOLD_OVERLAYS;
            string toolName = tool != null ? DeckOverlays.ToolName(tool) : (string)DeckText.HOLD_TOOLS;
            if (toolsOverlay && overlayName == toolName)
            {
                overlayName = string.Format(DeckText.OVERLAY_OF, overlayName);
            }
            UiKit.SetText(overlayLabel, overlayName);
            Fit(overlayPill, overlayLabel);

            Sprite swap = DeckOverlays.SwapIcon(mode, out bool turnsOff);
            overlaySwap.transform.parent.gameObject.SetActive(!toolsOverlay && (swap != null || turnsOff));
            overlaySwap.sprite = turnsOff ? EyeOff : swap;

            toolFill.enabled = tool != null;
            Sprite toolSprite = tool != null ? DeckOverlays.ToolIcon(tool) : null;
            toolIcon.sprite = toolSprite;
            toolIcon.enabled = toolSprite != null;
            UiKit.SetText(toolLabel, toolName);
            Fit(toolPill, toolLabel);
            Sprite last = DeckOverlays.LastToolIcon;
            toolLast.sprite = last;
            toolLast.transform.parent.gameObject.SetActive(last != null && tool == null);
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
            buildBadge = overlayBadge = toolBadge = null;
        }
    }
}
