using System.Collections.Generic;

namespace GravitasToolkit.Features.Blueprints
{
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
        /// <summary>Set when parts of a blueprint being edited are moved: they go to the room whole or not at all, and
        /// only what stands in the way matters (no materials, floors or research).</summary>
        internal BpEditRoom Room;
        /// <summary>With <see cref="Room"/>: the blueprint cell under the cursor.</summary>
        internal Vector2I Grab;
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
