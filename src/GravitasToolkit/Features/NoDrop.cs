using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// A Duplicant carrying a delivery who stops for a short, self-resolving interruption (catching their breath,
    /// an emote, a cough, a bladder accident...) keeps the load and then finishes the delivery, instead of dropping
    /// it where they stand (which, on a ladder, sends it to the bottom of the shaft).
    ///
    /// How the base game drops a load: not through the DropUnusedInventory chore (its monitor is never started in
    /// this version) but in <see cref="MinionModifiers"/>.OnBeginChore, which empties the Duplicant's carry
    /// storage at the start of every chore. An interrupting chore therefore dumps the load the moment it begins.
    ///
    /// What the feature does:
    ///  1. When a Duplicant's running <see cref="FetchAreaChore"/> with something in hand is replaced by one of the
    ///     short chore types in <see cref="KeepLoadTypes"/> (<see cref="ChoreDriver.SetChore"/>), and that short chore
    ///     actually begins (inside the same SetChore call), it remembers the delivery that was cut short. A chore that
    ///     is only queued, or chosen but never begun, leaves no record.
    ///  2. While that record stands, a short chore beginning does not empty the hands. Any other chore beginning
    ///     (sleep, eating, a player's move order, incapacitation, death, a new errand...) clears the record and the
    ///     game drops the load as usual.
    ///  3. When the Duplicant next looks for a chore with nothing running (<see cref="ChoreConsumer.FindNextChore"/>),
    ///     it builds the game's own context for the interrupted fetch errand with the carried item as the fetch
    ///     target and runs all of that errand's preconditions (still requested, permitted, work time, destination
    ///     reachable and operational, automation). If the errand is gone (cancelled, taken by someone else), any
    ///     other open errand that wants the item is tried. If one passes, the Duplicant resumes with it, unless the
    ///     brain found something that would have interrupted the delivery anyway (a need, an emergency, a higher
    ///     priority class); then the load is dropped as in the base game.
    ///  4. The resumed <see cref="FetchAreaChore"/> skips its pickup phase (the item is already in hand) and goes
    ///     straight to delivering; its start does not empty the hands.
    /// The load therefore always ends up delivered, or dropped by the game's own rule at the next chore that is
    /// not a short interruption, and a record never outlives <see cref="RecordLifetimeSeconds"/>.
    /// Duplicants only (Bionic ones included): robots drop through RobotAi and are not touched.
    /// </summary>
    [FeatureInfo(FeatureCategory.Duplicants, "sprite:icon_errand_storage", IdeaBy = "Ony", IdeaMod = "No Drop")]
    internal sealed class NoDrop : Feature
    {
        /// <summary>
        /// Safety limit on how long a Duplicant may hold a load between the interruption and resuming. Catching
        /// breath from empty takes well under a minute; past this the next chore drops the load as in the game.
        /// </summary>
        private const float RecordLifetimeSeconds = 120f;

        /// <summary>Most preconditions runs when looking for another errand for the load (once per interruption).</summary>
        private const int MaxFallbackCandidates = 32;

        private static NoDrop instance;

        private sealed class Record
        {
            public ChoreConsumer consumer;
            public GameObject minion;
            public FetchChore fetch;
            public float startTime;
            /// <summary>Set when the resumed errand has been handed to the brain.</summary>
            public Pickupable resumeItem;
            /// <summary>The resumed FetchAreaChore, once it has begun.</summary>
            public Chore resumeChore;
        }

        /// <summary>Usually empty; at most one entry per interrupted Duplicant.</summary>
        private static readonly List<Record> records = new List<Record>();

        /// <summary>
        /// Set by the SetChore prefix for the duration of that one SetChore call: the delivery about to be cut short
        /// and the short chore replacing it. It becomes a record only if that very chore begins (inside SetChore, where
        /// ChoreDriver begins the next chore synchronously); a chore that is chosen but never begins leaves nothing.
        /// </summary>
        private static Record candidate;
        private static Chore candidateChore;

        private static HashSet<ChoreType> keepLoadTypes;

        public NoDrop()
        {
            instance = this;
        }

        public override string Id => "NoDrop";

        public override string[] ConflictingMods => new[] { "NoDrop" };

        public override bool IsWanted(Options options) => options.NoDrop;

        protected override void InstallPatches()
        {
            MethodBase setChore = AccessTools.Method(typeof(ChoreDriver), nameof(ChoreDriver.SetChore));
            Prefix(setChore, nameof(ChoreDriver_SetChore_Prefix), "ChoreDriver.SetChore");
            Finalizer(setChore, nameof(ChoreDriver_SetChore_Finalizer), "ChoreDriver.SetChore");
            Prefix(AccessTools.Method(typeof(MinionModifiers), nameof(MinionModifiers.OnBeginChore)),
                nameof(MinionModifiers_OnBeginChore_Prefix), "MinionModifiers.OnBeginChore");
            Postfix(AccessTools.Method(typeof(ChoreConsumer), nameof(ChoreConsumer.FindNextChore)),
                nameof(ChoreConsumer_FindNextChore_Postfix), "ChoreConsumer.FindNextChore");
            Postfix(AccessTools.Method(typeof(FetchAreaChore.StatesInstance), nameof(FetchAreaChore.StatesInstance.Begin)),
                nameof(FetchAreaChore_Begin_Postfix), "FetchAreaChore.StatesInstance.Begin");
            ForgetOnSceneLoad(() =>
            {
                records.Clear();
                candidate = null;
                candidateChore = null;
            });
        }

        protected override void OnActiveChanged()
        {
            records.Clear();
        }

        /// <summary>
        /// Short chores a Duplicant returns from, done where they stand or a few steps away, that never use the
        /// carry storage. Sleep (Narcolepsy included), eating, toilets, stress reactions, fleeing, moving on the
        /// player's order and anything longer are left out on purpose: those drop the load as in the game.
        /// </summary>
        private static HashSet<ChoreType> KeepLoadTypes
        {
            get
            {
                if (keepLoadTypes == null)
                {
                    Database.ChoreTypes types = Db.Get().ChoreTypes;
                    keepLoadTypes = new HashSet<ChoreType>();
                    ChoreType[] wanted =
                    {
                        types.RecoverBreath,
                        types.BionicAbsorbOxygen_Critical,
                        types.EmoteHighPriority,
                        types.Emote,
                        types.Cough,
                        types.Vomit,
                        types.RadiationPain,
                        types.WaterDamageZap,
                        types.Fart,
                        types.Pee,
                    };
                    foreach (ChoreType type in wanted)
                    {
                        if (type != null)
                        {
                            keepLoadTypes.Add(type);
                        }
                    }
                }
                return keepLoadTypes;
            }
        }

        private static int IndexOf(GameObject minion)
        {
            for (int i = 0; i < records.Count; i++)
            {
                if (records[i].minion == minion)
                {
                    return i;
                }
            }
            return -1;
        }

        private static float Now => GameClock.Instance != null ? GameClock.Instance.GetTime() : 0f;

        private static bool IsExpired(Record record)
        {
            return record.consumer == null || record.minion == null || Now - record.startTime > RecordLifetimeSeconds;
        }

        private static bool HasLoad(Storage storage)
        {
            return storage != null && storage.items.Count > 0;
        }

        // Runs on every chore switch of every Duplicant and critter: the type test comes first.
        private static void ChoreDriver_SetChore_Prefix(ChoreDriver __instance, Chore.Precondition.Context context)
        {
            candidate = null;
            candidateChore = null;
            try
            {
                if (!instance.Active || context.chore == null || !(__instance.GetCurrentChore() is FetchAreaChore fetchArea))
                {
                    return;
                }
                if (!KeepLoadTypes.Contains(context.chore.choreType) || __instance.GetComponent<MinionModifiers>() == null)
                {
                    return;
                }
                FetchAreaChore.StatesInstance smi = fetchArea.smi;
                if (smi == null || smi.deliveries.Count == 0 || !HasLoad(__instance.GetComponent<Storage>()))
                {
                    return;
                }
                FetchChore fetch = smi.deliveries[0].chore;
                ChoreConsumer consumer = __instance.GetComponent<ChoreConsumer>();
                if (fetch == null || consumer == null)
                {
                    return;
                }
                // Only a candidate: it becomes a record when this short chore actually begins (OnBeginChore below).
                candidate = new Record
                {
                    consumer = consumer,
                    minion = __instance.gameObject,
                    fetch = fetch,
                };
                candidateChore = context.chore;
            }
            catch (Exception e)
            {
                candidate = null;
                candidateChore = null;
                Log.WarnOnce("NoDrop.SetChore", e);
            }
        }

        /// <summary>A candidate never outlives its SetChore call, whether the chore began, was cancelled or it threw.</summary>
        private static Exception ChoreDriver_SetChore_Finalizer(Exception __exception)
        {
            candidate = null;
            candidateChore = null;
            return __exception;
        }

        // Runs at the start of every Duplicant chore; the original empties the carry storage. Return false to keep it.
        private static bool MinionModifiers_OnBeginChore_Prefix(MinionModifiers __instance, object data)
        {
            if (candidate != null && candidate.minion == __instance.gameObject)
            {
                // The short stop chosen in SetChore is beginning now: from here on the delivery counts as interrupted.
                Record started = candidate;
                Chore stopChore = candidateChore;
                candidate = null;
                candidateChore = null;
                try
                {
                    if (instance.Active && data is Chore beginning && ReferenceEquals(beginning, stopChore)
                        && HasLoad(__instance.GetComponent<Storage>()))
                    {
                        int old = IndexOf(__instance.gameObject);
                        if (old >= 0)
                        {
                            records.RemoveAt(old);
                        }
                        started.startTime = Now;
                        records.Add(started);
                        return false;
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("NoDrop.BeginStop", e);
                }
            }
            if (records.Count == 0)
            {
                return true;
            }
            try
            {
                int index = IndexOf(__instance.gameObject);
                if (index < 0)
                {
                    return true;
                }
                Record record = records[index];
                if (!instance.Active || IsExpired(record) || !(data is Chore chore))
                {
                    records.RemoveAt(index);
                    return true;
                }
                if (record.resumeChore != null && chore == record.resumeChore)
                {
                    // The resumed delivery: it already took the load as its deliverables.
                    records.RemoveAt(index);
                    return false;
                }
                if (record.resumeItem == null && KeepLoadTypes.Contains(chore.choreType))
                {
                    return false;
                }
                records.RemoveAt(index);
                return true;
            }
            catch (Exception e)
            {
                records.Clear();
                Log.WarnOnce("NoDrop.OnBeginChore", e);
                return true;
            }
        }

        // Runs on every brain update of every Duplicant: return at once unless someone was interrupted.
        private static void ChoreConsumer_FindNextChore_Postfix(ChoreConsumer __instance, ref Chore.Precondition.Context out_context, ref bool __result)
        {
            if (records.Count == 0)
            {
                return;
            }
            try
            {
                int index = IndexOf(__instance.gameObject);
                if (index < 0)
                {
                    return;
                }
                Record record = records[index];
                if (!instance.Active || IsExpired(record))
                {
                    records.RemoveAt(index);
                    return;
                }
                if (record.resumeItem != null || __instance.choreDriver == null || __instance.choreDriver.HasChore())
                {
                    // Already resumed, or still busy with the interruption.
                    return;
                }
                if (__result && out_context.chore != null && KeepLoadTypes.Contains(out_context.chore.choreType))
                {
                    // Another short interruption first; the record stays.
                    return;
                }
                Storage storage = __instance.GetComponent<Storage>();
                if (!HasLoad(storage))
                {
                    records.RemoveAt(index);
                    return;
                }
                if (!TryBuildResume(__instance, record, storage, out Chore.Precondition.Context resume)
                    || (__result && out_context.chore != null && WouldInterrupt(out_context, resume)))
                {
                    // The next chore's start drops the load, as in the game.
                    records.RemoveAt(index);
                    return;
                }
                record.resumeItem = (Pickupable)resume.data;
                out_context = resume;
                __result = true;
            }
            catch (Exception e)
            {
                records.Clear();
                Log.WarnOnce("NoDrop.FindNextChore", e);
            }
        }

        /// <summary>The brain's choice beats the delivery: a need or emergency that would interrupt it, or a higher priority class.</summary>
        private static bool WouldInterrupt(Chore.Precondition.Context chosen, Chore.Precondition.Context resume)
        {
            Chore chore = chosen.chore;
            if (chosen.masterPriority.priority_class == PriorityScreen.PriorityClass.topPriority
                && resume.masterPriority.priority_class != PriorityScreen.PriorityClass.topPriority)
            {
                return true;
            }
            if (chore.choreType.interruptPriority > resume.chore.choreType.interruptPriority)
            {
                return true;
            }
            return chosen.masterPriority.priority_class > resume.masterPriority.priority_class;
        }

        /// <summary>
        /// The interrupted errand if it still passes all its preconditions with a carried item as the target,
        /// otherwise the best other open errand that wants a carried item.
        /// </summary>
        private static bool TryBuildResume(ChoreConsumer consumer, Record record, Storage storage, out Chore.Precondition.Context best)
        {
            best = default;
            List<GameObject> items = storage.items;
            for (int i = 0; i < items.Count; i++)
            {
                Pickupable pickupable = items[i] != null ? items[i].GetComponent<Pickupable>() : null;
                if (pickupable != null && pickupable.storage == storage)
                {
                    // The cell recorded at pickup time; the fetch target's reachability is tested from where it is now.
                    pickupable.UpdateCachedCellFromStoragePosition();
                }
            }
            if (IsOpenFor(record.fetch, consumer) && TryContext(record.fetch, consumer, items, out best))
            {
                return true;
            }
            GlobalChoreProvider provider = GlobalChoreProvider.Instance;
            if (provider == null || !provider.fetchMap.TryGetValue(consumer.gameObject.GetMyParentWorldId(), out List<FetchChore> chores))
            {
                return false;
            }
            bool found = false;
            int tried = 0;
            for (int i = 0; i < chores.Count && tried < MaxFallbackCandidates; i++)
            {
                FetchChore chore = chores[i];
                if (chore == record.fetch || !IsOpenFor(chore, consumer) || !WantsAny(chore, items))
                {
                    continue;
                }
                tried++;
                if (TryContext(chore, consumer, items, out Chore.Precondition.Context context)
                    && (!found || context.CompareTo(best) > 0))
                {
                    best = context;
                    found = true;
                }
            }
            return found;
        }

        private static bool IsOpenFor(FetchChore chore, ChoreConsumer consumer)
        {
            return chore != null && chore.provider != null && !chore.isComplete && chore.driver == null
                && (chore.overrideTarget == null || chore.overrideTarget == consumer) && chore.destination != null
                && !chore.isNull;
        }

        private static bool Wants(FetchChore chore, KPrefabID item)
        {
            return chore.criteria == FetchChore.MatchCriteria.MatchID
                ? chore.tags.Contains(item.PrefabTag)
                : item.HasTag(chore.tagsFirst);
        }

        private static bool WantsAny(FetchChore chore, List<GameObject> items)
        {
            for (int i = 0; i < items.Count; i++)
            {
                KPrefabID item = items[i] != null ? items[i].GetComponent<KPrefabID>() : null;
                if (item != null && Wants(chore, item))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Runs every precondition of the errand with each matching carried item as the fetch target.</summary>
        private static bool TryContext(FetchChore chore, ChoreConsumer consumer, List<GameObject> items, out Chore.Precondition.Context result)
        {
            result = default;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] == null)
                {
                    continue;
                }
                Pickupable pickupable = items[i].GetComponent<Pickupable>();
                if (pickupable == null || !Wants(chore, pickupable.KPrefabID))
                {
                    continue;
                }
                Chore.Precondition.Context context = new Chore.Precondition.Context(chore, consumer.consumerState, false, pickupable);
                context.RunPreconditions();
                if (context.IsSuccess() && context.data is Pickupable target && target == pickupable)
                {
                    result = context;
                    return true;
                }
            }
            return false;
        }

        // Every FetchAreaChore start. Only the one handed out by FindNextChore above is changed: with the target
        // already in hand, it has nothing to pick up. Without reservations its fetch phase goes straight to
        // delivering, which takes everything in the carry storage as its deliverables.
        private static void FetchAreaChore_Begin_Postfix(FetchAreaChore.StatesInstance __instance, Chore.Precondition.Context context)
        {
            if (records.Count == 0)
            {
                return;
            }
            try
            {
                if (context.consumerState == null || context.consumerState.consumer == null)
                {
                    return;
                }
                int index = IndexOf(context.consumerState.consumer.gameObject);
                if (index < 0)
                {
                    return;
                }
                Record record = records[index];
                if (record.resumeItem == null || !ReferenceEquals(context.data, record.resumeItem)
                    || record.resumeItem.storage == null || record.resumeItem.storage.gameObject != record.minion)
                {
                    return;
                }
                __instance.fetchables.Clear();
                record.resumeChore = __instance.master;
            }
            catch (Exception e)
            {
                Log.WarnOnce("NoDrop.FetchAreaBegin", e);
            }
        }
    }
}
