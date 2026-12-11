using System.Collections.Generic;

namespace GravitasToolkit.Features.NewColony
{
    // The plain data model of a new colony, shared by the window and the generation patches.
    //
    // Every value is concrete: what the window shows is what is generated. Values that follow the seed
    // (asteroid hexes, the seed's world traits, the asteroid a remix slot receives, the points of interest
    // the seed places) are recomputed by ColonyService.Refresh whenever the seed, the radius, the
    // composition or the mixing changes; a flag on each such value says whether the player fixed it
    // (Pinned, WorldChosen, TraitsChosen, TypeChosen), in which case Refresh keeps it.
    //
    // A null member means "the asteroid's own" (its world file decides). Main thread only.

    /// <summary>A starmap hex, the game's AxialI(R, Q).</summary>
    public struct HexPos : System.IEquatable<HexPos>
    {
        public int R;
        public int Q;

        public HexPos(int r, int q)
        {
            R = r;
            Q = q;
        }

        /// <summary>Ring number (distance from the centre hex).</summary>
        public int Ring => (System.Math.Abs(R) + System.Math.Abs(Q) + System.Math.Abs(-R - Q)) / 2;

        public int DistanceTo(HexPos other)
        {
            int dr = R - other.R;
            int dq = Q - other.Q;
            return (System.Math.Abs(dr) + System.Math.Abs(dq) + System.Math.Abs(-dr - dq)) / 2;
        }

        public bool Equals(HexPos other) => R == other.R && Q == other.Q;

        public override bool Equals(object obj) => obj is HexPos other && Equals(other);

        public override int GetHashCode() => (R * 397) ^ Q;

        public static bool operator ==(HexPos a, HexPos b) => a.Equals(b);

        public static bool operator !=(HexPos a, HexPos b) => !a.Equals(b);

        public override string ToString() => "(" + R + ", " + Q + ")";
    }

    /// <summary>The whole setup of a new colony.</summary>
    public sealed class ColonySetup
    {
        /// <summary>Cluster file id (CustomGameSettings ClusterLayout); gives the style, victory tags, required DLC, base points of interest.</summary>
        public string ClusterId;

        public int Seed;

        /// <summary>Starmap radius (ClusterLayout.numRings): hexes up to Radius - 1 rings from the centre.</summary>
        public int Radius;

        /// <summary>The asteroids in generation order (the index is the game's world index and seeds its traits). Exactly one IsStart.</summary>
        public List<AsteroidSetup> Asteroids = new List<AsteroidSetup>();

        /// <summary>Points of interest and the Temporal Tear (Spaced Out only).</summary>
        public List<PoiSetup> Pois = new List<PoiSetup>();

        /// <summary>Points of interest the seed would place (PoiSetup.Source) that the player removed.</summary>
        public HashSet<int> RemovedPois = new HashSet<int>();

        /// <summary>The game's custom settings, setting id -> level id (all but ClusterLayout and WorldgenSeed).</summary>
        public Dictionary<string, string> GameSettings = new Dictionary<string, string>();

        /// <summary>Content and remix settings, mixing setting id -> level id (DLC packs, asteroid remix, biome remix).</summary>
        public Dictionary<string, string> Mixing = new Dictionary<string, string>();

        /// <summary>Story ids that are ticked (Db.Stories ids, including GravitasToolkit's set-piece stories).</summary>
        public HashSet<string> Stories = new HashSet<string>();

        /// <summary>Leave out the Geothermal Heat Pump set-piece that an asteroid of this cluster brings.</summary>
        public bool RemoveGeothermal;

        /// <summary>Leave out the Demolior impactor that an asteroid brings (Prehistoric clusters: the Demolior setting Off).</summary>
        public bool RemoveDemolior;

        /// <summary>The Space sheet (Spaced Out): the sun and the sky events. Star None = the game's own starmap.</summary>
        public SpaceSetup Space = new SpaceSetup();

        public int StartIndex
        {
            get
            {
                for (int i = 0; i < Asteroids.Count; i++)
                {
                    if (Asteroids[i].IsStart)
                    {
                        return i;
                    }
                }
                return -1;
            }
        }

        public ColonySetup Clone()
        {
            ColonySetup copy = new ColonySetup
            {
                ClusterId = ClusterId,
                Seed = Seed,
                Radius = Radius,
                RemovedPois = new HashSet<int>(RemovedPois),
                GameSettings = new Dictionary<string, string>(GameSettings),
                Mixing = new Dictionary<string, string>(Mixing),
                Stories = new HashSet<string>(Stories),
                RemoveGeothermal = RemoveGeothermal,
                RemoveDemolior = RemoveDemolior,
                Space = Space.Clone(),
            };
            foreach (AsteroidSetup asteroid in Asteroids)
            {
                copy.Asteroids.Add(asteroid.Clone());
            }
            foreach (PoiSetup poi in Pois)
            {
                copy.Pois.Add(poi.Clone());
            }
            return copy;
        }
    }

    public sealed class AsteroidSetup
    {
        /// <summary>World file path (SettingsCache.worlds key). The same world may appear several times.</summary>
        public string World;

        /// <summary>Index of the cluster's own (remixed) placement this asteroid occupies, or -1 when added.</summary>
        public int Source = -1;

        /// <summary>The player chose World; otherwise it follows the slot (and its remix) on Refresh.</summary>
        public bool WorldChosen;

        public bool IsStart;

        public HexPos Hex;

        /// <summary>The player placed it on Hex; otherwise Refresh takes the hex the seed gives it.</summary>
        public bool Pinned;

