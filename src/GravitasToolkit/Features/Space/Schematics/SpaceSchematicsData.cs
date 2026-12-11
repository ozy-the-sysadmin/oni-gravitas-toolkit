using System.Collections.Generic;
using KSerialization;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// The schematics of one colony, on its SaveGame object (PrefabComponents.KeepOnSaveGame): which discovery holds
    /// which schematic (drawn once), the ones found, and the artifact kinds studied at a Xenology Bench. Added the
    /// first time schematics are drawn in a colony with Space discoveries; a colony that never had them has none.
    /// Without the mod the game skips this data; the buildings themselves are gone then.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    internal sealed class SpaceSchematicsData : KMonoBehaviour, ISim4000ms
    {
        public static SpaceSchematicsData Instance { get; private set; }

        /// <summary>Schematic building ids found.</summary>
        [Serialize] public List<string> unlocked = new List<string>();

        /// <summary>Discovery record ids, each holding the schematic at the same index of <see cref="recordSchematics"/>.</summary>
        [Serialize] public List<int> recordIds = new List<int>();
        [Serialize] public List<string> recordSchematics = new List<string>();

        /// <summary>The schematics were drawn (once per colony).</summary>
        [Serialize] public bool assigned;

        /// <summary>Artifact prefab ids studied at a Xenology Bench.</summary>
        [Serialize] public List<string> studied = new List<string>();

        /// <summary>Time receivers worked on 3 outposts at once (the Starlight harvest goal), and whether it is reached.</summary>
        [Serialize] public float starlightSeconds;
        [Serialize] public bool starlightDone;

        public static void Forget() => Instance = null;

        public void Sim4000ms(float dt)
        {
            if (StellarCollector.Arrays.Count == 0 && StellarCollector.Receivers.Count == 0)
            {
                return;
            }
            try
            {
                StellarCollector.Tick(this, dt);
            }
            catch (System.Exception e)
            {
                Log.WarnOnce("SpaceSchematics.Stellar", e);
            }
        }

        public static bool IsUnlocked(string id) => Instance != null && Instance.unlocked.Contains(id);

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Instance = this;
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            Instance = this;
            unlocked = unlocked ?? new List<string>();
            recordIds = recordIds ?? new List<int>();
            recordSchematics = recordSchematics ?? new List<string>();
            studied = studied ?? new List<string>();
        }

        protected override void OnCleanUp()
        {
            if (Instance == this)
            {
                Instance = null;
            }
            base.OnCleanUp();
        }

        /// <summary>The schematic a discovery holds, or null.</summary>
        public string SchematicOf(int recordId)
        {
            int index = recordIds.IndexOf(recordId);
            return index >= 0 && index < recordSchematics.Count ? recordSchematics[index] : null;
        }
    }
}
