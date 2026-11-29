using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Fewer supply trips that carry a crumb.
    ///
    /// How a delivery works in the base game: a Duplicant's errand list offers each FetchChore with the
    /// nearest stack it may take (FetchManager.FindFetchTarget walks the per-Duplicant pickup list, which
    /// keeps only the nearest stack per prefab, tag set and storage priority). When the errand starts,
    /// FetchAreaChore.StatesInstance.Begin decides the whole trip: it adds up to 9 more stacks of the same
    /// prefab found in a 9x9 box around that first stack, caps the total at the Duplicant's carry
    /// capacity, gives the errand min(requested, gathered), and hands what is left over to other errands
    /// for the same material within 3 cells of the destination. The amount is fixed there: the errand's
    /// FetchOrder2 immediately re-issues the shortfall as a new errand. So when the nearest stack is a
    /// crumb and nothing else lies in that small box, a Duplicant walks the whole way to deliver it, and
    /// the rest of the request becomes another trip.
    ///
    /// 1. Fuller trips. Right after the game has gathered its own extra stacks, and before it fixes the
    ///    amounts, the feature looks for further stacks of the same material within a few tiles of the
    ///    first one (the "detour" option) and offers them, nearest first, to the game's own gathering
    ///    test, which applies every rule the game uses (reachability, reservations, tags, priorities,
    ///    storages, the 10-stack limit, carry capacity). Each one is also checked with
    ///    FetchManager.IsFetchablePickup, so material a destination refuses (Minimum Freshness, forbidden
    ///    tags, same-priority storages) is never taken. It stops once the trip covers what the errand and
    ///    its grouped errands need, or the carry capacity. Duplicants only (Bionic ones too); Auto-Sweepers
    ///    and Flydos are left alone, and so are "!" emergency errands, which go straight as before. The work
    ///    happens once per trip, on the main thread, never in the errand search.
    ///
    /// 2. Storage bins wait for a worthwhile top-up. A Storage Bin or Conveyor Loader asks
    ///    for material as soon as it is 0.5 kg short of its capacity, so a bin that a conveyor or a
    ///    Duplicant keeps drawing from gets a stream of 2 kg deliveries. With the option set, such a
    ///    storage asks again only when it is short by at least that many kg (or by half its capacity,
    ///    whichever is less). Smart Storage Bins (automation), food storages and every building that uses
    ///    what it is given are not affected.
    /// </summary>
    [FeatureInfo(FeatureCategory.Storage, "sprite:icon_archetype_storage|sprite:icon_errand_supply", Summary = "A Duplicant on a supply errand also picks up more of the same material lying near the first stack, so fewer trips carry crumbs.", IdeaBy = "Peter Han", IdeaMod = "Efficient Supply")]
    internal sealed class EfficientSupply : Feature
    {
        /// <summary>The game's own limit of stacks in one trip (FetchAreaChore's gathering visitor).</summary>
        private const int MaxStacks = 10;

        /// <summary>Candidates ordered into a route; enough for 9 extra stacks with some refusals.</summary>
        private const int MaxRouteCandidates = 32;

        /// <summary>Path cost of one tile of walking for a Duplicant (MinionNavGrid floor transition).</summary>
        private const int NavCostPerTile = 10;

        private static EfficientSupply instance;

        // Fields of the compiler-generated closure of FetchAreaChore.StatesInstance.Begin, resolved by the transpiler.
        private static AccessTools.FieldRef<object, float> closureAvailable;
        private static AccessTools.FieldRef<object, float> closureCarry;
        private static AccessTools.FieldRef<object, Pickupable> closureRoot;
        private static AccessTools.FieldRef<object, FetchAreaChore.StatesInstance> closureThis;
        private static AccessTools.FieldRef<object, List<Pickupable>> closurePotential;
        private static AccessTools.FieldRef<object, List<Chore.Precondition.Context>> closureSucceeded;

        private struct Candidate
        {
            public Pickupable item;
            public int x;
            public int y;
            public int distance;
        }

        private static readonly List<Candidate> candidates = new List<Candidate>();
        private static readonly Comparison<Candidate> ByDistance = (a, b) => a.distance.CompareTo(b.distance);

        public EfficientSupply()
        {
            instance = this;
        }

        public override string Id => "EfficientSupply";

        public override bool IsWanted(Options options) => options.EfficientSupply;

        protected override void InstallPatches()
        {
            Transpiler(AccessTools.Method(typeof(FetchAreaChore.StatesInstance), nameof(FetchAreaChore.StatesInstance.Begin)),
                nameof(Begin_Transpiler), "FetchAreaChore.StatesInstance.Begin");
            Prefix(AccessTools.Method(typeof(FilteredStorage), nameof(FilteredStorage.OnFilterChanged), new[] { typeof(HashSet<Tag>) }),
                nameof(OnFilterChanged_Prefix), "FilteredStorage.OnFilterChanged");
        }

        protected override void OnActiveChanged()
        {
            RefreshBins();
        }

        public override void OnOptionsChanged()
        {
            // Turning the feature on or off is handled by OnActiveChanged; while off there is nothing to refresh.
            if (Active)
            {
                RefreshBins();
            }
        }

        // ---- 1. Fuller trips -------------------------------------------------------------------------

        /// <summary>
        /// Inserts a call to <see cref="OnGathered"/> right after Begin's second partitioner visit (loose items,
        /// then stored items, around the first stack), passing the closure that holds the running total and the
        /// game's gathering visitor.
        /// </summary>
        private static IEnumerable<CodeInstruction> Begin_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            Type closureType = null;
            int closureLocal = -1;
            int visitorLocal = -1;
            for (int i = 0; i + 1 < code.Count; i++)
            {
                if (code[i].opcode != OpCodes.Newobj || !(code[i].operand is ConstructorInfo ctor) || !code[i + 1].IsStloc())
                {
                    continue;
                }
                if (closureType == null && AccessTools.Field(ctor.DeclaringType, "fetch_amount_available") != null)
                {
                    closureType = ctor.DeclaringType;
                    closureLocal = code[i + 1].LocalIndex();
                }
                else if (ctor.DeclaringType == typeof(Func<object, object, Util.IterationInstruction>))
                {
                    visitorLocal = code[i + 1].LocalIndex();
                }
            }
            int visits = 0;
            int lastVisit = -1;
            for (int i = 0; i < code.Count; i++)
            {
                if ((code[i].opcode == OpCodes.Call || code[i].opcode == OpCodes.Callvirt)
                    && code[i].operand is MethodInfo method && method.Name == "ReadonlyVisitEntries")
                {
                    visits++;
                    lastVisit = i;
                }
            }
            if (closureType == null || closureLocal < 0 || visitorLocal < 0 || visits != 2 || !ResolveClosure(closureType))
            {
                // Harmony then fails the patch, and the feature reports itself off on this build.
                throw new InvalidOperationException("FetchAreaChore.StatesInstance.Begin does not have the expected shape");
            }
            code.InsertRange(lastVisit + 1, new[]
            {
                CodeInstruction.LoadLocal(closureLocal),
                CodeInstruction.LoadLocal(visitorLocal),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(EfficientSupply), nameof(OnGathered))),
            });
            return code;
        }

        private static bool ResolveClosure(Type type)
        {
            closureAvailable = Field<float>(type, "fetch_amount_available");
            closureCarry = Field<float>(type, "max_carry_weight");
            closureRoot = Field<Pickupable>(type, "root_fetchable");
            closureThis = Field<FetchAreaChore.StatesInstance>(type, "<>4__this");
            closurePotential = Field<List<Pickupable>>(type, "potential_fetchables");
            closureSucceeded = Field<List<Chore.Precondition.Context>>(type, "succeeded_contexts");
            return closureAvailable != null && closureCarry != null && closureRoot != null && closureThis != null
                && closurePotential != null && closureSucceeded != null;
        }

        /// <summary>A typed reference to an instance field of the closure, or null when it is missing or of another type.</summary>
        private static AccessTools.FieldRef<object, T> Field<T>(Type type, string name)
        {
            FieldInfo field = AccessTools.Field(type, name);
            if (field == null || field.IsStatic || (typeof(T).IsValueType ? field.FieldType != typeof(T) : !typeof(T).IsAssignableFrom(field.FieldType)))
            {
                return null;
            }
            return AccessTools.FieldRefAccess<object, T>(field);
        }

        /// <summary>Called from inside Begin, once per trip, before the trip's amounts are fixed.</summary>
        private static void OnGathered(object closure, Func<object, object, Util.IterationInstruction> visitor)
        {
            if (instance == null || !instance.Active || closure == null || visitor == null)
            {
                return;
            }
            try
            {
                Extend(closure, visitor);
            }
            catch (Exception e)
            {
                Log.WarnOnce("EfficientSupply.Gather", e);
            }
        }

        private static void Extend(object closure, Func<object, object, Util.IterationInstruction> visitor)
        {
            FetchAreaChore.StatesInstance smi = closureThis(closure);
            FetchChore root = smi?.rootChore;
            ChoreConsumerState state = smi?.rootContext.consumerState;
            // Duplicants only: not Auto-Sweepers (no MinionResume, fixed reach) nor Flydos.
            if (root == null || root.destination == null || state == null || state.hasSolidTransferArm
                || state.resume == null || state.navigator == null || state.prefabid == null
                || (state.worker != null && state.worker.IsFetchDrone()))
            {
                return;
            }
            // "!" errands go straight, as in the base game.
            if (root.masterPriority.priority_class == PriorityScreen.PriorityClass.topPriority)
            {
                return;
            }
            Pickupable rootItem = closureRoot(closure);
            List<Pickupable> potential = closurePotential(closure);
            if (rootItem == null || potential == null || potential.Count >= MaxStacks)
            {
                return;
            }
            ref float available = ref closureAvailable(closure);
            float carry = closureCarry(closure);
            float target = Mathf.Min(carry, AmountWanted(root, closureSucceeded(closure)));
            if (available >= target * 0.999f)
            {
                return;
            }
            if (!Game.Instance.fetchManager.prefabIdToFetchables.TryGetValue(rootItem.KPrefabID.PrefabTag, out FetchManager.FetchablesByPrefabId group))
            {
                return;
            }
            Navigator navigator = state.navigator;
            int rootCell = rootItem.cachedCell;
            if (!Grid.IsValidCell(rootCell))
            {
                return;
            }
            int rootCost = rootItem.GetNavigationCost(navigator, rootCell);
            if (rootCost < 0)
            {
                return;
            }
            int tiles = Math.Max(1, Options.Instance.EfficientSupplyDetour);
            // Not much further from the Duplicant than the first stack: walls make a near cell a long walk.
            int maxCost = rootCost + tiles * NavCostPerTile * 3 / 2;
            Grid.CellToXY(rootCell, out int rootX, out int rootY);
            byte world = Grid.WorldIdx[rootCell];
            int workerId = state.prefabid.InstanceID;

            candidates.Clear();
            List<FetchManager.Fetchable> all = group.fetchables.GetDataList();
            for (int i = 0; i < all.Count; i++)
            {
                Pickupable item = all[i].pickupable;
                if (item == null || item == rootItem)
                {
                    continue;
                }
                int cell = item.cachedCell;
                if (!Grid.IsValidCell(cell) || Grid.WorldIdx[cell] != world)
                {
                    continue;
                }
                Grid.CellToXY(cell, out int x, out int y);
                int distance = Math.Abs(x - rootX) + Math.Abs(y - rootY);
                if (distance > tiles || item.UnreservedFetchAmount <= 0f || !item.CouldBePickedUpByMinion(workerId)
                    || potential.Contains(item))
                {
                    continue;
                }
                int cost = item.GetNavigationCost(navigator, cell);
                if (cost < 0 || cost > maxCost)
                {
                    continue;
                }
                // Same tests as the errand's own target, destination rules included (WasteNot's filter hooks in here).
                if (!FetchManager.IsFetchablePickup(item, root, root.destination))
                {
                    continue;
                }
                candidates.Add(new Candidate { item = item, x = x, y = y, distance = distance });
            }
            if (candidates.Count == 0)
            {
                return;
            }
            candidates.Sort(ByDistance);
            int pool = Math.Min(candidates.Count, MaxRouteCandidates);

            int atX = rootX;
            int atY = rootY;
            // A route from the first stack, always to the nearest remaining candidate.
            while (available < target && potential.Count < MaxStacks)
            {
                int best = -1;
                int bestDistance = int.MaxValue;
                for (int i = 0; i < pool; i++)
                {
                    Candidate c = candidates[i];
                    if (c.item == null)
                    {
                        continue;
                    }
                    int d = Math.Abs(c.x - atX) + Math.Abs(c.y - atY);
                    if (d < bestDistance)
                    {
                        bestDistance = d;
                        best = i;
                    }
                }
                if (best < 0)
                {
                    break;
                }
                Candidate next = candidates[best];
                candidates[best] = default(Candidate);
                // The game's own gathering test; it adds the stack and its amount to the trip when it accepts it.
                Util.IterationInstruction result = visitor(next.item, null);
                if (potential.Count > 0 && potential[potential.Count - 1] == next.item)
                {
                    atX = next.x;
                    atY = next.y;
                }
                if (result == Util.IterationInstruction.Halt)
                {
                    break;
                }
            }
            candidates.Clear();
        }

        /// <summary>What the trip can deliver: the errand, plus the errands Begin will group with it (same test as Begin).</summary>
        private static float AmountWanted(FetchChore root, List<Chore.Precondition.Context> grouped)
        {
            float wanted = root.originalAmount;
            if (grouped == null)
            {
                return wanted;
            }
            int deliveries = 1;
            for (int i = 0; i < grouped.Count && deliveries < MaxStacks; i++)
            {
                if (grouped[i].chore is FetchChore other && other != root && other.overrideTarget == null && other.driver == null
                    && other.tagsHash == root.tagsHash && other.requiredTag == root.requiredTag && other.forbidHash == root.forbidHash)
                {
                    wanted += other.originalAmount;
                    deliveries++;
                }
            }
            return wanted;
        }

        // ---- 2. Storage bins wait for a worthwhile top-up ------------------------------------------

        /// <summary>Plain storages only: a Smart Storage Bin's fill level drives automation, so it keeps topping up.</summary>
        private static bool IsBin(FilteredStorage filtered)
        {
            KMonoBehaviour root = filtered.root;
            if (root == null || filtered.storage == null || filtered.choreType != Db.Get().ChoreTypes.StorageFetch)
            {
                return false;
            }
            return (root is StorageLocker && !(root is StorageLockerSmart)) || root is SolidConduitInbox;
        }

        /// <summary>
        /// FilteredStorage re-creates its request here after every change of contents, filter or settings,
        /// for (capacity - stored) as soon as that exceeds the 0.5 kg margin. A small shortfall is held back
        /// until it grows; the next change of contents asks again.
        /// </summary>
        private static bool OnFilterChanged_Prefix(FilteredStorage __instance, HashSet<Tag> tags)
        {
            try
            {
                if (instance == null || !instance.Active || tags == null || tags.Count == 0)
                {
                    return true;
                }
                float minimum = Options.Instance.EfficientSupplyBinTopUp;
                if (minimum <= 0f || !IsBin(__instance))
                {
                    return true;
                }
                float capacity = __instance.GetMaxCapacity();
                float missing = capacity - __instance.storage.storageFullMargin - __instance.GetAmountStored();
                if (missing <= 0f || missing >= Mathf.Min(minimum, capacity * 0.5f))
                {
                    return true;
                }
                // What the original does first, without making the new small request.
                FetchList2 pending = __instance.fetchList;
                if (pending != null)
                {
                    __instance.fetchList = null;
                    pending.Cancel("");
                }
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("EfficientSupply.OnFilterChanged", e);
                return true;
            }
        }

        /// <summary>After a toggle or a new minimum: storages left waiting ask again under the new rule.</summary>
        private static void RefreshBins()
        {
            if (Game.Instance == null)
            {
                return;
            }
            foreach (StorageLocker locker in UnityEngine.Object.FindObjectsByType<StorageLocker>(FindObjectsSortMode.None))
            {
                Refresh(locker != null ? locker.filteredStorage : null);
            }

            foreach (SolidConduitInbox inbox in UnityEngine.Object.FindObjectsByType<SolidConduitInbox>(FindObjectsSortMode.None))
            {
                Refresh(inbox != null ? inbox.filteredStorage : null);
            }
        }

        private static void Refresh(FilteredStorage filtered)
        {
            try
            {
                // A storage with a request in progress keeps it; one that is waiting asks now if it should.
                if (filtered != null && filtered.fetchList == null && filtered.filterable != null && IsBin(filtered))
                {
                    filtered.OnFilterChanged(filtered.filterable.GetTags());
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("EfficientSupply.RefreshBins", e);
            }
        }
    }
}
