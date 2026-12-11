using System.Collections.Generic;
using System.Runtime.Serialization;
using KSerialization;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Which schedule hours are Exercise hours, as saved. The game's own save never holds the Exercise group id:
    /// while it is written those hours are Work hours (an unknown group id would break loading without this mod),
    /// and this list says which of them to turn back into Exercise hours on load.
    ///
    /// It sits on the SaveGame object (added in SaveGame.OnPrefabInit whatever the option), which is written and
    /// read before the ScheduleManager, so the list is ready when the schedules spawn. A save loaded without the
    /// mod skips this block and keeps those hours as Work hours.
    ///
    /// The type name (namespace + class) is the key of the saved data; do not rename or move it.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class GymScheduleData : KMonoBehaviour
    {
        private const int CurrentDataVersion = 2;

        public static GymScheduleData Instance { get; private set; }

        /// <summary>Index of the schedule in ScheduleManager's list, one entry per Exercise hour.</summary>
        [Serialize]
        private List<int> scheduleIndices = new List<int>();

        /// <summary>Name of that schedule when saved: an entry is restored only if it still matches.</summary>
        [Serialize]
        private List<string> scheduleNames = new List<string>();

        /// <summary>Block index in that schedule, all timetables counted (0-23 first timetable, 24-47 second...).</summary>
        [Serialize]
        private List<int> blockIndices = new List<int>();

        /// <summary>
        /// The whole row of that schedule as saved (its blocks' group ids, Exercise written as Work): an entry is restored
        /// only if the row is unchanged, so hours repainted while the option was off are left alone. Empty before version 2.
        /// </summary>
        [Serialize]
        private List<string> scheduleRows = new List<string>();

        /// <summary>Format of the saved data, for a future migration.</summary>
        [Serialize]
        private int dataVersion = CurrentDataVersion;

        public int Count => blockIndices.Count;

        public void Clear()
        {
            scheduleIndices.Clear();
            scheduleNames.Clear();
            blockIndices.Clear();
            scheduleRows.Clear();
        }

        public void Add(int schedule, string name, int block, string row)
        {
            scheduleIndices.Add(schedule);
            scheduleNames.Add(name ?? string.Empty);
            blockIndices.Add(block);
            scheduleRows.Add(row ?? string.Empty);
        }

        /// <summary>One entry; <paramref name="row"/> is null for an entry saved before rows were kept.</summary>
        public void Get(int i, out int schedule, out string name, out int block, out string row)
        {
            schedule = scheduleIndices[i];
            name = scheduleNames[i];
            block = blockIndices[i];
            row = i < scheduleRows.Count ? scheduleRows[i] : null;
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
            if (scheduleIndices == null || scheduleNames == null || blockIndices == null
                || scheduleIndices.Count != blockIndices.Count || scheduleNames.Count != blockIndices.Count)
            {
                scheduleIndices = new List<int>();
                scheduleNames = new List<string>();
                blockIndices = new List<int>();
            }
            if (scheduleRows == null || scheduleRows.Count != blockIndices.Count)
            {
                // Version 1 kept no rows: its entries are restored on the index and name check alone.
                scheduleRows = new List<string>();
            }
            if (dataVersion < CurrentDataVersion)
            {
                dataVersion = CurrentDataVersion;
            }
        }
    }
}