        /// <summary>Size in percent of the world's own size, both sides (100 = own). Warn-and-try: see Validate.</summary>
        public int SizePercent = 100;

        /// <summary>True: Traits is the player's list (empty = none). False: Traits is what the seed gives (display only, refreshed).</summary>
        public bool TraitsChosen;

        public List<string> Traits = new List<string>();

        /// <summary>Meteor shower season ids; null = the asteroid's own.</summary>
        public List<string> Seasons;

        /// <summary>Fixed trait ids (TUNING.FIXEDTRAITS names, e.g. "sunlightHigh"); null = the asteroid's own.</summary>
        public string Sunlight;
        public string Radiation;
        public string NorthernLights;

        /// <summary>Solar flare level (SpaceRules.Flare*); null = rolled from the seed and the distance to the sun.</summary>
        public int? Flares;

        public GeyserSetup Geysers = new GeyserSetup();

        /// <summary>Landmark ids (ColonyLandmarks.*) on this asteroid; null = the asteroid's own.</summary>
        public List<string> Landmarks;

        /// <summary>Set by Refresh: the game's own placement rules find no hex for it here (it sits on the nearest free hex instead).</summary>
        public bool OutsideOwnRings;

        public AsteroidSetup Clone()
        {
            return new AsteroidSetup
            {
                World = World,
                Source = Source,
                WorldChosen = WorldChosen,
                IsStart = IsStart,
                Hex = Hex,
                Pinned = Pinned,
                SizePercent = SizePercent,
                TraitsChosen = TraitsChosen,
                Traits = new List<string>(Traits),
                Seasons = Seasons != null ? new List<string>(Seasons) : null,
                Sunlight = Sunlight,
                Radiation = Radiation,
                NorthernLights = NorthernLights,
                Flares = Flares,
                Geysers = Geysers.Clone(),
                Landmarks = Landmarks != null ? new List<string>(Landmarks) : null,
                OutsideOwnRings = OutsideOwnRings,
            };
        }
    }

    /// <summary>The star in the starmap's centre.</summary>
    public enum StarClass
    {
        None = 0,
        Red = 1,
        Yellow = 2,
        Blue = 3,
    }

    /// <summary>
    /// The Space sheet's settings. With a star, every asteroid is placed by its climate around the centre hex and takes its
    /// light and radiation from its distance; eclipses and flares are run-time events of the colony (Features/Space).
    /// </summary>
    public sealed class SpaceSetup
    {
        public StarClass Star;

        /// <summary>Event intensity: 0 off, 1 calm, 2 normal, 3 wild.</summary>
        public int Eclipses = 2;
        public int Flares = 2;

        /// <summary>When eclipses and flares begin: 0 after the first rocket launch, 1 at once, 2 at cycle <see cref="HazardCycle"/>.</summary>
        public int HazardStart;
        public int HazardCycle = 100;

        /// <summary>Sky variety (with a star): 0 Vanilla, 1 Varied, 2 Wild (Features/Space/SkyVariety).</summary>
        public int SkyVariety;

        public bool HasStar => Star != StarClass.None;

        /// <summary>Wormhole pairs with a star, 0-2 (Features/Space/Wormholes).</summary>
        public int Wormholes = 1;

        public SpaceSetup Clone() => (SpaceSetup)MemberwiseClone();

        public bool SameAs(SpaceSetup other)
        {
            if (Star != other.Star)
            {
                return false;
            }
            if (HasStar && Wormholes != other.Wormholes)
            {
                return false;
            }

            return !HasStar || (Eclipses == other.Eclipses && Flares == other.Flares && HazardStart == other.HazardStart
                && (HazardStart != 2 || HazardCycle == other.HazardCycle) && SkyVariety == other.SkyVariety);
        }
    }

    /// <summary>Geyser choices of one asteroid. Empty = the asteroid's own rules.</summary>
    public sealed class GeyserSetup
    {
        /// <summary>Geyser type id (GeyserConfigurator type, e.g. "steam") -> how many to add (placed where room allows).</summary>
        public Dictionary<string, int> Added = new Dictionary<string, int>();

        /// <summary>Own guaranteed geyser rule (GeyserRow.RuleKey) -> count kept (0 = removed).</summary>
        public Dictionary<string, int> Own = new Dictionary<string, int>();

        /// <summary>Random geysers (types decided where they land); null = the asteroid's own number.</summary>
        public int? Random;

        public bool IsEmpty => Added.Count == 0 && Own.Count == 0 && Random == null;

        public GeyserSetup Clone()
        {
            return new GeyserSetup
            {
                Added = new Dictionary<string, int>(Added),
                Own = new Dictionary<string, int>(Own),
                Random = Random,
            };
        }
    }

    public sealed class PoiSetup
    {
        /// <summary>Prefab id: "HarvestableSpacePOI_*", "ArtifactSpacePOI_*" or "TemporalTear".</summary>
        public string Type;

        public HexPos Hex;

        public bool Pinned;

        /// <summary>Which of the seed's placements this is (its order in the game's placement loop), or -1 when added by the player.</summary>
        public int Source = -1;

        /// <summary>The player chose Type; otherwise it follows the seed on Refresh.</summary>
        public bool TypeChosen;

        /// <summary>Harvestable fields only: total capacity in kg and the time to refill in cycles; null = rolled by the game.</summary>
        public float? CapacityKg;
        public float? RefillCycles;

        public PoiSetup Clone()
        {
            return new PoiSetup
            {
                Type = Type,
                Hex = Hex,
                Pinned = Pinned,
                Source = Source,
                TypeChosen = TypeChosen,
                CapacityKg = CapacityKg,
                RefillCycles = RefillCycles,
            };
        }
    }
}
