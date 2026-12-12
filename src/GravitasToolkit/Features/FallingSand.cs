using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// When a Duplicant digs out a cell and the loose solid above it (sand, regolith, snow...) falls, a
    /// dig errand is placed where that material lands, at the priority of the dig that set it off.
    ///
    /// How the game does it: the sim reports a solid cell that lost its support as an UnstableCellInfo;
    /// Game.StepTheSim passes it to UnstableGroundManager.Spawn(cell, ...), which removes nothing itself
    /// (the sim already did) and appends a pooled falling object to fallingObjects. UnstableGroundManager
    /// .Update moves nothing either (GameComps.Gravities does); each frame it checks every falling
    /// object and, once the cell below is solid, sends SimMessages.AddRemoveSubstance for the object's
    /// cell and releases it through ReleaseGO. The solid appears there a sim tick later.
    ///
    /// The feature:
    ///  1. Diggable.DoDigTick (only a dig errand being worked calls it) remembers the cell and the
    ///     errand's priority for a few seconds of game time. Robo-Miners, meteors, melting and doors
    ///     remove cells by other paths and are never remembered.
    ///  2. Spawn of a falling cell whose cell below is remembered tags the falling object with that
    ///     priority and remembers its own cell too, so the next cell up in a sand column is caught as
    ///     well. Comet.DepositTiles also calls Spawn; those are skipped.
    ///  3. ReleaseGO of a tagged object, except from ClearCell (sandbox/debug clearing), queues its
    ///     cell; once the solid is there, a dig errand is placed unless one exists, a build order sits
    ///     in the cell, or the cell has become a tile.
    /// Nothing is saved: material in mid-air when the colony is saved lands without an errand.
    /// </summary>
    [FeatureInfo(FeatureCategory.Duplicants, "sprite:icon_action_dig", Summary = "Sand, regolith or snow that falls when a Duplicant digs beneath it is marked for digging where it lands.", IdeaBy = "Peter Han", IdeaMod = "Falling Sand")]
    internal sealed class FallingSand : Feature
    {
        /// <summary>How long a dug cell, or a cell that started falling from one, sets off tagging.</summary>
        private const float SourceLifetime = 10f;

        /// <summary>How long a landing waits for the sim to add the solid before it is dropped.</summary>
        private const float LandingTimeout = 3f;

        private const string DigPlacerId = "DigPlacer";

        private static FallingSand instance;

        private struct Source
        {
            public PrioritySetting Priority;
            public float Time;
        }

        private struct PendingSpawn
        {
            public int Cell;
            public GameObject Falling;
        }

        private struct PendingLanding
        {
            public int Cell;
            public PrioritySetting Priority;
            public float Deadline;
        }

        private static readonly Comparison<PendingSpawn> BottomFirst = (a, b) => a.Cell.CompareTo(b.Cell);

        private readonly Dictionary<int, Source> sources = new Dictionary<int, Source>();
        private readonly List<int> expired = new List<int>();
        private readonly List<PendingSpawn> pendingSpawns = new List<PendingSpawn>();
        private readonly Dictionary<GameObject, PrioritySetting> tagged = new Dictionary<GameObject, PrioritySetting>();
        private readonly List<PendingLanding> pendingLandings = new List<PendingLanding>();

        private Game ownerGame;
        private bool ticking;
        private bool inComet;
        private bool inClearCell;

        public FallingSand()
        {
            instance = this;
        }

        public override string Id => "FallingSand";

        public override string[] ConflictingMods => new[] { "PeterHan.FallingSand" };

        public override bool IsWanted(Options options) => options.FallingSand;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(Diggable), nameof(Diggable.DoDigTick)),
                nameof(Diggable_DoDigTick_Postfix), "Diggable.DoDigTick");
            Postfix(AccessTools.Method(typeof(UnstableGroundManager), nameof(UnstableGroundManager.Spawn),
                    new[] { typeof(int), typeof(Element), typeof(float), typeof(float), typeof(byte), typeof(int) }),
                nameof(UnstableGroundManager_Spawn_Postfix), "UnstableGroundManager.Spawn");
            Prefix(AccessTools.Method(typeof(UnstableGroundManager), nameof(UnstableGroundManager.ReleaseGO)),
                nameof(UnstableGroundManager_ReleaseGO_Prefix), "UnstableGroundManager.ReleaseGO");
            Prefix(AccessTools.Method(typeof(UnstableGroundManager), nameof(UnstableGroundManager.ClearCell)),
                nameof(ClearCell_Prefix), "UnstableGroundManager.ClearCell");
            Finalizer(AccessTools.Method(typeof(UnstableGroundManager), nameof(UnstableGroundManager.ClearCell)),
                nameof(ClearCell_Finalizer), "UnstableGroundManager.ClearCell");
            Prefix(AccessTools.Method(typeof(Comet), nameof(Comet.DepositTiles)),
                nameof(Comet_DepositTiles_Prefix), "Comet.DepositTiles");
            Finalizer(AccessTools.Method(typeof(Comet), nameof(Comet.DepositTiles)),
                nameof(Comet_DepositTiles_Finalizer), "Comet.DepositTiles");
        }

        protected override void OnActiveChanged()
        {
            if (!Active)
            {
                Reset();
            }
        }

        private void Reset()
        {
            sources.Clear();
            pendingSpawns.Clear();
            tagged.Clear();
            pendingLandings.Clear();
            StopTicking();
        }

        /// <summary>Forgets everything when a different colony (or none) is loaded.</summary>
        private bool CheckColony()
        {
            Game game = Game.Instance;
            if (game != ownerGame)
            {
                Reset();
                ownerGame = game;
            }
            return game != null && GameClock.Instance != null;
        }

        private void StartTicking()
        {
            if (!ticking)
            {
                ticking = true;
                Ticker.Update += OnTick;
            }
        }

        private void StopTicking()
        {
            if (ticking)
            {
                ticking = false;
                Ticker.Update -= OnTick;
            }
        }

        private static void OnTick()
        {
            try
            {
                FallingSand self = instance;
                if (!self.Active || !self.CheckColony())
                {
                    self.Reset();
                    return;
                }
                self.FlushSpawns();
                self.ProcessLandings();
                if (self.pendingSpawns.Count == 0 && self.pendingLandings.Count == 0)
                {
                    self.StopTicking();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("FallingSand.Tick", e);
                instance.Reset();
            }
        }

        // Called for each work tick of every dig errand being worked: a dictionary write.
        private static void Diggable_DoDigTick_Postfix(Diggable __instance)
        {
            try
            {
                FallingSand self = instance;
                if (!self.Active || !__instance.WillDigTile() || !self.CheckColony())
                {
                    return;
                }
                Prioritizable prioritizable = __instance.prioritizable;
                if (prioritizable == null)
                {
                    return;
                }
                self.AddSource(__instance.GetCell(), prioritizable.GetMasterPriority());
            }
            catch (Exception e)
            {
                Log.WarnOnce("FallingSand.DoDigTick", e);
            }
        }

        private void AddSource(int cell, PrioritySetting priority)
        {
            float now = GameClock.Instance.GetTime();
            if (sources.Count >= 256)
            {
                PruneSources(now);
            }
            sources[cell] = new Source { Priority = priority, Time = now };
        }

        private void PruneSources(float now)
        {
            expired.Clear();
            foreach (KeyValuePair<int, Source> entry in sources)
            {
                if (now - entry.Value.Time > SourceLifetime)
                {
                    expired.Add(entry.Key);
                }
            }
            foreach (int cell in expired)
            {
                sources.Remove(cell);
            }
            expired.Clear();
        }

        private static void UnstableGroundManager_Spawn_Postfix(UnstableGroundManager __instance, int cell)
        {
            try
            {
                FallingSand self = instance;
                if (self.sources.Count == 0 || self.inComet || !self.Active)
                {
                    return;
                }
                List<GameObject> falling = __instance.fallingObjects;
                if (falling.Count == 0)
                {
                    return;
                }
                // Spawn appends the new falling object last. The decision waits for the end of the sim
                // step: a whole column can be reported at once, in any order.
                self.pendingSpawns.Add(new PendingSpawn { Cell = cell, Falling = falling[falling.Count - 1] });
                self.StartTicking();
            }
            catch (Exception e)
            {
                Log.WarnOnce("FallingSand.Spawn", e);
            }
        }

        /// <summary>Tags falls that started on top of a dug cell, bottom cell first so a column chains.</summary>
        private void FlushSpawns()
        {
            if (pendingSpawns.Count == 0)
            {
                return;
            }
            pendingSpawns.Sort(BottomFirst);
            float now = GameClock.Instance.GetTime();
            foreach (PendingSpawn spawn in pendingSpawns)
            {
                int below = Grid.CellBelow(spawn.Cell);
                if (spawn.Falling == null || !Grid.IsValidCell(below) || Grid.WorldIdx[below] != Grid.WorldIdx[spawn.Cell])
                {
                    continue;
                }
                if (sources.TryGetValue(below, out Source source) && now - source.Time <= SourceLifetime)
                {
                    tagged[spawn.Falling] = source.Priority;
                    // The cell this material left: whatever rests on it falls next.
                    sources[spawn.Cell] = new Source { Priority = source.Priority, Time = now };
                }
            }
            pendingSpawns.Clear();
        }

        // Also runs when any pooled sand effect finishes its animation: return early when nothing is tagged.
        private static void UnstableGroundManager_ReleaseGO_Prefix(GameObject go)
        {
            try
            {
                FallingSand self = instance;
                if (self.pendingSpawns.Count > 0 && self.Active && self.CheckColony())
                {
                    // In case it lands before the next tick.
                    self.FlushSpawns();
                }
                if (self.tagged.Count == 0 || go == null || !self.tagged.TryGetValue(go, out PrioritySetting priority))
                {
                    return;
                }
                self.tagged.Remove(go);
                if (self.inClearCell || !self.Active || GameClock.Instance == null)
                {
                    return;
                }
                int cell = Grid.PosToCell(go.transform.GetPosition());
                if (!Grid.IsValidCell(cell))
                {
                    return;
                }
                self.pendingLandings.Add(new PendingLanding
                {
                    Cell = cell,
                    Priority = priority,
                    Deadline = GameClock.Instance.GetTime() + LandingTimeout,
                });
                self.StartTicking();
            }
            catch (Exception e)
            {
                Log.WarnOnce("FallingSand.ReleaseGO", e);
            }
        }

        /// <summary>Waits for the sim to add the landed solid, then marks it for digging.</summary>
        private void ProcessLandings()
        {
            if (pendingLandings.Count == 0)
            {
                return;
            }
            float now = GameClock.Instance.GetTime();
            for (int i = pendingLandings.Count - 1; i >= 0; i--)
            {
                PendingLanding landing = pendingLandings[i];
                if (Grid.Solid[landing.Cell])
                {
                    pendingLandings.RemoveAt(i);
                    PlaceDig(landing.Cell, landing.Priority);
                }
                else if (now > landing.Deadline)
                {
                    pendingLandings.RemoveAt(i);
                }
            }
        }

        /// <summary>
        /// The tile branch of DigTool.PlaceDig, without its dependence on the dig tool's current filter
        /// settings, and only for loose material that is not already marked or under a build order.
        /// </summary>
        private static void PlaceDig(int cell, PrioritySetting priority)
        {
            if (Grid.Foundation[cell] || !Grid.Element[cell].IsUnstable || Grid.Element[cell].hardness == byte.MaxValue)
            {
                return;
            }
            if (Grid.Objects[cell, (int)ObjectLayer.DigPlacer] != null)
            {
                return;
            }
            for (int layer = 0; layer < (int)ObjectLayer.NumLayers; layer++)
            {
                GameObject occupant = Grid.Objects[cell, layer];
                if (occupant != null && occupant.GetComponent<Constructable>() != null)
                {
                    return;
                }
            }
            GameObject prefab = Assets.GetPrefab(new Tag(DigPlacerId));
            if (prefab == null)
            {
                return;
            }
            GameObject placer = Util.KInstantiate(prefab);
            Diggable diggable = placer.GetComponent<Diggable>();
            diggable.digTypeFlags = (int)Diggable.DiggableType.Tile;
            placer.SetActive(true);
            Grid.Objects[cell, (int)ObjectLayer.DigPlacer] = placer;
            Grid.SceneLayer layer2 = DigTool.Instance != null ? DigTool.Instance.visualizerLayer : Grid.SceneLayer.Move;
            Vector3 position = Grid.CellToPosCBC(cell, layer2);
            position.z -= 0.15f;
            placer.transform.SetPosition(position);
            EasingAnimations easing = placer.GetComponentInChildren<EasingAnimations>();
            if (easing != null)
            {
                easing.PlayAnimation("ScaleUp", 0f);
            }
            Prioritizable prioritizable = placer.GetComponent<Prioritizable>();
            if (prioritizable != null)
            {
                prioritizable.SetMasterPriority(priority);
            }
        }

        private static void ClearCell_Prefix()
        {
            instance.inClearCell = true;
        }

        private static Exception ClearCell_Finalizer(Exception __exception)
        {
            instance.inClearCell = false;
            return __exception;
        }

        private static void Comet_DepositTiles_Prefix()
        {
            instance.inComet = true;
        }

        private static Exception Comet_DepositTiles_Finalizer(Exception __exception)
        {
            instance.inComet = false;
            return __exception;
        }
    }
}
