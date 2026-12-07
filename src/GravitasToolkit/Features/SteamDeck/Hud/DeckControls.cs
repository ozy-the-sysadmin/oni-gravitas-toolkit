using System.Collections.Generic;
using GravitasToolkit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Key = GravitasToolkit.Features.SteamDeck.Hud.DeckControlsTable.Key;
using Tab = GravitasToolkit.Features.SteamDeck.Hud.DeckControlsTable.Tab;

namespace GravitasToolkit.Features.SteamDeck.Hud
{
    /// <summary>
    /// The Deck controls page, opened from the pause menu's "Deck controls" row on the tab for what the player was doing:
    /// a drawing of the Deck with every input named by what it does there (<see cref="DeckControlsTable"/>). L1 / R1 change
    /// tab, D-pad down opens the tab's sub-block (Placing: the material table; Panels: the alert jump) and up closes it,
    /// B closes the sub-block then the page; touch works on the tabs, the block and Done. Laid out at 1280 × 800 and scaled
    /// to the screen, whatever the interface size.
    /// </summary>
    internal static class DeckControls
    {
        private const float Width = 1180f, Height = 732f;
        /// <summary>The drawing's origin in the window (the mock's coordinates).</summary>
        private const float Ox = 290f, Oy = 246f;

        private static readonly Color WindowFill = new Color32(204, 204, 204, 255);
        private static readonly Color TitleFill = new Color32(127, 61, 94, 255);
        private static readonly Color Pink = new Color32(135, 69, 102, 255);
        private static readonly Color TabFill = new Color32(62, 67, 87, 255);
        private static readonly Color Ink = UiPalette.Hex(0x1c1c1c);
        private static readonly Color InkSoft = UiPalette.Hex(0x3a3a3a);
        private static readonly Color Stroke = new Color32(28, 30, 38, 255);
        private static readonly Color Leader = new Color32(90, 90, 98, 255);
        private static readonly Color Dark = new Color32(40, 43, 56, 255);
        private static readonly Color Mid = new Color32(98, 104, 124, 255);
        private static readonly Color ScreenFill = new Color32(20, 22, 28, 255);

        /// <summary>Leader anchors on the drawing, per input (the mock's LEFT and RIGHT tables).</summary>
        private static readonly Vector2[] Anchors =
        {
            new Vector2(90, 10), new Vector2(90, 24), new Vector2(148, 57), new Vector2(60, 115), new Vector2(128, 102),
            new Vector2(111, 193), new Vector2(117, 244), new Vector2(160, 337), new Vector2(164, 375),
            new Vector2(510, 10), new Vector2(510, 24), new Vector2(452, 57), new Vector2(540, 93), new Vector2(518, 115),
            new Vector2(562, 115), new Vector2(540, 137), new Vector2(472, 102), new Vector2(489, 193), new Vector2(483, 244),
            new Vector2(440, 337), new Vector2(436, 375),
        };

        private static RectTransform root;
        private static RectTransform window;
        private static RectTransform page;
        private static RectTransform done;
        private static PauseScreen pause;
        private static Tab tab;
        private static Tab remembered;
        private static float rememberedAt = -100f;
        private const float RememberSeconds = 3f;

        public static bool IsOpen => root != null;

        /// <summary>The tab shown (a sub-block when one is open).</summary>
        internal static Tab Shown => tab;

        /// <summary>Notes what the player is doing as the pause menu opens: the page opens on that tab.</summary>
        public static void Remember()
        {
            // Menu first drops what is in hand or closes what is open (the game's Escape), and only a later press opens
            // the pause menu: a press soon after keeps what the first one saw.
            Tab now = Situation();
            if (now != Tab.World || Time.unscaledTime - rememberedAt > RememberSeconds)
            {
                remembered = now;
            }
            rememberedAt = Time.unscaledTime;
        }

        internal static Tab Situation()
        {
            IDeckMode mode = DeckInput.Mode;
            if (mode is WheelMode)
            {
                return Tab.Wheel;
            }
            if (mode is DeckFocus)
            {
                return Tab.Focus;
            }
            if (mode is DeckFocus)
            {
                return Tab.Focus;
            }
            if (mode != null)
            {
                return Tab.Panels;
            }
            if (DeckHud.ScreenOpen)
            {
                return Tab.Screen;
            }
            InterfaceTool tool = PlayerController.Instance != null ? PlayerController.Instance.ActiveTool : null;
            if (tool is BuildTool || tool is PrebuildTool || tool is BaseUtilityBuildTool)
            {
                return Tab.Placing;
            }
            if (tool is CopySettingsTool)
            {
                return Tab.Copy;
            }
            if (tool != null && !(tool is SelectTool))
            {
                return Tab.Area;
            }
            return DeckHud.Selected ? Tab.Selected : Tab.World;
        }

