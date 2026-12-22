using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Spaced Out: quiet notifications for rockets that stop in space (a space POI or an empty hex, not an asteroid
    /// they land on). "<rocket> arrived at <place>" when one reaches such a destination, then "<rocket> is idle at
    /// <place>" once nothing on it can collect any more, with the reasons in the tooltip. Each has its
    /// own setting. Both are Neutral notifications without the slide-in, so nothing moves, and silent unless the sound
    /// setting is on; clicking one opens the starmap on the rocket and selects it.
    ///
    /// "Can collect" is the game's own test for a round-trip rocket's return
    /// (RocketClusterDestinationSelector.CanRocketDrill || CanCollectFromHexCellInventory): a Drillcone that can drill,
    /// an artifact module that can harvest, or a cargo bay that can take something from the hex's inventory.
    /// A Drillcone drilling while every cargo bay is full counts as idle (it only fills the hex).
    /// Rockets in round-trip mode come back by themselves when that test fails, so they get no notification.
    ///
    /// Arrival is RocketClusterDestinationSelector.OnClusterLocationChanged reaching the destination (once per arrival;
    /// Clustercraft.OnClusterDestinationReached is not used, Sim4000ms repeats it). While a rocket stays, the test is
    /// re-run a second after something that can change it: the craft's RocketDrilling or RocketCollectingResources tag
    /// (the drills and cargo bays start and stop), an artifact module's storage, the craft moving or changing
    /// destination. The idle notification clears when collecting resumes (a POI refills at each new cycle) and both
    /// clear when the rocket leaves. Notifications are not saved: a rocket waiting in space is picked up again on load,
    /// without sound.
    /// </summary>
    [FeatureInfo(FeatureCategory.Information, "sprite:ic_rocket|building:NoseconeHarvest", Dlc = FeatureDlc.SpacedOut,
        Summary = "A quiet notice when a rocket arrives at a space destination, and when it has nothing left to collect there.",
        IdeaBy = "Antisfera", IdeaMod = "Rocket Idle Notifier", Stage = FeatureStage.Beta)]
    internal sealed class RocketNotices : Feature
    {
        private static LocString Arrived = "{0} arrived at {1}";
        private static LocString Idle = "{0} is idle at {1}";
        private static LocString IdleHeader = "Nothing on this rocket can collect any more:";
        private static LocString ReasonLine = "\n    • {0}";
        private static LocString ReasonNoDiamond = "The Drillcone is out of diamond.";
        private static LocString ReasonPoiDepleted = "{0} is depleted until it refills.";
        private static LocString ReasonCargoFull = "The cargo bays are full.";
        private static LocString ReasonHexEmpty = "Nothing is left in this hex for the cargo bays.";
        private static LocString ReasonArtifactFull = "The artifact module already holds an artifact.";
        private static LocString ReasonNothingHere = "There is nothing here to collect.";
        private static LocString ClickHint = "Click to select the rocket.";

        private const float SettleSeconds = 1f;

        private static RocketNotices instance;

        private static readonly Action<object, object> OnCraftTagsChanged = (context, data) => instance.TagsChanged((Watch)context, data);
        private static readonly Action<object, object> OnRecheck = (context, data) => instance.Schedule((Watch)context);
        private static readonly Action<object, object> OnCraftDestroyed = (context, data) =>
        {
            try
            {
                instance.Forget((Watch)context);
            }
            catch (Exception e)
            {
                Log.WarnOnce("RocketNotices.Destroyed", e);
            }
        };
        private static readonly Action<object> OnSettled = data => instance.Settled((Watch)data);
        private static readonly Action<object> OnAdopt = data => instance.Adopt((Clustercraft)data, false);
        private static readonly Notification.ClickCallback OnClick = data => SelectRocket((Watch)data);

        /// <summary>Rockets waiting at a destination in space, with what was subscribed and posted for each.</summary>
        private readonly Dictionary<Clustercraft, Watch> watches = new Dictionary<Clustercraft, Watch>();

        private sealed class Watch
        {
            public Clustercraft Craft;
            public RocketClusterDestinationSelector Selector;
            public AxialI Location;
            public string Place;
            public Notification Arrival;
            public Notification Idle;
            public SchedulerHandle Pending;

            /// <summary>The next test only finds what the rocket was doing already (colony loaded, option turned on): no sound.</summary>
            public bool Quiet;
            public readonly List<KeyValuePair<KMonoBehaviour, int>> Subscriptions = new List<KeyValuePair<KMonoBehaviour, int>>();
        }

        public RocketNotices()
        {
            instance = this;
        }

        public override string Id => "RocketNotices";

        public override string[] ConflictingMods => new[] { "3792356047.Steam" };

        public override bool IsWanted(Options options) => options.RocketNotices;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(RocketClusterDestinationSelector), nameof(RocketClusterDestinationSelector.OnClusterLocationChanged)),
                nameof(OnClusterLocationChanged_Postfix), "RocketClusterDestinationSelector.OnClusterLocationChanged");
            Postfix(AccessTools.Method(typeof(RocketClusterDestinationSelector), nameof(RocketClusterDestinationSelector.OnSpawn)),
                nameof(OnSpawn_Postfix), "RocketClusterDestinationSelector.OnSpawn");
            Postfix(AccessTools.Method(typeof(NotificationScreen), nameof(NotificationScreen.AddNotification)),
                nameof(AddNotification_Postfix), "NotificationScreen.AddNotification");
            ForgetOnSceneLoad(watches.Clear);
        }

        protected override void OnActiveChanged()
        {
            if (Active)
            {
                if (DlcManager.FeatureClusterSpaceEnabled() && Game.Instance != null)
                {
                    foreach (Clustercraft craft in Components.Clustercrafts.Items)
                    {
                        Adopt(craft, false);
                    }
                }
                return;
            }
            foreach (Watch watch in new List<Watch>(watches.Values))
            {
                Forget(watch);
            }
        }

        public override void OnOptionsChanged()
        {
            foreach (Watch watch in watches.Values)
            {
                if (!Options.Instance.RocketNoticesArrival)
                {
                    Clear(ref watch.Arrival);
                }
                if (!Options.Instance.RocketNoticesIdle)
                {
                    Clear(ref watch.Idle);
                }
                else if (watch.Idle == null)
                {
                    watch.Quiet = true;
                    Schedule(watch);
                }
            }
        }

        private static void OnClusterLocationChanged_Postfix(RocketClusterDestinationSelector __instance, object data)
        {
            try
            {
                if (instance.Active && data is ClusterLocationChangedEvent moved && moved.newLocation == __instance.GetDestination())
                {
                    instance.Adopt(__instance.GetComponent<Clustercraft>(), true);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RocketNotices.Arrival", e);
            }
        }

        // On load no arrival fires; the modules spawn after the selector, so the rocket is looked at a moment later.
        private static void OnSpawn_Postfix(RocketClusterDestinationSelector __instance)
        {
            try
            {
                if (instance.Active && GameScheduler.Instance != null)
                {
                    Clustercraft craft = __instance.GetComponent<Clustercraft>();
                    if (craft != null)
                    {
                        GameScheduler.Instance.Schedule("RocketNotices.Load", SettleSeconds, OnAdopt, craft);
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RocketNotices.Load", e);
            }
        }

        // The game slides every new entry in from the side; ours appear in place.
        private static void AddNotification_Postfix(NotificationScreen __instance, Notification notification)
        {
            try
            {
                if (!instance.Active || !(notification?.customClickData is Watch)
                    || !__instance.entriesByMessage.TryGetValue(notification.titleText, out NotificationScreen.Entry entry) || entry?.label == null)
                {
                    return;
                }
                NotificationAnimator animator = entry.label.GetComponent<HierarchyReferences>()?.GetReference<NotificationAnimator>("Animator");
                if (animator != null)
                {
                    animator.Stop();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RocketNotices.Animator", e);
            }
        }

        /// <summary>Starts watching a rocket that waits at its destination in space; <paramref name="arrived"/> posts the arrival.</summary>
        private void Adopt(Clustercraft craft, bool arrived)
        {
            if (!Active || craft == null || !DlcManager.FeatureClusterSpaceEnabled())
            {
                return;
            }
            if (watches.TryGetValue(craft, out Watch old))
            {
                if (!arrived)
                {
                    return;
                }
                Forget(old);
            }
            RocketClusterDestinationSelector selector = craft.GetComponent<RocketClusterDestinationSelector>();
            if (selector == null || !WaitsInSpace(craft, selector, craft.Location))
            {
                return;
            }
            ClusterGrid.Instance.GetLocationDescription(craft.Location, out _, out string place, out _);
            Watch watch = new Watch { Craft = craft, Selector = selector, Location = craft.Location, Place = place, Quiet = !arrived };
            watches[craft] = watch;
            Subscribe(watch, craft, (int)GameHashes.TagsChanged, OnCraftTagsChanged);
            Subscribe(watch, craft, (int)GameHashes.ClusterDestinationChanged, OnRecheck);
            Subscribe(watch, craft, (int)GameHashes.ClusterLocationChanged, OnRecheck);
            Subscribe(watch, craft, (int)GameHashes.ObjectDestroyed, OnCraftDestroyed);
            foreach (ArtifactHarvestModule.StatesInstance module in craft.GetAllArtifactHarvestModules())
            {
                Subscribe(watch, module.GetComponent<Storage>(), (int)GameHashes.OnStorageChange, OnRecheck);
            }
            if (arrived && Options.Instance.RocketNoticesArrival)
            {
                watch.Arrival = Post(watch, string.Format(Arrived, craft.Name, place), ArrivalTooltip, expires: true, quiet: false);
            }
            Schedule(watch);
        }

        private static void Subscribe(Watch watch, KMonoBehaviour target, int hash, Action<object, object> handler)
        {
            if (target != null)
            {
                watch.Subscriptions.Add(new KeyValuePair<KMonoBehaviour, int>(target, target.Subscribe(hash, handler, watch)));
            }
        }

        /// <summary>Not round trip, not landing: stopped at its destination hex, where no asteroid is.</summary>
        private static bool WaitsInSpace(Clustercraft craft, RocketClusterDestinationSelector selector, AxialI location)
        {
            return !selector.Repeat && craft.Status == Clustercraft.CraftStatus.InFlight && !craft.IsFlightInProgress()
                && craft.Location == location && selector.GetDestination() == location
                && ClusterUtil.GetAsteroidWorldIdAtLocation(location) < 0;
        }

        private void TagsChanged(Watch watch, object data)
        {
            if (data is Boxed<TagChangedEventData> changed
                && (changed.value.tag == GameTags.RocketDrilling || changed.value.tag == GameTags.RocketCollectingResources))
            {
                Schedule(watch);
            }
        }

        /// <summary>Several modules start or stop together: one test a moment after the first change.</summary>
        private void Schedule(Watch watch)
        {
            if (!watch.Pending.IsValid && GameScheduler.Instance != null)
            {
                watch.Pending = GameScheduler.Instance.Schedule("RocketNotices", SettleSeconds, OnSettled, watch);
            }
        }

        private void Settled(Watch watch)
        {
            watch.Pending = default;
            bool quiet = watch.Quiet;
            watch.Quiet = false;
            try
            {
                if (!Active || !watches.TryGetValue(watch.Craft, out Watch current) || current != watch)
                {
                    return;
                }
                Clustercraft craft = watch.Craft;
                if (craft == null || !WaitsInSpace(craft, watch.Selector, watch.Location))
                {
                    Forget(watch);
                    return;
                }
                if ((watch.Selector.CanRocketDrill() || watch.Selector.CanCollectFromHexCellInventory()) && !OnlyFillsTheHex(craft))
                {
                    Clear(ref watch.Idle);
                    return;
                }
                if (watch.Idle == null && Options.Instance.RocketNoticesIdle && HasCollectors(craft))
                {
                    Clear(ref watch.Arrival);
                    watch.Idle = Post(watch, string.Format(Idle, craft.Name, watch.Place), IdleTooltip, expires: false, quiet: quiet);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RocketNotices.Check", e);
            }
        }

        /// <summary>
        /// Every cargo bay is full and no artifact module waits for an artifact: a Drillcone still drills (the game's
        /// test asks only for diamond and a minable point), but into the hex, where nothing on the rocket can take it.
        /// </summary>
        private static bool OnlyFillsTheHex(Clustercraft craft)
        {
            List<RocketModuleHexCellCollector.Instance> bays = craft.GetAllHexCellCollectorModules();
            if (bays.Count == 0 || !bays.TrueForAll(bay => bay.storage.RemainingCapacity() <= 0f))
            {
                return false;
            }
            List<ArtifactHarvestModule.StatesInstance> modules = craft.GetAllArtifactHarvestModules();
            return modules.TrueForAll(module => module.receptacle.Occupant != null);
        }

        private static bool HasCollectors(Clustercraft craft)
        {
            return craft.GetAllResourceHarvestModules().Count > 0 || craft.GetAllHexCellCollectorModules().Count > 0
                || craft.GetAllArtifactHarvestModules().Count > 0;
        }

        /// <summary>Stops watching a rocket and takes its notifications away.</summary>
        private void Forget(Watch watch)
        {
            watch.Pending.ClearScheduler();
            watch.Pending = default;
            foreach (KeyValuePair<KMonoBehaviour, int> subscription in watch.Subscriptions)
            {
                if (subscription.Key != null)
                {
                    subscription.Key.Unsubscribe(subscription.Value);
                }
            }
            watch.Subscriptions.Clear();
            Clear(ref watch.Arrival);
            Clear(ref watch.Idle);
            if (watch.Craft is object && watches.TryGetValue(watch.Craft, out Watch current) && current == watch)
            {
                watches.Remove(watch.Craft);
            }
        }

        private static Notification Post(Watch watch, string title, Func<List<Notification>, object, string> tooltip, bool expires, bool quiet)
        {
            Notifier notifier = watch.Craft.GetComponent<Notifier>();
            if (notifier == null || NotificationManager.Instance == null)
            {
                return null;
            }
            Notification notification = new Notification(title, NotificationType.Neutral, tooltip, watch, expires: expires,
                custom_click_callback: OnClick, custom_click_data: watch, volume_attenuation: false)
            {
                playSound = !quiet && Options.Instance.RocketNoticesSound,
            };
            notifier.Add(notification);
            return notification.Notifier != null ? notification : null;
        }

        private static void Clear(ref Notification notification)
        {
            if (notification != null && NotificationManager.Instance != null)
            {
                notification.Clear();
            }
            notification = null;
        }

        private static void SelectRocket(Watch watch)
        {
            Clustercraft craft = watch?.Craft;
            if (craft == null || ManagementMenu.Instance == null)
            {
                return;
            }
            ManagementMenu.Instance.OpenClusterMap();
            ClusterMapScreen.Instance?.SetTargetFocusPosition(craft.Location);
            ClusterMapSelectTool.Instance?.Select(craft.GetComponent<KSelectable>());
        }

        private static string ArrivalTooltip(List<Notification> group, object data)
        {
            return ClickHint;
        }

        /// <summary>Why nothing collects, read from the rocket when the tooltip shows.</summary>
        private static string IdleTooltip(List<Notification> group, object data)
        {
            StringBuilder text = new StringBuilder(IdleHeader);
            Clustercraft craft = (data as Watch)?.Craft;
            int reasons = 0;
            if (craft != null)
            {
                reasons += DrillReasons(craft, text) + CargoReasons(craft, text) + ArtifactReasons(craft, text);
            }
            if (reasons == 0)
            {
                text.AppendFormat(ReasonLine, ReasonNothingHere);
            }
            text.Append("\n\n").Append(ClickHint);
            return text.ToString();
        }

        private static int DrillReasons(Clustercraft craft, StringBuilder text)
        {
            List<ResourceHarvestModule.StatesInstance> drills = craft.GetAllResourceHarvestModules();
            if (drills.Count == 0)
            {
                return 0;
            }
            if (!drills.Exists(drill => drill.HasAnyAmountOfDiamond()))
            {
                text.AppendFormat(ReasonLine, ReasonNoDiamond);
                return 1;
            }
            ClusterGridEntity poi = craft.GetPOIAtCurrentLocation();
            HarvestablePOIStates.Instance harvestable = poi != null && poi.GetComponent<HarvestablePOIClusterGridEntity>() != null
                ? poi.GetSMI<HarvestablePOIStates.Instance>() : null;
            if (harvestable != null && !harvestable.POICanBeHarvested())
            {
                text.AppendFormat(ReasonLine, string.Format(ReasonPoiDepleted, poi.Name));
                return 1;
            }
            return 0;
        }

        private static int CargoReasons(Clustercraft craft, StringBuilder text)
        {
            List<RocketModuleHexCellCollector.Instance> bays = craft.GetAllHexCellCollectorModules();
            if (bays.Count == 0)
            {
                return 0;
            }
            bool allFull = bays.TrueForAll(bay => bay.storage.RemainingCapacity() <= 0f);
            text.AppendFormat(ReasonLine, allFull ? ReasonCargoFull : ReasonHexEmpty);
            return 1;
        }

        private static int ArtifactReasons(Clustercraft craft, StringBuilder text)
        {
            List<ArtifactHarvestModule.StatesInstance> modules = craft.GetAllArtifactHarvestModules();
            if (modules.Count > 0 && modules.TrueForAll(module => module.receptacle.Occupant != null))
            {
                text.AppendFormat(ReasonLine, ReasonArtifactFull);
                return 1;
            }
            return 0;
        }
    }
}
