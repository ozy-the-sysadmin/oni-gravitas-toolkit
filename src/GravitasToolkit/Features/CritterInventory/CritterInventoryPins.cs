using System.Collections.Generic;
using KSerialization;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The critter kinds pinned to the resources panel, per world, saved with the colony. It sits on the
    /// SaveGame object (added in SaveGame.OnPrefabInit); without the mod the game skips its saved block.
    /// Kept apart from WorldInventory.pinnedResources so nothing the game reads from there changes.
    /// Do not rename or move this class: saved data is matched by its full type name.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    internal sealed class CritterInventoryPins : KMonoBehaviour
    {
        private const char Separator = '/';

        public static CritterInventoryPins Instance { get; private set; }

        /// <summary>One entry per pin: "world/T|W/AdultPrefabId".</summary>
        [Serialize]
        private List<string> pins = new List<string>();

        private readonly HashSet<CritterKind> worldPins = new HashSet<CritterKind>();
        private int cachedWorld = -1;
        private int cachedVersion = -1;
        private int version;

        /// <summary>Bumped on every change, so screens can tell when to resync.</summary>
        public int Version => version;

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

        /// <summary>The kinds pinned on one world. The set is reused; do not keep or modify it.</summary>
        public HashSet<CritterKind> ForWorld(int world)
        {
            if (world != cachedWorld || version != cachedVersion)
            {
                cachedWorld = world;
                cachedVersion = version;
                worldPins.Clear();
                if (pins == null)
                {
                    pins = new List<string>();
                }
                foreach (string entry in pins)
                {
                    if (TryParse(entry, out int entryWorld, out CritterKind kind) && entryWorld == world)
                    {
                        worldPins.Add(kind);
                    }
                }
            }
            return worldPins;
        }

        public bool IsPinned(int world, CritterKind kind) => ForWorld(world).Contains(kind);

        public void SetPinned(int world, CritterKind kind, bool pinned)
        {
            string entry = Format(world, kind);
            pins.Remove(entry);
            if (pinned)
            {
                pins.Add(entry);
            }
            version++;
        }

        public void UnpinAll(int world)
        {
            pins.RemoveAll(entry => TryParse(entry, out int entryWorld, out _) && entryWorld == world);
            version++;
        }

        private static string Format(int world, CritterKind kind)
        {
            return world.ToString() + Separator + (kind.Tame ? "T" : "W") + Separator + kind.Adult.Name;
        }

        private static bool TryParse(string entry, out int world, out CritterKind kind)
        {
            world = -1;
            kind = default;
            if (string.IsNullOrEmpty(entry))
            {
                return false;
            }
            string[] parts = entry.Split(new[] { Separator }, 3);
            if (parts.Length != 3 || !int.TryParse(parts[0], out world) || parts[2].Length == 0)
            {
                return false;
            }
            kind = new CritterKind(new Tag(parts[2]), parts[1] == "T");
            return true;
        }
    }
}