        // ---- Pause menu ----

        /// <summary>Adds the "Deck controls" row between Options and Colony Summary.</summary>
        public static void AddPauseRow(PauseScreen screen)
        {
            IList<KButtonMenu.ButtonInfo> buttons = screen.buttons;
            if (buttons == null || !SteamDeck.Serves)
            {
                return;
            }
            string summary = STRINGS.UI.FRONTEND.PAUSE_SCREEN.COLONY_SUMMARY;
            int at = buttons.Count;
            for (int i = 0; i < buttons.Count; i++)
            {
                if (buttons[i] != null && buttons[i].text == summary)
                {
                    at = i;
                    break;
                }
            }
            List<KButtonMenu.ButtonInfo> list = new List<KButtonMenu.ButtonInfo>(buttons);
            list.Insert(at, new KButtonMenu.ButtonInfo(DeckText.CONTROLS_ROW, global::Action.NumActions, () => Open(remembered)));
            screen.buttons = list.ToArray();
        }

        private static ColorStyleSetting rowStyle;

        /// <summary>Paints the row magenta once the pause menu has made its buttons.</summary>
        public static void PaintPauseRow(KButtonMenu menu)
        {
            if (!(menu is PauseScreen) || menu.buttons == null || menu.buttonObjects == null)
            {
                return;
            }
            string row = DeckText.CONTROLS_ROW;
            for (int i = 0; i < menu.buttons.Count && i < menu.buttonObjects.Length; i++)
            {
                if (menu.buttons[i] == null || menu.buttons[i].text != row || menu.buttonObjects[i] == null)
                {
                    continue;
                }
                KButton button = menu.buttonObjects[i].GetComponent<KButton>();
                KImage image = button != null ? button.bgImage : null;
                if (image == null || image.colorStyleSetting == null)
                {
                    return;
                }
                if (rowStyle == null)
                {
                    rowStyle = Object.Instantiate(image.colorStyleSetting);
                    rowStyle.inactiveColor = Pink;
                    rowStyle.activeColor = new Color32(150, 80, 115, 255);
                    rowStyle.hoverColor = new Color32(160, 88, 124, 255);
                }
                image.colorStyleSetting = rowStyle;
                image.ApplyColorStyleSetting();
            }
        }

        // ---- Window ----

        public static void Open(Tab start)
        {
            Close();
            pause = PauseScreen.Instance != null && PauseScreen.Instance.gameObject.activeInHierarchy ? PauseScreen.Instance : null;
            Transform parent = pause != null && pause.transform.parent != null ? pause.transform.parent
                : GameScreenManager.Instance != null ? GameScreenManager.Instance.ssOverlayCanvas.transform : null;
            if (parent == null)
            {
                return;
            }
            root = UiKit.Fill(parent, "GravitasToolkitDeckControls");
            root.gameObject.layer = parent.gameObject.layer;
            root.SetAsLastSibling();
            // In front of the Deck HUD, which sits on the game's overlay canvas.
            Canvas own = root.gameObject.AddComponent<Canvas>();
            own.overrideSorting = true;
            own.sortingOrder = 1000;
            root.gameObject.AddComponent<GraphicRaycaster>();
            // Blocks clicks to what is under the page.
            UiKit.Image(root, new Color(0f, 0f, 0f, 0.55f), null, true);
            RectTransform frame = UiKit.Rect(root, "Frame");
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0.5f, 0.5f);
            frame.sizeDelta = new Vector2(1280f, 800f);
            frame.anchoredPosition = Vector2.zero;
            Rect area = root.rect;
            float scale = area.width > 1f && area.height > 1f ? Mathf.Min(area.width / 1280f, area.height / 800f) : 1f;
            frame.localScale = new Vector3(scale, scale, 1f);
            window = DeckLook.Box(frame, "Window", 50f, 34f, Width, Height);
            UiKit.Image(DeckLook.Box(window, "Shadow", -4f, -2f, Width + 8f, Height + 10f), new Color(0f, 0f, 0f, 0.45f));
            UiKit.Image(UiKit.Fill(window, "Fill"), WindowFill, null, true);
            RectTransform title = DeckLook.Box(window, "TitleBar", 0f, 0f, Width, 26f);
            UiKit.Image(title, TitleFill);
            DeckLook.Text(DeckLook.Box(title, "Title", 12f, 1f, 600f, 24f), DeckText.CONTROLS_TITLE, true, 15, Color.white, true);
            RectTransform close = DeckLook.BoxRight(title, "Close", 4f, 3f, 20f, 20f);
            Image x = UiKit.Image(close, Color.white, UiGlyphs.Close, true);
            x.preserveAspect = true;
            close.gameObject.AddComponent<Button>().onClick.AddListener(Close);
            DeckLook.Text(DeckLook.Box(window, "Heading", 0f, 42f, Width, 32f), DeckText.CONTROLS_HEADING, true, 21, Ink, true,
                TextAlignmentOptions.Center);
            done = DeckLook.BoxBottom(window, "Done", 22f, 8f, 120f, 34f, true);
            DeckLook.Plate(done, TabFill, true);
            DeckLook.Text(done, DeckText.CONTROLS_DONE, true, 15, Color.white, true, TextAlignmentOptions.Center);
            done.gameObject.AddComponent<Button>().onClick.AddListener(Close);
            if (pause != null)
            {
                pause.panelRoot.rectTransform().localScale = Vector3.zero;
            }
            Show(start);
        }

