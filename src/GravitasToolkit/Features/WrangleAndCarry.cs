using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The Duplicant who has just wrangled a critter carries it to a Critter Drop-Off (or another building that
    /// asks for critters) as their next errand, instead of leaving it bagged on the floor for whoever picks up
    /// the delivery later.
    ///
    /// How the base game does it: wrangling (<see cref="Capturable"/> work, or a Critter/Fish Pick-Up's
    /// <see cref="FixedCaptureChore"/>) ends in <see cref="Baggable.SetWrangled"/>, which adds the Bagged tag. The
    /// critter's own brain then enters BaggedStates, which adds Creatures.Deliverable, and only then can the
    /// drop-off's CreatureFetch <see cref="FetchChore"/> target it. The Duplicant's chore has just ended, so the
    /// scheduler re-evaluates their brain within a couple of frames, usually before the critter has updated.
    ///
    /// What the feature does: it remembers the wrangler. When that Duplicant's brain next looks for a chore
    /// (<see cref="ChoreConsumer.FindNextChore"/>), it builds the game's own context for an open CreatureFetch
    /// chore with this exact critter as the fetch target and runs every precondition of that chore against the
    /// Duplicant (permissions, work schedule, reachability through doors, building operational, automation). If
    /// one passes, it hands that context to the brain in place of an ordinary work errand; the game then turns it
    /// into its usual FetchAreaChore. Personal needs, emergencies and "!" priority errands still win.
    ///
    /// Timing: the brain scheduler updates one Duplicant per frame, so without help the wrangler would not look
    /// again for tens of frames in a large colony. While the critter is not yet deliverable the wrangler is held,
    /// empty-handed, for at most <see cref="HoldFrames"/> frames with their brain re-queued on every pass, and the
    /// critter's tag change re-queues the brain the moment it becomes deliverable. The hold matters: once the
    /// Duplicant has started another ordinary errand the game's interrupt rule (which this feature keeps) no longer
    /// lets the delivery replace it, so a hold of a few frames is what makes the carry reliable. All limits count
    /// rendered frames, which is also what the brain scheduler counts, so game speed does not change them.
    /// </summary>
    [FeatureInfo(FeatureCategory.Duplicants, "building:CritterDropOff", IdeaBy = "Sanchozz", IdeaMod = "Wrangle & Carry")]
    internal sealed class WrangleAndCarry : Feature
    {
        /// <summary>Longest wait, empty-handed, for the critter to become deliverable (about a quarter second).</summary>
        private const int HoldFrames = 15;

        /// <summary>How long after the wrangle the delivery is still offered, if the wrangler is free by then.</summary>
        private const int OfferFrames = 300;

        private static WrangleAndCarry instance;

        private sealed class Pending
        {
            public ChoreConsumer consumer;
            public Brain brain;
            public KPrefabID critter;
            public Pickupable pickupable;
            public int wrangledFrame;
            /// <summary>Frame of the first pass that held the Duplicant; -1 before.</summary>
            public int holdStartFrame = -1;
            public int tagsHandle = -1;
        }

        /// <summary>Usually empty; at most one entry per Duplicant who has just wrangled.</summary>
        private static readonly List<Pending> pending = new List<Pending>();

        /// <summary>The Duplicant doing Capturable work while its OnCompleteWork runs.</summary>
        private static WorkerBase currentWrangler;

        /// <summary>True while a Baggable spawns: a saved wrangled critter re-applies its state, nobody wrangled it.</summary>
        private static bool baggableSpawning;

        private static ChoreType creatureFetch;

        // EventSystem calls extended handlers as (handlerData, eventData).
        private static readonly Action<object, object> OnCritterTagsChanged = (entry, data) => CritterTagsChanged((Pending)entry);

        public WrangleAndCarry()
        {
            instance = this;
        }

        public override string Id => "WrangleAndCarry";

        public override string[] ConflictingMods => new[] { "Sanchozz.ONIMods.WrangleCarry" };

        public override bool IsWanted(Options options) => options.WrangleAndCarry;

        protected override void InstallPatches()
        {
            Prefix(AccessTools.Method(typeof(Capturable), nameof(Capturable.OnCompleteWork)),
                nameof(Capturable_OnCompleteWork_Prefix), "Capturable.OnCompleteWork");
            Finalizer(AccessTools.Method(typeof(Capturable), nameof(Capturable.OnCompleteWork)),
                nameof(Capturable_OnCompleteWork_Finalizer), "Capturable.OnCompleteWork");
            Prefix(AccessTools.Method(typeof(Baggable), nameof(Baggable.OnSpawn)),
                nameof(Baggable_OnSpawn_Prefix), "Baggable.OnSpawn");
            Finalizer(AccessTools.Method(typeof(Baggable), nameof(Baggable.OnSpawn)),
                nameof(Baggable_OnSpawn_Finalizer), "Baggable.OnSpawn");
            Postfix(AccessTools.Method(typeof(Baggable), nameof(Baggable.SetWrangled)),
                nameof(Baggable_SetWrangled_Postfix), "Baggable.SetWrangled");
            Postfix(AccessTools.Method(typeof(ChoreConsumer), nameof(ChoreConsumer.FindNextChore)),
                nameof(ChoreConsumer_FindNextChore_Postfix), "ChoreConsumer.FindNextChore");
        }

        protected override void OnActiveChanged()
        {
            ClearAll();
        }

        private static void Capturable_OnCompleteWork_Prefix(WorkerBase worker)
        {
            currentWrangler = worker;
        }

        private static Exception Capturable_OnCompleteWork_Finalizer(Exception __exception)
        {
            currentWrangler = null;
            return __exception;
        }

        private static void Baggable_OnSpawn_Prefix()
        {
            baggableSpawning = true;
        }

        private static Exception Baggable_OnSpawn_Finalizer(Exception __exception)
        {
            baggableSpawning = false;
            return __exception;
        }

        private static void Baggable_SetWrangled_Postfix(Baggable __instance)
        {
            // Loading a save (or spawning a critter that was saved wrangled) re-applies the state: do nothing.
            if (baggableSpawning)
            {
                return;
            }
            try
            {
                if (!instance.Active || __instance == null)
                {
                    return;
                }
                ChoreConsumer consumer = currentWrangler != null
                    ? currentWrangler.GetComponent<ChoreConsumer>()
                    : FindFixedCaptureRancher(__instance.gameObject);
                // Cargo bays and incubators also call SetWrangled; nobody wrangled those.
                if (consumer == null || consumer.navigator == null || consumer.consumerState == null || consumer.consumerState.hasSolidTransferArm)
                {
                    return;
                }
                KPrefabID critter = __instance.GetComponent<KPrefabID>();
                Pickupable pickupable = __instance.GetComponent<Pickupable>();
                Brain brain = consumer.GetComponent<Brain>();
                if (critter == null || pickupable == null || brain == null || !AnyOpenRequestFor(critter, consumer))
                {
                    return;
                }
                Track(consumer, brain, critter, pickupable);
                // Lets the critter enter its bagged state (which makes it deliverable) on the next brain pass.
                Brain critterBrain = __instance.GetComponent<Brain>();
                if (critterBrain != null && Game.BrainScheduler != null)
                {
                    Game.BrainScheduler.PrioritizeBrain(critterBrain);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("WrangleAndCarry.SetWrangled", e);
            }
        }

        /// <summary>
        /// A Critter Pick-Up with a pre-capture animation wrangles without Capturable work (in the exit of its
        /// FixedCaptureChore state): find the Duplicant running that chore. Only reached during play.
        /// </summary>
        private static ChoreConsumer FindFixedCaptureRancher(GameObject critter)
        {
            foreach (MinionIdentity minion in Components.LiveMinionIdentities.Items)
            {
                if (minion == null || !minion.isSpawned)
                {
                    continue;
                }
                ChoreDriver driver = minion.GetComponent<ChoreDriver>();
                // GetSMI does not create the state machine instance, unlike ChoreDriver.smi.
                if (driver != null && driver.GetSMI() is ChoreDriver.StatesInstance driverSmi
                    && driverSmi.GetCurrentChore() is FixedCaptureChore chore && chore.smi != null
                    && chore.smi.sm.creature.Get(chore.smi) == critter)
                {
                    return minion.GetComponent<ChoreConsumer>();
                }
            }
            return null;
        }

        private static ChoreType CreatureFetch
        {
            get
            {
                if (creatureFetch == null)
                {
                    creatureFetch = Db.Get().ChoreTypes.CreatureFetch;
                }
                return creatureFetch;
            }
        }

        private static List<FetchChore> FetchChoresNear(ChoreConsumer consumer)
        {
            GlobalChoreProvider provider = GlobalChoreProvider.Instance;
            if (provider == null)
            {
                return null;
            }
            provider.fetchMap.TryGetValue(consumer.gameObject.GetMyParentWorldId(), out List<FetchChore> chores);
            return chores;
        }

        /// <summary>Cheap filter: the chore asks for this kind of critter and nobody has taken it.</summary>
        private static bool Wants(FetchChore chore, KPrefabID critter)
        {
            if (chore == null || chore.choreType != CreatureFetch || chore.driver != null || chore.overrideTarget != null || chore.isNull)
            {
                return false;
            }
            return chore.criteria == FetchChore.MatchCriteria.MatchID
                ? chore.tags.Contains(critter.PrefabTag)
                : critter.HasTag(chore.tagsFirst);
        }

        /// <summary>Skips the whole mechanism (and its short wait) when no building wants this critter.</summary>
        private static bool AnyOpenRequestFor(KPrefabID critter, ChoreConsumer consumer)
        {
            List<FetchChore> chores = FetchChoresNear(consumer);
            if (chores == null)
            {
                return false;
            }
            for (int i = 0; i < chores.Count; i++)
            {
                if (Wants(chores[i], critter))
                {
                    return true;
                }
            }
            return false;
        }

        private static void Track(ChoreConsumer consumer, Brain brain, KPrefabID critter, Pickupable pickupable)
        {
            int now = Time.frameCount;
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                Pending old = pending[i];
                if (old.consumer == consumer || old.critter == critter || IsStale(old, now))
                {
                    RemoveAt(i);
                }
            }
            Pending entry = new Pending
            {
                consumer = consumer,
                brain = brain,
                critter = critter,
                pickupable = pickupable,
                wrangledFrame = now,
            };
            entry.tagsHandle = critter.Subscribe((int)GameHashes.TagsChanged, OnCritterTagsChanged, entry);
            pending.Add(entry);
        }

        private static bool IsStale(Pending entry, int now)
        {
            return entry.consumer == null || entry.brain == null || entry.critter == null || entry.pickupable == null
                || now - entry.wrangledFrame > OfferFrames;
        }

        /// <summary>Every removal goes through here so the critter subscription is always released.</summary>
        private static void RemoveAt(int index)
        {
            Pending entry = pending[index];
            pending.RemoveAt(index);
            if (entry.tagsHandle != -1)
            {
                if (entry.critter != null)
                {
                    entry.critter.Unsubscribe(entry.tagsHandle);
                }
                entry.tagsHandle = -1;
            }
        }

        private static void ClearAll()
        {
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                RemoveAt(i);
            }
        }

        /// <summary>The critter just became deliverable: have the wrangler look for a chore right away.</summary>
        private static void CritterTagsChanged(Pending entry)
        {
            try
            {
                int index = pending.IndexOf(entry);
                if (index < 0)
                {
                    return;
                }
                if (!instance.Active || IsStale(entry, Time.frameCount) || !entry.critter.HasTag(GameTags.Creatures.Bagged))
                {
                    RemoveAt(index);
                    return;
                }
                if (entry.critter.HasTag(GameTags.Creatures.Deliverable) && Game.BrainScheduler != null)
                {
                    Game.BrainScheduler.PrioritizeBrain(entry.brain);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("WrangleAndCarry.TagsChanged", e);
            }
        }

        // Runs on every brain update of every Duplicant: return at once unless someone has just wrangled.
        private static void ChoreConsumer_FindNextChore_Postfix(ChoreConsumer __instance, ref Chore.Precondition.Context out_context, ref bool __result)
        {
            if (pending.Count == 0)
            {
                return;
            }
            try
            {
                if (!instance.Active)
                {
                    ClearAll();
                    return;
                }
                int now = Time.frameCount;
                int index = -1;
                for (int i = pending.Count - 1; i >= 0; i--)
                {
                    if (IsStale(pending[i], now))
                    {
                        RemoveAt(i);
                    }
                    else if (pending[i].consumer == __instance)
                    {
                        index = i;
                    }
                }
                if (index >= 0)
                {
                    Steer(pending[index], __instance, now, ref out_context, ref __result);
                }
            }
            catch (Exception e)
            {
                ClearAll();
                Log.WarnOnce("WrangleAndCarry.FindNextChore", e);
            }
        }

        private static void Steer(Pending entry, ChoreConsumer consumer, int now, ref Chore.Precondition.Context out_context, ref bool result)
        {
            KPrefabID critter = entry.critter;
            if (!critter.HasTag(GameTags.Creatures.Bagged) || critter.HasTag(GameTags.Stored) || critter.HasTag(GameTags.Dead))
            {
                Drop(entry);
                return;
            }
            Chore current = consumer.choreDriver.GetCurrentChore();
            int fetchInterrupt = CreatureFetch.interruptPriority;
            if (result)
            {
                // The brain found something better than the current chore; only ordinary errands give way.
                if (!IsOrdinaryWork(out_context.chore, out_context.masterPriority, fetchInterrupt))
                {
                    return;
                }
            }
            else if (current != null && !CanInterrupt(current, fetchInterrupt))
            {
                // Busy with something the delivery may not interrupt (the base game's rule). The entry stays, so
                // the delivery is still offered if this ends while the critter waits; the offer then expires.
                return;
            }
            if (!critter.HasTag(GameTags.Creatures.Deliverable))
            {
                // The critter has not entered its bagged state yet: hold the Duplicant for a few frames, looking
                // again on every brain-scheduler pass. Past that, let them go; the entry stays and the tag change
                // re-queues their brain when the critter is ready.
                if (current == null && entry.holdStartFrame < 0)
                {
                    entry.holdStartFrame = now;
                }
                if (current == null && now - entry.holdStartFrame <= HoldFrames)
                {
                    result = false;
                    if (Game.BrainScheduler != null)
                    {
                        Game.BrainScheduler.PrioritizeBrain(entry.brain);
                    }
                }
                return;
            }
            // The FetchableMonitor rules the fetch manager applies to everything it offers: entombed, stored
            // privately, reserved by another critter, forced unfetchable or unreachable.
            FetchableMonitor.Instance fetchable = entry.pickupable.fetchable_monitor;
            if (fetchable == null || !fetchable.IsFetchable() || !TryBuildDelivery(consumer, entry, out Chore.Precondition.Context delivery))
            {
                Drop(entry);
                return;
            }
            if (result && out_context.masterPriority.priority_class > delivery.masterPriority.priority_class)
            {
                return;
            }
            out_context = delivery;
            result = true;
            Drop(entry);
        }

        private static void Drop(Pending entry)
        {
            int index = pending.IndexOf(entry);
            if (index >= 0)
            {
                RemoveAt(index);
            }
        }

        /// <summary>A same-tier work errand at ordinary priority (not a need, not an emergency, not "!").</summary>
        private static bool IsOrdinaryWork(Chore chore, PrioritySetting priority, int fetchInterrupt)
        {
            return chore != null && chore.choreType.interruptPriority <= fetchInterrupt
                && priority.priority_class < PriorityScreen.PriorityClass.personalNeeds;
        }

        /// <summary>The base game's interrupt rule (ChoreConsumer.ChooseChore) for a CreatureFetch errand.</summary>
        private static bool CanInterrupt(Chore current, int fetchInterrupt)
        {
            int currentInterrupt = current.masterPriority.priority_class == PriorityScreen.PriorityClass.topPriority
                ? Db.Get().ChoreTypes.TopPriority.interruptPriority
                : current.choreType.interruptPriority;
            return fetchInterrupt > currentInterrupt && !current.choreType.interruptExclusion.Overlaps(CreatureFetch.tags);
        }

        /// <summary>
        /// The best open CreatureFetch chore that passes all of its own preconditions for this Duplicant with this
        /// critter as the fetch target, ranked the way the brain ranks chores.
        /// </summary>
        private static bool TryBuildDelivery(ChoreConsumer consumer, Pending entry, out Chore.Precondition.Context best)
        {
            best = default;
            bool found = false;
            List<FetchChore> chores = FetchChoresNear(consumer);
            if (chores == null)
            {
                return false;
            }
            for (int i = 0; i < chores.Count; i++)
            {
                FetchChore chore = chores[i];
                if (!Wants(chore, entry.critter))
                {
                    continue;
                }
                Chore.Precondition.Context context = new Chore.Precondition.Context(chore, consumer.consumerState, false, entry.pickupable);
                context.RunPreconditions();
                if (context.IsSuccess() && (!found || context.CompareTo(best) > 0))
                {
                    best = context;
                    found = true;
                }
            }
            return found;
        }
    }
}
