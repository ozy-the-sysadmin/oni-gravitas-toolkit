using System;
using System.Collections.Generic;
using HarmonyLib;
using KSerialization;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Makes a Duplicant wait for a wash station (Wash Basin, Sink, Hand Sanitizer, Decontamination
    /// Shower, Ore Scrubber) that is in use, instead of walking past it unwashed.
    ///
    /// How washing on the way works in the game: each ready station keeps a "reactable" on its cell.
    /// At the start of every step a Duplicant takes, ReactionMonitor.PollForReactables looks for
    /// reactables in the Duplicant's cell and starts the first one that accepts it; while a reaction
    /// runs, the Duplicant's movement is held. A station's reactable refuses everyone while someone is
    /// using it, so a second Duplicant just carries on.
    ///
    /// The feature runs after that poll. If nothing started, and a station in the cell is busy but
    /// would otherwise have accepted this Duplicant (same test, with the "busy" part left out), the
    /// Duplicant is given a private waiting reaction, modelled on the game's own Duplicant Checkpoint:
    /// it stands idle until the station is free, its route no longer passes here, the station becomes
    /// unusable (broken, disabled, out of supplies), or a time limit runs out. When the wait ends the game
    /// polls again in the same cell and the Duplicant washes normally. Other chores can still interrupt the
    /// wait, as with a checkpoint.
    ///
    /// Several waiting Duplicants take turns in arrival order (<see cref="Waiting"/>): only the one waiting
    /// longest is let go when the station frees, and the others hold for a moment (<see cref="TurnSeconds"/>)
    /// while it steps up, since the station shows in use only once its reaction has begun.
    ///
    /// The poll runs at every step of every Duplicant, so the patch returns at once when there is nothing to do: feature
    /// off, or no station's switch on (<see cref="EnabledCount"/>).
    ///
    /// A Duplicant waits only at a station whose <see cref="SinkQueueSwitch"/> is on, set with its Enable Queue button.
    /// A station starts with the QueueForSinksNewStations option's value, off by default as the base game does not queue.
    /// The switch is added to the station prefabs, and to the stations already built, only while the feature is on;
    /// otherwise only stations loaded with a saved switch keep it, unused.
    /// </summary>
    [FeatureInfo(FeatureCategory.Duplicants, "building:WashBasin", Tags = FeatureTags.SavedWithColony, IdeaBy = "Peter Han", IdeaMod = "Queue for Sinks")]
    internal sealed class QueueForSinks : Feature
    {
        /// <summary>Longest a Duplicant waits for one station, in game seconds.</summary>
        private const float MaxWaitSeconds = 20f;

        /// <summary>How long the next in line lets the one just let go step up to the station, in game seconds.</summary>
        private const float TurnSeconds = 1f;

        /// <summary>After giving up, how long a Duplicant ignores busy stations, in game seconds.</summary>
        private const float GiveUpCooldownSeconds = 30f;

        // Like the game's own toggles, the button names what pressing it does. The checkpoint icon: the wait works like one.
        internal const string ButtonIcon = "action_clearance";
        // Just before the buttons at 1 (Disable Building, Copy Settings).
        internal const float ButtonSortOrder = 0.99f;
        internal static LocString EnableText = "Enable Queue";
        internal static LocString EnableTooltip = "Duplicants passing while this station is in use wait for it instead of walking past unwashed";
        internal static LocString DisableText = "Disable Queue";
        internal static LocString DisableTooltip = "Duplicants walk past this station while it is in use";
        internal static LocString StatusName = "Queue Enabled";
        internal static LocString StatusTooltip = "Duplicants passing while this station is in use wait for it instead of walking past unwashed";

        private static StatusItem queueStatus;

        /// <summary>Spawned switches, so a change of option or mode reaches the existing stations.</summary>
        internal static readonly List<SinkQueueSwitch> Live = new List<SinkQueueSwitch>();

        /// <summary>Duplicants waiting now, for first come, first served.</summary>
        private static readonly List<WaitReactable> Waiting = new List<WaitReactable>();

        /// <summary>Spawned switches that are on, kept by <see cref="SinkQueueSwitch"/>.</summary>
        internal static int EnabledCount;

        /// <summary>Wash station prefabs, recorded as they are registered.</summary>
        private static readonly List<Tag> stationPrefabs = new List<Tag>();

        private static readonly HashedString WaitId = new HashedString("GravitasToolkitQueueForSink");
        private static readonly HashedString WaitAnim = new HashedString("anim_idle_distracted_kanim");

        private static QueueForSinks instance;

        /// <summary>Game time at which each Duplicant (by instance id) last gave up waiting.</summary>
        private readonly Dictionary<int, float> gaveUpAt = new Dictionary<int, float>();

        public QueueForSinks()
        {
            instance = this;
        }

        public override string Id => "QueueForSinks";

        public override string[] ConflictingMods => new[] { "PeterHan.QueueForSink" };

        public override bool IsWanted(Options options) => options.QueueForSinks;

        /// <summary>The feature is on: stations show their switch, and Duplicants wait where it is on.</summary>
        internal static bool On => instance != null && instance.Active;

        /// <summary>Enable Queue for a station that has never had its own setting.</summary>
        internal static bool NewStationDefault => Options.Instance != null && Options.Instance.QueueForSinksNewStations;

        internal static StatusItem QueueStatus => queueStatus ?? (queueStatus = new StatusItem("GravitasToolkit_SinkQueue", StatusName,
            StatusTooltip, "", StatusItem.IconType.Info, NotificationType.Neutral, false, OverlayModes.None.ID));

        protected override void InstallPatches()
        {
            // Spawned objects are destroyed without OnCleanUp when the colony is left.
            ForgetOnSceneLoad(() =>
            {
                Live.Clear();
                EnabledCount = 0;
                Waiting.Clear();
                instance.gaveUpAt.Clear();
            });
            Postfix(AccessTools.Method(typeof(BuildingConfigManager), nameof(BuildingConfigManager.RegisterBuilding)),
                nameof(RegisterBuilding_Postfix), "BuildingConfigManager.RegisterBuilding");
            Postfix(AccessTools.Method(typeof(ReactionMonitor.Instance), nameof(ReactionMonitor.Instance.PollForReactables)),
                nameof(PollForReactables_Postfix), "ReactionMonitor.Instance.PollForReactables");
        }

        protected override void OnActiveChanged()
        {
            ApplyActive();
        }

        /// <summary>Adds the switches when the feature is turned on, and shows or hides their status and button.</summary>
        private static void ApplyActive()
        {
            if (On)
            {
                PrefabComponents.Attach(stationPrefabs, go => go.AddOrGet<SinkQueueSwitch>());
            }
            foreach (SinkQueueSwitch station in Live)
            {
                if (station != null)
                {
                    station.RefreshStatus();
                }
            }
            GameObject selected = SelectTool.Instance != null && SelectTool.Instance.selected != null
                ? SelectTool.Instance.selected.gameObject
                : null;
            if (selected != null && Game.Instance != null && selected.GetComponent<SinkQueueSwitch>() != null)
            {
                Game.Instance.userMenu.Refresh(selected);
            }
        }

        // The switch is on the station prefabs only while the feature is on; otherwise only stations loaded with a saved
        // switch keep it, unused. Turned on later: ApplyActive adds it.
        private static void RegisterBuilding_Postfix(BuildingConfigManager __instance, IBuildingConfig config)
        {
            try
            {
                if (config == null || !__instance.configTable.TryGetValue(config, out BuildingDef def)
                    || def == null || def.BuildingComplete == null)
                {
                    return;
                }
                GameObject prefab = def.BuildingComplete;
                if (prefab.GetComponent<HandSanitizer>() != null || prefab.GetComponent<OreScrubber>() != null)
                {
                    stationPrefabs.Add(prefab.PrefabID());
                    PrefabComponents.AddOrKeep<SinkQueueSwitch>(prefab, On);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("QueueForSinks.RegisterBuilding", e);
            }
        }

        private static void PollForReactables_Postfix(ReactionMonitor.Instance __instance, Navigator.ActiveTransition transition)
        {
            // This runs inside the Duplicant's movement code: nothing may escape.
            try
            {
                if (!instance.Active || EnabledCount == 0)
                {
                    return;
                }
                if (!__instance.IsReacting())
                {
                    instance.TryQueue(__instance, transition);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("QueueForSinks.PollForReactables", e);
            }
        }

        private void TryQueue(ReactionMonitor.Instance monitor, Navigator.ActiveTransition transition)
        {
            GameObject dupe = monitor.gameObject;
            // The same lookup the game just did: reactables registered on the Duplicant's cell.
            Grid.CellToXY(Grid.PosToCell(dupe), out int x, out int y);
            ListPool<ScenePartitionerEntry, QueueForSinks>.PooledList entries = ListPool<ScenePartitionerEntry, QueueForSinks>.Allocate();
            GameScenePartitioner.Instance.GatherEntries(x, y, 1, 1,
                GameScenePartitioner.Instance.objectLayers[(int)monitor.def.ReactionLayer], entries);
            WorkableReactable busyStation = null;
            foreach (ScenePartitionerEntry entry in entries)
            {
                if (entry.obj is WorkableReactable reactable && reactable.IsReacting && reactable.workable != null
                    && IsWashStation(reactable.workable) && QueueOn(reactable.workable)
                    && WouldAcceptIfFree(reactable, dupe, transition))
                {
                    busyStation = reactable;
                    break;
                }
            }
            entries.Recycle();
            if (busyStation == null)
            {
                return;
            }

            float now = GameClock.Instance.GetTime();
            int dupeId = dupe.GetInstanceID();
            if (gaveUpAt.TryGetValue(dupeId, out float gaveUp))
            {
                if (now - gaveUp < GiveUpCooldownSeconds)
                {
                    return;
                }
                gaveUpAt.Remove(dupeId);
            }

            WaitReactable wait = new WaitReactable(busyStation.workable, busyStation.choreType, dupe);
            if (!monitor.TryReact(wait, now, transition))
            {
                wait.Cleanup();
            }
        }

        private static bool IsWashStation(Workable workable)
        {
            return workable.GetComponent<HandSanitizer>() != null || workable.GetComponent<OreScrubber>() != null;
        }

        private static bool QueueOn(Workable workable)
        {
            SinkQueueSwitch station = workable.GetComponent<SinkQueueSwitch>();
            return station != null && station.queue;
        }

        /// <summary>Runs the station's own acceptance test for this Duplicant as if nobody were using it.</summary>
        private static bool WouldAcceptIfFree(WorkableReactable station, GameObject dupe, Navigator.ActiveTransition transition)
        {
            GameObject user = station.reactor;
            station.reactor = null;
            try
            {
                return station.CanBegin(dupe, transition);
            }
            finally
            {
                station.reactor = user;
            }
        }

        private enum StationState
        {
            Busy,
            Free,
            Unusable,
        }

        /// <summary>
        /// Free: ready for the next Duplicant. Busy: in use, or just used and about to be ready again. Unusable: broken,
        /// disabled or out of supplies, so waiting is pointless.
        /// </summary>
        private static StationState GetState(Workable workable)
        {
            HandSanitizer sanitizer = workable.GetComponent<HandSanitizer>();
            if (sanitizer != null && sanitizer.smi != null)
            {
                HandSanitizer.States sm = sanitizer.smi.sm;
                if (sanitizer.smi.IsInsideState(sm.ready.free))
                {
                    return StationState.Free;
                }
                return sanitizer.smi.IsInsideState(sm.ready) || sanitizer.smi.IsInsideState(sm.notready) && sanitizer.smi.IsReady()
                    ? StationState.Busy : StationState.Unusable;
            }
            OreScrubber scrubber = workable.GetComponent<OreScrubber>();
            if (scrubber != null && scrubber.smi != null)
            {
                OreScrubber.States sm = scrubber.smi.sm;
                if (scrubber.smi.IsInsideState(sm.ready.free))
                {
                    return StationState.Free;
                }
                return scrubber.smi.IsInsideState(sm.ready) ? StationState.Busy : StationState.Unusable;
            }
            return StationState.Unusable;
        }

        /// <summary>
        /// No Duplicant has been waiting for this station longer than <paramref name="wait"/>, and none was just let go to
        /// it (the station shows in use only once that one has stepped up).
        /// </summary>
        private static bool FirstInLine(WaitReactable wait, float now)
        {
            bool first = true;
            for (int i = Waiting.Count - 1; i >= 0; i--)
            {
                WaitReactable other = Waiting[i];
                if (other.ReleasedAt >= 0f && now - other.ReleasedAt > TurnSeconds)
                {
                    Waiting.RemoveAt(i);
                }
                else if (other != wait && other.Station == wait.Station && (other.ReleasedAt >= 0f || other.StartTime < wait.StartTime))
                {
                    first = false;
                }
            }
            return first;
        }

        /// <summary>One Duplicant standing in line for one station.</summary>
        private sealed class WaitReactable : Reactable
        {
            internal readonly Workable Station;
            internal float StartTime;
            /// <summary>When this Duplicant was let go to the free station; negative while it waits.</summary>
            internal float ReleasedAt = -1f;
            private readonly GameObject intended;
            private Navigator navigator;
            private bool animating;

            public WaitReactable(Workable station, ChoreType choreType, GameObject intended)
                : base(station.gameObject, WaitId, choreType, 1, 1)
            {
                Station = station;
                this.intended = intended;
                // Like the Duplicant Checkpoint: more important chores may still take the Duplicant away.
                preventChoreInterruption = false;
                // The base class registers every reactable on its cell; this one is for one Duplicant only.
                GameScenePartitioner.Instance.Free(ref partitionerEntry);
            }

            public override bool InternalCanBegin(GameObject new_reactor, Navigator.ActiveTransition transition)
            {
                return reactor == null && new_reactor == intended;
            }

            protected override void InternalBegin()
            {
                navigator = reactor.GetComponent<Navigator>();
                StartTime = GameClock.Instance.GetTime();
                Waiting.Add(this);
                KBatchedAnimController anim = reactor.GetComponent<KBatchedAnimController>();
                KAnimFile idle = Assets.GetAnim(WaitAnim);
                if (anim != null && idle != null)
                {
                    anim.AddAnimOverrides(idle, 1f);
                    anim.Play("idle_pre");
                    anim.Queue("idle_default", KAnim.PlayMode.Loop);
                    animating = true;
                }
            }

            public override void Update(float dt)
            {
                try
                {
                    if (Station == null || navigator == null)
                    {
                        Cleanup();
                        return;
                    }
                    float now = GameClock.Instance.GetTime();
                    StationState state = GetState(Station);
                    if (state == StationState.Unusable)
                    {
                        Cleanup();
                        return;
                    }
                    // Whoever came first goes first.
                    if (state == StationState.Free && FirstInLine(this, now))
                    {
                        ReleasedAt = now;
                        Cleanup();
                        return;
                    }
                    if (now - StartTime > MaxWaitSeconds)
                    {
                        if (reactor != null)
                        {
                            instance.gaveUpAt[reactor.GetInstanceID()] = now;
                        }
                        Cleanup();
                        return;
                    }
                    // The Duplicant's errand may have changed while it stood here.
                    navigator.AdvancePath(trigger_advance: false);
                    if (!navigator.path.IsValid())
                    {
                        Cleanup();
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("QueueForSinks.Wait", e);
                    Cleanup();
                }
            }

            // Called twice by Reactable.End, so it must be safe to repeat.
            protected override void InternalEnd()
            {
                // One let go to the station stays listed for a moment, until FirstInLine drops it.
                if (ReleasedAt < 0f)
                {
                    Waiting.Remove(this);
                }
                if (animating && reactor != null)
                {
                    animating = false;
                    KBatchedAnimController anim = reactor.GetComponent<KBatchedAnimController>();
                    KAnimFile idle = Assets.GetAnim(WaitAnim);
                    if (anim != null && idle != null)
                    {
                        anim.RemoveAnimOverrides(idle);
                    }
                }
            }

            protected override void InternalCleanup()
            {
            }
        }
    }

    /// <summary>
    /// A wash station's Enable Queue switch, saved with the colony; its button and status show only while the feature is
    /// on. Top-level class: the save file names components by type name, so this name and the field names must not
    /// change. A save loads without the mod: the game skips the unknown component.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class SinkQueueSwitch : KMonoBehaviour
    {
        /// <summary>Duplicants wait for this station when it is busy.</summary>
        [Serialize]
        public bool queue;

        /// <summary>
        /// <see cref="queue"/> holds this station's own setting. False for a station built, or first loaded, since the
        /// feature was on: it then takes the new-station default. Saves from before this field have it false too; a
        /// switch turned on there stays on.
        /// </summary>
        [Serialize]
        public bool queueSet;

        // Filled in by the game when the component spawns.
#pragma warning disable CS0649
        [MyCmpGet]
        private KSelectable selectable;
#pragma warning restore CS0649

        private Guid statusHandle = Guid.Empty;

        /// <summary>This switch is counted in <see cref="QueueForSinks.EnabledCount"/>.</summary>
        private bool counted;

        private static readonly Action<object, object> OnRefreshUserMenuDelegate = (component, data) => ((SinkQueueSwitch)component).OnRefreshUserMenu();
        private static readonly Action<object, object> OnCopySettingsDelegate = (component, data) => ((SinkQueueSwitch)component).OnCopySettings(data);

        protected override void OnSpawn()
        {
            base.OnSpawn();
            Subscribe((int)GameHashes.RefreshUserMenu, OnRefreshUserMenuDelegate, this);
            Subscribe((int)GameHashes.CopySettings, OnCopySettingsDelegate, this);
            QueueForSinks.Live.Add(this);
            if (!queueSet)
            {
                queueSet = true;
                queue = queue || QueueForSinks.NewStationDefault;
            }
            UpdateCount();
            RefreshStatus();
        }

        protected override void OnCleanUp()
        {
            // Not listed: the colony was left and the count already reset.
            if (QueueForSinks.Live.Remove(this) && counted)
            {
                counted = false;
                QueueForSinks.EnabledCount--;
            }
            base.OnCleanUp();
        }

        private void OnRefreshUserMenu()
        {
            try
            {
                if (!QueueForSinks.On || Game.Instance == null)
                {
                    return;
                }
                KIconButtonMenu.ButtonInfo button = queue
                    ? new KIconButtonMenu.ButtonInfo(QueueForSinks.ButtonIcon, QueueForSinks.DisableText, () => SetQueue(false),
                        tooltipText: QueueForSinks.DisableTooltip)
                    : new KIconButtonMenu.ButtonInfo(QueueForSinks.ButtonIcon, QueueForSinks.EnableText, () => SetQueue(true),
                        tooltipText: QueueForSinks.EnableTooltip);
                // AddButton wraps the click so that the menu is refreshed afterwards.
                Game.Instance.userMenu.AddButton(gameObject, button, QueueForSinks.ButtonSortOrder);
            }
            catch (Exception e)
            {
                Log.WarnOnce("QueueForSinks.UserMenu", e);
            }
        }

        private void OnCopySettings(object data)
        {
            try
            {
                GameObject source = data as GameObject;
                SinkQueueSwitch other = source != null ? source.GetComponent<SinkQueueSwitch>() : null;
                if (other != null)
                {
                    SetQueue(other.queue);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("QueueForSinks.CopySettings", e);
            }
        }

        internal void SetQueue(bool value)
        {
            queue = value;
            queueSet = true;
            if (isSpawned)
            {
                UpdateCount();
            }
            RefreshStatus();
        }

        private void UpdateCount()
        {
            if (queue != counted)
            {
                counted = queue;
                QueueForSinks.EnabledCount += queue ? 1 : -1;
            }
        }

        internal void RefreshStatus()
        {
            if (selectable == null || !isSpawned)
            {
                return;
            }
            try
            {
                statusHandle = selectable.ToggleStatusItem(QueueForSinks.QueueStatus, statusHandle, queue && QueueForSinks.On, this);
            }
            catch (Exception e)
            {
                Log.WarnOnce("QueueForSinks.Status", e);
            }
        }
    }
}
