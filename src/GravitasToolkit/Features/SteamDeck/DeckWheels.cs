using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// The wheels opened by holding a wheel button: build categories (and the recent buildings), tools, overlays, the
    /// management screens. Each acts through the game's own menus (PlanScreen, ToolMenu, OverlayScreen, ManagementMenu),
    /// as clicking their buttons does.
    /// </summary>
    internal static class DeckWheels
    {
        private const int RecentCount = 8;

        /// <summary>The buildings the player last picked, newest first (this session only), and the skin each was picked with.</summary>
        private static readonly List<BuildingDef> recent = new List<BuildingDef>(RecentCount);
        private static readonly Dictionary<BuildingDef, string> facades = new Dictionary<BuildingDef, string>();
        /// <summary>The building last selected in the world, copied (materials, skin, rotation) by the Y tap while its type is the newest picked.</summary>
        private static Building source;

        /// <summary>
        /// The wheel for a held button, or null when its menu is not there (the tap is then given back).
        /// <paramref name="tapped"/>: opened by touch, so its button pressed again closes it.
        /// </summary>
        public static IDeckMode ForButton(global::Action button, bool tapped = false)
        {
            switch (button)
            {
                case global::Action.BuildingCancel:
                    return PlanScreen.Instance != null ? new BuildWheel(button, tapped) : null;
                case global::Action.Dig:
                    return ToolMenu.Instance != null ? new ToolWheel(button, tapped) : null;
                case global::Action.Overlay1:
                case global::Action.RotateBuilding:
                    return OverlayMenu.Instance != null && OverlayScreen.Instance != null ? new OverlayWheel(button, tapped) : null;
                case global::Action.ManageSkills:
                case global::Action.ManageResearch:
                case global::Action.ManageStarmap:
                case global::Action.ManagePriorities:
                    return ManagementMenu.Instance != null ? new ScreensWheel(button, tapped) : null;
                default:
                    return null;
            }
        }

        public static void Remember(BuildingDef def, string facade)
        {
            if (def == null)
            {
                return;
            }
            facades[def] = facade;
            recent.Remove(def);
            recent.Insert(0, def);
            if (recent.Count > RecentCount)
            {
                recent.RemoveAt(RecentCount);
            }
        }

        /// <summary>
        /// A building selected in the world: its type becomes the newest picked, and the Y tap builds the same, with its
        /// materials, skin and rotation (as the game's Copy Building), while it still exists.
        /// </summary>
        public static void RememberSelected(Building building)
        {
            if (building == null || building.Def == null || !building.Def.ShouldShowInBuildMenu())
            {
                return;
            }
            source = building;
            BuildingFacade facade = building.GetComponent<BuildingFacade>();
            Remember(building.Def, facade != null ? facade.CurrentFacade : null);
        }

        /// <summary>The selected building to copy for <paramref name="def"/>, or null (none, another type, or gone).</summary>
        public static Building SourceFor(BuildingDef def)
        {
            return source != null && source.Def == def ? source : null;
        }

        public static void ForgetRecent()
        {
            source = null;
            recent.Clear();
            facades.Clear();
        }

        /// <summary>The skin the building was last picked with (null: the game's choice).</summary>
        public static string Facade(BuildingDef def)
        {
            return def != null && facades.TryGetValue(def, out string facade) ? facade : null;
        }

        /// <summary>The newest building picked that the menu still shows, other than <paramref name="except"/>, or null.</summary>
        public static BuildingDef LastShown(BuildingDef except = null)
        {
            foreach (BuildingDef def in recent)
            {
                if (def != except && Shown(def))
                {
                    return def;
                }
            }
            return null;
        }

        internal static IReadOnlyList<BuildingDef> Recent => recent;

        private static readonly ConditionalWeakTable<PlanScreen.ToggleEntry, List<BuildingDef>> buildings = new ConditionalWeakTable<PlanScreen.ToggleEntry, List<BuildingDef>>();

        /// <summary>
        /// Every building of a build-menu category, offered now or not (<see cref="Shown"/> tells). The game fills
        /// <c>buildingDefs</c> once, when the colony loads, without the debug buildings unless debug mode is on by then: they
        /// are added here, so they appear when it is turned on later.
        /// </summary>
        internal static List<BuildingDef> Buildings(PlanScreen.ToggleEntry entry) => buildings.GetValue(entry, AllBuildings);

        private static List<BuildingDef> AllBuildings(PlanScreen.ToggleEntry entry)
        {
            List<BuildingDef> all = new List<BuildingDef>(entry.buildingDefs);
            foreach (PlanScreen.PlanInfo info in TUNING.BUILDINGS.PLANORDER)
            {
                if (info.category != entry.planCategory)
                {
                    continue;
                }
                foreach (KeyValuePair<string, string> item in info.buildingAndSubcategoryData)
                {
                    BuildingDef def = Assets.GetBuildingDef(item.Key);
                    if (def != null && def.DebugOnly && Game.IsCorrectDlcActiveForCurrentSave(def) && !all.Contains(def))
                    {
                        all.Add(def);
                    }
                }
            }
            return all;
        }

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

    /// <summary>
    /// What every wheel does with the buttons: either stick, the D-pad, the trackpad and touch aim; A or a trackpad click
    /// picks the aimed slot, or the centre when nothing is aimed (releasing the held opener leaves the wheel
    /// open, or picks the aimed slot with the "letting go picks" option); B steps back from All, then closes; Y marks a
    /// favourite; L1 / R1 change the aimed slot's value. Opens with nothing aimed.
    /// </summary>
    internal abstract class WheelMode : IDeckMode
    {
        /// <summary>The trackpad pointer must move this far before it aims; nearer the centre than <see cref="PadDeadZone"/> the aim stays.</summary>
        private const float PadStart = 6f;
        private const float PadDeadZone = 22f;
        /// <summary>
        /// The pointer stays this near the centre, so its angle follows the latest movement: a stick that reaches the game as
        /// cursor movement aims where it points at once instead of dragging a pointer round the rim.
        /// </summary>
        private const float PadReach = 30f;
        private const float PadJump = 150f;

        protected readonly global::Action Opener;
        protected readonly DeckWheelView View;
        /// <summary>Opened by touch, moved on to All, or its held opener released: the opener pressed again closes it.</summary>
        private bool tapped;
        private Vector2 pad;
        private bool padAiming;
        private Vector3 lastMouse;
        private float viewScale = 1f;

        /// <summary>
        /// A wheel aims with either stick. One that leaves the cursor free (false) aims with the right stick: the left one
        /// and the trackpad move the cursor.
        /// </summary>
        public virtual bool HoldsCursor => true;

        /// <summary>Opened by touch, moved on to All, or its held opener released.</summary>
        protected bool Tapped => tapped;

        /// <summary>0: the first ring; 1: All.</summary>
        protected int Level { get; private set; }

        /// <summary>Opened by holding its button (not by touch), so a tap of that button may have done the same.</summary>
        protected bool OpenedByHold { get; }

        protected WheelMode(global::Action opener, string id, bool openedByTouch)
        {
            Opener = opener;
            tapped = openedByTouch;
            OpenedByHold = !openedByTouch;
            View = new DeckWheelView(id);
            View.Touched = OnTouched;
            lastMouse = Input.mousePosition;
            Canvas canvas = GameScreenManager.Instance.ssOverlayCanvas.GetComponent<Canvas>();
            viewScale = canvas != null && canvas.scaleFactor > 0.01f ? canvas.scaleFactor : 1f;
        }

        /// <summary>Fills the view for <paramref name="level"/>; <paramref name="hot"/> -1 aims at nothing.</summary>
        protected abstract void Fill(int level, int hot);

        /// <summary>The hub's lines for the slot aimed (null: the centre).</summary>
        protected abstract WheelHub Hub(WheelItem aimed);

        /// <summary>Something happens when nothing is aimed and the wheel is picked from (the centre).</summary>
        protected virtual bool HasCentre => true;

        /// <summary>The centre's action.</summary>
        protected virtual void Centre()
        {
        }

        /// <summary>L1 / R1 (the layout's zoom buttons) on this wheel.</summary>
        protected virtual void Alt(bool up)
        {
        }

        /// <summary>Y on a slot: its favourite mark.</summary>
        protected virtual void ToggleFavourite(WheelItem item)
        {
        }

        /// <summary>Once per frame before the wheel aims (a wheel that follows the cursor looks at it here).</summary>
        protected virtual void Follow()
        {
        }

        /// <summary>The wheel closed (whatever closed it).</summary>
        protected virtual void Closed()
        {
        }

        /// <summary>A pick that moves to another ring instead of closing (All; a category); true when it did.</summary>
        protected virtual bool Enter(WheelItem item)
        {
            if (!item.IsAll)
            {
                return false;
            }
            GoTo(1, -1);
            return true;
        }

        /// <summary>B: one level back; false closes the wheel.</summary>
        protected virtual bool StepBack()
        {
            if (Level == 0)
            {
                return false;
            }
            GoTo(0, -2);
            return true;
        }

        /// <summary>Y with <paramref name="aimed"/> (null: nothing aimed): a favourite by default.</summary>
        protected virtual void OnY(WheelItem aimed)
        {
            if (aimed != null && !aimed.IsAll)
            {
                ToggleFavourite(aimed);
                View.Refresh();
            }
        }

        /// <summary>A button no wheel uses; true when this wheel takes it.</summary>
        protected virtual bool OtherButton(global::Action action, bool down)
        {
            return false;
        }

        /// <summary>Shows a level and its hub; the hub follows every change of aim.</summary>
        protected void Show(List<WheelItem> items, float radius, int hot)
        {
            View.Show(items, radius, hot);
            View.CentreShown = HasCentre;
            RefreshHub();
        }

        protected void RefreshHub()
        {
            View.SetHub(Hub(View.HotItem));
        }

        /// <summary>Shows another level (0: the first ring); every level past the first counts as tapped.</summary>
        protected void GoTo(int level, int hot)
        {
            Level = level;
            if (level > 0)
            {
                tapped = true;
            }
            padAiming = false;
            pad = Vector2.zero;
            Fill(level, hot);
        }

        public bool OnButton(global::Action action, bool down)
        {
            // Y opens the Build wheel and searches in it: a second press of Y searches rather than closing it.
            if (action == Opener && !(down && tapped && action == global::Action.BuildingCancel))
            {
                if (!down)
                {
                    bool letGo = !tapped;
                    tapped = true;
                    if (letGo && View.HotItem != null && Options.Instance.SteamDeckReleasePicks)
                    {
                        Choose();
                    }
                }
                else if (tapped)
                {
                    // Released once (or opened by touch): its own button closes it.
                    DeckInput.Open(null);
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
                        Back();
                    }
                    return true;
                case global::Action.ZoomIn:
                case global::Action.ZoomOut:
                    if (down)
                    {
                        Alt(action == global::Action.ZoomIn);
                        RefreshHub();
                    }
                    return true;
                case global::Action.BuildingCancel:
                    if (down)
                    {
                        OnY(View.HotItem);
                    }
                    return true;
                case global::Action.ManageSkills:
                case global::Action.ManageResearch:
                case global::Action.ManageStarmap:
                case global::Action.ManagePriorities:
                    if (down && View.Step(Direction(action)))
                    {
                        Moved(false);
                    }
                    return true;
                default:
                    return OtherButton(action, down);
            }
        }

        private static Vector2 Direction(global::Action dpad)
        {
            switch (dpad)
            {
                case global::Action.ManageSkills: return Vector2.up;
                case global::Action.ManageResearch: return Vector2.right;
                case global::Action.ManageStarmap: return Vector2.down;
                default: return Vector2.left;
            }
        }

        private void Back()
        {
            if (!StepBack())
            {
                DeckInput.Open(null);
            }
        }

        private void Moved(bool pad)
        {
            DeckWheels.PlaySound("HUD_Mouseover");
            DeckHaptics.Tick();
            RefreshHub();
        }

        public void Tick(Vector2 stick)
        {
            Follow();
            if (DeckInput.Mode != this)
            {
                return;
            }
            // A trackpad in mouse mode sends deltas of several pixels on the cursor action; a stick stays within 1.
            bool steered = false;
            if (stick.magnitude > 1.05f)
            {
                PadMoved(stick);
            }
            else if (View.Steer(stick, out steered))
            {
                Moved(false);
            }
            Vector3 mouse = Input.mousePosition;
            Vector2 delta = HoldsCursor ? (Vector2)((mouse - lastMouse) / viewScale) : Vector2.zero;
            lastMouse = mouse;
            if (steered)
            {
                // The stick points: it alone aims, and the pointer starts from its direction when it lets go.
                pad = stick.normalized * PadReach;
                padAiming = true;
            }
            else if (delta.sqrMagnitude > 0f)
            {
                PadMoved(delta);
            }
        }

        /// <summary>The trackpad (or the mouse) moves a pointer from the wheel's centre; it aims by angle.</summary>
        private void PadMoved(Vector2 delta)
        {
            if (delta.magnitude > PadJump)
            {
                // A touch elsewhere moved the mouse at once: start again from the centre.
                pad = Vector2.zero;
                padAiming = false;
                return;
            }
            pad = Vector2.ClampMagnitude(pad + delta, PadReach);
            if (!padAiming && pad.magnitude >= PadStart)
            {
                padAiming = true;
            }
            if (padAiming && pad.magnitude >= PadDeadZone && View.Aim(Mathf.Atan2(pad.x, pad.y) * Mathf.Rad2Deg))
            {
                Moved(true);
            }
        }

        private void OnTouched(Vector2 local)
        {
            int hit = View.HitTest(local);
            if (hit == -2)
            {
                Back();
                return;
            }
            if (hit == -1)
            {
                if (HasCentre)
                {
                    View.SetHot(-1);
                    Choose();
                }
                return;
            }
            View.SetHot(hit);
            RefreshHub();
            Choose();
        }

        private void Choose()
        {
            WheelItem item = View.HotItem;
            if (item == null)
            {
                if (!HasCentre)
                {
                    return;
                }
                DeckInput.Open(null);
                Run(Centre);
                return;
            }
            if (item.Locked)
            {
                DeckWheels.PlaySound("Negative");
                return;
            }
            if (Enter(item))
            {
                DeckWheels.PlaySound("HUD_Click");
                return;
            }
            DeckInput.Open(null);
            Run(item.Choose);
        }

        private void Run(System.Action action)
        {
            try
            {
                action?.Invoke();
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteamDeck.Choose." + GetType().Name, e);
            }
        }

        /// <summary>The value under L1 / R1 hit its end: a firm pulse.</summary>
        protected static void AtEnd()
        {
            DeckHaptics.Firm();
        }

        public void Close()
        {
            View.Destroy();
            try
            {
                Closed();
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteamDeck.WheelClosed." + GetType().Name, e);
            }
        }
    }
}
