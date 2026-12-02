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
    /// it stands idle until the station is free, its route no longer passes here, or a time limit
    /// runs out. When the wait ends the game polls again in the same cell and the Duplicant washes
    /// Duplicant washes normally. Other chores can still interrupt the wait, as with a checkpoint.
    ///
    /// In Manual mode (QueueForSinksMode, the default) a Duplicant waits only at a station whose
    /// <see cref="SinkQueueSwitch"/> is on, set with its Enable Queue button. The switch is added to the station prefabs,
    /// and to the stations already built, only while the feature is on in Manual mode; otherwise only stations loaded
    /// with a saved switch keep it, unused.
    /// </summary>
    [FeatureInfo(FeatureCategory.Duplicants, "building:WashBasin", Tags = FeatureTags.SavedWithColony, IdeaBy = "Peter Han", IdeaMod = "Queue for Sinks")]
    internal sealed class QueueForSinks : Feature
    {
        /// <summary>Longest a Duplicant waits for one station, in game seconds.</summary>
        private const float MaxWaitSeconds = 20f;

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

        /// <summary>The feature is on in Manual mode: Duplicants wait only where a station's switch is on.</summary>
        internal static bool Manual => instance != null && instance.Active && Options.Instance != null
            && Options.Instance.QueueForSinksMode == SinkQueueMode.Manual;

        internal static StatusItem QueueStatus => queueStatus ?? (queueStatus = new StatusItem("GravitasToolkit_SinkQueue", StatusName,
            StatusTooltip, "", StatusItem.IconType.Info, NotificationType.Neutral, false, OverlayModes.None.ID));

        protected override void InstallPatches()
        {
            // Spawned objects are destroyed without OnCleanUp when the colony is left.
            ForgetOnSceneLoad(Live.Clear);
            Postfix(AccessTools.Method(typeof(BuildingConfigManager), nameof(BuildingConfigManager.RegisterBuilding)),
                nameof(RegisterBuilding_Postfix), "BuildingConfigManager.RegisterBuilding");
            Postfix(AccessTools.Method(typeof(ReactionMonitor.Instance), nameof(ReactionMonitor.Instance.PollForReactables)),
                nameof(PollForReactables_Postfix), "ReactionMonitor.Instance.PollForReactables");
        }

        protected override void OnActiveChanged()
        {
            ApplyMode();
        }

        public override void OnOptionsChanged()
        {
            ApplyMode();
        }

        /// <summary>Adds the switches when Manual mode starts, and shows or hides their status and button.</summary>
        private static void ApplyMode()
        {
            if (Manual)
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

        // The switch is on the station prefabs only while the feature is on in Manual mode; otherwise only stations
        // loaded with a saved switch keep it, unused. Manual mode turned on later: ApplyMode adds it.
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
                    PrefabComponents.AddOrKeep<SinkQueueSwitch>(prefab, Manual);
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
                if (instance.Active && !__instance.IsReacting())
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

            // The same lookup the game just did: reactables registered on the Duplicant's cell.
            Grid.CellToXY(Grid.PosToCell(dupe), out int x, out int y);
            ListPool<ScenePartitionerEntry, QueueForSinks>.PooledList entries = ListPool<ScenePartitionerEntry, QueueForSinks>.Allocate();
            GameScenePartitioner.Instance.GatherEntries(x, y, 1, 1,
                GameScenePartitioner.Instance.objectLayers[(int)monitor.def.ReactionLayer], entries);
            WorkableReactable busyStation = null;
            foreach (ScenePartitionerEntry entry in entries)
            {
                if (entry.obj is WorkableReactable reactable && reactable.IsReacting && reactable.workable != null
                    && IsWashStation(reactable.workable) && QueueAllowed(reactable.workable)
                    && WouldAcceptIfFree(reactable, dupe, transition))
                {
                    busyStation = reactable;
                    break;
                }
            }
            entries.Recycle();

            if (busyStation != null)
            {
                WaitReactable wait = new WaitReactable(busyStation.workable, busyStation.choreType, dupe);
                if (!monitor.TryReact(wait, now, transition))
                {
                    wait.Cleanup();
                }
            }
        }

        private static bool IsWashStation(Workable workable)
        {
            return workable.GetComponent<HandSanitizer>() != null || workable.GetComponent<OreScrubber>() != null;
        }

        /// <summary>Always mode: every station; Manual mode: a station whose switch is on.</summary>
        private static bool QueueAllowed(Workable workable)
        {
            if (!Manual)
            {
                return true;
            }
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

        private static bool IsFree(Workable workable)
        {
            HandSanitizer sanitizer = workable.GetComponent<HandSanitizer>();
            if (sanitizer != null)
            {
                return sanitizer.smi != null && sanitizer.smi.IsInsideState(sanitizer.smi.sm.ready.free);
            }
            OreScrubber scrubber = workable.GetComponent<OreScrubber>();
            return scrubber != null && scrubber.smi != null && scrubber.smi.IsInsideState(scrubber.smi.sm.ready.free);
        }

        /// <summary>One Duplicant standing in line for one station.</summary>
        private sealed class WaitReactable : Reactable
        {
            private readonly Workable station;
            private readonly GameObject intended;
            private Navigator navigator;
            private float startTime;
            private bool animating;

            public WaitReactable(Workable station, ChoreType choreType, GameObject intended)
                : base(station.gameObject, WaitId, choreType, 1, 1)
            {
                this.station = station;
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
                startTime = GameClock.Instance.GetTime();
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
                    if (station == null || navigator == null || IsFree(station))
                    {
                        Cleanup();
                        return;
                    }
                    if (GameClock.Instance.GetTime() - startTime > MaxWaitSeconds)
                    {
                        if (reactor != null)
                        {
                            instance.gaveUpAt[reactor.GetInstanceID()] = GameClock.Instance.GetTime();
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
    /// A wash station's Enable Queue switch for Manual mode, saved with the colony; its button and status show only in
    /// Manual mode. Top-level class: the save file names components by type name, so this name and the field name must
    /// not change. A save loads without the mod: the game skips the unknown component.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class SinkQueueSwitch : KMonoBehaviour
    {
        /// <summary>Duplicants wait for this station when it is busy. Off for new stations.</summary>
        [Serialize]
        public bool queue;

        // Filled in by the game when the component spawns.
#pragma warning disable CS0649
        [MyCmpGet]
        private KSelectable selectable;
#pragma warning restore CS0649

        private Guid statusHandle = Guid.Empty;

        private static readonly Action<object, object> OnRefreshUserMenuDelegate = (component, data) => ((SinkQueueSwitch)component).OnRefreshUserMenu();
        private static readonly Action<object, object> OnCopySettingsDelegate = (component, data) => ((SinkQueueSwitch)component).OnCopySettings(data);

        protected override void OnSpawn()
        {
            base.OnSpawn();
            Subscribe((int)GameHashes.RefreshUserMenu, OnRefreshUserMenuDelegate, this);
            Subscribe((int)GameHashes.CopySettings, OnCopySettingsDelegate, this);
            QueueForSinks.Live.Add(this);
            RefreshStatus();
        }

        protected override void OnCleanUp()
        {
            QueueForSinks.Live.Remove(this);
            base.OnCleanUp();
        }

        private void OnRefreshUserMenu()
        {
            try
            {
                if (!QueueForSinks.Manual || Game.Instance == null)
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
            RefreshStatus();
        }

        internal void RefreshStatus()
        {
            if (selectable == null || !isSpawned)
            {
                return;
            }
            try
            {
                statusHandle = selectable.ToggleStatusItem(QueueForSinks.QueueStatus, statusHandle, queue && QueueForSinks.Manual, this);
            }
            catch (Exception e)
            {
                Log.WarnOnce("QueueForSinks.Status", e);
            }
        }
    }
}
