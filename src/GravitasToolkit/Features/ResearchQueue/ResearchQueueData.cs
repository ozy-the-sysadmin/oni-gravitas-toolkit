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
    /// Once the player has moved a row in the Queue box, the list holds every row in the order shown; the rows that
    /// came in only as research another one needs are listed in <see cref="NeededIds"/> too, so cancelling what needs
    /// them drops them as well.
    ///
    /// The type name (namespace + class) is the key of the saved data; do not rename or move it.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class ResearchQueueData : KMonoBehaviour
    {
        // 2: neededIds added.
        private const int CurrentDataVersion = 2;

        public static ResearchQueueData Instance { get; private set; }

        /// <summary>Tech ids, first to research first. May hold ids already researched or unknown; callers prune.</summary>
        [Serialize]
        private List<string> targetIds = new List<string>();

        /// <summary>Ids in <see cref="targetIds"/> that are there only because a later one needs them.</summary>
        [Serialize]
        private List<string> neededIds = new List<string>();

        /// <summary>Format of the saved data, for a future migration.</summary>
        [Serialize]
        private int dataVersion = CurrentDataVersion;

        public List<string> TargetIds => targetIds;

        public List<string> NeededIds => neededIds;

        public bool IsNeeded(string id) => neededIds.Contains(id);

        public void Clear()
        {
            targetIds.Clear();
            neededIds.Clear();
        }

        /// <summary>Drops marks of ids no longer listed.</summary>
        public void PruneNeeded()
        {
            for (int i = neededIds.Count - 1; i >= 0; i--)
            {
                if (!targetIds.Contains(neededIds[i]))
                {
                    neededIds.RemoveAt(i);
                }
            }
        }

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
            // Version 1 had no needed marks: every listed id was a target of its own.
            if (neededIds == null || dataVersion < 2)
            {
                neededIds = new List<string>();
            }
            if (dataVersion < CurrentDataVersion)
            {
                dataVersion = CurrentDataVersion;
            }
        }
    }
}
