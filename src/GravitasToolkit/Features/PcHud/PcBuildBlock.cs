using System;
using System.Collections.Generic;
using GravitasToolkit.Features.SteamDeck;
using OniKit.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Bottom-left: the build block (mock sf.js consoleBar, build part). Row 1 the search (<see cref="PcBuildSearch"/>);
    /// row 2 the build menu's categories, read from the game's live list (<see cref="PlanScreen.toggleEntries"/>, the
    /// plan order with what mods add) and shown only where the game shows them, each with its hotkey in the corner (a
    /// group sharing a modifier, Caps Lock 1-4, shows the modifier once before it); a divider; then Copy: what the game's
    /// Copy Building (B) would build now, its icon and name (after a colony load, the last building taken this session),
    /// dashed and empty before anything was selected or taken.
    /// A category opens through the game's own category click, so the game's state, sounds and hotkeys stay in charge;
    /// its buildings show in the drawer above (<see cref="PcBuildDrawer"/>).
    /// Replaces: the game's build menu row (<see cref="PlanScreen"/>), its building grid and its Copy button, shrunk so
    /// their logic, hotkeys and the material panel keep running.
    /// </summary>
    internal sealed class PcBuildBlock : PcPart
    {
        private const float RefreshSeconds = 0.25f;
        private const float CheckSeconds = 0.5f;

        private readonly PcBuildSearch search = new PcBuildSearch();
        private readonly PcBuildDrawer drawer = new PcBuildDrawer();
        private readonly List<Category> categories = new List<Category>();

        private RectTransform block;
        private float blockWidth;
        private RectTransform copyBox;
        private Image copyIcon;
        private PcTileLook copyTile;
        private bool copyTileShown;
        private LocText copyName;
        private float copyNameW;
        private float copyNameSize;
        private LocText copyEmpty;
        private Image copyFrame;
        private Image copyOutline;
        private bool copyDrawn;
        private BuildingDef copyShown;
        private Sprite copySpriteShown;
        private int structure;
        private float nextRefresh;
        private float nextCheck;
        private BuildingDef lastInHand;

        private sealed class Category
        {
            public PlanScreen.ToggleEntry Entry;
            public PcButton Button;
            public float X;
            public float W;
            public Sprite Icon;
            public string Key;
        }

        public override string Name => "BuildBlock";

        public override bool Stands => !PcLayout.StarmapOpen;

        /// <summary>The build menu runs as a row (not the game's hotkey-only build menu option, which has no PlanScreen).</summary>
        private static bool Usable => PlanScreen.Instance != null && PlanScreen.Instance.gameObject.activeSelf;

        public override void HideGameParts(Action<Component> hide)
        {
            if (!Usable)
            {
                return;
            }
            PlanScreen plan = PlanScreen.Instance;
            hide(plan);
            if (plan.copyBuildingButton != null)
            {
                hide(plan.copyBuildingButton.transform);
            }
            // The game's building grid: the drawer shows the open category instead. The material panel beside it stays.
            if (plan.buildingGroupsRoot != null)
            {
                hide(plan.buildingGroupsRoot);
            }
        }

        public override void Build(RectTransform root)
        {
            if (!Usable)
            {
                return;
            }
            PcTheme t = PcKit.T;
            bool tight = PcLayout.Tight;
            float pitch = tight ? 37f : 42f, catW = tight ? 35f : 40f, copyW = tight ? 132f : 172f;
            float x0 = PcLayout.Margin, top = PcLayout.BarTop, h = PcLayout.BarHeight;

            // Which categories show, with their hotkeys (the game's own bindings).
            categories.Clear();
            List<PlanScreen.ToggleEntry> entries = PlanScreen.Instance.toggleEntries;
            for (int i = 0; i < entries.Count; i++)
            {
                PlanScreen.ToggleEntry entry = entries[i];
                if (entry.toggleInfo == null || entry.toggleInfo.toggle == null || !entry.toggleInfo.toggle.gameObject.activeSelf)
                {
                    continue;
                }
                string key = KeyOf(PlanScreen.GetPlanCategoryAction(i), out Modifier modifier);
                categories.Add(new Category
                {
                    Entry = entry,
                    // Caps Lock + 1 would not fit on the button: the game's tooltip names it.
                    Key = modifier == Modifier.None ? key : null,
                    Icon = PlanScreen.IconNameMap.TryGetValue(entry.planCategory, out string icon) ? Assets.GetSprite(icon) : null,
                });
            }
            float rowW = categories.Count * pitch - (pitch - catW);
            float fieldW = Mathf.Max(rowW, 230f);
            float copyX = 12f + fieldW + 24f;
            blockWidth = copyX + copyW + 12f;
            block = PcKit.Panel(root, "BuildBlock", x0, top, blockWidth, h);

            for (int i = 0; i < categories.Count; i++)
            {
                Category c = categories[i];
                c.X = 12f + i * pitch;
                c.W = catW;
                PlanScreen.ToggleEntry entry = c.Entry;
                c.Button = PcKit.Button(block, "Category" + i, c.X, PcLayout.Row2, catW, PcLayout.RowHeight, c.Icon, (tight ? 24f : 26f) * t.BarIcon,
                    c.Key, null, () => OnCategory(entry));
                c.Button.Silent = true;
                PcKit.Art(c.Button, t.TileArt, catW / 2f - 22f, PcLayout.RowHeight / 2f - 22f, 44f);
                if (c.Entry.toggleInfo.toggle.TryGetComponent(out ToolTip tip))
                {
                    PcMirror.Tip(c.Button.gameObject, tip);
                }
            }

            search.Build(root, block, 12f, PcLayout.Row1, fieldW, PcLayout.RowHeight, x0, top);
            if (t.Piece.a <= 0f)
            {
                PcKit.Rule(block, "Divider", copyX - 12f, 14f, 1f, h - 28f);
            }
            BuildCopy(copyX, copyW, h - 16f, tight);
            drawer.Build(root);

            PcLayout.SearchWidth = fieldW;
            PcLayout.BuildRight = x0 + blockWidth;
            PcLayout.LeftStackTop = PcLayout.BarTop;
            structure = Structure();
            nextRefresh = nextCheck = 0f;
            copyDrawn = false;
            Refresh();
        }

        private static Color CopyBack(PcTheme t) => t.Piece.a > 0f ? t.Piece : PcTheme.A(t.Ink, 0.07f);

        private void BuildCopy(float x, float w, float h, bool tight)
        {
            PcTheme t = PcKit.T;
            copyBox = PcKit.Rect(block, "Copy", x, PcLayout.Row1, w, h);
            copyFrame = UiKit.Image(copyBox, CopyBack(t), PcShapes.Fill(t.RadiusS, 0f), true);
            PcKit.PieceFrame(copyBox);
            // Empty, it is the same shape without its fill.
            copyOutline = UiKit.Image(UiKit.Fill(copyBox, "Outline"), PcTheme.A(t.Ink, 0.2f), PcShapes.Outline(t.RadiusS, 0f, 1.5f));
            PcKit.Label(copyBox, "Label", PcBuildText.Copy, 12f, 10f, w - 50f, 16f, 13f, t.T3, true);
            PcKit.KeyCap(copyBox, PcKeys.Of(global::Action.CopyBuilding), w - 32f, 8f);
            float icon = tight ? 36f : 42f;
            copyIcon = PcKit.Icon(copyBox, "Icon", null, 9f, 36f + (h - 36f - icon) / 2f - 2f, icon, icon);
            copyTile = new PcTileLook(copyBox, 9f, 36f + (h - 36f - icon) / 2f - 2f, icon);
            copyTileShown = false;
            copyNameW = w - icon - 26f;
            copyNameSize = tight ? 14.5f : 16.5f;
            copyName = PcKit.Label(copyBox, "Name", string.Empty, 9f + icon + 9f, 36f, copyNameW, h - 40f, copyNameSize, t.T1, true);
            copyEmpty = PcKit.Label(copyBox, "Empty", string.Empty, 12f, 38f, w - 24f, h - 44f, 15.5f, t.T3);
            copyEmpty.alignment = TextAlignmentOptions.TopLeft;
            PcKit.SetFitted(copyEmpty, PcBuildText.CopyEmpty, w - 24f, 15.5f, 13.5f, h - 44f);
            PcButton press = copyBox.gameObject.AddComponent<PcButton>();
            press.Plain = true;
            press.Silent = true;
            press.Clicked = () =>
            {
                PlanScreen plan = PlanScreen.Instance;
                if (plan != null && plan.copyBuildingButton != null)
                {
                    PcMirror.Press(plan.copyBuildingButton);
                }
            };
            if (PlanScreen.Instance.copyBuildingButton.TryGetComponent(out ToolTip tip))
            {
                PcMirror.Tip(copyBox.gameObject, tip);
            }
        }

        /// <summary>"1", "-", "=" and the modifier apart (Caps Lock 1 -> "1" + CapsLock), from the player's bindings.</summary>
        private static string KeyOf(global::Action action, out Modifier modifier)
        {
            modifier = Modifier.None;
            if (action == global::Action.NumActions)
            {
                return string.Empty;
            }
            BindingEntry binding = GameUtil.ActionToBinding(action);
            modifier = binding.mModifier;
            KKeyCode code = binding.mKeyCode;
            if (code >= KKeyCode.Alpha0 && code <= KKeyCode.Alpha9)
            {
                return ((int)(code - KKeyCode.Alpha0)).ToString();
            }
            if (code == KKeyCode.None)
            {
                return string.Empty;
            }
            return GameUtil.GetKeycodeLocalized(code).ToUpperInvariant();
        }

        private void OnCategory(PlanScreen.ToggleEntry entry)
        {
            if (search.Open)
            {
                search.Close();
            }
            // The game's own category click: its sounds, the refusal of a locked category, opening or closing.
            PlanScreen.Instance.OnClickCategory(entry.toggleInfo);
        }

        /// <summary>The shown categories as one number (rebuilt when research or a mod shows or hides one).</summary>
        private static int Structure()
        {
            int n = 17;
            foreach (PlanScreen.ToggleEntry entry in PlanScreen.Instance.toggleEntries)
            {
                bool shown = entry.toggleInfo != null && entry.toggleInfo.toggle != null && entry.toggleInfo.toggle.gameObject.activeSelf;
                n = n * 31 + (shown ? 1 : 2);
            }
            return n;
        }

        public override void Tick()
        {
            if (block == null)
            {
                return;
            }
            search.Tick();
            // The building in hand joins the recent list (from the menu, the search, Copy, or the game's own paths).
            BuildingDef inHand = PcHudLayer.DefInHand;
            if (inHand != lastInHand)
            {
                lastInHand = inHand;
                PcBuildSearch.Remember(inHand);
                nextRefresh = 0f;
            }
            float now = Time.unscaledTime;
            if (now >= nextCheck)
            {
                nextCheck = now + CheckSeconds;
                if (Structure() != structure)
                {
                    PcHudLayer.RebuildSoon();
                    return;
                }
            }
            if (now >= nextRefresh)
            {
                nextRefresh = now + RefreshSeconds;
                Refresh();
            }
        }

        private void Refresh()
        {
            PlanScreen plan = PlanScreen.Instance;
            KIconToggleMenu.ToggleInfo active = plan.ActiveCategoryToggleInfo;
            Category open = null;
            foreach (Category c in categories)
            {
                bool on = active != null && c.Entry.toggleInfo == active;
                c.Button.On = on;
                c.Button.Dim = plan.CategoryInteractive.TryGetValue(c.Entry.toggleInfo, out bool interactive) && !interactive;
                if (on)
                {
                    open = c;
                }
            }
            // A building in hand: its card takes the list's place (its category's button brings the list back).
            if (open != null && !search.Open && PcHudLayer.DefInHand == null)
            {
                drawer.Refresh(open.Entry, PcLayout.Margin, blockWidth, open.X, open.W);
            }
            else
            {
                drawer.Refresh(null, 0f, 0f, 0f, 0f);
            }
            PcLayout.LeftStackTop = float.IsNaN(drawer.Top) ? PcLayout.BarTop : drawer.Top;
            PcLayout.BuildOpen = search.Open || !float.IsNaN(drawer.Top);
            RefreshCopy();
        }

        private void RefreshCopy()
        {
            PcTheme t = PcKit.T;
            PlanScreen plan = PlanScreen.Instance;
            if (plan.lastSelectedBuildingDef == null)
            {
                SeedCopy(plan);
            }
            BuildingDef def = plan.lastSelectedBuildingDef;
            Sprite sprite = null;
            if (def != null && plan.copyBuildingButton != null)
            {
                Transform fg = plan.copyBuildingButton.transform.Find("FG");
                if (fg != null && fg.TryGetComponent(out Image image))
                {
                    sprite = image.sprite;
                }
            }
            bool tile = copyTile.Show(def, plan.lastSelectedBuilding);
            if (!copyDrawn || def != copyShown || sprite != copySpriteShown || tile != copyTileShown)
            {
                copyDrawn = true;
                copyTileShown = tile;
                copyShown = def;
                copySpriteShown = sprite;
                bool has = def != null;
                copyFrame.color = has || t.Piece.a > 0f ? CopyBack(t) : Color.clear;
                copyOutline.gameObject.SetActive(!has);
                copyIcon.sprite = sprite ?? (has ? Sprite(def) : null);
                copyIcon.enabled = !tile && copyIcon.sprite != null;
                PcKit.SetFitted(copyName, has ? PlainName(def) : string.Empty, copyNameW, copyNameSize, copyNameSize - 2f, copyName.rectTransform.sizeDelta.y);
                copyEmpty.gameObject.SetActive(!has);
            }
        }

        /// <summary>
        /// The game's Copy is empty in a colony until a building is selected or picked: it takes the last building put in
        /// hand this session instead, so Copy and B work right after a load. Nothing ever taken: it stays empty.
        /// </summary>
        private static void SeedCopy(PlanScreen plan)
        {
            BuildingDef latest = PcBuildSearch.LatestOffered();
            if (latest != null && (!latest.DebugOnly || DebugHandler.InstantBuildMode))
            {
                plan.lastSelectedBuildingDef = latest;
                plan.RefreshCopyBuildingButton();
            }
        }

        /// <summary>
        /// The game bounces a category's button when a building becomes available, by world position: hidden at scale 0,
        /// every button stands at one point and stays there. The bounces are ended and the row laid out again.
        /// </summary>
        private static void SettleGameRow()
        {
            PlanScreen plan = PlanScreen.Instance;
            if (plan == null)
            {
                return;
            }
            RectTransform row = null;
            foreach (KeyValuePair<KToggle, Bouncer> pair in plan.toggleBouncers)
            {
                if (pair.Key == null || pair.Value == null)
                {
                    continue;
                }
                pair.Value.StopAllCoroutines();
                pair.Value.m_bouncing = false;
                Vector3 p = pair.Key.transform.localPosition;
                pair.Key.transform.localPosition = new Vector3(0f, 0f, float.IsNaN(p.z) || float.IsInfinity(p.z) ? 0f : p.z);
                row = pair.Key.transform.parent as RectTransform;
            }
            if (row != null)
            {
                LayoutRebuilder.MarkLayoutForRebuild(row);
            }
        }

        public override void Forget()
        {
            SettleGameRow();
            search.Forget();
            drawer.Forget();
            categories.Clear();
            block = null;
            copyBox = null;
            copyTile = null;
            copyShown = null;
            copySpriteShown = null;
            lastInHand = null;
        }

        // ---- Shared with the search and the drawer ----

        private static readonly Dictionary<BuildingDef, string> plainNames = new Dictionary<BuildingDef, string>();
        private static readonly List<BuildingDef> offered = new List<BuildingDef>();

        /// <summary>The building's name without the game's link markup (cached; names do not change in a session).</summary>
        public static string PlainName(BuildingDef def)
        {
            if (!plainNames.TryGetValue(def, out string name))
            {
                name = UiText.Plain(def.Name);
                plainNames[def] = name;
            }
            return name;
        }

        public static Sprite Sprite(BuildingDef def) => DeckWheels.BuildingSprite(def);

        /// <summary>A building the build menu offers: researched (or sandbox, instant build), in this game's DLCs.</summary>
        public static bool Offered(BuildingDef def) => DeckWheels.Shown(def);

        /// <summary>Can be placed now (materials known, not one already built where only one is allowed...).</summary>
        public static bool Buildable(BuildingDef def)
        {
            if (Game.Instance.SandboxModeActive || DebugHandler.InstantBuildMode)
            {
                return true;
            }
            return PlanScreen.Instance.GetBuildableState(def) == PlanScreen.RequirementsState.Complete;
        }

        /// <summary>Every building the build menu offers now, in plan order (one shared list, refilled per call).</summary>
        public static List<BuildingDef> AllOffered()
        {
            offered.Clear();
            foreach (PlanScreen.ToggleEntry entry in PlanScreen.Instance.toggleEntries)
            {
                foreach (BuildingDef def in DeckWheels.Buildings(entry))
                {
                    if (Offered(def) && !offered.Contains(def))
                    {
                        offered.Add(def);
                    }
                }
            }
            return offered;
        }

        /// <summary>The game's tooltip of the building's toggle in the open category (its description and costs), if any.</summary>
        public static ToolTip GameTip(BuildingDef def)
        {
            PlanScreen plan = PlanScreen.Instance;
            return plan != null && plan.activeCategoryBuildingToggles.TryGetValue(def, out PlanBuildingToggle toggle) && toggle != null
                ? toggle.GetComponent<ToolTip>()
                : null;
        }

        /// <summary>
        /// A tile of the open category: selected through the game's build-menu toggle, exactly as its click (the same
        /// building again puts it down).
        /// </summary>
        public static void Select(BuildingDef def)
        {
            PlanScreen plan = PlanScreen.Instance;
            if (plan == null || def == null)
            {
                return;
            }
            if (plan.activeCategoryBuildingToggles.TryGetValue(def, out PlanBuildingToggle toggle) && toggle != null)
            {
                plan.OnSelectBuilding(toggle.gameObject, def);
                return;
            }
            Take(def);
        }

        /// <summary>
        /// A building from the search or the recent list into the hand through the game's Copy Building path (it opens
        /// the category and selects the building as the build menu does). The one already in hand stays.
        /// </summary>
        public static void Take(BuildingDef def)
        {
            PlanScreen plan = PlanScreen.Instance;
            if (plan == null || def == null || def == PcHudLayer.DefInHand)
            {
                return;
            }
            plan.CopyBuildingOrder(def, null);
        }
    }
}
