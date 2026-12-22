using System;
using System.Collections.Generic;
using KSerialization;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The plant kinds pinned in the column's Plants tab, per world, saved with the colony on the SaveGame object. Added at
    /// the first pin; without the mod the game skips its saved block.
    /// Do not rename or move this class: saved data is matched by its full type name.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    internal sealed class PcPlantPins : KMonoBehaviour
    {
        public static PcPlantPins Instance { get; private set; }

        /// <summary>One entry per pin: "world/F|W/PrefabId" (farmed or wild).</summary>
        [Serialize]
        private List<string> pins = new List<string>();

        /// <summary>Bumped on every change, so the tab can tell when to list again.</summary>
        public int Version { get; private set; }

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

        private static string Prefix(int world, bool farmed) => world + (farmed ? "/F/" : "/W/");

        public void ForWorld(int world, Action<Tag, bool> each)
        {
            string farmed = Prefix(world, true), wild = Prefix(world, false);
            foreach (string pin in pins)
            {
                bool isFarmed = pin.StartsWith(farmed, StringComparison.Ordinal);
                if (isFarmed || pin.StartsWith(wild, StringComparison.Ordinal))
                {
                    each(new Tag(pin.Substring(farmed.Length)), isFarmed);
                }
            }
        }

        public bool IsPinned(int world, Tag plant, bool farmed) => pins.Contains(Prefix(world, farmed) + plant.Name);

        public void SetPinned(int world, Tag plant, bool farmed, bool pinned)
        {
            string pin = Prefix(world, farmed) + plant.Name;
            pins.Remove(pin);
            if (pinned)
            {
                pins.Add(pin);
            }
            Version++;
        }
    }
}
