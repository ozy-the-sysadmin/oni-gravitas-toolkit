namespace GravitasToolkit.Features.Blueprints
{
    /// <summary>
    /// The player-facing layer model: build order, file keys, the game's names and icons, and which
    /// BuildingDefs belong to which layer. Layer masks are bytes with bit (1 &lt;&lt; (int)layer).
    /// </summary>
    public static class BlueprintLayers
    {
        public const int Count = 8;

        /// <summary>Mask with every layer.</summary>
        public const byte All = 0xFF;

        /// <summary>The layers in build order (tiles first, so buildings standing on planned tiles are valid sites).</summary>
        public static readonly BlueprintLayer[] BuildOrder =
        {
            BlueprintLayer.Tiles,
            BlueprintLayer.Background,
            BlueprintLayer.Buildings,
            BlueprintLayer.LiquidPipes,
            BlueprintLayer.GasPipes,
            BlueprintLayer.ConveyorRails,
            BlueprintLayer.PowerWires,
            BlueprintLayer.Automation,
        };

        /// <summary>The Grid.Objects layers read at capture. Every building is found from at least one of them;
        /// buildings are de-duplicated by instance and classified by their def, not by the layer they were found
        /// on, because Grid.Objects also holds buildings at their port cells: BuildingDef.MarkArea writes a building's
        /// conduit ports on the *ConduitConnection layer (Grid.GetObjectLayerForConduitType), its power ports on
        /// WireConnectors, a wire bridge at its two link cells on WireConnectors and a logic bridge at its port cells on
        /// LogicGate; conduit and wire bridges (BuildLocationRule Conduit/WireBridge/LogicBridge) are not marked on
        /// their footprint at all, so they are found at their end cells.
        /// Replacement* layers are not read: a replacement site is skipped and the finished part it replaces is kept.</summary>
        internal static readonly ObjectLayer[] ScanLayers =
        {
            ObjectLayer.Building,
            ObjectLayer.FoundationTile,
            ObjectLayer.Backwall,
            ObjectLayer.Gantry,
            ObjectLayer.LadderTile,
            ObjectLayer.TravelTubeTile,
            ObjectLayer.LiquidConduit,
            ObjectLayer.LiquidConduitConnection,
            ObjectLayer.GasConduit,
            ObjectLayer.GasConduitConnection,
            ObjectLayer.SolidConduit,
            ObjectLayer.SolidConduitConnection,
            ObjectLayer.Wire,
            ObjectLayer.WireConnectors,
            ObjectLayer.LogicWire,
            ObjectLayer.LogicGate,
        };

        public static byte Bit(BlueprintLayer layer)
        {
            return (byte)(1 << (int)layer);
        }

        public static bool Contains(byte mask, BlueprintLayer layer)
        {
            return (mask & (1 << (int)layer)) != 0;
        }

        /// <summary>File key ("L" fields).</summary>
        public static string Key(BlueprintLayer layer)
        {
            switch (layer)
            {
                case BlueprintLayer.Tiles:
                    return "tile";
                case BlueprintLayer.Background:
                    return "back";
                case BlueprintLayer.Buildings:
                    return "bld";
                case BlueprintLayer.LiquidPipes:
                    return "liq";
                case BlueprintLayer.GasPipes:
                    return "gas";
                case BlueprintLayer.ConveyorRails:
                    return "conv";
                case BlueprintLayer.PowerWires:
                    return "pow";
                default:
                    return "auto";
            }
        }

        public static bool TryParseKey(string key, out BlueprintLayer layer)
        {
            for (int i = 0; i < Count; i++)
            {
                if (Key((BlueprintLayer)i) == key)
                {
                    layer = (BlueprintLayer)i;
                    return true;
                }
            }
            layer = BlueprintLayer.Buildings;
            return false;
        }

        /// <summary>The game's own name for the layer, in the player's language.</summary>
        public static string DisplayName(BlueprintLayer layer)
        {
            switch (layer)
            {
                case BlueprintLayer.Tiles:
                    return STRINGS.UI.TOOLS.FILTERLAYERS.TILES.NAME;
                case BlueprintLayer.Background:
                    return STRINGS.UI.TOOLS.FILTERLAYERS.BACKWALL.NAME;
                case BlueprintLayer.Buildings:
                    return STRINGS.UI.TOOLS.FILTERLAYERS.BUILDINGS.NAME;
                case BlueprintLayer.LiquidPipes:
                    return STRINGS.UI.TOOLS.FILTERLAYERS.LIQUIDPIPES.NAME;
                case BlueprintLayer.GasPipes:
                    return STRINGS.UI.TOOLS.FILTERLAYERS.GASPIPES.NAME;
                case BlueprintLayer.ConveyorRails:
                    return STRINGS.UI.TOOLS.FILTERLAYERS.SOLIDCONDUITS.NAME;
                case BlueprintLayer.PowerWires:
                    return STRINGS.UI.TOOLS.FILTERLAYERS.WIRES.NAME;
                default:
                    return STRINGS.UI.TOOLS.FILTERLAYERS.LOGIC.NAME;
            }
        }

        /// <summary>Overlay sprite used as the layer's icon (Assets.GetSprite); null where the layer uses a
        /// building icon instead (Tiles: building "Tile", Background: building "ExteriorWall",
        /// Buildings: sprite "icon_category_base"). Not verified in game.</summary>
        public static string IconSprite(BlueprintLayer layer)
        {
            switch (layer)
            {
                case BlueprintLayer.Buildings:
                    return "icon_category_base";
                case BlueprintLayer.LiquidPipes:
                    return "overlay_liquidvent";
                case BlueprintLayer.GasPipes:
                    return "overlay_gasvent";
                case BlueprintLayer.ConveyorRails:
                    return "overlay_conveyor";
                case BlueprintLayer.PowerWires:
                    return "overlay_power";
                case BlueprintLayer.Automation:
                    return "overlay_logic";
                default:
                    return null;
            }
        }

        /// <summary>Building whose build-menu icon stands for the layer when <see cref="IconSprite"/> is null.</summary>
        public static string IconBuilding(BlueprintLayer layer)
        {
            return layer == BlueprintLayer.Tiles ? "Tile" : layer == BlueprintLayer.Background ? "ExteriorWall" : null;
        }

        /// <summary>Layers whose parts form networks through their connection masks.</summary>
        public static bool IsNetworked(BlueprintLayer layer)
        {
            return layer >= BlueprintLayer.LiquidPipes;
        }

        /// <summary>The layer of a def, or null for content blueprints never capture (rocket modules and
        /// anything on a layer outside the eight).</summary>
        public static BlueprintLayer? Of(BuildingDef def)
        {
            if (def == null)
            {
                return null;
            }
            if (def.IsFoundation)
            {
                return BlueprintLayer.Tiles;
            }
            switch (def.ObjectLayer)
            {
                case ObjectLayer.Backwall:
                    return BlueprintLayer.Background;
                case ObjectLayer.LiquidConduit:
                case ObjectLayer.LiquidConduitConnection:
                    return BlueprintLayer.LiquidPipes;
                case ObjectLayer.GasConduit:
                case ObjectLayer.GasConduitConnection:
                    return BlueprintLayer.GasPipes;
                case ObjectLayer.SolidConduit:
                case ObjectLayer.SolidConduitConnection:
                    return BlueprintLayer.ConveyorRails;
                case ObjectLayer.Wire:
                case ObjectLayer.WireConnectors:
                    return BlueprintLayer.PowerWires;
                case ObjectLayer.LogicWire:
                case ObjectLayer.LogicGate:
                    return BlueprintLayer.Automation;
                case ObjectLayer.Building:
                case ObjectLayer.Gantry:
                    return BlueprintLayer.Buildings;
                default:
                    return null;
            }
        }

        /// <summary>The conduit type a pipe layer carries, or None.</summary>
        public static ConduitType ConduitOf(BlueprintLayer layer)
        {
            switch (layer)
            {
                case BlueprintLayer.LiquidPipes:
                    return ConduitType.Liquid;
                case BlueprintLayer.GasPipes:
                    return ConduitType.Gas;
                case BlueprintLayer.ConveyorRails:
                    return ConduitType.Solid;
                default:
                    return ConduitType.None;
            }
        }

        public static BlueprintLayer? OfConduit(ConduitType type)
        {
            switch (type)
            {
                case ConduitType.Liquid:
                    return BlueprintLayer.LiquidPipes;
                case ConduitType.Gas:
                    return BlueprintLayer.GasPipes;
                case ConduitType.Solid:
                    return BlueprintLayer.ConveyorRails;
                default:
                    return null;
            }
        }
    }
}