        public static void Close()
        {
            if (root == null)
            {
                return;
            }
            Object.Destroy(root.gameObject);
            root = window = page = done = null;
            if (pause != null && pause.panelRoot != null)
            {
                pause.panelRoot.rectTransform().localScale = Vector3.one;
            }
            pause = null;
        }

        public static void Forget()
        {
            if (root != null)
            {
                Object.Destroy(root.gameObject);
            }
            root = window = page = done = null;
            pause = null;
            remembered = Tab.World;
        }

        /// <summary>Buttons while the page is open; true when swallowed (A and the cursor go on to the page's buttons).</summary>
        public static bool OnButton(global::Action action, bool down)
        {
            if (root == null)
            {
                return false;
            }
            if (pause != null && (pause.gameObject == null || !pause.gameObject.activeInHierarchy))
            {
                // The pause menu went away under the page.
                Close();
                return false;
            }
            if (action == global::Action.MouseLeft)
            {
                return false;
            }
            if (!down)
            {
                return true;
            }
            switch (action)
            {
                case global::Action.ZoomOut:
                case global::Action.ZoomIn:
                    StepTab(action == global::Action.ZoomIn ? 1 : -1);
                    break;
                case global::Action.ManageStarmap:
                    Show(DeckControlsTable.Block(DeckControlsTable.Parent(tab)));
                    break;
                case global::Action.ManageSkills:
                    Show(DeckControlsTable.Parent(tab));
                    break;
                case global::Action.MouseRight:
                    if (tab != DeckControlsTable.Parent(tab))
                    {
                        Show(DeckControlsTable.Parent(tab));
                    }
                    else
                    {
                        Close();
                    }
                    break;
                case global::Action.Escape:
                    Close();
                    break;
            }
            return true;
        }

        private static void StepTab(int step)
        {
            Tab[] tabs = DeckControlsTable.MainTabs;
            int at = System.Array.IndexOf(tabs, DeckControlsTable.Parent(tab));
            Show(tabs[(at + step + tabs.Length) % tabs.Length]);
        }

        private static void Show(Tab next)
        {
            if (window == null)
            {
                return;
            }
            tab = next;
            if (page != null)
            {
                Object.Destroy(page.gameObject);
            }
            page = UiKit.Fill(window, "Page", 0f, 26f, 0f, 0f);
            page.SetSiblingIndex(done.GetSiblingIndex());
            Tabs();
            Drawing();
            Labels();
            Note();
        }

        // ---- Tabs ----

