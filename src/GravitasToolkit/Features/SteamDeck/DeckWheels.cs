using System;
using System.Collections.Generic;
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

        /// <summary>The buildings the player last picked, newest first (this session only).</summary>
        private static readonly List<BuildingDef> recent = new List<BuildingDef>(RecentCount);

        /// <summary>
        /// The wheel for a held button, or null when its menu is not there (the tap is then given back).
        /// <paramref name="tapped"/>: opened by touch, so no release of a held button picks.
        /// </summary>
        public static IDeckMode ForButton(global::Action button, bool tapped = false)
        {
            switch (button)
            {
                case global::Action.ManageResources:
                    return PlanScreen.Instance != null ? new BuildWheel(button, false, 0) : null;
                case global::Action.Dig:
                    return ToolMenu.Instance != null ? new ToolWheel(button, tapped) : null;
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

    /// <summary>
    /// What every wheel does with the buttons: the stick, the D-pad, the trackpad and touch aim; A, a trackpad click or the
    /// opener's release picks the aimed slot, or the centre when nothing is aimed; B steps back from All, then closes; Y
    /// marks a favourite; L1 / R1 change the aimed slot's value. Opens with nothing aimed.
    /// </summary>
    internal abstract class WheelMode : IDeckMode
    {
        /// <summary>The trackpad pointer must move this far before it aims; nearer the centre than <see cref="PadDeadZone"/> the aim stays.</summary>
        private const float PadStart = 6f;
        private const float PadDeadZone = 36f;
        private const float PadJump = 150f;

        protected readonly global::Action Opener;
        protected readonly DeckWheelView View;
        /// <summary>Opened by touch, or moved on to All: a release of the opener no longer picks.</summary>
        private bool tapped;
        private Vector2 pad;
        private bool padAiming;
        private Vector3 lastMouse;
        private float viewScale = 1f;

        /// <summary>0: the first ring; 1: All.</summary>
        protected int Level { get; private set; }

        /// <summary>The choice being made is the opener's release (hold, steer, release), not A.</summary>
        protected bool ChosenByRelease { get; private set; }

        protected WheelMode(global::Action opener, string id, bool openedByTouch)
        {
            Opener = opener;
            tapped = openedByTouch;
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

        /// <summary>The wheel closed (whatever closed it).</summary>
        protected virtual void Closed()
        {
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
            if (action == Opener)
            {
                if (!down && !tapped)
                {
                    ChosenByRelease = true;
                    Choose();
                    ChosenByRelease = false;
                }
                else if (down && tapped)
                {
                    // A wheel opened by touch: its own button closes it.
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
                        WheelItem item = View.HotItem;
                        if (item != null && !item.IsAll)
                        {
                            ToggleFavourite(item);
                            View.Refresh();
                        }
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
                    return false;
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
            if (Level > 0)
            {
                GoTo(0, -2);
                return;
            }
            DeckInput.Open(null);
        }

        private void Moved(bool pad)
        {
            DeckWheels.PlaySound("HUD_Mouseover");
            DeckHaptics.Tick();
            RefreshHub();
        }

        public void Tick(Vector2 stick)
        {
            // A trackpad in mouse mode sends deltas of several pixels on the cursor action; a stick stays within 1.
            if (stick.magnitude > 1.05f)
            {
                PadMoved(stick);
            }
            else if (View.Steer(stick))
            {
                Moved(false);
            }
            Vector3 mouse = Input.mousePosition;
            Vector2 delta = (mouse - lastMouse) / viewScale;
            lastMouse = mouse;
            if (delta.sqrMagnitude > 0f)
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
            pad = Vector2.ClampMagnitude(pad + delta, View.DiscRadius);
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
                    if (ChosenByRelease)
                    {
                        DeckInput.Open(null);
                    }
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
            if (item.IsAll)
            {
                GoTo(1, -1);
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
