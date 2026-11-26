using System.Collections.Generic;

namespace GravitasToolkit.Features.Blueprints
{
    // Contract between the UI (stage B) and placement (stage C). Shared file: extend only additively.
    //
    // How the UI finds the placer: BlueprintPlacement.Placer (static; null while the feature is off). Begin
    // outside a loaded colony raises Finished at once with Cancelled = true. Typical use:
    //     var placer = BlueprintPlacement.Placer;
    //     if (placer != null) { placer.Finished += OnFinished; placer.Begin(request); }
    // Begin hides nothing itself: the UI closes or parks its own windows before calling it (revision 6:
    // during placement only the ghost and a cursor card are shown). Finished is raised exactly once per
    // Begin (placement ended by the player, by Cancel, or after one confirmed placement without
    // KeepPlacing), and again once per UndoLast with the undo's result (Undone = true).
    // Everything is main-thread only.

    public interface IBlueprintPlacer
    {
        void Begin(PlacementRequest request);
        bool IsPlacing { get; }
        void Cancel();
        bool CanUndoLast { get; }
        void UndoLast();
        event System.Action<PlacementResult> Finished;
    }

    public sealed class PlacementRequest
    {
        /// <summary>The blueprint as shown in the viewer (not mirrored, all layers). Placement works on its
        /// own prepared copy; the library's cached object is never changed.</summary>
        public Blueprint Blueprint;
        /// <summary>Layer mask, bits from BlueprintLayers.Bit(layer).</summary>
        public byte Layers = BlueprintLayers.All;
        /// <summary>Materials as chosen in the viewer (null = as saved, auto substitutes).</summary>
        public MaterialChoices Materials;
        /// <summary>Start mirrored (the mirror key toggles it while placing when the layers allow it).</summary>
        public bool Mirror;
        public bool ApplySettings = true;
        public bool DigOpenSpace;
        public bool OutlineOnly;
        /// <summary>Stay in placement after a confirmed placement.</summary>
        public bool KeepPlacing;
    }

    public enum PlacementReason
    {
        NotResearched,
        NeedsDlc,
        MissingMod,
        Blocked,
        OtherWorld,
        NoMaterial,
        /// <summary>Deprecated or debug-only building.</summary>
        NotBuildable,
        /// <summary>Rocket-interior-only building outside a rocket, or the reverse.</summary>
        RocketInterior,
        /// <summary>One per asteroid and the active world already has one.</summary>
        OnePerWorld,
    }

    public struct PlacementReasonLine
    {
        public PlacementReason Reason;
        /// <summary>Player text, already safe (never names unowned DLC content).</summary>
        public string Text;
        public int Parts;
    }

    public sealed class PlacementResult
    {
        public int Placed;
        public int SkippedAlreadyThere;
        public int Blocked;
        public int ToDig;
        public bool Cancelled;
        /// <summary>True when this result reports an UndoLast (counts are the orders cancelled).</summary>
        public bool Undone;
        /// <summary>Layers that received at least one order (BlueprintLayers bits).</summary>
        public byte LayersPlaced;
        /// <summary>How many confirmed placements this session made (KeepPlacing can make several).</summary>
        public int Placements;
        /// <summary>Parts left out and why (unresearched, DLC, missing mod, blocked...).</summary>
        public readonly List<PlacementReasonLine> Reasons = new List<PlacementReasonLine>();
    }
}
