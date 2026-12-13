using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Loose items that end up inside Neutronium (any natural solid of hardness 255, the game's own "cannot be dug" test in
    /// Diggable) are moved to the nearest cell nearby that is not Neutronium, in the same world. That cell may be open (the
    /// item falls as usual) or an ordinary diggable solid (the item is entombed there as the game entombs any item, and
    /// digging releases it), so an item is never carried past diggable rock into a space it could not have reached.
    ///
    /// How items get there in the base game (Pickupable, GravityComponents, Comet, EntombedItemManager, WorldGenSpawner):
    ///  - Pickupable.TryToOffsetIfBuried pushes an item out of a cell only when it is a built tile (Grid.Foundation) or has
    ///    sim cell properties; a natural solid entombs it (HandleSolidCell). Neutronium is never dug, so it stays forever.
    ///  - A solid ore chunk entombed that way is absorbed by EntombedItemManager into plain data (cell, element, mass ...)
    ///    released only when the cell stops being solid; other items stay live, tagged Entombed, unselectable.
    ///  - Debris reaches Neutronium mainly from meteor impacts (Comet spawns its ore up to ~1.3 cells from the impact point,
    ///    inside walls too) and from sideways throws: GravityComponents treats a wall cell under the item's new position as a
    ///    floor and puts the item on top of it, inside the wall when the wall is taller than one cell.
    ///  - Worldgen items whose cell is solid wait in WorldGenSpawner until the cell opens.
    ///
    /// Patches (all check Active first):
    ///  - Pickupable.TryToOffsetIfBuried prefix (an item spawning, a solid change in its cell, a worker starting on it):
    ///    moves the item first, then the game's own code runs at the new cell.
    ///  - Pickupable.OnCellChange prefix (each time a loose item enters another cell): an item entering Neutronium is put back
    ///    where it came from (or the nearest usable cell) and this one change is skipped; the move raises the next one.
    ///  - Game.OnSpawn postfix: once per colony, after everything has spawned, one pass over the entombed-item data, the
    ///    waiting worldgen items and the loose items. The same pass runs when the option is turned on in a running colony.
    /// Nothing is saved.
    /// </summary>
    [FeatureInfo(FeatureCategory.Storage, "sprite:status_item_entombed|sprite:icon_errand_tidy",
        Summary = "Items stuck inside Neutronium, where they could never be dug out, are moved to the nearest cell that is not Neutronium.", IdeaBy = "Sgt_Imalas", IdeaMod = "Bury Me Not!")]
    internal sealed class UnburyItems : Feature
    {
        /// <summary>Furthest a buried item is moved, in cells on either axis. Items reach Neutronium by a cell or two (a
        /// sideways bounce, meteor debris); asteroid borders are 4-16 cells thick (WorldBorderThickness 10, range 6), so an
        /// item deeper than this has no business being dug up for free and is left alone.</summary>
        private const int SearchRadius = 4;

        private static readonly CellOffset[] SearchOffsets = BuildOffsets(SearchRadius);

        private static readonly System.Action OnColonyReady = () => FreeAllSafe("colony load");

        private static UnburyItems instance;

        public UnburyItems()
        {
            instance = this;
        }

        public override string Id => "UnburyItems";

        public override string[] ConflictingMods => new[] { "UndigYourself" };

        public override bool IsWanted(Options options) => options.UnburyItems;

        protected override void InstallPatches()
        {
            Prefix(AccessTools.Method(typeof(Pickupable), nameof(Pickupable.TryToOffsetIfBuried)),
                nameof(TryToOffsetIfBuried_Prefix), "Pickupable.TryToOffsetIfBuried");
            Prefix(AccessTools.Method(typeof(Pickupable), nameof(Pickupable.OnCellChange)),
                nameof(OnCellChange_Prefix), "Pickupable.OnCellChange");
            Postfix(AccessTools.Method(typeof(Game), nameof(Game.OnSpawn)), nameof(Game_OnSpawn_Postfix), "Game.OnSpawn");
        }

        protected override void OnActiveChanged()
        {
            if (Active && Game.Instance != null && SaveGame.Instance != null)
            {
                FreeAllSafe("option turned on");
            }
        }

        // Up first (Neutronium is mostly floor), nearest ring first, then straight before diagonal.
        private static CellOffset[] BuildOffsets(int radius)
        {
            List<CellOffset> offsets = new List<CellOffset>();
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    if (dx != 0 || dy != 0)
                    {
                        offsets.Add(new CellOffset(dx, dy));
                    }
                }
            }
            offsets.Sort((a, b) =>
            {
                int c = Math.Max(Math.Abs(a.x), Math.Abs(a.y)).CompareTo(Math.Max(Math.Abs(b.x), Math.Abs(b.y)));
                if (c == 0)
                {
                    c = (Math.Abs(a.x) + Math.Abs(a.y)).CompareTo(Math.Abs(b.x) + Math.Abs(b.y));
                }
                if (c == 0)
                {
                    c = b.y.CompareTo(a.y);
                }
                return c != 0 ? c : a.x.CompareTo(b.x);
            });
            return offsets.ToArray();
        }

        /// <summary>A natural solid no Duplicant can ever dig: Diggable cancels and never works hardness 255. In the base
        /// game only Neutronium (Unobtanium) has it. Built tiles are left to the game, which pushes items out of them.</summary>
        private static bool IsUndiggable(int cell)
        {
            return Grid.Solid[cell] && !Grid.Foundation[cell] && Grid.Element[cell].hardness == byte.MaxValue;
        }

        /// <summary>An item lying in the world: not stored, carried or worn, and not a living Duplicant, critter or robot
        /// (those have their own rescue). A dead Duplicant counts, as the game's own push out of built tiles treats it.</summary>
        private static bool IsLoose(Pickupable pickupable)
        {
            KPrefabID id = pickupable.KPrefabID;
            if (pickupable.storage != null || id == null || id.HasTag(GameTags.Stored) || id.HasTag(GameTags.Equipped))
            {
                return false;
            }
            return id.HasTag(GameTags.Corpse) || IsItem(pickupable.gameObject);
        }

        /// <summary>Not something that moves by itself: Duplicants, critters and robots have a Navigator or Health.</summary>
        private static bool IsItem(GameObject go)
        {
            return go.GetComponent<Health>() == null && go.GetComponent<Navigator>() == null;
        }

        /// <summary>The cell the item came from when it is usable, else the nearest usable cell; InvalidCell for none.</summary>
        private static int FindTarget(int from, int cameFrom)
        {
            byte world = Grid.WorldIdx[from];
            // 255 is "no world"; it is also what every cell holds before the world grid is set up while loading.
            if (world == byte.MaxValue)
            {
                return Grid.InvalidCell;
            }
            Vector2I origin = Grid.CellToXY(from);
            if (cameFrom != from && Grid.IsValidCell(cameFrom) && IsTarget(cameFrom, world))
            {
                Vector2I xy = Grid.CellToXY(cameFrom);
                if (Math.Abs(xy.x - origin.x) <= SearchRadius && Math.Abs(xy.y - origin.y) <= SearchRadius)
                {
                    return cameFrom;
                }
            }
            for (int i = 0; i < SearchOffsets.Length; i++)
            {
                int x = origin.x + SearchOffsets[i].x;
                int y = origin.y + SearchOffsets[i].y;
                if (x < 0 || y < 0 || x >= Grid.WidthInCells || y >= Grid.HeightInCells)
                {
                    continue;
                }
                int cell = Grid.XYToCell(x, y);
                if (IsTarget(cell, world))
                {
                    return cell;
                }
            }
            return Grid.InvalidCell;
        }

        private static bool IsTarget(int cell, byte world)
        {
            return Grid.WorldIdx[cell] == world && !IsUndiggable(cell);
        }

        /// <summary>Places the item in the cell as the game's TryToOffsetIfBuried does, keeping its depth, and restarts its
        /// fall with no speed so a thrown item does not fly back into the wall.</summary>
        private static void Relocate(Pickupable pickupable, int cell)
        {
            if (!pickupable.handleFallerComponents && !Grid.Solid[cell])
            {
                // A corpse has no faller to bring it down: put it on the floor below, within its world.
                byte world = Grid.WorldIdx[cell];
                int below = Grid.CellBelow(cell);
                while (Grid.IsValidCell(below) && Grid.WorldIdx[below] == world && !Grid.Solid[below])
                {
                    cell = below;
                    below = Grid.CellBelow(cell);
                }
            }
            Vector3 position = Grid.CellToPosCBC(cell, Grid.SceneLayer.Move);
            KCollider2D collider = pickupable.GetComponent<KCollider2D>();
            if (collider != null)
            {
                position.y += GravityComponent.GetGroundOffset(collider);
            }
            position.z = pickupable.transform.GetPosition().z;
            pickupable.transform.SetPosition(position);
            pickupable.RemoveFaller();
            pickupable.AddFaller(Vector2.zero);
        }

        /// <summary>Moves a loose item out of an undiggable cell. False when it is not in one or no cell qualifies.</summary>
        private static bool TryFree(Pickupable pickupable, int cell, int cameFrom)
        {
            if (!Grid.IsValidCell(cell) || !IsUndiggable(cell) || !IsLoose(pickupable))
            {
                return false;
            }
            int target = FindTarget(cell, cameFrom);
            if (target == Grid.InvalidCell)
            {
                return false;
            }
            Relocate(pickupable, target);
            return true;
        }

        // Runs when a loose item spawns, when a solid change reaches its cell, and when a worker starts on it.
        private static void TryToOffsetIfBuried_Prefix(Pickupable __instance)
        {
            try
            {
                if (instance.Active)
                {
                    TryFree(__instance, Grid.PosToCell(__instance), __instance.cachedCell);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("UnburyItems.TryToOffsetIfBuried", e);
            }
        }

        // Runs each time a loose item enters a new cell. cachedCell is still the cell it left.
        private static bool OnCellChange_Prefix(Pickupable __instance)
        {
            try
            {
                if (!instance.Active)
                {
                    return true;
                }
                if (!TryFree(__instance, Grid.PosToCell(__instance.transform.GetPosition()), __instance.cachedCell))
                {
                    return true;
                }
                // The game's own handling at the new cell (built tile push-out, entombed state). The move raises a fresh
                // cell change next frame, which updates the item's partitioner entries and cached cell as usual.
                __instance.TryToOffsetIfBuried(CellOffset.none);
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("UnburyItems.OnCellChange", e);
                return true;
            }
        }

        private static void Game_OnSpawn_Postfix(Game __instance)
        {
            try
            {
                // Runs from the first Game.LateUpdate, once every saved object has spawned and the world grid is set.
                __instance.OnSpawnComplete += OnColonyReady;
            }
            catch (Exception e)
            {
                Log.WarnOnce("UnburyItems.Game.OnSpawn", e);
            }
        }

        private static void FreeAllSafe(string reason)
        {
            try
            {
                if (instance.Active && Game.Instance != null && SaveGame.Instance != null && Grid.WorldIdx != null)
                {
                    int waiting = FreeWorldGenItems();
                    int data = FreeEntombedData();
                    int live = FreeLiveItems();
                    if (waiting + data + live > 0)
                    {
                        Log.Info("UnburyItems (" + reason + "): moved " + live + " items, " + data + " entombed ores and "
                            + waiting + " unspawned map items out of Neutronium");
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("UnburyItems.FreeAll", e);
            }
        }

        /// <summary>Worldgen items held back because their cell is solid. Spawned in place only when a cell qualifies; the
        /// spawn runs Pickupable.OnSpawn, whose TryToOffsetIfBuried (patched above) moves the new item.</summary>
        private static int FreeWorldGenItems()
        {
            WorldGenSpawner spawner = SaveGame.Instance.worldGenSpawner;
            if (spawner == null || spawner.spawnables == null)
            {
                return 0;
            }
            ListPool<WorldGenSpawner.Spawnable, UnburyItems>.PooledList found = ListPool<WorldGenSpawner.Spawnable, UnburyItems>.Allocate();
            foreach (WorldGenSpawner.Spawnable spawnable in spawner.spawnables)
            {
                int cell = spawnable.cell;
                if (spawnable.isSpawned || !spawnable.solidChangedPartitionerEntry.IsValid() || !Grid.IsValidCell(cell)
                    || !IsUndiggable(cell) || FindTarget(cell, cell) == Grid.InvalidCell)
                {
                    continue;
                }
                // Items only: critters that wait in rock (burrowers) have Health and their own behaviour.
                GameObject prefab = Assets.GetPrefab(spawnable.GetPrefabTag());
                if (prefab != null && prefab.GetComponent<Pickupable>() != null && IsItem(prefab))
                {
                    found.Add(spawnable);
                }
            }
            foreach (WorldGenSpawner.Spawnable spawnable in found)
            {
                spawnable.Spawn();
            }
            int count = found.Count;
            found.Recycle();
            return count;
        }

        /// <summary>Ore chunks the EntombedItemManager turned into data: each is spawned at its new cell as the manager itself
        /// spawns one whose cell was dug out. In a diggable solid the new chunk is entombed again there by the game.</summary>
        private static int FreeEntombedData()
        {
            EntombedItemManager manager = SaveGame.Instance.entombedItemManager;
            EntombedItemVisualizer visualizer = Game.Instance.GetComponent<EntombedItemVisualizer>();
            if (manager == null || visualizer == null)
            {
                return 0;
            }
            int count = 0;
            for (int i = manager.cells.Count - 1; i >= 0; i--)
            {
                int cell = manager.cells[i];
                if (!Grid.IsValidCell(cell) || !IsUndiggable(cell))
                {
                    continue;
                }
                Element element = ElementLoader.FindElementByHash((SimHashes)manager.elementIds[i]);
                int target = element == null || element.substance == null ? Grid.InvalidCell : FindTarget(cell, cell);
                if (target == Grid.InvalidCell)
                {
                    continue;
                }
                float mass = manager.masses[i];
                float temperature = manager.temperatures[i];
                byte diseaseIdx = manager.diseaseIndices[i];
                int diseaseCount = manager.diseaseCounts[i];
                visualizer.RemoveItem(cell);
                manager.RemoveItem(i);
                element.substance.SpawnResource(Grid.CellToPosCCC(target, Grid.SceneLayer.Ore), mass, temperature, diseaseIdx, diseaseCount);
                count++;
            }
            return count;
        }

        /// <summary>Live items already entombed in Neutronium (or loaded before the world grid was ready). The game's own
        /// TryToOffsetIfBuried, with the prefix above, moves each and clears its entombed state.</summary>
        private static int FreeLiveItems()
        {
            ListPool<Pickupable, UnburyItems>.PooledList found = ListPool<Pickupable, UnburyItems>.Allocate();
            List<Pickupable> items = Components.Pickupables.Items;
            for (int i = 0; i < items.Count; i++)
            {
                Pickupable pickupable = items[i];
                if (pickupable == null || pickupable.storage != null)
                {
                    continue;
                }
                int cell = Grid.PosToCell(pickupable);
                if (Grid.IsValidCell(cell) && IsUndiggable(cell) && IsLoose(pickupable) && FindTarget(cell, cell) != Grid.InvalidCell)
                {
                    found.Add(pickupable);
                }
            }
            foreach (Pickupable pickupable in found)
            {
                if (pickupable != null)
                {
                    pickupable.TryToOffsetIfBuried(CellOffset.none);
                }
            }
            int count = found.Count;
            found.Recycle();
            return count;
        }
    }
}
