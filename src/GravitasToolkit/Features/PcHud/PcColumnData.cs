using System.Collections.Generic;
using GravitasToolkit.Features.SteamDeck.Hud;
using STRINGS;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// What the right column shows, read from the game: the asteroids in the game's hotkey order, the worst diagnostic of
    /// each, the rockets at the current asteroid, resource rates from the game's own resource trackers, the critter and
    /// plant census, the diagnostics. Read at most once a second; nothing here runs per frame.
    /// </summary>
    internal static class PcColumnData
    {
        /// <summary>The trackers keep about 5 cycles (Tracker: 750 points); the rate is averaged over what they hold, up to that.</summary>
        public const int RateCycles = 5;

        private const float CycleSeconds = 600f;

        private static readonly List<ColonyDiagnostic> warnings = new List<ColonyDiagnostic>();
        private static readonly Dictionary<long, ResourceTracker> trackers = new Dictionary<long, ResourceTracker>();

        /// <summary>Discovered asteroids (no rocket interiors), in the order of the game's world hotkeys.</summary>
        public static void Asteroids(List<int> into)
        {
            into.Clear();
            ClusterManager cm = ClusterManager.Instance;
            if (cm == null)
            {
                return;
            }
            // The game's list is shared and refilled on each call: copied.
            into.AddRange(cm.GetDiscoveredAsteroidIDsSorted());
            if (into.Count == 0)
            {
                into.Add(cm.activeWorldId);
            }
        }

        /// <summary>The worst opinion among <see cref="Warnings"/> (Normal when none warns).</summary>
        public static ColonyDiagnostic.DiagnosticResult.Opinion Worst(int world)
        {
            ColonyDiagnostic.DiagnosticResult.Opinion worst = ColonyDiagnostic.DiagnosticResult.Opinion.Normal;
            foreach (ColonyDiagnostic d in Warnings(world))
            {
                if (d.LatestResult.opinion < worst)
                {
                    worst = d.LatestResult.opinion;
                }
            }
            return worst;
        }

        /// <summary>The diagnostics that warn for the world, of those the game shows and the player has not hidden. One list, refilled on each call.</summary>
        public static List<ColonyDiagnostic> Warnings(int world)
        {
            warnings.Clear();
            ColonyDiagnosticUtility utility = ColonyDiagnosticUtility.Instance;
            if (utility == null || !utility.worldDiagnostics.TryGetValue(world, out List<ColonyDiagnostic> list))
            {
                return warnings;
            }
            bool inhabited = Components.LiveMinionIdentities.GetWorldItems(world).Count > 0;
            foreach (ColonyDiagnostic d in list)
            {
                if ((inhabited || !DeckColumn.ForDuplicants(d)) && DeckColumn.Warns(d) && DeckColumn.Visible(utility, world, d) && !IsHidden(d))
                {
                    warnings.Add(d);
                }
            }
            return warnings;
        }

        /// <summary>Hidden itself, or the alert that says the same is.</summary>
        private static bool IsHidden(ColonyDiagnostic d)
        {
            return HideAlerts.IsHidden(DeckColumn.Name(d))
                || d is BreathabilityDiagnostic && (HideAlerts.IsHidden(MISC.NOTIFICATIONS.INSUFFICIENTOXYGENLASTCYCLE.NAME) || HideAlerts.IsHidden(MISC.NOTIFICATIONS.NO_OXYGEN_GENERATOR.NAME))
                || d is FoodDiagnostic && HideAlerts.IsHidden(MISC.NOTIFICATIONS.NEEDFOOD.NAME)
                || d is ToiletDiagnostic && HideAlerts.IsHidden(MISC.NOTIFICATIONS.NEEDTOILET.NAME)
                || d is IdleDiagnostic && HideAlerts.IsHidden(DUPLICANTS.STATUSITEMS.IDLE.NOTIFICATION_NAME);
        }

        /// <summary>Hides, on every asteroid, the diagnostics that warn for this one; the alerts' hidden list brings them back.</summary>
        public static void HideWarnings(int world)
        {
            foreach (string name in Warnings(world).ConvertAll(DeckColumn.Name))
            {
                HideAlerts.Hide(name);
            }
        }

        /// <summary>Danger (red triangle) for Bad and Duplicant-threatening; attention (amber dot) for the milder warnings.</summary>
        public static bool IsDanger(ColonyDiagnostic.DiagnosticResult.Opinion o) =>
            o != ColonyDiagnostic.DiagnosticResult.Opinion.Unset && o <= ColonyDiagnostic.DiagnosticResult.Opinion.Bad;

        // ---- Rockets ----

        internal struct Rocket
        {
            public Clustercraft Craft;
            public string Status;
            public bool Moving;
        }

        /// <summary>Rockets landed on, launching from, orbiting or flying to the world (Spaced Out only), at most <paramref name="max"/>.</summary>
        public static void Rockets(WorldContainer world, List<Rocket> into, int max)
        {
            into.Clear();
            if (world == null || !DlcManager.FeatureClusterSpaceEnabled())
            {
                return;
            }
            ClusterGridEntity here = world.GetComponent<ClusterGridEntity>();
            foreach (Clustercraft craft in Components.Clustercrafts.Items)
            {
                if (into.Count >= max)
                {
                    break;
                }
                if (craft == null || craft.ModuleInterface == null)
                {
                    continue;
                }
                LaunchPad pad = craft.ModuleInterface.CurrentPad;
                bool onPad = pad != null && pad.GetMyWorldId() == world.id;
                ClusterTraveler traveler = craft.GetComponent<ClusterTraveler>();
                bool toHere = traveler != null && traveler.GetDestinationWorldID() == world.id;
                switch (craft.Status)
                {
                    case Clustercraft.CraftStatus.Grounded:
                        if (onPad)
                        {
                            into.Add(new Rocket { Craft = craft, Status = PcColumnText.Landed });
                        }
                        break;
                    case Clustercraft.CraftStatus.Launching:
                        if (onPad)
                        {
                            into.Add(new Rocket { Craft = craft, Status = PcColumnText.Launching, Moving = true });
                        }
                        break;
                    case Clustercraft.CraftStatus.Landing:
                        if (toHere)
                        {
                            into.Add(new Rocket { Craft = craft, Status = PcColumnText.Landing, Moving = true });
                        }
                        break;
                    default:
                        if (traveler != null && traveler.IsTraveling() && toHere)
                        {
                            float cycles = traveler.TravelETA() / CycleSeconds;
                            string status = cycles < 1f ? (string)PcColumnText.InFlightSoon
                                : string.Format(PcColumnText.InFlight, Mathf.CeilToInt(cycles));
                            into.Add(new Rocket { Craft = craft, Status = status, Moving = true });
                        }
                        else if (here != null && (traveler == null || !traveler.IsTraveling()) && craft.Location == here.Location)
                        {
                            into.Add(new Rocket { Craft = craft, Status = PcColumnText.InOrbit });
                        }
                        break;
                }
            }
        }

        // ---- Rates ----

        /// <summary>
        /// Average change per cycle over the history the game's resource tracker holds (up to <see cref="RateCycles"/>
        /// cycles, the same history the All Resources charts draw). False when there is under a cycle of history.
        /// </summary>
        public static bool RatePerCycle(int world, Tag tag, out float rate)
        {
            rate = 0f;
            ResourceTracker tracker = Tracker(world, tag);
            if (tracker == null || tracker.dataPoints == null || tracker.dataPoints.Count < 2 || GameClock.Instance == null)
            {
                return false;
            }
            // Index 0 is the newest point (Tracker.ChartableData reads them so).
            DataPoint newest = tracker.dataPoints[0];
            float from = GameClock.Instance.GetTime() - RateCycles * CycleSeconds;
            int oldest = 0;
            for (int i = 1; i < tracker.dataPoints.Count; i++)
            {
                if (tracker.dataPoints[i].periodStart < from)
                {
                    break;
                }
                oldest = i;
            }
            DataPoint old = tracker.dataPoints[oldest];
            float span = (newest.periodEnd - old.periodEnd) / CycleSeconds;
            if (span < 1f)
            {
                return false;
            }
            rate = (newest.periodValue - old.periodValue) / span;
            return true;
        }

        private static ResourceTracker Tracker(int world, Tag tag)
        {
            long key = ((long)world << 32) ^ (uint)tag.GetHashCode();
            if (!trackers.TryGetValue(key, out ResourceTracker tracker) || tracker == null)
            {
                tracker = TrackerTool.Instance != null ? TrackerTool.Instance.GetResourceStatistic(world, tag) : null;
                if (tracker != null)
                {
                    trackers[key] = tracker;
                }
            }
            return tracker;
        }

        public static void Forget()
        {
            trackers.Clear();
        }

        // ---- Plants ----

        internal sealed class PlantCount
        {
            public Tag Prefab;
            public int Count;
            public int Wilting;
        }

        /// <summary>
        /// The plants of the world by kind, farmed (planted by a Duplicant: ReceptacleMonitor.Replanted) and wild apart.
        /// Every uprootable plant (crops and decorative plants alike). A tree is one plant: its branches, plants of their own
        /// for the game, are not counted, but a wilting branch makes its tree a wilting one.
        /// </summary>
        public static void Plants(int world, Dictionary<Tag, PlantCount> farmed, Dictionary<Tag, PlantCount> wild)
        {
            foreach (PlantCount c in farmed.Values)
            {
                c.Count = c.Wilting = 0;
            }
            foreach (PlantCount c in wild.Values)
            {
                c.Count = c.Wilting = 0;
            }
            wilting.Clear();
            List<Uprootable> plants = Components.Uprootables.Items;
            for (int i = 0; i < plants.Count; i++)
            {
                Uprootable plant = plants[i];
                if (plant == null || plant.GetMyWorldId() != world || !plant.TryGetComponent(out KPrefabID id) || id.HasTag(GameTags.Dead))
                {
                    continue;
                }
                bool wilts = plant.TryGetComponent(out WiltCondition wilt) && wilt.IsWilting();
                if (id.HasTag(GameTags.PlantBranch))
                {
                    GameObject trunk = wilts ? TrunkOf(plant.gameObject) : null;
                    if (trunk != null)
                    {
                        wilting.Add(trunk);
                    }
                    continue;
                }
                Dictionary<Tag, PlantCount> table = IsFarmed(plant.gameObject) ? farmed : wild;
                if (!table.TryGetValue(id.PrefabTag, out PlantCount count))
                {
                    count = new PlantCount { Prefab = id.PrefabTag };
                    table.Add(id.PrefabTag, count);
                }
                count.Count++;
                if (wilts)
                {
                    wilting.Add(plant.gameObject);
                }
            }
            foreach (GameObject plant in wilting)
            {
                if ((IsFarmed(plant) ? farmed : wild).TryGetValue(plant.PrefabID(), out PlantCount count) && count.Wilting < count.Count)
                {
                    count.Wilting++;
                }
            }
            wilting.Clear();
        }

        private static readonly HashSet<GameObject> wilting = new HashSet<GameObject>();

        private static bool IsFarmed(GameObject plant) => plant.TryGetComponent(out ReceptacleMonitor receptacle) && receptacle.Replanted;

        /// <summary>The tree a branch grows on: Arbor and Bonbon trees share one branch type, vines and sea trees have their own.</summary>
        private static GameObject TrunkOf(GameObject branch)
        {
            PlantBranch.Instance tree = branch.GetSMI<PlantBranch.Instance>();
            if (tree != null)
            {
                return tree.HasTrunk ? tree.trunk.gameObject : null;
            }
            VineBranch.Instance vine = branch.GetSMI<VineBranch.Instance>();
            return vine != null ? vine.Mother : branch.GetSMI<SeaTreeBranch.Instance>()?.Root;
        }

        /// <summary>The plants of one kind on the world, for cycling the selection through them.</summary>
        public static void CollectPlants(Tag prefab, bool farmed, int world, List<KSelectable> into)
        {
            into.Clear();
            List<Uprootable> plants = Components.Uprootables.Items;
            for (int i = 0; i < plants.Count; i++)
            {
                Uprootable plant = plants[i];
                if (plant == null || plant.GetMyWorldId() != world || !plant.TryGetComponent(out KPrefabID id) || id.PrefabTag != prefab)
                {
                    continue;
                }
                if (IsFarmed(plant.gameObject) == farmed && plant.TryGetComponent(out KSelectable selectable))
                {
                    into.Add(selectable);
                }
            }
        }
    }
}
