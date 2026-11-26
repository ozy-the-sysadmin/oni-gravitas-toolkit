using System;
using System.Collections.Generic;

namespace GravitasToolkit.Features.Blueprints
{
    /// <summary>
    /// The eight player-facing layers, in build order. Names are the game's own filter names
    /// (STRINGS.UI.TOOLS.FILTERLAYERS); <see cref="BlueprintLayers"/> maps them to ObjectLayers.
    /// The numeric value is the build order and the bit in a layer mask (1 &lt;&lt; value).
    /// </summary>
    public enum BlueprintLayer : byte
    {
        Tiles = 0,
        Background = 1,
        Buildings = 2,
        LiquidPipes = 3,
        GasPipes = 4,
        ConveyorRails = 5,
        PowerWires = 6,
        Automation = 7,
    }

    /// <summary>Which edge of the blueprint a utility crossed when it was captured.</summary>
    public enum PortSide : byte
    {
        Left = 0,
        Right = 1,
        Up = 2,
        Down = 3,
    }

    /// <summary>
    /// One building, tile or utility segment of a blueprint, as stored in the file. Identifiers are the
    /// game's stable strings (prefab ids, element/material tag names, facade ids, DLC ids) and are only
    /// resolved against the running game by <see cref="BlueprintGame"/>, so a part whose content is
    /// missing here keeps its data unchanged.
    /// </summary>
    public sealed class BlueprintPart
    {
        /// <summary>BuildingDef.PrefabID. File field "id".</summary>
        public string PrefabId;

        /// <summary>Origin cell (Building.GetCell()) relative to the blueprint's bottom-left cell. Fields "x", "y".</summary>
        public int X;

        public int Y;

        /// <summary>Rotatable orientation; Neutral when the building has none. Field "rot", omitted for Neutral.</summary>
        public Orientation Orientation;

        /// <summary>One material tag name per recipe ingredient (element ids such as "SandStone", or material
        /// prefab tags such as "WoodLog"). Field "el". Never null; may be shorter than the def's ingredient list
        /// in a damaged file (placement then fills the rest).</summary>
        public string[] Materials = Array.Empty<string>();

        /// <summary>BuildingFacade id; null for the default look. Field "facade".</summary>
        public string Facade;

        /// <summary>UtilityConnections bitmask (Left 1, Right 2, Up 4, Down 8) for pipes, rails, wires,
        /// automation wires and tubes; 0 otherwise. Bits that pointed out of the captured box are cleared.
        /// Field "conn".</summary>
        public int Connections;

        /// <summary>Building settings written by the settings converters ("Converter.key" -&gt; value);
        /// null when none. Field "set". Same shape as Constructable.reconstructableState.</summary>
        public Dictionary<string, string> Settings;

        /// <summary>Display name in the author's language, stored for parts whose def may be missing for
        /// another reader (DLC or mod content). Field "name". Null otherwise.</summary>
        public string Name;

        /// <summary>The def's required DLC ids (BuildingDef.GetRequiredDlcIds). Field "dlc". Null when none.</summary>
        public string[] Dlc;

        /// <summary>Captured as a construction site rather than a finished building. Field "planned".</summary>
        public bool Planned;

        /// <summary>Footprint and layer, stored with <see cref="Name"/> for parts whose def may be missing
        /// elsewhere so a placeholder can be drawn. 0 / null when not stored (the def decides).
        /// Fields "w", "h", "L".</summary>
        public int Width;

        public int Height;

        public BlueprintLayer? StoredLayer;

        public BlueprintPart Clone()
        {
            BlueprintPart copy = (BlueprintPart)MemberwiseClone();
            copy.Materials = (string[])Materials.Clone();
            copy.Dlc = Dlc != null ? (string[])Dlc.Clone() : null;
            copy.Settings = Settings != null ? new Dictionary<string, string>(Settings) : null;
            return copy;
        }
    }

    /// <summary>What one pipe or rail network carried when the blueprint was captured (most mass in that
    /// network). Information only: placement never creates contents. File entry in "carried".</summary>
    public sealed class CarriedEntry
    {
        public BlueprintLayer Layer;

        /// <summary>Any cell of the network.</summary>
        public int X;

        public int Y;

        /// <summary>Element or item tag name; empty when the network was empty.</summary>
        public string Element = string.Empty;
    }

    /// <summary>A utility the capture box cut: an open end at the box edge. File entry in "ports".</summary>
    public sealed class EdgePort
    {
        public BlueprintLayer Layer;

        /// <summary>The utility cell inside the box.</summary>
        public int X;

        public int Y;

        public PortSide Side;

        /// <summary>Player label ("Water in"); empty for an unlabelled open end.</summary>
        public string Label = string.Empty;
    }

