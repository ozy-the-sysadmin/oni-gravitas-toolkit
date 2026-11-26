using System.Collections.Generic;
using System.Runtime.Serialization;
using KSerialization;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The colony's research targets, in the order they are to be researched. The first one is the game's own
    /// target (<c>Research.saveData.targetResearchId</c>); the others wait behind it. It sits on the SaveGame
    /// object (added in SaveGame.OnPrefabInit) and exists whether or not the option is on, so the queue survives
    /// the option being switched off. A save loaded without the mod skips this block and keeps the game's target.
    ///
    /// The type name (namespace + class) is the key of the saved data; do not rename or move it.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class ResearchQueueData : KMonoBehaviour
    {
        private const int CurrentDataVersion = 1;

        public static ResearchQueueData Instance { get; private set; }

        /// <summary>Tech ids, first to research first. May hold ids already researched or unknown; callers prune.</summary>
        [Serialize]
        private List<string> targetIds = new List<string>();

        /// <summary>Format of the saved data, for a future migration.</summary>
        [Serialize]
        private int dataVersion = CurrentDataVersion;

        public List<string> TargetIds => targetIds;

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Instance = this;
        }

        protected override void OnCleanUp()
        {
            if (Instance == this)
            {
                Instance = null;
            }
            base.OnCleanUp();
        }

        [OnDeserialized]
        private void OnDeserialized()
        {
            if (targetIds == null)
            {
                targetIds = new List<string>();
            }
            // Version 1 is the first format: nothing to migrate yet.
            if (dataVersion < CurrentDataVersion)
            {
                dataVersion = CurrentDataVersion;
            }
        }
    }
}
