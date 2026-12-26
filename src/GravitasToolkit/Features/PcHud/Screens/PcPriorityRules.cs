using System.Collections.Generic;
using KSerialization;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The errand levels set per asteroid (or rocket) in the PC interface's Priorities window, saved with the colony on the
    /// SaveGame object: what a new Duplicant starts with there. Added at the first change; without the mod the game skips
    /// its saved block, and each Duplicant's own levels are the game's.
    /// Do not rename or move this class: saved data is matched by its full type name.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    internal sealed class PcPriorityRules : KMonoBehaviour
    {
        public static PcPriorityRules Instance { get; private set; }

        /// <summary>World id, then errand type id, then level (0-5).</summary>
        [Serialize]
        private Dictionary<int, Dictionary<string, int>> levels = new Dictionary<int, Dictionary<string, int>>();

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

        public bool Knows(int world) => levels.ContainsKey(world);

        public bool TryGet(int world, string errand, out int level)
        {
            level = 0;
            return levels.TryGetValue(world, out Dictionary<string, int> of) && of.TryGetValue(errand, out level);
        }

        public void Set(int world, string errand, int level)
        {
            if (!levels.TryGetValue(world, out Dictionary<string, int> of))
            {
                levels[world] = of = new Dictionary<string, int>();
            }
            of[errand] = level;
        }

        /// <summary>A copy, for undo.</summary>
        public Dictionary<int, Dictionary<string, int>> Copy()
        {
            Dictionary<int, Dictionary<string, int>> copy = new Dictionary<int, Dictionary<string, int>>();
            foreach (KeyValuePair<int, Dictionary<string, int>> of in levels)
            {
                copy[of.Key] = new Dictionary<string, int>(of.Value);
            }
            return copy;
        }

        public void Restore(Dictionary<int, Dictionary<string, int>> copy) => levels = copy;

        /// <summary>Forgets rockets and asteroids that are gone: the game gives their number to the next one.</summary>
        public void Prune()
        {
            List<int> gone = null;
            foreach (int world in levels.Keys)
            {
                if (!PcPlaces.Exists(world))
                {
                    (gone = gone ?? new List<int>()).Add(world);
                }
            }
            gone?.ForEach(world => levels.Remove(world));
        }
    }
}
