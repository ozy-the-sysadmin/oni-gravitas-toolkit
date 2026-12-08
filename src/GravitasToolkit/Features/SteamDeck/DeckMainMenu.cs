using System.Collections.Generic;
using GravitasToolkit.Core;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// The main menu as a launcher for thumbs and the D-pad: one big card (Resume, or New Game when the game hides its
    /// Resume button), New Game and Load Game below, then one row of small tiles for the game's other buttons. Every
    /// button presses the game's own (KButton.SignalClick), so it does exactly what the game's does; a tile shows only
    /// while the game's button exists and is shown. The game's column is made invisible (a CanvasGroup) rather than
    /// switched off, so the menu's layout does not move; its DLC banners are switched off. The news row shows one of
    /// the game's news tiles at a time, in the corner; under Moono, its BRUTAL credit tile goes right of a lone tile, so
    /// the row keeps room for it there. A D-pad press shows a focus frame and moves it; A then presses the focused
    /// button; any cursor or touch movement hides the frame and A clicks again.
    /// Lives under the game's menu bar, so it scales with the front end's canvas and goes with the menu.
    /// </summary>
    internal static class DeckMainMenu
    {
        // In canvas units: the approved mock-up's pixels at 1280x800 over the front end's canvas scale there (0.891).
        private const float Left = 48f;
        private const float Top = 188f;
        private const float Width = 628f;
        private const float CardHeight = 191f;
        private const float WideHeight = 123f;
        private const float TileHeight = 98f;
        private const float RowGap = 16f;
        private const float ColumnGap = 14f;
        private const float TileGap = 8f;
        private const float EdgeMargin = 24f;
        private const float FocusOffset = 2f;
        private const float FocusWidth = 4.5f;
        private const float NewsSeconds = 8f;
        private const float StickDeadZone = 0.2f;

        private enum Role
        {
            Card,
            Wide,
            Tile,
        }

        private sealed class Item
        {
            public RectTransform Rect;
            public Image Back;
            public Image Icon;
            public LocText Glyph;
            public LocText Title;
            public LocText Sub;
            public KButton Target;
            public ColorStyleSetting Style;
            public Role Role;
            public bool Over;
        }

        private static readonly Color FocusColour = UiPalette.Hex(0xffcc66);
        private static readonly Vector3[] corners = new Vector3[4];
        private static readonly List<Item> items = new List<Item>();
        private static readonly List<Item> nav = new List<Item>();
        private static readonly MotdBox[] boxes = new MotdBox[3];
        private static readonly Image[] ring = new Image[4];

        private static MainMenu builtFor;
        private static RectTransform root;
        private static RectTransform content;
        private static RectTransform focusFrame;
        private static CanvasGroup columnHider;
        private static bool logosWereActive;
        private static RectTransform newsRow;
        private static HorizontalLayoutGroup newsLayout;
        private static RectOffset newsPadding;
        private static Item card;
        private static Item newGame;
        private static Item loadGame;
        private static Item focused;
        private static GameObject closetAttention;
        private static GameObject closetBadge;
        private static bool focusShown;
        private static bool aTaken;
        private static Vector3 lastMouse;
        private static Vector2 lastSize;
        private static int newsIndex;
        private static float nextNews;
        private static float newsCheckAt = -1f;
        private static bool? brutalBeside;

        private static TextStyleSetting cardTitle;
        private static TextStyleSetting cardSub;
        private static TextStyleSetting wideTitle;
        private static TextStyleSetting tileTitle;
        private static TextStyleSetting glyphStyle;

        /// <summary>Our menu is shown in place of the game's column.</summary>
        public static bool Shown => root != null;

        /// <summary>The focus frame is shown (tests).</summary>
        internal static bool FocusShown => focusShown && Shown;

        /// <summary>The game's button the focused one presses (tests).</summary>
        internal static KButton FocusedTarget => focused?.Target;

        /// <summary>Our buttons in reading order with the game's button each presses (tests).</summary>
        internal static IEnumerable<KeyValuePair<RectTransform, KButton>> Buttons()
        {
            foreach (Item item in nav)
            {
                yield return new KeyValuePair<RectTransform, KButton>(item.Rect, item.Target);
            }
        }

        /// <summary>Once a frame while the feature is active: shows, keeps or takes back our menu.</summary>
        public static void Tick()
        {
            MainMenu menu = MainMenu.Instance;
            bool want = menu != null && Game.Instance == null && SteamDeck.Serves && Options.Instance.SteamDeckMainMenu;
            if (!ReferenceEquals(builtFor, null) && root == null)
            {
                // The menu was destroyed with ours (a colony was loaded).
                Forget();
            }
            if (want && (root == null || builtFor != menu))
            {
                Hide();
                Show(menu);
            }
            else if (!want && root != null)
            {
                Hide();
            }
            if (root == null)
            {
                return;
            }
            Vector2 size = root.rect.size;
            if (size != lastSize)
            {
                lastSize = size;
                Layout();
            }
            TickFocus();
            TickNews();
            if (closetBadge != null && closetAttention != null && closetBadge.activeSelf != closetAttention.activeSelf)
            {
                closetBadge.SetActive(closetAttention.activeSelf);
            }
        }

        /// <summary>After MainMenu.RefreshResumeButton: Resume may have come or gone, its line changed.</summary>
        public static void Refresh()
        {
            if (root != null)
            {
                Layout();
            }
        }

        private static void Show(MainMenu menu)
        {
            if (menu.buttonParent == null || menu.Button_ResumeGame == null || menu.Button_NewGame == null)
            {
                return;
            }
            builtFor = menu;
            DeckScreen.UndoMenuFit(menu);
            Transform bar = menu.buttonParent.transform.parent;
            root = UiKit.Rect(bar, "GravitasDeckMenu");
            root.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            UiKit.Stretch(root);
            root.SetSiblingIndex(menu.buttonParent.transform.GetSiblingIndex() + 1);
            content = UiKit.Rect(root, "Buttons");
            MakeStyles(menu);
            ColorStyleSetting normal = menu.normalButtonStyle;
            card = Make(menu, Role.Card, menu.topButtonStyle, null);
            newGame = Make(menu, Role.Wide, normal, menu.Button_NewGame);
            loadGame = Make(menu, Role.Wide, normal, Find(menu, global::STRINGS.UI.FRONTEND.MAINMENU.LOADGAME));
            Tile(menu, "OverviewUI_reports_icon", DeckText.MENU_SUMMARIES, Find(menu, global::STRINGS.UI.FRONTEND.MAINMENU.RETIREDCOLONIES));
            Item closet = Tile(menu, "editspawnedoutfit", DeckText.MENU_CLOSET, menu.lockerButton);
            AddClosetBadge(menu, closet);
            Tile(menu, "OverviewUI_jobs_icon", global::STRINGS.UI.FRONTEND.MODS.TITLE, Find(menu, global::STRINGS.UI.FRONTEND.MODS.TITLE));
            Tile(menu, "OverviewUI_pausemenu_icon", global::STRINGS.UI.FRONTEND.MAINMENU.OPTIONS, Find(menu, global::STRINGS.UI.FRONTEND.MAINMENU.OPTIONS));
            Tile(menu, null, DeckText.MENU_LANGUAGE, Find(menu, global::STRINGS.UI.FRONTEND.MAINMENU.TRANSLATIONS));
            Tile(menu, "status_item_change_door_control_state", global::STRINGS.UI.FRONTEND.MAINMENU.QUITTODESKTOP, Find(menu, global::STRINGS.UI.FRONTEND.MAINMENU.QUITTODESKTOP));
            SetIcon(newGame, "icon_positive");
            UiKit.SetText(newGame.Title, global::STRINGS.UI.FRONTEND.MAINMENU.NEWGAME);
            SetIcon(loadGame, "icon_folder");
            UiKit.SetText(loadGame.Title, global::STRINGS.UI.FRONTEND.MAINMENU.LOADGAME);
            focusFrame = UiKit.Rect(content, "Focus");
            for (int i = 0; i < ring.Length; i++)
            {
                RectTransform side = UiKit.Rect(focusFrame, "Side");
                ring[i] = UiKit.Image(side, FocusColour);
            }
            columnHider = menu.buttonParent.AddComponent<CanvasGroup>();
            columnHider.alpha = 0f;
            columnHider.interactable = false;
            columnHider.blocksRaycasts = false;
            if (menu.logoGroup != null)
            {
                logosWereActive = menu.logoGroup.activeSelf;
                menu.logoGroup.SetActive(false);
            }
            TakeNews(menu);
            focused = card;
            focusShown = true;
            lastMouse = Input.mousePosition;
            lastSize = root.rect.size;
            Layout();
        }

        /// <summary>Gives the game its menu back as it was.</summary>
        public static void Hide()
        {
            if (columnHider != null)
            {
                Object.Destroy(columnHider);
            }
            if (builtFor != null && builtFor.logoGroup != null && logosWereActive)
            {
                builtFor.logoGroup.SetActive(true);
            }
            if (newsRow != null)
            {
                newsRow.localScale = Vector3.one;
                if (newsLayout != null && newsPadding != null)
                {
                    newsLayout.padding = newsPadding;
                }
                foreach (MotdBox box in boxes)
                {
                    if (box != null)
                    {
                        box.gameObject.SetActive(HasNews(box));
                    }
                }
            }
            UiKit.Destroy(root);
            Forget();
        }

        private static void Forget()
        {
            builtFor = null;
            root = content = focusFrame = newsRow = null;
            columnHider = null;
            newsLayout = null;
            newsPadding = null;
            card = newGame = loadGame = focused = null;
            closetAttention = closetBadge = null;
            focusShown = aTaken = false;
            newsCheckAt = -1f;
            items.Clear();
            nav.Clear();
            System.Array.Clear(boxes, 0, boxes.Length);
            System.Array.Clear(ring, 0, ring.Length);
        }

        // ---- Building -------------------------------------------------------------------------------------------

        private static void MakeStyles(MainMenu menu)
        {
            if (cardTitle != null)
            {
                return;
            }
            LocText[] labels = menu.Button_ResumeGame.GetComponentsInChildren<LocText>(true);
            TextStyleSetting title = labels.Length > 0 ? labels[0].textStyleSetting : null;
            cardTitle = title != null ? title.DeriveStyle(38) : UiText.Head(38, Color.white);
            wideTitle = title != null ? title.DeriveStyle(29) : UiText.Head(29, Color.white);
            tileTitle = title != null ? title.DeriveStyle(16) : UiText.Head(16, Color.white);
            // The game's line under Resume is drawn in its title font (its own style names the body font).
            cardSub = title != null ? title.DeriveStyle(20) : UiText.Head(20, Color.white);
            glyphStyle = UiText.Body(25, Color.white, bold: true);
        }

        private static Item Make(MainMenu menu, Role role, ColorStyleSetting style, KButton target)
        {
            Item item = new Item { Role = role, Style = style, Target = target };
            item.Rect = UiKit.Rect(content, role.ToString());
            item.Back = UiKit.Image(item.Rect, style.inactiveColor, menu.Button_NewGame.bgImage.sprite, raycast: true);
            item.Title = UiKit.Text(item.Rect, "Title", string.Empty, role == Role.Card ? cardTitle : role == Role.Wide ? wideTitle : tileTitle,
                TextAlignmentOptions.Center);
            if (role == Role.Card)
            {
                item.Sub = UiKit.Text(item.Rect, "Line", string.Empty, cardSub, TextAlignmentOptions.Center);
            }
            UiPointer pointer = item.Rect.gameObject.AddComponent<UiPointer>();
            pointer.Hovered = over =>
            {
                item.Over = over;
                Paint(item);
            };
            pointer.Clicked = () => Press(item);
            items.Add(item);
            return item;
        }

        private static Item Tile(MainMenu menu, string icon, string title, KButton target)
        {
            Item item = Make(menu, Role.Tile, menu.normalButtonStyle, target);
            if (icon != null)
            {
                SetIcon(item, icon);
            }
            else
            {
                item.Glyph = UiKit.Text(item.Rect, "Glyph", DeckText.MENU_LANGUAGE_ICON, glyphStyle, TextAlignmentOptions.Center);
                item.Glyph.overflowMode = TextOverflowModes.Overflow;
            }
            UiKit.SetText(item.Title, title);
            return item;
        }

        /// <summary>The Supply Closet button's mark for unopened items, copied on the tile and shown when the game's is.</summary>
        private static void AddClosetBadge(MainMenu menu, Item closet)
        {
            HierarchyReferences refs = menu.lockerButton != null ? menu.lockerButton.GetComponent<HierarchyReferences>() : null;
            RectTransform attention = refs != null ? refs.TryGetReference<RectTransform>("AttentionIcon") : null;
            Image mark = attention != null ? attention.GetComponentInChildren<Image>(true) : null;
            if (mark == null)
            {
                return;
            }
            closetAttention = attention.gameObject;
            RectTransform badge = UiKit.Rect(closet.Rect, "Attention");
            badge.anchorMin = badge.anchorMax = badge.pivot = Vector2.one;
            badge.anchoredPosition = new Vector2(6f, 6f);
            badge.sizeDelta = new Vector2(24f, 24f);
            // The game's mark pulses its alpha; ours stays solid.
            Image image = UiKit.Image(badge, UiPalette.WithAlpha(mark.color, 1f), mark.sprite);
            image.preserveAspect = true;
            closetBadge = badge.gameObject;
            closetBadge.SetActive(closetAttention.activeSelf);
        }

        private static void SetIcon(Item item, string sprite)
        {
            if (item.Icon == null)
            {
                RectTransform rt = UiKit.Rect(item.Rect, "Icon");
                item.Icon = UiKit.Image(rt, Color.white);
                item.Icon.preserveAspect = true;
            }
            item.Icon.sprite = UiArt.Named(sprite);
            item.Icon.enabled = item.Icon.sprite != null;
        }

        /// <summary>The game's shown menu button whose label is <paramref name="label"/>, or null.</summary>
        private static KButton Find(MainMenu menu, string label)
        {
            foreach (Transform child in menu.buttonParent.transform)
            {
                if (!child.gameObject.activeSelf)
                {
                    continue;
                }
                KButton button = child.GetComponent<KButton>();
                LocText text = child.GetComponentInChildren<LocText>();
                if (button != null && text != null && text.text == label)
                {
                    return button;
                }
            }
            return null;
        }

        // ---- Layout -----------------------------------------------------------------------------------------------

        private static void Layout()
        {
            MainMenu menu = builtFor;
            if (menu == null)
            {
                return;
            }
            bool resume = menu.Button_ResumeGame.gameObject.activeSelf;
            card.Target = resume ? menu.Button_ResumeGame : menu.Button_NewGame;
            SetIcon(card, resume ? "iconRight" : "icon_positive");
            UiKit.SetText(card.Title, resume ? (string)global::STRINGS.UI.FRONTEND.MAINMENU.RESUMEGAME : (string)global::STRINGS.UI.FRONTEND.MAINMENU.NEWGAME);
            UiKit.SetText(card.Sub, resume ? ResumeLine(menu) : (string)DeckText.MENU_NEW_COLONY);
            nav.Clear();
            float y = 0f;
            Place(card, 0f, y, Width, CardHeight);
            y += CardHeight + RowGap;
            newGame.Rect.gameObject.SetActive(resume);
            bool load = loadGame.Target != null;
            loadGame.Rect.gameObject.SetActive(load);
            if (resume && load)
            {
                float half = (Width - ColumnGap) / 2f;
                Place(newGame, 0f, y, half, WideHeight);
                Place(loadGame, half + ColumnGap, y, half, WideHeight);
            }
            else if (resume)
            {
                Place(newGame, 0f, y, Width, WideHeight);
            }
            else if (load)
            {
                Place(loadGame, 0f, y, Width, WideHeight);
            }
            if (resume || load)
            {
                y += WideHeight + RowGap;
            }
            int tiles = 0;
            foreach (Item item in items)
            {
                bool shown = item.Role == Role.Tile && item.Target != null && item.Target.gameObject.activeSelf;
                if (item.Role == Role.Tile)
                {
                    item.Rect.gameObject.SetActive(shown);
                }
                if (shown)
                {
                    tiles++;
                }
            }
            if (tiles > 0)
            {
                float w = (Width - (tiles - 1) * TileGap) / tiles;
                float x = 0f;
                foreach (Item item in items)
                {
                    if (item.Role == Role.Tile && item.Rect.gameObject.activeSelf)
                    {
                        Place(item, x, y, w, TileHeight);
                        x += w + TileGap;
                    }
                }
                y += TileHeight;
            }
            // Kept inside the screen when a large interface size makes the canvas small.
            Vector2 area = root.rect.size;
            float scale = Mathf.Min(1f, (area.y - Top - EdgeMargin) / Mathf.Max(1f, y), (area.x - Left - EdgeMargin) / Width);
            scale = Mathf.Max(0.4f, scale);
            UiKit.Place(content, Left, Top, Width, y);
            content.localScale = new Vector3(scale, scale, 1f);
            if (focused == null || !nav.Contains(focused))
            {
                focused = card;
            }
            focusFrame.SetAsLastSibling();
            ShowFocusFrame();
            newsCheckAt = Time.unscaledTime + 0.1f;
        }

        private static void Place(Item item, float x, float y, float w, float h)
        {
            UiKit.Place(item.Rect, x, y, w, h);
            nav.Add(item);
            bool tile = item.Role == Role.Tile;
            float iconBox = tile ? 34f : 45f;
            float iconGap = tile ? 8f : 9f;
            float titleHeight = item.Title.fontSize * 1.25f;
            float subHeight = item.Sub != null ? item.Sub.fontSize * 1.35f + 2f : 0f;
            float total = iconBox + iconGap + titleHeight + subHeight;
            // The sprite's darker bottom band takes about 4 units: centred on the face above it.
            float top = Mathf.Max(2f, (h - 4f - total) / 2f);
            if (item.Icon != null)
            {
                UiKit.Place(item.Icon.rectTransform, (w - iconBox) / 2f, top, iconBox, iconBox);
            }
            if (item.Glyph != null)
            {
                UiKit.Place(item.Glyph.rectTransform, 0f, top, w, iconBox);
            }
            UiKit.Place(item.Title.rectTransform, 4f, top + iconBox + iconGap, w - 8f, titleHeight);
            if (item.Sub != null)
            {
                UiKit.Place(item.Sub.rectTransform, 10f, top + iconBox + iconGap + titleHeight + 2f, w - 20f, subHeight - 2f);
            }
            Paint(item);
        }

        /// <summary>The game's own line under Resume (colony and cycle), with the Duplicants its save header counts.</summary>
        private static string ResumeLine(MainMenu menu)
        {
            LocText[] labels = menu.Button_ResumeGame.GetComponentsInChildren<LocText>(true);
            string line = labels.Length > 1 ? labels[1].text : string.Empty;
            string path = SaveLoader.GetLatestSaveForCurrentDLC();
            if (string.IsNullOrEmpty(path) || !menu.saveFileEntries.TryGetValue(path, out MainMenu.SaveFileEntry entry))
            {
                return line;
            }
            int dupes = entry.headerData.numberOfDuplicants;
            if (dupes <= 0)
            {
                return line;
            }
            return dupes == 1 ? string.Format(DeckText.MENU_ONE_DUPLICANT, line) : string.Format(DeckText.MENU_DUPLICANTS, line, dupes);
        }

        private static void Paint(Item item)
        {
            if (item.Back == null || item.Style == null)
            {
                return;
            }
            bool lit = item.Over || (focusShown && item == focused);
            item.Back.color = lit ? item.Style.hoverColor : item.Style.inactiveColor;
        }

        // ---- Buttons and focus --------------------------------------------------------------------------------

        private static void Press(Item item)
        {
            if (item.Target != null && item.Target.gameObject.activeInHierarchy)
            {
                item.Target.SignalClick(KKeyCode.Mouse0);
            }
        }

        /// <summary>
        /// A controller button, before DeckInput's own handling; true when the menu used it. Only while our menu is the
        /// top screen: the D-pad (official layout: up Skills, down Starmap, right Research, left Priorities) shows and
        /// moves the focus, A presses the focused button.
        /// </summary>
        public static bool OnButton(global::Action action, bool down)
        {
            if (root == null)
            {
                return false;
            }
            if (action == global::Action.MouseLeft)
            {
                if (down && focusShown && focused != null && OnTop())
                {
                    aTaken = true;
                    UiKit.Click();
                    Press(focused);
                    return true;
                }
                if (!down && aTaken)
                {
                    aTaken = false;
                    return true;
                }
                return false;
            }
            Vector2 direction;
            switch (action)
            {
                case global::Action.ManageSkills:
                    direction = Vector2.down;
                    break;
                case global::Action.ManageStarmap:
                    direction = Vector2.up;
                    break;
                case global::Action.ManageResearch:
                    direction = Vector2.right;
                    break;
                case global::Action.ManagePriorities:
                    direction = Vector2.left;
                    break;
                default:
                    return false;
            }
            if (!OnTop())
            {
                return false;
            }
            if (down)
            {
                if (focusShown)
                {
                    Move(direction);
                }
                else
                {
                    SetFocus(focused ?? card, true);
                }
            }
            return true;
        }

        /// <summary>Test entry: a D-pad direction as the menu reads it (x right, y down).</summary>
        internal static void Move(Vector2 direction)
        {
            if (focused == null)
            {
                return;
            }
            // The nearest button that faces this one in that direction (their spans overlap across it), the nearest
            // row first, then the closest centre; one that does not face it only when none does.
            Rect a = Bounds(focused);
            bool horizontal = direction.x != 0f;
            Item best = null;
            float bestScore = float.MaxValue;
            foreach (Item item in nav)
            {
                if (item == focused || !item.Rect.gameObject.activeSelf)
                {
                    continue;
                }
                Rect b = Bounds(item);
                if (Vector2.Dot(b.center - a.center, direction) <= 1f)
                {
                    continue;
                }
                float gap = horizontal
                    ? (direction.x > 0f ? b.xMin - a.xMax : a.xMin - b.xMax)
                    : (direction.y > 0f ? b.yMin - a.yMax : a.yMin - b.yMax);
                bool faces = horizontal ? b.yMin < a.yMax && b.yMax > a.yMin : b.xMin < a.xMax && b.xMax > a.xMin;
                float across = horizontal ? Mathf.Abs(b.center.y - a.center.y) : Mathf.Abs(b.center.x - a.center.x);
                float score = faces ? Mathf.Max(0f, gap) + across * 0.1f : 100000f + Mathf.Max(0f, gap) + across * 2f;
                if (score < bestScore - 0.5f)
                {
                    bestScore = score;
                    best = item;
                }
            }
            if (best != null)
            {
                SetFocus(best, true);
            }
        }

        /// <summary>An item's rect in the content's units, y down.</summary>
        private static Rect Bounds(Item item)
        {
            Vector2 p = item.Rect.anchoredPosition;
            return new Rect(p.x, -p.y, item.Rect.sizeDelta.x, item.Rect.sizeDelta.y);
        }

        private static void SetFocus(Item item, bool shown)
        {
            Item previous = focused;
            focused = item;
            focusShown = shown;
            if (previous != null && previous != item)
            {
                Paint(previous);
            }
            Paint(item);
            ShowFocusFrame();
        }

        private static void HideFocus()
        {
            focusShown = false;
            if (focused != null)
            {
                Paint(focused);
            }
            ShowFocusFrame();
        }

        private static void ShowFocusFrame()
        {
            if (focusFrame == null)
            {
                return;
            }
            bool on = focusShown && focused != null;
            focusFrame.gameObject.SetActive(on);
            if (!on)
            {
                return;
            }
            Vector2 p = focused.Rect.anchoredPosition;
            Vector2 s = focused.Rect.sizeDelta;
            float o = FocusOffset + FocusWidth;
            UiKit.Place(focusFrame, p.x - o, -p.y - o, s.x + 2f * o, s.y + 2f * o);
            float w = s.x + 2f * o;
            float h = s.y + 2f * o;
            UiKit.Place(ring[0].rectTransform, 0f, 0f, w, FocusWidth);
            UiKit.Place(ring[1].rectTransform, 0f, h - FocusWidth, w, FocusWidth);
            UiKit.Place(ring[2].rectTransform, 0f, FocusWidth, FocusWidth, h - 2f * FocusWidth);
            UiKit.Place(ring[3].rectTransform, w - FocusWidth, FocusWidth, FocusWidth, h - 2f * FocusWidth);
        }

        /// <summary>No screen (Options, Load Game, a dialog, a mod's window or notice) is open over the menu.</summary>
        private static bool OnTop()
        {
            KScreenManager manager = KScreenManager.Instance;
            if (manager == null || builtFor == null)
            {
                return false;
            }
            List<KScreen> stack = manager.screenStack;
            for (int i = stack.Count - 1; i >= 0; i--)
            {
                KScreen screen = stack[i];
                if (screen == builtFor)
                {
                    return true;
                }
                // Any screen over the menu but the tooltips covers it, modal or not: PLib's dialogs (other mods' notices at
                // start) are not modal.
                if (screen != null && screen.IsScreenActive() && !(screen is ToolTipScreen))
                {
                    return false;
                }
            }
            return true;
        }

        private static void TickFocus()
        {
            Vector3 mouse = Input.mousePosition;
            bool moved = (mouse - lastMouse).sqrMagnitude > 4f;
            lastMouse = mouse;
            if (focusShown && (moved || Input.touchCount > 0 || DeckInput.Stick().sqrMagnitude > StickDeadZone * StickDeadZone || !OnTop()))
            {
                HideFocus();
            }
        }

        // ---- News -------------------------------------------------------------------------------------------------

        private static void TakeNews(MainMenu menu)
        {
            MainMenu_Motd motd = menu.motd;
            if (motd == null || motd.boxA == null)
            {
                return;
            }
            boxes[0] = motd.boxA;
            boxes[1] = motd.boxB;
            boxes[2] = motd.boxC;
            newsRow = motd.boxA.transform.parent as RectTransform;
            newsLayout = newsRow != null ? newsRow.GetComponent<HorizontalLayoutGroup>() : null;
            newsIndex = 0;
            nextNews = Time.unscaledTime + NewsSeconds;
            if (newsLayout != null && BrutalBeside())
            {
                // Moono draws its credit tile right of a lone news tile: room for it, at the tiles' size.
                RectOffset was = newsLayout.padding;
                newsPadding = new RectOffset(was.left, was.right, was.top, was.bottom);
                float tile = ((RectTransform)motd.boxA.transform).rect.width;
                newsLayout.padding = new RectOffset(was.left, was.right + Mathf.CeilToInt(Mathf.Max(tile, 300f) + newsLayout.spacing + 4f), was.top, was.bottom);
            }
        }

        /// <summary>Moono (a player some use for this game) runs and draws its BRUTAL credit beside the news.</summary>
        private static bool BrutalBeside()
        {
            if (brutalBeside == null)
            {
                brutalBeside = System.Type.GetType("OniMoono.Host.BrutalCredit, OniMoono") != null;
            }
            return brutalBeside.Value;
        }

        private static bool HasNews(MotdBox box)
        {
            return box != null && box.pageDatas != null && box.pageDatas.Length > 0;
        }

        private static bool HasNews(int index)
        {
            return HasNews(boxes[index]);
        }

        /// <summary>One news tile at a time (the game shows each as its news arrives), the next every few seconds.</summary>
        private static void TickNews()
        {
            if (newsRow == null)
            {
                return;
            }
            float now = Time.unscaledTime;
            bool step = now >= nextNews;
            if (step)
            {
                nextNews = now + NewsSeconds;
            }
            if (step || !HasNews(newsIndex))
            {
                // The next tile that has news (the game fills them when its news arrives).
                for (int i = 1; i <= boxes.Length; i++)
                {
                    int next = (newsIndex + i) % boxes.Length;
                    if (HasNews(next))
                    {
                        newsIndex = next;
                        break;
                    }
                }
            }
            for (int i = 0; i < boxes.Length; i++)
            {
                MotdBox box = boxes[i];
                bool show = i == newsIndex && HasNews(i);
                if (box != null && box.gameObject.activeSelf != show)
                {
                    box.gameObject.SetActive(show);
                    newsCheckAt = now + 0.1f;
                }
            }
            if (newsCheckAt >= 0f && now >= newsCheckAt)
            {
                newsCheckAt = -1f;
                KeepNewsClear();
            }
        }

        /// <summary>Shrinks the news row from its corner when it would reach our buttons (narrow screens).</summary>
        private static void KeepNewsClear()
        {
            newsRow.localScale = Vector3.one;
            Rect ours = ScreenRect(content);
            Rect news = default;
            bool found = false;
            foreach (MotdBox box in boxes)
            {
                if (box != null && box.gameObject.activeInHierarchy)
                {
                    Rect r = ScreenRect((RectTransform)box.transform);
                    news = found ? Rect.MinMaxRect(Mathf.Min(news.xMin, r.xMin), Mathf.Min(news.yMin, r.yMin), Mathf.Max(news.xMax, r.xMax), Mathf.Max(news.yMax, r.yMax)) : r;
                    found = true;
                }
            }
            if (!found)
            {
                return;
            }
            float margin = Screen.height * 0.02f;
            bool overlapsY = news.yMax + margin > ours.yMin && news.yMin < ours.yMax + margin;
            if (!overlapsY || news.xMin >= ours.xMax + margin)
            {
                return;
            }
            Rect row = ScreenRect(newsRow);
            float right = row.xMax;
            float scale = Mathf.Clamp((right - ours.xMax - margin) / Mathf.Max(1f, right - news.xMin), 0.5f, 1f);
            float scaleY = Mathf.Clamp((ours.yMin - margin - row.yMin) / Mathf.Max(1f, news.yMax - row.yMin), 0.5f, 1f);
            float k = Mathf.Max(scale, scaleY);
            newsRow.localScale = new Vector3(k, k, 1f);
        }

        /// <summary>A rect in screen pixels, y up (the front end's canvas is an overlay).</summary>
        internal static Rect ScreenRect(RectTransform rt)
        {
            rt.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }
    }
}