        private static void Tabs()
        {
            Tab current = DeckControlsTable.Parent(tab);
            TextStyleSetting style = UiText.Head(14, Color.white, true);
            List<float> widths = new List<float>();
            float total = 2f * (28f + 8f);
            foreach (Tab t in DeckControlsTable.MainTabs)
            {
                float w = Mathf.Ceil(UiText.Width(DeckControlsTable.Title(t), style)) + 22f;
                widths.Add(w);
                total += w + 6f;
            }
            float x = Mathf.Round((Width - total + 6f) / 2f);
            DeckLook.Badge(page, global::Action.ZoomOut, x + 14f, 62f + 17f, false);
            x += 36f;
            for (int i = 0; i < DeckControlsTable.MainTabs.Length; i++)
            {
                Tab t = DeckControlsTable.MainTabs[i];
                RectTransform rt = DeckLook.Box(page, "Tab" + t, x, 62f, widths[i], 34f);
                if (t == current)
                {
                    UiKit.Image(DeckLook.Box(rt, "Border", -1f, -1f, widths[i] + 2f, 36f), new Color32(95, 45, 70, 255));
                }
                UiKit.Image(UiKit.Fill(rt, "Fill"), t == current ? Pink : TabFill, null, true);
                DeckLook.Text(UiKit.Fill(rt, "Name"), DeckControlsTable.Title(t), true, 14, Color.white, true, TextAlignmentOptions.Center);
                Tab target = t;
                rt.gameObject.AddComponent<Button>().onClick.AddListener(() => Show(target));
                x += widths[i] + 6f;
            }
            DeckLook.Badge(page, global::Action.ZoomIn, x + 8f + 14f - 6f, 62f + 17f, false);
        }

        // ---- The drawing ----

        /// <summary>A rectangle of the drawing at (x, y) from its origin, with the drawing's 2 px dark outline.</summary>
        private static RectTransform Part(string name, float x, float y, float w, float h, Color fill, float ppu = 1f, float stroke = 2f)
        {
            Image back = DeckLook.Plate(DeckLook.Box(page, name + "Stroke", Ox + x - stroke, Oy + y - 26f - stroke, w + 2f * stroke, h + 2f * stroke), Stroke);
            back.pixelsPerUnitMultiplier = ppu;
            RectTransform rt = DeckLook.Box(page, name, Ox + x, Oy + y - 26f, w, h);
            DeckLook.Plate(rt, fill).pixelsPerUnitMultiplier = ppu;
            return rt;
        }

        private static void Disc(string name, float cx, float cy, float r, Color fill)
        {
            UiKit.Image(DeckLook.Box(page, name + "Stroke", Ox + cx - r - 2f, Oy + cy - 26f - r - 2f, 2f * r + 4f, 2f * r + 4f), Stroke, UiGlyphs.Dot);
            UiKit.Image(DeckLook.Box(page, name, Ox + cx - r, Oy + cy - 26f - r, 2f * r, 2f * r), fill, UiGlyphs.Dot);
        }

        private static void Words(string text, float cx, float cy, int size, Color colour, bool head = true, float w = 120f)
        {
            DeckLook.Text(DeckLook.Box(page, "Words", Ox + cx - w / 2f, Oy + cy - 26f - 10f, w, 20f), text, head, size, colour, true,
                TextAlignmentOptions.Center);
        }

