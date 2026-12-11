using System.Collections.Generic;
using KSerialization;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// Our harvestable starmap fields, built like the game's (HarvestablePOIConfig): the small slow fields for lime,
    /// fossil, peat and abyssalite, the gas anomalies, the mixed fields of the Wild sky, and the comet. Registered
    /// whatever the options, so a colony that has them always loads with the mod. Each prefab carries only its own type
    /// id (never a vanilla prefab: HarvestablePOIConfigurator.FindType logs an error for an unknown id), so without the
    /// mod the game skips these prefabs whole. documentation/space.md.
    /// </summary>
    public sealed class SpaceFieldsConfig : IMultiEntityConfig
    {
        public const string PrefabPrefix = "HarvestableSpacePOI_";

        public const string Lime = "GravitasToolkit_LimeField";
        public const string Fossil = "GravitasToolkit_FossilField";
        public const string Peat = "GravitasToolkit_PeatField";
        public const string Abyssalite = "GravitasToolkit_AbyssaliteField";
        public const string Hydrogen = "GravitasToolkit_HydrogenAnomaly";
        public const string Chlorine = "GravitasToolkit_ChlorineAnomaly";
        public const string Methane = "GravitasToolkit_MethaneAnomaly";
        public const string Oxygen = "GravitasToolkit_OxygenAnomaly";
        public const string NickelIron = "GravitasToolkit_NickelIronShard";
        public const string CometRemnant = "GravitasToolkit_CometRemnant";
        public const string StellarAsh = "GravitasToolkit_StellarAsh";
        public const string FrozenNursery = "GravitasToolkit_FrozenNursery";
        public const string Comet = "GravitasToolkit_Comet";

        /// <summary>Kinds of our fields, for placement.</summary>
        internal enum Kind
        {
            Slow,
            Gas,
            Mixed,
            Comet,
        }

        /// <summary>One field type: elements, ranges, and the band of the starmap (area share u from the sun) it goes in.</summary>
        internal sealed class Field
        {
            public string Type;
            public Kind Kind;
            public string Anim;
            public float CapacityMin;
            public float CapacityMax;
            public float RefillMin;
            public float RefillMax;
            public int Databanks;
            public float BandMin;
            public float BandMax;
            /// <summary>The gas a gas anomaly gives (worlds without it get the anomaly), else 0.</summary>
            public SimHashes Gas;

            public string PrefabId => PrefabPrefix + Type;
        }

        private const float Cycle = 600f;

        /// <summary>Every field of ours, in a fixed order (sky variety draws from it with the colony's seed).</summary>
        internal static readonly Field[] Fields =
        {
            new Field { Type = Lime, Kind = Kind.Slow, Anim = "rocky_asteroid_field", CapacityMin = 4000f, CapacityMax = 6000f, RefillMin = 100f * Cycle, RefillMax = 150f * Cycle, Databanks = 20, BandMin = 0.5f, BandMax = 1f },
            new Field { Type = Fossil, Kind = Kind.Slow, Anim = "rocky_asteroid_field", CapacityMin = 4000f, CapacityMax = 6000f, RefillMin = 100f * Cycle, RefillMax = 150f * Cycle, Databanks = 20, BandMin = 0.5f, BandMax = 1f },
            new Field { Type = Peat, Kind = Kind.Slow, Anim = "organic_mass_field", CapacityMin = 4000f, CapacityMax = 6000f, RefillMin = 50f * Cycle, RefillMax = 100f * Cycle, Databanks = 20, BandMin = 0.33f, BandMax = 0.67f },
            new Field { Type = Abyssalite, Kind = Kind.Slow, Anim = "rocky_asteroid_field", CapacityMin = 4000f, CapacityMax = 6000f, RefillMin = 100f * Cycle, RefillMax = 150f * Cycle, Databanks = 20, BandMin = 0.67f, BandMax = 1f },
            new Field { Type = Hydrogen, Kind = Kind.Gas, Anim = "gas_giant_cloud", CapacityMin = 10000f, CapacityMax = 20000f, RefillMin = 50f * Cycle, RefillMax = 100f * Cycle, Databanks = 20, BandMin = 0.33f, BandMax = 1f, Gas = SimHashes.Hydrogen },
            new Field { Type = Chlorine, Kind = Kind.Gas, Anim = "chlorine_cloud", CapacityMin = 10000f, CapacityMax = 20000f, RefillMin = 50f * Cycle, RefillMax = 100f * Cycle, Databanks = 20, BandMin = 0.33f, BandMax = 1f, Gas = SimHashes.ChlorineGas },
            new Field { Type = Methane, Kind = Kind.Gas, Anim = "gas_giant_cloud", CapacityMin = 10000f, CapacityMax = 20000f, RefillMin = 50f * Cycle, RefillMax = 100f * Cycle, Databanks = 20, BandMin = 0.33f, BandMax = 1f, Gas = SimHashes.Methane },
            new Field { Type = Oxygen, Kind = Kind.Gas, Anim = "helium_cloud", CapacityMin = 10000f, CapacityMax = 20000f, RefillMin = 50f * Cycle, RefillMax = 100f * Cycle, Databanks = 20, BandMin = 0.33f, BandMax = 1f, Gas = SimHashes.Oxygen },
            new Field { Type = NickelIron, Kind = Kind.Mixed, Anim = "metallic_asteroid_field", CapacityMin = 20000f, CapacityMax = 40000f, RefillMin = 50f * Cycle, RefillMax = 100f * Cycle, Databanks = 30, BandMin = 0.6f, BandMax = 1f },
            new Field { Type = CometRemnant, Kind = Kind.Mixed, Anim = "ice_asteroid_field", CapacityMin = 15000f, CapacityMax = 30000f, RefillMin = 50f * Cycle, RefillMax = 100f * Cycle, Databanks = 30, BandMin = 0.5f, BandMax = 1f },
            new Field { Type = StellarAsh, Kind = Kind.Mixed, Anim = "oxidized_asteroid_field", CapacityMin = 20000f, CapacityMax = 40000f, RefillMin = 50f * Cycle, RefillMax = 100f * Cycle, Databanks = 30, BandMin = 0f, BandMax = 0.35f },
            new Field { Type = FrozenNursery, Kind = Kind.Mixed, Anim = "frozen_ore_field", CapacityMin = 15000f, CapacityMax = 30000f, RefillMin = 50f * Cycle, RefillMax = 100f * Cycle, Databanks = 30, BandMin = 0.6f, BandMax = 1f },
            new Field { Type = Comet, Kind = Kind.Comet, Anim = "interstellar_ice_field", CapacityMin = 15000f, CapacityMax = 25000f, RefillMin = 1e30f, RefillMax = 1e30f, Databanks = 0, BandMin = 0.6f, BandMax = 1f },
        };

        private static Dictionary<HashedString, Field> byType;

        internal static Field Find(HashedString type)
        {
            if (byType == null)
            {
                byType = new Dictionary<HashedString, Field>();
                foreach (Field field in Fields)
                {
                    byType[new HashedString(field.Type)] = field;
                }
            }
            return byType.TryGetValue(type, out Field found) ? found : null;
        }

        internal static Field FindPrefab(string prefabId)
        {
            if (prefabId == null || !prefabId.StartsWith(PrefabPrefix, System.StringComparison.Ordinal))
            {
                return null;
            }
            return Find(new HashedString(prefabId.Substring(PrefabPrefix.Length)));
        }

        public static string CometPrefabId => PrefabPrefix + Comet;

        private static Dictionary<SimHashes, float> Elements(string type)
        {
            switch (type)
            {
                case Lime: return new Dictionary<SimHashes, float> { { SimHashes.Lime, 6f }, { SimHashes.SedimentaryRock, 4f } };
                case Fossil: return new Dictionary<SimHashes, float> { { SimHashes.Fossil, 5f }, { SimHashes.SedimentaryRock, 3f }, { SimHashes.Lime, 2f } };
                case Peat: return new Dictionary<SimHashes, float> { { SimHashes.Peat, 6f }, { SimHashes.Dirt, 4f } };
                case Abyssalite: return new Dictionary<SimHashes, float> { { SimHashes.Katairite, 6f }, { SimHashes.Granite, 4f } };
                case Hydrogen: return new Dictionary<SimHashes, float> { { SimHashes.Hydrogen, 1f } };
                case Chlorine: return new Dictionary<SimHashes, float> { { SimHashes.ChlorineGas, 1f } };
                case Methane: return new Dictionary<SimHashes, float> { { SimHashes.Methane, 1f } };
                case Oxygen: return new Dictionary<SimHashes, float> { { SimHashes.Oxygen, 1f } };
                case NickelIron:
                    // Nickel ore is Prehistoric Planet content; without the pack the shard carries rust instead.
                    return DlcManager.IsContentSubscribed(DlcManager.DLC4_ID)
                        ? new Dictionary<SimHashes, float> { { SimHashes.IronOre, 6f }, { SimHashes.NickelOre, 2f } }
                        : new Dictionary<SimHashes, float> { { SimHashes.IronOre, 6f }, { SimHashes.Rust, 2f } };
                case StellarAsh: return new Dictionary<SimHashes, float> { { SimHashes.Sulfur, 5f }, { SimHashes.Rust, 4f }, { SimHashes.GoldAmalgam, 1f } };
                case FrozenNursery: return new Dictionary<SimHashes, float> { { SimHashes.Ice, 6f }, { SimHashes.Algae, 3f }, { SimHashes.Dirt, 1f } };
                default:
                    // The comet and its remnant: ice, dirty ice, solid carbon dioxide and about 2 % fullerene.
                    return new Dictionary<SimHashes, float> { { SimHashes.Ice, 5f }, { SimHashes.DirtyIce, 3f }, { SimHashes.SolidCarbonDioxide, 1.5f }, { SimHashes.Fullerene, 0.2f } };
            }
        }

        public List<GameObject> CreatePrefabs()
        {
            List<GameObject> result = new List<GameObject>();
            if (!DlcManager.IsExpansion1Active())
            {
                return result;
            }
            List<string> rockOrbit = new List<string>
            {
                Db.Get().OrbitalTypeCategories.iceRock.Id,
                Db.Get().OrbitalTypeCategories.frozenOre.Id,
                Db.Get().OrbitalTypeCategories.rocky.Id,
            };
            List<string> gasOrbit = new List<string>
            {
                Db.Get().OrbitalTypeCategories.iceCloud.Id,
                Db.Get().OrbitalTypeCategories.heliumCloud.Id,
                Db.Get().OrbitalTypeCategories.purpleGas.Id,
            };
            foreach (Field field in Fields)
            {
                HarvestablePOIConfigurator.HarvestablePOIType type = new HarvestablePOIConfigurator.HarvestablePOIType(field.Type, Elements(field.Type), field.Databanks, null,
                    field.CapacityMin, field.CapacityMax, field.RefillMin, field.RefillMax, canProvideArtifacts: false, field.Kind == Kind.Gas ? gasOrbit : rockOrbit, 20, DlcManager.EXPANSION1);
                HarvestablePOIConfig.HarvestablePOIParams def = new HarvestablePOIConfig.HarvestablePOIParams(field.Anim, type);
                Strings.Add(def.nameStringKey.String, SpaceFieldsText.Name(field.Type));
                Strings.Add(def.descStringKey.String, SpaceFieldsText.Description(field.Type));
                result.Add(field.Kind == Kind.Comet ? CreateComet(def) : HarvestablePOIConfig.CreateHarvestablePOI(def));
            }
            return result;
        }

        /// <summary>HarvestablePOIConfig.CreateHarvestablePOI with our grid entity, for the comet's own art; nothing to give at first.</summary>
        private static GameObject CreateComet(HarvestablePOIConfig.HarvestablePOIParams def)
        {
            GameObject go = EntityTemplates.CreateEntity(def.id, def.id);
            go.AddOrGet<SaveLoadRoot>();
            go.AddOrGet<HarvestablePOIConfigurator>().presetType = def.poiType.idHash;
            CometGridEntity entity = go.AddOrGet<CometGridEntity>();
            entity.m_name = Strings.Get(def.nameStringKey);
            entity.m_Anim = def.anim;
            go.AddOrGetDef<HarvestablePOIStates.Def>();
            go.AddOrGet<InfoDescription>().description = Strings.Get(def.descStringKey);
            KPrefabID id = go.GetComponent<KPrefabID>();
            id.requiredDlcIds = def.poiType.GetRequiredDlcIds();
            id.forbiddenDlcIds = def.poiType.GetForbiddenDlcIds();
            return go;
        }

        public void OnPrefabInit(GameObject inst)
        {
        }

        public void OnSpawn(GameObject inst)
        {
        }
    }

    /// <summary>The comet on the starmap: a harvestable field drawn with the game's ice shower art; it tells the comet feature it is there.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class CometGridEntity : HarvestablePOIClusterGridEntity
    {
        public override List<AnimConfig> AnimConfigs => new List<AnimConfig>
        {
            new AnimConfig
            {
                animFile = Assets.GetAnim("shower_cluster_ice_kanim"),
                initialAnim = "idle_loop",
                playMode = KAnim.PlayMode.Loop,
            },
        };

        public override Sprite GetUISprite()
        {
            Sprite sprite = Def.GetUISpriteFromMultiObjectAnim(Assets.GetAnim("shower_cluster_ice_kanim"), "ui");
            return sprite != null ? sprite : base.GetUISprite();
        }

        public override void OnSpawn()
        {
            base.OnSpawn();
            SpaceComet.Spawned(this);
        }

        public override void OnCleanUp()
        {
            SpaceComet.Removed(this);
            base.OnCleanUp();
        }
    }
}
