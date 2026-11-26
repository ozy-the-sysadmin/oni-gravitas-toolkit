using System.Collections.Generic;
using System.Runtime.Serialization;
using KSerialization;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The achievements pinned in this colony, in the order they were pinned. It sits on the SaveGame object
    /// (added in SaveGame.OnPrefabInit) whatever the option, so pins survive the option being off. A save
    /// loaded without the mod skips this block; nothing else refers to it.
    ///
    /// The type name (namespace + class) is the key of the saved data; do not rename or move it.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class AchievementTrackerData : KMonoBehaviour
    {
        private const int CurrentDataVersion = 1;

        public static AchievementTrackerData Instance { get; private set; }

        /// <summary>ColonyAchievement ids. May hold ids this game no longer has (a DLC switched off); callers skip them.</summary>
        [Serialize]
        private List<string> pinnedIds = new List<string>();

        /// <summary>Format of the saved data, for a future migration.</summary>
        [Serialize]
        private int dataVersion = CurrentDataVersion;

        public List<string> PinnedIds => pinnedIds;

        public bool IsPinned(string id) => pinnedIds.Contains(id);

        public void SetPinned(string id, bool pinned)
        {
            if (string.IsNullOrEmpty(id))
            {
                return;
            }
            if (pinned)
            {
                if (!pinnedIds.Contains(id))
                {
                    pinnedIds.Add(id);
                }
            }
            else
            {
                pinnedIds.Remove(id);
            }
        }

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Instance = this;
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            AchievementTracker.OnColonySpawned();
        }

        protected override void OnCleanUp()
        {
            if (Instance == this)
            {
                Instance = null;
            }
            AchievementTracker.OnColonyCleanedUp();
            base.OnCleanUp();
        }

        [OnDeserialized]
        private void OnDeserialized()
        {
            if (pinnedIds == null)
            {
                pinnedIds = new List<string>();
            }
            pinnedIds.RemoveAll(string.IsNullOrEmpty);
            // Version 1 is the first format: nothing to migrate yet.
            if (dataVersion < CurrentDataVersion)
            {
                dataVersion = CurrentDataVersion;
            }
        }
    }
}