        private static void Drawing()
        {
            Part("L2", 52f, 6f, 76f, 16f, new Color32(48, 52, 66, 255));
            Part("R2", 472f, 6f, 76f, 16f, new Color32(48, 52, 66, 255));
            Part("L1", 40f, 20f, 100f, 12f, new Color32(88, 94, 114, 255));
            Part("R1", 460f, 20f, 100f, 12f, new Color32(88, 94, 114, 255));
            Part("Body", 0f, 30f, 600f, 260f, TabFill, 0.12f, 3f);
            RectTransform screen = Part("Screen", 170f, 50f, 260f, 168f, ScreenFill, 0.5f);
            Part("View", 140f, 52f, 16f, 10f, Mid);
            Part("Menu", 444f, 52f, 16f, 10f, Mid);
            Part("DPadV", 52f, 91f, 16f, 48f, Dark);
            Part("DPadH", 36f, 107f, 48f, 16f, Dark);
            UiKit.Image(DeckLook.Box(page, "DPadMid", Ox + 52f, Oy + 107f - 26f, 16f, 16f), Dark);
            Disc("LStickRim", 128f, 102f, 26f, Dark);
            Disc("LStick", 128f, 102f, 18f, Mid);
            Disc("RStickRim", 472f, 102f, 26f, Dark);
            Disc("RStick", 472f, 102f, 18f, Mid);
            Part("LPad", 78f, 160f, 66f, 66f, new Color32(52, 56, 72, 255), 0.6f);
            Part("RPad", 456f, 160f, 66f, 66f, new Color32(52, 56, 72, 255), 0.6f);
            Part("Steam", 100f, 238f, 34f, 12f, Mid, 0.5f);
            Part("Qam", 466f, 238f, 34f, 12f, Mid, 0.5f);
            foreach (KeyValuePair<string, Vector2> face in new[]
            {
                new KeyValuePair<string, Vector2>("Y", new Vector2(540f, 93f)), new KeyValuePair<string, Vector2>("X", new Vector2(518f, 115f)),
                new KeyValuePair<string, Vector2>("B", new Vector2(562f, 115f)), new KeyValuePair<string, Vector2>("A", new Vector2(540f, 137f)),
            })
            {
                Disc("Face" + face.Key, face.Value.x, face.Value.y, 10f, Dark);
                Words(face.Key, face.Value.x, face.Value.y, 12, UiPalette.Hex(0xd8dbe6), false, 20f);
            }
            Part("Inset", 150f, 312f, 300f, 82f, TabFill, 0.25f);
            Color pill = new Color32(150, 155, 172, 255);
            Part("L4", 160f, 322f, 22f, 30f, pill, 0.6f);
            Part("L5", 164f, 360f, 22f, 30f, pill, 0.6f);
            Part("R4", 418f, 322f, 22f, 30f, pill, 0.6f);
            Part("R5", 414f, 360f, 22f, 30f, pill, 0.6f);
            Color pillInk = UiPalette.Hex(0x15171d);
            Words("L4", 171f, 337f, 11, pillInk, true, 22f);
            Words("L5", 175f, 375f, 11, pillInk, true, 22f);
            Words("R4", 429f, 337f, 11, pillInk, true, 22f);
            Words("R5", 425f, 375f, 11, pillInk, true, 22f);
            Words(DeckText.CONTROLS_BACK, 300f, 353f, 13, DeckLook.Grey);
            Words(DeckText.CONTROLS_BACK_CAPTION, 300f, 410f, 12, InkSoft, false, 300f);
            Tab block = DeckControlsTable.Block(DeckControlsTable.Parent(tab));
            if (block == Tab.Table)
            {
                Block(screen, Tab.Table, 0f, 0f, 260f, 168f);
            }
            else if (block == Tab.Jump)
            {
                Block(screen, Tab.Jump, -14f, -12f, 288f, 226f);
            }
            else
            {
                DeckLook.Text(UiKit.Fill(screen, "Oni"), "ONI", true, 22, UiPalette.Hex(0xd8dbe6), true, TextAlignmentOptions.Center);
            }
        }