    /// <summary>
    /// A captured layout. Everything here is stored in the file; networks, circuits, flows, availability and
    /// drawing data are derived (<see cref="BlueprintAnalysis"/>, <see cref="BlueprintDrawing"/>) and never stored.
    /// Main-thread object: not locked. Call <see cref="Touch"/> after changing it so derived data is rebuilt.
    /// </summary>
    public sealed class Blueprint
    {
        /// <summary>The file format's major version this build writes and reads.</summary>
        public const int FormatVersion = 1;

        /// <summary>Display name. For a library file the file name wins and this is kept in step with it.</summary>
        public string Name = string.Empty;

        public string Notes = string.Empty;

        /// <summary>Who made it; empty means anonymous. File field "creator" (older "author" is read too).</summary>
        public string Creator = string.Empty;

        /// <summary>Display name of the colony's start asteroid, as text in the author's language.</summary>
        public string StartAsteroid = string.Empty;

        /// <summary>The world's settings name key (WorldContainer.worldType), so a reader can show its own name.</summary>
        public string StartAsteroidId = string.Empty;

        /// <summary>Game build that saved it ("U60-763796").</summary>
        public string SavedGame = string.Empty;

        /// <summary>Colony cycle when saved; -1 when unknown.</summary>
        public int SavedCycle = -1;

        /// <summary>UTC time when saved; null when unknown.</summary>
        public System.DateTime? SavedUtc;

        /// <summary>Mod and version that wrote the file.</summary>
        public string SavedMod = string.Empty;

        public int Width;

        public int Height;

        public List<BlueprintPart> Parts = new List<BlueprintPart>();

        /// <summary>Natural cells saved for context (never placed): element tag names indexed by
        /// <see cref="ContextCells"/>. Null when no context was saved.</summary>
        public string[] ContextPalette;

        /// <summary>Width*Height palette indices, row-major from the bottom row (index y*Width+x);
        /// <see cref="NoContext"/> where nothing was saved. Null when no context was saved.</summary>
        public byte[] ContextCells;

        public const byte NoContext = 255;

        public List<CarriedEntry> Carried = new List<CarriedEntry>();

        public List<EdgePort> Ports = new List<EdgePort>();

        /// <summary>Bumped by <see cref="Touch"/>; derived data built for an older revision is rebuilt.</summary>
        public int Revision { get; private set; }

        /// <summary>Derived data cache, owned by <see cref="BlueprintAnalysis"/>.</summary>
        internal object AnalysisCache;

        /// <summary>Derived data cache, owned by <see cref="BlueprintDrawing"/>.</summary>
        internal object DrawingCache;

        /// <summary>Marks the blueprint as changed so derived data is rebuilt on next use.</summary>
        public void Touch()
        {
            Revision++;
            AnalysisCache = null;
            DrawingCache = null;
        }

        /// <summary>The context element at a cell, or null.</summary>
        public string ContextAt(int x, int y)
        {
            if (ContextCells == null || ContextPalette == null || x < 0 || y < 0 || x >= Width || y >= Height)
            {
                return null;
            }
            byte index = ContextCells[y * Width + x];
            return index < ContextPalette.Length ? ContextPalette[index] : null;
        }

        /// <summary>Deep copy, without derived data.</summary>
        public Blueprint Clone()
        {
            Blueprint copy = (Blueprint)MemberwiseClone();
            copy.AnalysisCache = null;
            copy.DrawingCache = null;
            copy.Parts = new List<BlueprintPart>(Parts.Count);
            foreach (BlueprintPart part in Parts)
            {
                copy.Parts.Add(part.Clone());
            }
            copy.ContextPalette = ContextPalette != null ? (string[])ContextPalette.Clone() : null;
            copy.ContextCells = ContextCells != null ? (byte[])ContextCells.Clone() : null;
            copy.Carried = new List<CarriedEntry>(Carried.Count);
            foreach (CarriedEntry entry in Carried)
            {
                copy.Carried.Add(new CarriedEntry { Layer = entry.Layer, X = entry.X, Y = entry.Y, Element = entry.Element });
            }
            copy.Ports = new List<EdgePort>(Ports.Count);
            foreach (EdgePort port in Ports)
            {
                copy.Ports.Add(new EdgePort { Layer = port.Layer, X = port.X, Y = port.Y, Side = port.Side, Label = port.Label });
            }
            return copy;
        }

        /// <summary>True when both serialise to the same file text (the format is canonical).</summary>
        public bool ContentEquals(Blueprint other)
        {
            return other != null && BlueprintFormat.Serialize(this, false) == BlueprintFormat.Serialize(other, false);
        }
    }
}
