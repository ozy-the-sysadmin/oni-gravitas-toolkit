using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using KSerialization;
using Newtonsoft.Json;

namespace GravitasToolkit.Features.Space
{
    /// <summary>What a discovery is: its kind decides its art, its requirement and its rewards.</summary>
    internal static class DiscoveryKind
    {
        public const string Derelict = "Derelict";
        public const string CryoPod = "CryoPod";
        /// <summary>An anomaly to study: a rocket with a research module parked a few cycles (SpaceAnomalies).</summary>
        public const string Anomaly = "Anomaly";
        /// <summary>The Gravitas vault, hidden until three code fragments are found (SpaceStations).</summary>
        public const string Vault = "Vault";
    }

    internal enum DiscoveryState
    {
        /// <summary>Its hex is not revealed: nothing shows.</summary>
        Hidden,
        /// <summary>Revealed: an unknown signal on the starmap.</summary>
        Signal,
        /// <summary>A rocket went there: its kind shows.</summary>
        Identified,
        /// <summary>The reward was given: it stays as a landmark.</summary>
        Claimed,
    }

    /// <summary>What the event asks for. Never a way to fail: bring something, stay a while, or have someone aboard.</summary>
    internal static class RequirementKind
    {
        /// <summary>Material in the rocket's cargo bays, used up when claiming.</summary>
        public const string Bring = "Bring";
        /// <summary>A rocket stopped at the hex this many cycles (any rocket, any number of visits).</summary>
        public const string Park = "Park";
        /// <summary>A Duplicant aboard who learned the skill.</summary>
        public const string Skill = "Skill";
        /// <summary>A rocket carrying a research module stopped at the hex this many cycles (any visits).</summary>
        public const string Study = "Study";
    }

    /// <summary>The extra reward on top of a derelict's stash.</summary>
    internal static class ExtraReward
    {
        public const string None = "";
        /// <summary>Reveals two other discoveries' hexes.</summary>
        public const string FlightLog = "FlightLog";
        /// <summary>A space trait for one Duplicant aboard (chosen in the event).</summary>
        public const string Trait = "Trait";
        /// <summary>A colony bonus.</summary>
        public const string Bonus = "Bonus";
        /// <summary>A Vacillator Recharge in the hex (one or two per colony).</summary>
        public const string Recharge = "Recharge";
        /// <summary>A Gravitas schematic (SpaceSchematicRewards; databanks until the schematics feature takes it).</summary>
        public const string Schematic = "Schematic";
        /// <summary>The next locked Gravitas journal, note or e-mail in the database.</summary>
        public const string Lore = "Lore";
    }

    /// <summary>One item left in the hex for the cargo bays: an element tag (kg) or an entity prefab (units).</summary>
    internal sealed class RewardItem
    {
        public string Tag;
        public float Amount;
    }

    /// <summary>One discovery, rolled once from the colony's seed when the feature first ran in the colony, then saved.</summary>
    internal sealed class DiscoveryRecord
    {
        public int Id;
        public string Kind;
        public int R;
        public int Q;
        public DiscoveryState State;
        /// <summary>1 near the start, 3 far.</summary>
        public int Tier;
        /// <summary>Variant of the art and of the texts.</summary>
        public int Look;
        public List<RewardItem> Items = new List<RewardItem>();
        public string Extra = ExtraReward.None;
        public string TraitId;
        public string ReqKind;
        public string ReqTag;
        public float ReqAmount;
        public string ReqSkill;
        /// <summary>A second requirement on top of the first: a Duplicant aboard with this skill (the vault).</summary>
        public string AlsoSkill;
        /// <summary>The schematic a Schematic reward gives; empty for one from the colony's pool.</summary>
        public string SchematicId;
        /// <summary>Seconds a rocket stood at the hex (for a Park requirement).</summary>
        public float ParkedSeconds;

        [JsonIgnore]
        public AxialI Hex => new AxialI(R, Q);
    }

    /// <summary>
    /// The discoveries of one colony, on its SaveGame object (PrefabComponents.KeepOnSaveGame): the records and the
    /// colony bonuses collected. Added the first time Space discoveries run in a colony with a sun; a colony that never
    /// used it has none. Without the mod the game skips this component's data and the colony is vanilla. The records are
    /// kept as one JSON string, so the save holds only a string and simple lists.
    /// </summary>
    [SerializationConfig(KSerialization.MemberSerialization.OptIn)]
    internal sealed class SpaceDiscoveriesData : KMonoBehaviour, ISim1000ms
    {
        public static SpaceDiscoveriesData Instance { get; private set; }

        [Serialize] private string recordsJson;

        /// <summary>The records were rolled (once per colony).</summary>
        [Serialize] public bool placed;

        /// <summary>Colony bonus ids collected (SpaceBonuses).</summary>
        [Serialize] public List<string> bonuses = new List<string>();

        /// <summary>The anomalies were rolled (once per colony, also into a colony whose other records came first).</summary>
        [Serialize] public bool anomaliesPlaced;

        /// <summary>The vault was rolled.</summary>
        [Serialize] public bool vaultPlaced;

        /// <summary>Code fragments found: "station:r,q" for a Gravitas station visited by crew, "derelict:id" for a derelict.</summary>
        [Serialize] public List<string> fragments = new List<string>();

        public List<DiscoveryRecord> Records = new List<DiscoveryRecord>();

        public static void Forget() => Instance = null;

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Instance = this;
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            Instance = this;
            SpaceDiscoveries.Refresh();
        }

        protected override void OnCleanUp()
        {
            if (Instance == this)
            {
                Instance = null;
            }
            base.OnCleanUp();
        }

        [OnSerializing]
        private void OnSerializing()
        {
            try
            {
                recordsJson = JsonConvert.SerializeObject(Records);
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceDiscoveries.Save", e);
            }
        }

        [OnDeserialized]
        private void OnDeserialized()
        {
            try
            {
                Records = string.IsNullOrEmpty(recordsJson) ? new List<DiscoveryRecord>()
                    : JsonConvert.DeserializeObject<List<DiscoveryRecord>>(recordsJson) ?? new List<DiscoveryRecord>();
                bonuses = bonuses ?? new List<string>();
                fragments = fragments ?? new List<string>();
            }
            catch (Exception e)
            {
                Records = new List<DiscoveryRecord>();
                Log.WarnOnce("SpaceDiscoveries.Load", e);
            }
        }

        /// <summary>The next free record id.</summary>
        public int NextId()
        {
            int id = 0;
            foreach (DiscoveryRecord record in Records)
            {
                id = System.Math.Max(id, record.Id);
            }
            return id + 1;
        }

        public DiscoveryRecord Find(int id)
        {
            foreach (DiscoveryRecord record in Records)
            {
                if (record.Id == id)
                {
                    return record;
                }
            }
            return null;
        }

        public void Sim1000ms(float dt)
        {
            SpaceDiscoveries.Tick(this, dt);
        }
    }
}