        /// <summary>The sub-block in the Deck's screen: a pink ring once open; A on it (touch, the cursor) opens or closes it.</summary>
        private static void Block(RectTransform screen, Tab block, float x, float y, float w, float h)
        {
            bool open = tab == block;
            RectTransform rt = DeckLook.Box(screen, "Block", x, y, w, h);
            if (open)
            {
                UiKit.Image(DeckLook.Box(rt, "Ring", -3f, -3f, w + 6f, h + 6f), Pink);
            }
            UiKit.Image(UiKit.Fill(rt, "Fill"), ScreenFill, null, true);
            Tab parent = DeckControlsTable.Parent(block);
            rt.gameObject.AddComponent<Button>().onClick.AddListener(() => Show(open ? parent : block));
            bool table = block == Tab.Table;
            DeckLook.Badge(rt, table ? global::Action.ManageDiagnostics : global::Action.MouseLeft, 10f + 14f, 6f + 12f, false);
            DeckLook.Text(DeckLook.Box(rt, "Head", 42f, 6f, w - 84f, 24f), table ? DeckText.BLOCK_TABLE : DeckText.BLOCK_JUMP, true, 13,
                Color.white, true);
            DeckLook.Badge(rt, open ? global::Action.MouseRight : global::Action.ManageStarmap, w - 10f - 12f, 6f + 12f, false);
            float rowY = 34f;
            if (table)
            {
                BlockRow(rt, ref rowY, w, DeckText.BLOCK_TABLE_CLOSE, global::Action.MouseRight);
                BlockRow(rt, ref rowY, w, DeckText.BLOCK_TABLE_ROW, global::Action.ManageSkills, global::Action.ZoomOut, global::Action.ZoomIn);
                BlockRow(rt, ref rowY, w, DeckText.BLOCK_TABLE_INGREDIENT, global::Action.ManageResearch);
                BlockRow(rt, ref rowY, w, DeckText.BLOCK_TABLE_PLACE, global::Action.MouseLeft);
                BlockRow(rt, ref rowY, w, DeckText.BLOCK_TABLE_MOVE, "LS");
            }
            else
            {
                BlockRow(rt, ref rowY, w, DeckText.BLOCK_JUMP_NEXT, global::Action.MouseLeft, global::Action.ManageResearch);
                BlockRow(rt, ref rowY, w, DeckText.BLOCK_JUMP_SETTINGS, global::Action.ManageStarmap);
                BlockRow(rt, ref rowY, w, DeckText.BLOCK_JUMP_ACTIONS, global::Action.ManageDiagnostics);
                BlockRow(rt, ref rowY, w, DeckText.BLOCK_JUMP_ENDS, "LS");
                BlockRow(rt, ref rowY, w, DeckText.BLOCK_JUMP_BACK, global::Action.MouseRight);
                BlockRow(rt, ref rowY, w, DeckText.BLOCK_JUMP_ZOOM, global::Action.ZoomOut, global::Action.ZoomIn);
                BlockRow(rt, ref rowY, w, DeckText.BLOCK_JUMP_OVERLAYS, global::Action.RotateBuilding, global::Action.CycleSpeed);
                BlockRow(rt, ref rowY, w, DeckText.BLOCK_JUMP_END_FIRST, global::Action.Dig, global::Action.BuildingCancel,
                    global::Action.CopyBuilding, global::Action.ManageResources);
            }
        }

        private static void BlockRow(RectTransform block, ref float y, float w, string text, params global::Action[] glyphs)
        {
            float x = 10f;
            foreach (global::Action a in glyphs)
            {
                GlyphBadge badge = DeckLook.Badge(block, a, x + 12f, y + 10f, false);
                badge.transform.localScale = new Vector3(0.83f, 0.83f, 1f);
                x += 24f;
            }
            Shrink(DeckLook.Text(DeckLook.Box(block, "Row", x + 4f, y, w - x - 10f, 20f), text, false, 12, DeckLook.Soft));
            y += 21f;
        }

        private static void BlockRow(RectTransform block, ref float y, float w, string text, string glyph)
        {
            RectTransform badge = DeckLook.Box(block, "Badge", 10f, y, 24f, 20f);
            DeckLook.Plate(badge, DeckLook.BadgeFill);
            DeckLook.Text(badge, glyph, false, 10, Color.white, true, TextAlignmentOptions.Center);
            Shrink(DeckLook.Text(DeckLook.Box(block, "Row", 38f, y, w - 48f, 20f), text, false, 12, DeckLook.Soft));
            y += 21f;
        }

        /// <summary>A block row longer than the block (a translation, the longest English row) gets smaller, down to 9 px.</summary>
        private static void Shrink(LocText label)
        {
            label.enableAutoSizing = true;
            label.fontSizeMin = 9f;
            label.fontSizeMax = 12f;
        }

        // ---- Labels ----

