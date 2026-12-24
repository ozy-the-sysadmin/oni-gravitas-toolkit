using System;
using Newtonsoft.Json;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features.Blueprints
{
    /// <summary>
    /// Blueprints: capture an area into a file, keep files in a library of real folders, view a blueprint layer
    /// by layer, and place it as ordinary build orders.
    ///
    /// Three parts. The core without UI (this file and the ones it names): the data model and file format
    /// (<see cref="Blueprint"/>, <see cref="BlueprintFormat"/>), the library on disk (<see cref="BlueprintLibrary"/>),
    /// capture (<see cref="BlueprintCapture"/>), settings converters (<see cref="SettingsConverters"/>), derived
    /// analysis (<see cref="BlueprintAnalysis"/>, <see cref="BlueprintTransforms"/>) and drawing data for the UI
    /// (<see cref="BlueprintDrawing"/>). The UI: the toolbar button, the selector and the viewer. Placement: the
    /// placement tool. The last two plug in through the partial methods below, in their own files
    /// (BlueprintsFeature.Ui.cs, BlueprintsFeature.Placement.cs).
    ///
    /// With the option off nothing acts, and nothing is ever written to the colony's save:
    /// blueprint files live in Documents\Klei\OxygenNotIncluded\BlueprintLibrary.
    /// The whole feature lives in this folder and namespace so it can become its own mod.
    /// </summary>
    [FeatureInfo(FeatureCategory.Buildings, "sprite:icon_display_screen_blueprint|sprite:icon_category_base|building:Tile",
        Summary = "Save areas of your colony as blueprint files, organise and share them, and place them as build orders.", Stage = FeatureStage.Alpha)]
    internal sealed partial class BlueprintsFeature : Feature
    {
        public const string FeatureId = "Blueprints";

        /// <summary>The registered instance; null before the registry creates it.</summary>
        internal static BlueprintsFeature Instance { get; private set; }

        /// <summary>True while the feature should act (option on, not broken, no conflicting mod).</summary>
        internal static bool IsActive => Instance != null && Instance.Active;

        public BlueprintsFeature()
        {
            Instance = this;
        }

        public override string Id => FeatureId;

        public override bool IsWanted(Options options)
        {
            return options.Blueprints;
        }

        protected override void InstallPatches()
        {
            SettingsConverters.RegisterBuiltIns();
            ForgetOnSceneLoad(OnSceneLoad);
            UnityEngine.Application.quitting += OnQuitting;
            InstallUiPatches();
            InstallPlacementPatches();
            InstallRoomPatches();
        }

        protected override void OnActiveChanged()
        {
            if (!Active)
            {
                // Turned off: close whatever is open and drop the session trash (deletions become final).
                BlueprintLibrary.CloseSession();
            }
            if (!Active && BpEditRoom.IsOpen)
            {
                BpEditRoom.Current.Leave();
            }
            OnUiActiveChanged(Active);
            OnPlacementActiveChanged(Active);
        }

        private static void OnSceneLoad()
        {
            BlueprintGame.ForgetColony();
            BpEditRoom.Forget();
            OnColonyUnloadedUi();
            OnColonyUnloadedPlacement();
        }

        private static void OnQuitting()
        {
            try
            {
                BlueprintLibrary.CloseSession();
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.OnQuitting", e);
            }
        }

        // ---- Extension points for the UI and placement ------------------------------------------------
        // Implement these in BlueprintsFeature.Ui.cs / BlueprintsFeature.Placement.cs (same partial class), and
        // install Harmony patches there with this feature's Prefix/Postfix helpers so a missing target only marks
        // Blueprints broken. Patch bodies must check BlueprintsFeature.IsActive first.

        /// <summary>UI: toolbar button (ToolMenu.CreateBasicTools postfix), hotkey, selector and viewer screens.</summary>
        partial void InstallUiPatches();

        /// <summary>UI: hide the button and close the selector and viewer when turned off; show the button when on.</summary>
        partial void OnUiActiveChanged(bool active);

        /// <summary>UI: forget screens and per-colony UI state before a scene load.</summary>
        static partial void OnColonyUnloadedUi();

        /// <summary>Placement: placement tool (PlayerController.OnPrefabInit prefix) and the Constructable.FinishConstruction
        /// postfix that applies saved settings.</summary>
        partial void InstallPlacementPatches();

        /// <summary>Editing in a room: keys, Escape, and what must not reach the colony.</summary>
        partial void InstallRoomPatches();

        /// <summary>Placement: stop placing and remove outlines when turned off.</summary>
        partial void OnPlacementActiveChanged(bool active);

        /// <summary>Placement: drop the undo stack and outlines before a scene load.</summary>
        static partial void OnColonyUnloadedPlacement();
    }

    /// <summary>
    /// The viewer window's geometry and side bar, saved in the mod's options file (not in the save). The UI owns
    /// these values; they are re-validated against the screen every time they are applied.
    /// </summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class BlueprintsWindowState
    {
        /// <summary>Left edge in canvas pixels; NaN until the window was first moved (the UI uses its default).</summary>
        [JsonProperty]
        public float X { get; set; } = float.NaN;

        [JsonProperty]
        public float Y { get; set; } = float.NaN;

        /// <summary>Drawing area size, without the side bar. Default 600×440, minimum 320×240.</summary>
        [JsonProperty]
        public float Width { get; set; } = 600f;

        [JsonProperty]
        public float Height { get; set; } = 440f;

        /// <summary>Whether the 224-px side bar is open.</summary>
        [JsonProperty]
        public bool SideBarOpen { get; set; } = true;

        /// <summary>Last side-bar tab; saved but not restored on open (a blueprint always opens on Details).</summary>
        [JsonProperty]
        public string Tab { get; set; } = "details";

        /// <summary>Slid to an edge by a title-bar double-click, with the position to slide back to.</summary>
        [JsonProperty]
        public bool Parked { get; set; }

        [JsonProperty]
        public float UnparkedX { get; set; } = float.NaN;

        [JsonProperty]
        public float UnparkedY { get; set; } = float.NaN;
    }
}
