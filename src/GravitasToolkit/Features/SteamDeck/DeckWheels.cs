using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using GravitasToolkit.Core.Ui;
using UnityEngine;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// The wheels opened by holding a wheel button: build categories (and the recent buildings), tools, overlays.
    /// Each acts through the game's own menus (PlanScreen, ToolMenu, OverlayScreen), as clicking their buttons does.
    /// </summary>
    internal static class DeckWheels
    {
        private const int RecentCount = 8;

        /// <summary>The buildings the player last picked, newest first (this session only).</summary>
        private static readonly List<BuildingDef> recent = new List<BuildingDef>(RecentCount);

        /// <summary>The wheel for a held button, or null when its menu is not there (the tap is then given back).</summary>
        public static IDeckMode ForButton(global::Action button)
        {
            switch (button)
            {
                case global::Action.CopyBuilding:
                    return PlanScreen.Instance != null ? new BuildWheel(button, false, 0) : null;
                case global::Action.Dig:
                    return ToolMenu.Instance != null ? new ToolWheel(button) : null;
                case global::Action.RotateBuilding:
                    return OverlayMenu.Instance != null && OverlayScreen.Instance != null ? new OverlayWheel(button) : null;
                case global::Action.ManageSkills:
                case global::Action.ManageResearch:
                case global::Action.ManageStarmap:
                case global::Action.ManagePriorities:
                    return ManagementMenu.Instance != null ? new MenuWheel(button) : null;
                default:
                    return null;
            }
        }

        public static void Remember(BuildingDef def)
        {
            if (def == null)
            {
                return;
            }
            recent.Remove(def);
            recent.Insert(0, def);
            if (recent.Count > RecentCount)
            {
                recent.RemoveAt(RecentCount);
            }
        }

        public static void ForgetRecent()
        {
            recent.Clear();
        }

        internal static IReadOnlyList<BuildingDef> Recent => recent;

        /// <summary>A building the build menu shows (researched, or sandbox and instant build).</summary>
        public static bool Shown(BuildingDef def)
        {
            if (def == null || !def.ShouldShowInBuildMenu() || !def.IsAvailable())
            {
                return false;
            }
            if (Game.Instance.SandboxModeActive || DebugHandler.InstantBuildMode)
            {
                return true;
            }
            PlanScreen.RequirementsState state = PlanScreen.Instance.GetBuildableState(def);
            return state != PlanScreen.RequirementsState.Invalid && state != PlanScreen.RequirementsState.Tech;
        }

        public static void PlaySound(string name)
        {
            try
            {
                string sound = GlobalAssets.GetSound(name);
                if (sound != null)
                {
                    KMonoBehaviour.PlaySound(sound);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteamDeck.Sound", e);
            }
        }

        public static Sprite BuildingSprite(BuildingDef def)
        {
            return def.GetUISprite("ui", false);
        }
    }

    /// <summary>Common behaviour of the wheels: the stick picks, A or the release chooses, B closes.</summary>
    internal abstract class WheelMode : IDeckMode
    {
        protected readonly global::Action Opener;
        protected readonly DeckWheelView View;
        private bool steered;

        protected WheelMode(global::Action opener, string id)
        {
            Opener = opener;
            View = new DeckWheelView(id);
        }

        public bool OnButton(global::Action action, bool down)
        {
            if (action == Opener)
            {
                // Hold, steer, release: the release chooses. Released without steering, the wheel stays for A.
                if (!down && steered)
                {
                    Choose();
                }
                return true;
            }
            switch (action)
            {
                case global::Action.MouseLeft:
                    if (down)
                    {
                        Choose();
                    }
                    return true;
                case global::Action.MouseRight:
                    if (down)
                    {
                        DeckInput.Open(null);
                    }
                    return true;
                case global::Action.ZoomIn:
                case global::Action.ZoomOut:
                    if (down)
                    {
                        Alt(action == global::Action.ZoomIn);
                    }
                    return true;
                default:
                    return false;
            }
        }

        public void Tick(Vector2 stick)
        {
            if (View.Steer(stick))
            {
                steered = true;
                DeckWheels.PlaySound("HUD_Mouseover");
            }
        }

        private void Choose()
        {
            WheelItem item = View.HotItem;
            if (item == null || item.Locked)
            {
                DeckWheels.PlaySound("Negative");
                return;
            }
            DeckInput.Open(null);
            try
            {
                item.Choose();
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteamDeck.Choose." + GetType().Name, e);
            }
        }

        /// <summary>The bumpers (the layout's zoom buttons) on this wheel.</summary>
        protected virtual void Alt(bool up)
        {
        }

        public abstract void Hints();

        public void Close()
        {
            View.Destroy();
        }
    }

    internal sealed class BuildWheel : WheelMode
    {
        private bool showingRecent;

        public BuildWheel(global::Action opener, bool recentFirst, int hot)
            : base(opener, "Build")
        {
            showingRecent = recentFirst;
            Fill(hot);
        }

        private void Fill(int hot)
        {
            if (showingRecent)
            {
                List<WheelItem> items = new List<WheelItem>();
                foreach (BuildingDef def in DeckWheels.Recent)
                {
                    if (!DeckWheels.Shown(def))
                    {
                        continue;
                    }
                    BuildingDef chosen = def;
                    items.Add(new WheelItem
                    {
                        Icon = DeckWheels.BuildingSprite(def),
                        Name = STRINGS.UI.StripLinkFormatting(def.Name),
                        Sub = DeckText.SAME_MATERIALS,
                        Choose = () => PlanScreen.Instance.CopyBuildingOrder(chosen, null),
                    });
                }
                View.Show(items, 0);
                View.SetExtra(items.Count == 0 ? (string)DeckText.NO_RECENT : string.Empty);
                return;
            }
            View.Show(Categories(), hot);
            View.SetExtra(string.Empty);
        }

        private List<WheelItem> Categories()
        {
            PlanScreen plan = PlanScreen.Instance;
            List<WheelItem> items = new List<WheelItem>();
            for (int i = 0; i < plan.toggleEntries.Count; i++)
            {
                PlanScreen.ToggleEntry entry = plan.toggleEntries[i];
                KToggle toggle = entry.toggleInfo.toggle;
                if (toggle != null && !toggle.gameObject.activeSelf)
                {
                    continue;
                }
                int shown = 0;
                foreach (BuildingDef def in entry.buildingDefs)
                {
                    if (DeckWheels.Shown(def))
                    {
                        shown++;
                    }
                }
                bool locked = plan.CategoryInteractive.TryGetValue(entry.toggleInfo, out bool interactive) && !interactive;
                PlanScreen.ToggleEntry chosen = entry;
                int index = items.Count;
                items.Add(new WheelItem
                {
                    Icon = PlanScreen.IconNameMap.TryGetValue(entry.planCategory, out string icon) ? Assets.GetSprite(icon) : null,
                    Name = entry.toggleInfo.text,
                    Sub = locked ? (string)DeckText.NEEDS_RESEARCH : string.Format(DeckText.BUILDINGS_COUNT, shown),
                    Locked = locked || shown == 0,
                    Choose = () => DeckInput.Open(new BuildGrid(Opener, chosen, index)),
                });
            }
            return items;
        }

        protected override void Alt(bool up)
        {
            showingRecent = !showingRecent;
            Fill(0);
            DeckHints.Refresh();
            DeckWheels.PlaySound("HUD_Click");
        }

        public override void Hints()
        {
            DeckHints.Add(global::Action.AnalogCursor, DeckText.PICK);
            DeckHints.Add(global::Action.MouseLeft, showingRecent ? DeckText.BUILD : DeckText.OPEN);
            DeckHints.Add(global::Action.ZoomIn, showingRecent ? DeckText.CATEGORIES : DeckText.RECENT);
            DeckHints.Add(global::Action.MouseRight, DeckText.CLOSE);
        }
    }

    internal sealed class ToolWheel : WheelMode
    {
        private const int DefaultPriority = 5;

        public ToolWheel(global::Action opener)
            : base(opener, "Tools")
        {
            ToolMenu menu = ToolMenu.Instance;
            List<WheelItem> items = new List<WheelItem>();
            int hot = 0;
            foreach (ToolMenu.ToolCollection collection in menu.basicTools)
            {
                ToolMenu.ToolCollection chosen = collection;
                if (collection == menu.currentlySelectedCollection)
                {
                    hot = items.Count;
                }
                items.Add(new WheelItem
                {
                    Icon = Assets.GetSprite(collection.icon),
                    Name = collection.text,
                    Choose = () =>
                    {
                        if (ToolMenu.Instance.currentlySelectedCollection != chosen)
                        {
                            ToolMenu.Instance.ChooseCollection(chosen, autoSelectTool: false);
                        }
                    },
                });
            }
            View.Show(items, hot);
            ShowPriority();
        }

        private static int Priority()
        {
            PrioritySetting setting = ToolMenu.Instance.PriorityScreen.GetLastSelectedPriority();
            return setting.priority_class == PriorityScreen.PriorityClass.basic && setting.priority_value >= 1
                ? setting.priority_value
                : DefaultPriority;
        }

        private void ShowPriority()
        {
            View.SetExtra(string.Format(DeckText.PRIORITY, Priority()));
        }

        protected override void Alt(bool up)
        {
            int value = Mathf.Clamp(Priority() + (up ? 1 : -1), 1, 9);
            ToolMenu.Instance.PriorityScreen.SetScreenPriority(new PrioritySetting(PriorityScreen.PriorityClass.basic, value), play_sound: true);
            ShowPriority();
        }

        public override void Hints()
        {
            DeckHints.Add(global::Action.AnalogCursor, DeckText.PICK);
            DeckHints.Add(global::Action.MouseLeft, DeckText.USE);
            DeckHints.Add(global::Action.ZoomOut, DeckText.PRIORITY_DOWN);
            DeckHints.Add(global::Action.ZoomIn, DeckText.PRIORITY_UP);
            DeckHints.Add(global::Action.MouseRight, DeckText.CLOSE);
        }
    }

    internal sealed class OverlayWheel : WheelMode
    {
        public OverlayWheel(global::Action opener)
            : base(opener, "Overlays")
        {
            HashedString active = OverlayScreen.Instance.GetMode();
            List<WheelItem> items = new List<WheelItem>();
            int hot = 0;
            foreach (KIconToggleMenu.ToggleInfo info in OverlayMenu.Instance.overlayToggleInfos)
            {
                OverlayMenu.OverlayToggleInfo overlay = info is OverlayMenu.OverlayToggleGroup group ? group.GetActiveToggleInfo() : info as OverlayMenu.OverlayToggleInfo;
                if (overlay == null || !overlay.IsUnlocked())
                {
                    continue;
                }
                bool shown = overlay.simView == active;
                if (shown)
                {
                    hot = items.Count;
                }
                HashedString mode = overlay.simView;
                items.Add(new WheelItem
                {
                    Icon = Assets.GetSprite(info.icon),
                    Name = info.text,
                    Sub = shown ? (string)DeckText.NORMAL_VIEW : string.Empty,
                    Choose = () => OverlayScreen.Instance.ToggleOverlay(OverlayScreen.Instance.GetMode() == mode ? OverlayModes.None.ID : mode),
                });
            }
            View.Show(items, hot);
        }

        public override void Hints()
        {
            DeckHints.Add(global::Action.AnalogCursor, DeckText.PICK);
            DeckHints.Add(global::Action.MouseLeft, DeckText.SHOW);
            DeckHints.Add(global::Action.MouseRight, DeckText.CLOSE);
        }
    }

    /// <summary>
    /// The management screens (Vitals, Consumables, Schedule, Priorities, Skills, Research, Starmap, Report, Database) as
    /// the game's top-right menu lists them; choosing one presses its hotkey, so locks and toggling stay the game's.
    /// </summary>
    internal sealed class MenuWheel : WheelMode
    {
        public MenuWheel(global::Action opener)
            : base(opener, "Menus")
        {
            List<WheelItem> items = new List<WheelItem>();
            int hot = 0;
            foreach (KIconToggleMenu.ToggleInfo info in ManagementMenu.Instance.toggleInfo)
            {
                if (info.hotKey == global::Action.NumActions || info.toggle == null || !info.toggle.gameObject.activeInHierarchy)
                {
                    continue;
                }
                if (info.hotKey == opener)
                {
                    hot = items.Count;
                }
                global::Action hotkey = info.hotKey;
                items.Add(new WheelItem
                {
                    Icon = Assets.GetSprite(info.icon),
                    Name = info.text,
                    Locked = !info.toggle.IsInteractable(),
                    Choose = () => DeckInput.Tap(hotkey),
                });
            }
            View.Show(items, hot);
        }

        public override void Hints()
        {
            DeckHints.Add(global::Action.AnalogCursor, DeckText.PICK);
            DeckHints.Add(global::Action.MouseLeft, DeckText.OPEN);
            DeckHints.Add(global::Action.MouseRight, DeckText.CLOSE);
        }
    }

    /// <summary>The buildings of one category as a grid, walked with the cursor stick.</summary>
    internal sealed class BuildGrid : IDeckMode
    {
        private const float FirstRepeat = 0.35f;
        private const float Repeat = 0.13f;
        private const float StepThreshold = 0.5f;

        private readonly global::Action opener;
        private readonly int categoryIndex;
        private readonly List<BuildingDef> defs = new List<BuildingDef>();
        private readonly DeckGridView view;
        private int hot;
        private Vector2Int lastStep;
        private float nextStepAt;

        public BuildGrid(global::Action opener, PlanScreen.ToggleEntry entry, int categoryIndex)
        {
            this.opener = opener;
            this.categoryIndex = categoryIndex;
            foreach (BuildingDef def in entry.buildingDefs)
            {
                if (DeckWheels.Shown(def))
                {
                    defs.Add(def);
                }
            }
            Sprite icon = PlanScreen.IconNameMap.TryGetValue(entry.planCategory, out string name) ? Assets.GetSprite(name) : null;
            view = new DeckGridView(icon, entry.toggleInfo.text, defs);
            Highlight(0);
        }

        private void Highlight(int index)
        {
            if (defs.Count == 0)
            {
                return;
            }
            hot = Mathf.Clamp(index, 0, defs.Count - 1);
            BuildingDef def = defs[hot];
            bool materials = PlanScreen.Instance.GetBuildableState(def) != PlanScreen.RequirementsState.Materials;
            view.SetHot(hot, STRINGS.UI.StripLinkFormatting(def.Name), materials ? string.Empty : (string)DeckText.NO_MATERIALS);
        }

        public bool OnButton(global::Action action, bool down)
        {
            if (action == opener || action == global::Action.ZoomIn || action == global::Action.ZoomOut)
            {
                return true;
            }
            if (action == global::Action.MouseLeft)
            {
                if (down && defs.Count > 0)
                {
                    BuildingDef def = defs[hot];
                    DeckInput.Open(null);
                    try
                    {
                        PlanScreen.Instance.CopyBuildingOrder(def, null);
                    }
                    catch (Exception e)
                    {
                        Log.WarnOnce("SteamDeck.BuildGrid", e);
                    }
                }
                return true;
            }
            if (action == global::Action.MouseRight)
            {
                if (down)
                {
                    DeckInput.Open(new BuildWheel(opener, false, categoryIndex));
                }
                return true;
            }
            return false;
        }

        public void Tick(Vector2 stick)
        {
            Vector2Int step = Vector2Int.zero;
            if (Mathf.Abs(stick.x) >= StepThreshold && Mathf.Abs(stick.x) >= Mathf.Abs(stick.y))
            {
                step.x = stick.x > 0f ? 1 : -1;
            }
            else if (Mathf.Abs(stick.y) >= StepThreshold)
            {
                step.y = stick.y > 0f ? -1 : 1;
            }
            if (step == Vector2Int.zero)
            {
                lastStep = step;
                return;
            }
            float now = Time.unscaledTime;
            if (step == lastStep && now < nextStepAt)
            {
                return;
            }
            nextStepAt = now + (step == lastStep ? Repeat : FirstRepeat);
            lastStep = step;
            int next = hot + step.x + step.y * DeckGridView.Columns;
            if (next >= 0 && next < defs.Count && next != hot)
            {
                Highlight(next);
                DeckWheels.PlaySound("HUD_Mouseover");
            }
        }

        public void Hints()
        {
            DeckHints.Add(global::Action.AnalogCursor, DeckText.PICK);
            DeckHints.Add(global::Action.MouseLeft, DeckText.BUILD);
            DeckHints.Add(global::Action.MouseRight, DeckText.BACK);
        }

        public void Close()
        {
            view.Destroy();
        }
    }
}