        private static void Labels()
        {
            TextStyleSetting nameStyle = UiText.Body(15, Ink, true);
            TextStyleSetting detailStyle = UiText.Body(12, InkSoft);
            for (int i = 0; i < Anchors.Length; i++)
            {
                Key key = (Key)i;
                DeckControlsTable.Row row = DeckControlsTable.Get(tab, key);
                bool left = i < DeckControlsTable.LeftCount;
                int r = left ? i : i - DeckControlsTable.LeftCount;
                float y = (left ? 140f + 56f * r : r < 11 ? 134f + 44f * r : 626f) - 26f;
                string name = row.Name;
                string detail = row.Detail != null ? (string)row.Detail : string.Empty;
                float textW = UiText.Width(name, nameStyle);
                foreach (string line in detail.Split('\n'))
                {
                    textW = Mathf.Max(textW, UiText.Width(line, detailStyle));
                }
                textW = Mathf.Min(Mathf.Ceil(textW) + 2f, 228f);
                int lines = detail.Length == 0 ? 0 : detail.Split('\n').Length;
                float glyphX = left ? 274f - textW - 32f : 906f;
                RectTransform label = DeckLook.Box(page, "Label" + key, glyphX, y, textW + 32f, 20f + 14f * lines);
                CanvasGroup fade = label.gameObject.AddComponent<CanvasGroup>();
                fade.alpha = row.Grey ? 0.5f : 1f;
                fade.blocksRaycasts = false;
                bool hold = row.Hold || key == Key.B || key == Key.L2;
                global::Action action = DeckControlsTable.ActionOf(key);
                if (action != global::Action.NumActions)
                {
                    DeckLook.Badge(label, action, 14f, 12f, hold);
                }
                else
                {
                    TextBadge(label, DeckControlsTable.ShortName(key), hold);
                }
                DeckLook.Text(DeckLook.Box(label, "Name", 32f, 0f, textW, 20f), name, false, 15, row.Pink ? Pink : Ink, true);
                if (lines > 0)
                {
                    LocText text = DeckLook.Text(DeckLook.Box(label, "Detail", 32f, 20f, textW, 14f * lines), detail, false, 12, InkSoft);
                    text.lineSpacing = -6f;
                }
                Vector2 anchor = Anchors[i];
                float lx = left ? 282f : 898f;
                Lead(anchor, lx, y + 20f, key >= Key.Y && key <= Key.A ? 10f : 0f, left);
            }
        }

        private static void TextBadge(RectTransform parent, string name, bool hold)
        {
            float w = name.Length > 1 ? 28f : 24f;
            RectTransform rt = DeckLook.Box(parent, "Badge", 14f - w / 2f, 0f, w, 24f);
            DeckLook.Plate(rt, DeckLook.BadgeFill);
            DeckLook.Text(UiKit.Fill(rt, "Name"), name, false, name.Length > 2 ? 9 : 11, Color.white, true, TextAlignmentOptions.Center);
            if (hold)
            {
                UiKit.Image(DeckLook.Box(rt, "Hold", 6f, 21f, w - 12f, 2f), DeckLook.Grey);
            }
        }

        /// <summary>The leader from the button (on a face button's rim) to its label: a slant, then 14 px level, a pink dot on the button.</summary>
        private static void Lead(Vector2 anchor, float lx, float ly, float rim, bool left)
        {
            float ex = lx + (left ? -14f : 14f);
            float ax = Ox + anchor.x, ay = Oy + anchor.y - 26f;
            if (rim > 0f)
            {
                Vector2 d = new Vector2(ex - ax, ly - ay).normalized;
                ax += d.x * rim;
                ay += d.y * rim;
            }
            Segment(ax, ay, ex, ly);
            Segment(ex, ly, lx, ly);
            UiKit.Image(DeckLook.Box(page, "Dot", ax - 3f, ay - 3f, 6f, 6f), Pink, UiGlyphs.Dot);
        }

        private static void Segment(float x0, float y0, float x1, float y1)
        {
            float dx = x1 - x0, dy = y1 - y0;
            float length = Mathf.Sqrt(dx * dx + dy * dy);
            if (length < 0.5f)
            {
                return;
            }
            RectTransform rt = UiKit.Rect(page, "Leader");
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(x0, -y0);
            rt.sizeDelta = new Vector2(length, 1.5f);
            rt.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(dy, dx) * Mathf.Rad2Deg);
            UiKit.Image(rt, Leader);
        }

        private static void Note()
        {
            string pink = "<b><color=#" + ColorUtility.ToHtmlStringRGB(Pink) + ">" + DeckText.CONTROLS_CHANGES + "</color></b>";
            string text = string.Format(DeckText.CONTROLS_NOTE, pink);
            Tab parent = DeckControlsTable.Parent(tab);
            if (parent == Tab.Selected)
            {
                text += " " + DeckText.CONTROLS_NOTE_SELECTED;
            }
            else if (parent == Tab.World)
            {
                text += "\n" + DeckText.CONTROLS_NOTE_WORLD;
            }
            else if (parent == Tab.Wheel)
            {
                text += "\n" + DeckText.CONTROLS_NOTE_WHEEL;
            }
            RectTransform rt = DeckLook.BoxBottom(page, "Note", 24f, 18f, 900f, 40f);
            LocText label = DeckLook.Text(rt, text, false, 13, InkSoft);
            label.alignment = TextAlignmentOptions.BottomLeft;
            label.richText = true;
        }
    }
}
