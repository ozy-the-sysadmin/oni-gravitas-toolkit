using System;
using HarmonyLib;
using GravitasToolkit.Core;
using GravitasToolkit.Features.SteamDeck.Hud;
using Steamworks;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GravitasToolkit.Features.SteamDeck
{
    public enum CursorHelpMode
    {
        [PeterHan.PLib.Options.Option("Off", "The game's cursor.")]
        Off,

        [PeterHan.PLib.Options.Option("Slow", "The cursor slows over buttons.")]
        Slow,

        [PeterHan.PLib.Options.Option("Slow and snap", "The cursor slows over buttons and settles on the one it rests on.")]
        SlowAndSnap,
    }

    public enum DeckVibration
    {
        [PeterHan.PLib.Options.Option("Light", "Half as strong.")]
        Light,

        [PeterHan.PLib.Options.Option("Normal", "Clear without being loud.")]
        Normal,

        [PeterHan.PLib.Options.Option("Strong", "Twice as strong.")]
        Strong,
    }

    public enum DeckUiSize
    {
        [PeterHan.PLib.Options.Option("Game's", "The size set in the game's options.")]
        Game,

        [PeterHan.PLib.Options.Option("125 %", "Larger text and buttons for the 7-inch screen.")]
        Large,

        [PeterHan.PLib.Options.Option("140 %", "Larger still; some wide windows may need scrolling.")]
        Larger,
    }

    /// <summary>
    /// Controller play shaped for the Steam Deck, on the game's own Steam Input actions. On a Deck the mod's layout
    /// (<see cref="DeckLayout"/>) adds L2 and R2 as a second Actions and Copy Building button; everything is built on
    /// the actions the game's layout already has:
    ///  - Holding Copy Building, Dig, Rotate (whichever buttons the layout sends them from) or a D-pad direction opens a
    ///    wheel of build categories, tools, overlays or management screens (<see cref="DeckWheels"/>); a tap is replayed
    ///    to the game unchanged.
    ///  - Area tools take two presses (<see cref="DeckInput"/>).
    ///  - A compact colony interface: one bar across the top, three corner buttons, the asteroid's column (<see cref="DeckHud"/>).
    ///  - The virtual cursor slows over buttons (<see cref="DeckCursor"/>); the camera stick walks the details panel
    ///    (<see cref="DeckPanel"/>) and scrolls any other list under the cursor (<see cref="DeckScroll"/>).
    ///  - In the mod's own windows B steps back, the D-pad walks the controls, the bumpers and Y / X are the window's
    ///    (<see cref="DeckWindows"/>).
    ///  - Text fields the game leaves alone (PLib's) open Steam's keyboard like the game's own (<see cref="DeckTextFields"/>).
    ///  - On a Deck: the interface size and two-finger touch (<see cref="DeckScreen"/>).
    ///  - The main menu as large buttons the D-pad moves through (<see cref="DeckMainMenu"/>).
    /// Every controller event passes through KInputController.QueueControllerEvent, which the feature filters.
    /// </summary>
    [FeatureInfo(FeatureCategory.Interface, "sprite:icon_action_dig", Summary = "Wheels, two-press tools and a compact interface for playing on a Steam Deck.", Stage = FeatureStage.Alpha)]
    internal sealed class SteamDeck : Feature
    {
        private static SteamDeck instance;
        private static bool? onDeck;

        public SteamDeck()
        {
            instance = this;
        }

        public override string Id => "SteamDeck";

        public override bool IsWanted(Options options) => options.SteamDeck;

        /// <summary>True when the game runs on a Steam Deck (asked of Steam once).</summary>
        public static bool OnDeck
        {
            get
            {
                if (onDeck == null)
                {
                    try
                    {
                        onDeck = DistributionPlatform.Initialized && SteamUtils.IsSteamRunningOnSteamDeck();
                    }
                    catch (Exception e)
                    {
                        Log.WarnOnce("SteamDeck.OnDeck", e);
                        onDeck = false;
                    }
                }
                return onDeck.Value;
            }
        }

        /// <summary>Test entry: behave as on a Deck (null = ask Steam).</summary>
        internal static void ForceDeck(bool? deck)
        {
            onDeck = deck;
        }

        /// <summary>The feature is on and this machine is one it serves (a Deck, or any machine with the PC option).</summary>
        public static bool Serves => instance != null && instance.Active && (OnDeck || Options.Instance.SteamDeckOnPc);

        /// <summary>Serves and the player is using the controller right now.</summary>
        public static bool Engaged => Serves && KInputManager.currentControllerIsGamepad;

        /// <summary>The feature is on and the game runs on a Steam Deck (interface size, touch).</summary>
        public static bool ActiveOnDeck => instance != null && instance.Active && OnDeck;

        protected override void InstallPatches()
        {
            Prefix(AccessTools.Method(typeof(KInputController), nameof(KInputController.QueueControllerEvent)),
                nameof(QueueControllerEvent_Prefix), "KInputController.QueueControllerEvent");
            Postfix(AccessTools.Method(typeof(SteamInputInterpreter), nameof(SteamInputInterpreter.GetSteamCursorMovement)),
                nameof(GetSteamCursorMovement_Postfix), "SteamInputInterpreter.GetSteamCursorMovement");
            Postfix(AccessTools.Method(typeof(SteamInputInterpreter), nameof(SteamInputInterpreter.GetSteamCameraMovement)),
                nameof(GetSteamCameraMovement_Postfix), "SteamInputInterpreter.GetSteamCameraMovement");
            Prefix(AccessTools.Method(typeof(VirtualInputModule), nameof(VirtualInputModule.UpdateModule)),
                nameof(UpdateModule_Prefix), "VirtualInputModule.UpdateModule");
            Prefix(AccessTools.Method(typeof(KCanvasScaler), nameof(KCanvasScaler.SetUserScale)),
                nameof(SetUserScale_Prefix), "KCanvasScaler.SetUserScale");
            Postfix(AccessTools.Method(typeof(PlanScreen), nameof(PlanScreen.OnSelectBuilding)),
                nameof(OnSelectBuilding_Postfix), "PlanScreen.OnSelectBuilding");
            Postfix(AccessTools.Method(typeof(SelectTool), nameof(SelectTool.Select)), nameof(Select_Postfix), "SelectTool.Select");
            Postfix(AccessTools.Method(typeof(KScreen), nameof(KScreen.OnShow)),
                nameof(OnShow_Postfix), "KScreen.OnShow");
            Postfix(AccessTools.Method(typeof(MainMenu), nameof(MainMenu.RefreshResumeButton)),
                nameof(RefreshResumeButton_Postfix), "MainMenu.RefreshResumeButton");
            Postfix(AccessTools.Method(typeof(PauseScreen), nameof(PauseScreen.ConfigureButtonInfos)),
                nameof(ConfigureButtonInfos_Postfix), "PauseScreen.ConfigureButtonInfos");
            Prefix(AccessTools.Method(typeof(SteamInputInterpreter), nameof(SteamInputInterpreter.Precache)),
                nameof(Precache_Prefix), "SteamInputInterpreter.Precache");
            Prefix(AccessTools.Method(typeof(SteamInputInterpreter), nameof(SteamInputInterpreter.Update)),
                nameof(SteamInputUpdate_Prefix), "SteamInputInterpreter.Update");
            Postfix(AccessTools.Method(typeof(SteamInputInterpreter), nameof(SteamInputInterpreter.Update)),
                nameof(SteamInputUpdate_Postfix), "SteamInputInterpreter.Update");
            Prefix(AccessTools.Method(typeof(PlayerController), nameof(PlayerController.OnKeyDown)),
                nameof(PlayerKeyDown_Prefix), "PlayerController.OnKeyDown");
            Prefix(AccessTools.Method(typeof(PlayerController), nameof(PlayerController.OnKeyUp)),
                nameof(PlayerKeyUp_Prefix), "PlayerController.OnKeyUp");
            Ticker.Start();
            Ticker.Update += Tick;
            ForgetOnSceneLoad(Forget);
        }

        protected override void OnActiveChanged()
        {
            if (!Active)
            {
                Forget();
                DeckMainMenu.Hide();
            }
            DeckScreen.Apply();
        }

        public override void OnOptionsChanged()
        {
            DeckScreen.Apply();
        }

        private static void Tick()
        {
            if (instance == null || !instance.Active)
            {
                return;
            }
            DeckScreen.Tick();
            DeckInputLog.Tick();
            if (Serves)
            {
                BackButtons.Ensure();
                DeckTouch.Tick();
                DeckInput.Tick();
                DeckLongPress.Tick();
                DeckHaptics.Update();
                DeckPanel.Tick();
                DeckScroll.Tick();
                DeckWindows.Tick();
                DeckTextFields.Tick();
                DeckOverlays.Tick();
            }
            DeckHud.Tick();
            DeckMainMenu.Tick();
        }

        private static void Forget()
        {
            DeckScreen.Forget();
            DeckInputLog.Close();
            DeckTouch.Forget();
            DeckInput.Close();
            DeckLongPress.Forget();
            DeckPanel.Forget();
            DeckScroll.Forget();
            DeckWindows.Forget();
            DeckTextFields.Forget();
            DeckHud.OnSceneLeft();
            DeckColonyPanel.Forget();
            DeckPlaces.Forget();
            DeckControls.Forget();
            DeckOverlays.Forget();
            DeckGlyphs.Forget();
            DeckWheels.ForgetRecent();
        }

        private static void Precache_Prefix()
        {
            try
            {
                DeckLayout.Apply(instance != null && instance.Active);
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteamDeck.Precache", e);
            }
        }

        /// <summary>Runs while the mod's layout is in use, even with the option turned off since: Steam keeps it.</summary>
        private static void SteamInputUpdate_Postfix(SteamInputInterpreter __instance)
        {
            try
            {
                DeckInputLog.AfterSteamInput(__instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteamDeck.SteamInputUpdate.Log", e);
            }
        }

        private static void SteamInputUpdate_Prefix(SteamInputInterpreter __instance)
        {
            try
            {
                DeckLayout.RecoverHandles(__instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteamDeck.SteamInputUpdate", e);
            }
        }

        private static void SetUserScale_Prefix(ref float scale)
        {
            try
            {
                DeckScreen.ReplaceScale(ref scale);
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteamDeck.SetUserScale", e);
            }
        }

        private static void OnSelectBuilding_Postfix(BuildingDef def, string facadeID)
        {
            try
            {
                if (Serves)
                {
                    DeckWheels.Remember(def, facadeID);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteamDeck.OnSelectBuilding", e);
            }
        }

        /// <summary>The release of a world tap the mod took is the mod's too.</summary>
        private static bool tapTaken;

        /// <summary>
        /// A tap in the world (the Deck hands a tap over as a left click from the mouse, never from the pad) closes what is
        /// open, as touch screens do, and reaches nothing in the world: no selection, no tool. A and the cursor are untouched.
        /// </summary>
        private static bool PlayerKeyDown_Prefix(KButtonEvent e)
        {
            try
            {
                if (!Serves || e.Controller == null || e.Controller.IsGamepad || !(e.IsAction(global::Action.MouseLeft) || e.IsAction(global::Action.ShiftMouseLeft)))
                {
                    return true;
                }
                if (DeckTouch.Snapped)
                {
                    // A near miss: the button beside it takes the tap; nothing in the world, and nothing closes.
                    e.TryConsume(e.GetAction());
                    tapTaken = true;
                    return false;
                }
                UnityEngine.EventSystems.EventSystem events = UnityEngine.EventSystems.EventSystem.current;
                if (events != null && events.IsPointerOverGameObject())
                {
                    return true;
                }
                e.TryConsume(e.GetAction());
                tapTaken = true;
                DeckInput.Open(null);
                ManagementMenu.Instance?.CloseAll();
                SelectTool.Instance?.Select(null);
                CloseMessage();
                // Held still, the finger flips a switch under it (DeckLongPress).
                DeckLongPress.TouchDown();
                return false;
            }
            catch (Exception ex)
            {
                Log.WarnOnce("SteamDeck.PlayerKeyDown", ex);
                return true;
            }
        }

        /// <summary>A tutorial or message window, closed as its own × does.</summary>
        private static void CloseMessage()
        {
            NotificationScreen screen = NotificationScreen.Instance;
            if (screen != null && screen.messageDialog != null)
            {
                UnityEngine.Object.Destroy(screen.messageDialog.gameObject);
                screen.messageDialog = null;
            }
        }

        private static bool PlayerKeyUp_Prefix(KButtonEvent e)
        {
            if (!tapTaken || e.Controller == null || e.Controller.IsGamepad || !(e.IsAction(global::Action.MouseLeft) || e.IsAction(global::Action.ShiftMouseLeft)))
            {
                return true;
            }
            tapTaken = false;
            DeckLongPress.Up();
            e.TryConsume(e.GetAction());
            return false;
        }

        private static void Select_Postfix(KSelectable new_selected)
        {
            try
            {
                if (Serves && new_selected != null && new_selected.TryGetComponent(out Building building))
                {
                    DeckWheels.RememberSelected(building);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteamDeck.Select", e);
            }
        }

        private static void OnShow_Postfix(KScreen __instance, bool show)
        {
            try
            {
                if (instance.Active)
                {
                    DeckScreen.ScreenShown(__instance, show);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteamDeck.OnShow", e);
            }
        }

        private static void ConfigureButtonInfos_Postfix(PauseScreen __instance)
        {
            try
            {
                if (instance.Active)
                {
                    DeckControls.AddPauseRow(__instance);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteamDeck.ConfigureButtonInfos", e);
            }
        }

        private static void RefreshResumeButton_Postfix()
        {
            try
            {
                DeckMainMenu.Refresh();
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteamDeck.RefreshResumeButton", e);
            }
        }

        private static bool QueueControllerEvent_Prefix(KInputController __instance, global::Action action, bool is_down)
        {
            try
            {
                if (__instance.IsGamepad && (action == global::Action.ManageResources || action == global::Action.ManageDiagnostics) && !Serves)
                {
                    // The back buttons' rows stay once added (BackButtons): off, they must do nothing, as before.
                    return false;
                }
                if (!Serves || !__instance.IsGamepad || !KInputManager.isFocused)
                {
                    return true;
                }
                return !DeckInput.Filter(__instance, action, is_down);
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteamDeck.QueueControllerEvent", e);
                return true;
            }
        }

        private static void GetSteamCursorMovement_Postfix(ref Vector2 __result)
        {
            if (DeckInput.HoldsCursor)
            {
                __result = Vector2.zero;
            }
        }

        private static void GetSteamCameraMovement_Postfix(ref Vector2 __result)
        {
            if (DeckInput.HoldsCamera || DeckPanel.HoldsCamera || DeckScroll.HoldsCamera)
            {
                __result = Vector2.zero;
            }
        }

        private static void UpdateModule_Prefix(VirtualInputModule __instance)
        {
            try
            {
                if (Serves)
                {
                    DeckCursor.BeforeMove(__instance);
                }
                else
                {
                    DeckCursor.Reset(__instance);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteamDeck.UpdateModule", e);
            }
        }
    }
}
