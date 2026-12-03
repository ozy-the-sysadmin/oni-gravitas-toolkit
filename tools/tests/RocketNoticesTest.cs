// RocketNotices (Spaced Out save, e.g. B5_E1_SO.sav), in order in one launch; RocketNoticesTest.Run <arg>:
//   "run"     builds a rocket (engine, solid cargo bay, Spacefarer module, Drillcone without diamond) on the start
//             asteroid, flies it to the nearest harvestable space POI and checks: arrival notice; idle notice (out of
//             diamond, hex empty); diamond loaded -> idle clears while drilling; POI and hex emptied -> idle again with
//             "depleted". Ends paused with the idle notice up (screenshot it then).
//   "after"   on that rocket: click selects it on the starmap and keeps the notice; option off removes the notices, on
//             brings the idle one back; cargo bay filled -> reason "cargo bays full"; POI refilled -> idle clears;
//             round trip to the next hex -> no notice.
//   "save"    stops the rocket where it is (no round trip, no arrival) and saves RocketNotices.sav; then
//             TestLab.Load RocketNotices, then "loaded": the idle notice is rebuilt (cargo bays full), no arrival notice.
//   "state"   lists the rockets, the feature's notices and watched rockets.
// Every step counts NotificationScreen.PlayDingSound calls for the feature's notices (want 0) and checks they are
// Neutral with playSound off.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GravitasToolkit.Features;
using HarmonyLib;
using UnityEngine;

namespace OniTests
{
    public static class RocketNoticesTest
    {
        private static int dings;

        private static string H(AxialI a) => a.R + "," + a.Q;

        private static void PlayDingSound_Prefix(Notification notification)
        {
            if (notification?.customClickData is RocketNotices.Watch)
            {
                dings++;
            }
        }

        private static List<Notification> Ours() =>
            NotificationScreen.Instance.notifications.Where(n => n.customClickData is RocketNotices.Watch).ToList();

        private static Notification Find(Clustercraft craft, string word) =>
            Ours().FirstOrDefault(n => n.titleText.StartsWith(craft.Name) && n.titleText.Contains(word));

        private static Clustercraft TestCraft() => Components.Clustercrafts.Items.LastOrDefault(c => c != null
            && c.GetAllResourceHarvestModules().Count > 0 && c.Status == Clustercraft.CraftStatus.InFlight);

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("RocketNotices " + arg, output);
            var feature = (RocketNotices)Kit.Feature("RocketNotices");
            if (!r.Require(feature != null && feature.Active, "feature active", "") || !r.Require(DlcManager.FeatureClusterSpaceEnabled(), "Spaced Out save", ""))
            {
                r.Summary();
                yield break;
            }
            Harmony harmony = new Harmony("oniprobe.rocketnotices");
            harmony.Patch(AccessTools.Method(typeof(NotificationScreen), nameof(NotificationScreen.PlayDingSound)),
                prefix: new HarmonyMethod(typeof(RocketNoticesTest), nameof(PlayDingSound_Prefix)));
            dings = 0;
            bool instant = DebugHandler.InstantBuildMode;
            try
            {
                if (arg == "state")
                {
                    foreach (Clustercraft c in Components.Clustercrafts.Items)
                    {
                        RocketClusterDestinationSelector s = c.ModuleInterface.GetClusterDestinationSelector();
                        output.Append("  craft '").Append(c.Name).Append("' status=").Append(c.Status).Append(" at ").Append(H(c.Location))
                            .Append(" dest=").Append(H(s.GetDestination())).Append(" repeat=").Append(s.Repeat).Append(" modules=").Append(c.ModuleInterface.ClusterModules.Count)
                            .Append(" tags drilling=").Append(c.HasTag(GameTags.RocketDrilling)).Append(" collecting=").Append(c.HasTag(GameTags.RocketCollectingResources)).Append('\n');
                        foreach (Ref<RocketModuleCluster> m in c.ModuleInterface.ClusterModules)
                        {
                            var launch = m.Get().GetComponent<LaunchableRocketCluster>()?.smi;
                            output.Append("    ").Append(m.Get().name).Append(launch == null ? "" : " launch state=" + launch.GetCurrentState().name + " above=" + launch.DistanceAboveGround).Append('\n');
                        }
                    }
                    foreach (Notification n in Ours())
                    {
                        output.Append("  notice '").Append(n.titleText).Append("'\n");
                    }
                    foreach (var w in feature.watches.Values)
                    {
                        output.Append("  watching '").Append(w.Craft.Name).Append("' at ").Append(H(w.Location)).Append(" pending=").Append(w.Pending.IsValid)
                            .Append(" canDrill=").Append(w.Selector.CanRocketDrill()).Append(" canCollect=").Append(w.Selector.CanCollectFromHexCellInventory())
                            .Append(" inFlight=").Append(w.Craft.IsFlightInProgress()).Append(" game time=").Append(GameClock.Instance.GetTime()).Append('\n');
                    }
                }
                IEnumerator steps = arg == "after" ? After(r, output, feature) : arg == "run" ? Fly(r, output)
                    : arg == "save" ? Save(r, output) : arg == "loaded" ? Loaded(r) : Enumerable.Empty<object>().GetEnumerator();
                while (steps.MoveNext())
                {
                    yield return steps.Current;
                }
                foreach (Notification n in Ours())
                {
                    r.Check(!n.playSound && n.Type == NotificationType.Neutral, "quiet notice: " + n.titleText, "playSound=" + n.playSound + " type=" + n.Type);
                }
                r.Equal(0, dings, "notification sounds played for our notices");
            }
            finally
            {
                DebugHandler.InstantBuildMode = instant;
                harmony.UnpatchAll("oniprobe.rocketnotices");
                Kit.Pause();
            }
            r.Summary();
        }

        private static IEnumerator Fly(Report r, StringBuilder o)
        {
            WorldContainer start = ClusterManager.Instance.GetStartWorld();
            AxialI home = start.GetComponent<ClusterGridEntity>().Location;
            var fog = SaveGame.Instance.GetSMI<ClusterFogOfWarManager.Instance>();
            fog.DEBUG_REVEAL_ENTIRE_MAP();
            HarvestablePOIClusterGridEntity poi = ClusterGrid.Instance.cellContents.Values.SelectMany(l => l)
                .OfType<HarvestablePOIClusterGridEntity>().OrderBy(p => AxialUtil.GetDistance(p.Location, home)).FirstOrDefault();
            if (!r.Require(poi != null, "a harvestable space POI", "")) yield break;
            o.Append("  POI ").Append(poi.Name).Append(" at ").Append(H(poi.Location)).Append('\n');

            DebugHandler.InstantBuildMode = true;
            LaunchPad pad = null;
            for (int i = 0; i < 40 && pad == null; i++)
            {
                int c = ClusterManager.Instance.GetRandomSurfaceCell(start.id, 9);
                if (c < 0) continue;
                Vector2I xy = Grid.CellToXY(c);
                pad = Kit.SpawnBuilding("LaunchPad", Grid.XYToCell(xy.x - 4, xy.y), out _)?.GetComponent<LaunchPad>();
            }
            if (!r.Require(pad != null, "launch pad built", "")) yield break;
            yield return Kit.Frames(5);
            BuildingDef engineDef = Assets.GetBuildingDef("CO2Engine");
            BuildingDef bayDef = Assets.GetBuildingDef("SolidCargoBaySmall");
            BuildingDef drillDef = Assets.GetBuildingDef("NoseconeHarvest");
            GameObject engine = pad.AddBaseModule(engineDef, engineDef.DefaultElements().ToArray());
            yield return Kit.Frames(5);
            GameObject bay = engine.GetComponent<ReorderableBuilding>().AddModule(bayDef, bayDef.DefaultElements().ToArray());
            yield return Kit.Frames(5);
            // A command module carries the launch state machine.
            BuildingDef habitatDef = Assets.GetBuildingDef("HabitatModuleMedium");
            GameObject habitat = bay.GetComponent<ReorderableBuilding>().AddModule(habitatDef, habitatDef.DefaultElements().ToArray());
            yield return Kit.Frames(5);
            GameObject drill = habitat.GetComponent<ReorderableBuilding>().AddModule(drillDef, drillDef.DefaultElements().ToArray());
            yield return Kit.Frames(30);
            Clustercraft craft = engine.GetComponent<RocketModuleCluster>().CraftInterface.GetComponent<Clustercraft>();
            if (!r.Require(craft != null && drill != null, "rocket assembled", "")) yield break;
            DebugHandler.InstantBuildMode = false;

            RocketClusterDestinationSelector sel = craft.ModuleInterface.GetClusterDestinationSelector();
            sel.Repeat = false;
            sel.SetDestination(poi.Location);
            ClusterTraveler traveler = craft.GetComponent<ClusterTraveler>();
            SpeedControlScreen.Instance.SetSpeed(2);
            Kit.Unpause();
            DebugHandler.InstantBuildMode = true;
            craft.Launch(false);
            DebugHandler.InstantBuildMode = false;
            bool[] ok = new bool[1];
            yield return Kit.Until(() => craft.Status == Clustercraft.CraftStatus.InFlight, 150f, ok);
            if (!r.Require(ok[0], "rocket in flight", craft.Status.ToString())) yield break;
            r.Equal(0, Ours().Count, "notices while travelling");
            for (int steps = 0; craft.Location != poi.Location && steps < 60; steps++)
            {
                if (!traveler.AdvancePathOneStep()) break;
                yield return Kit.Frames(2);
            }
            if (!r.Require(craft.Location == poi.Location, "rocket reached the POI", H(craft.Location))) yield break;
            EmptyHex(craft.Location);
            yield return Kit.Frames(10);
            Notification arrival = Find(craft, "arrived");
            r.Check(arrival != null && arrival.titleText.Contains(poi.Name), "arrival notice names the rocket and the POI", string.Join(" | ", Ours().Select(n => n.titleText)));

            yield return Kit.GameSeconds(4f);
            Notification idle = Find(craft, "idle");
            r.Check(idle != null, "idle notice without diamond", string.Join(" | ", Ours().Select(n => n.titleText)));
            r.Check(Find(craft, "arrived") == null, "arrival notice replaced by the idle one", "");
            string tip = idle?.ToolTip(null, idle.tooltipData) ?? "";
            r.Check(tip.Contains("diamond") && tip.Contains("Nothing is left in this hex"), "idle reasons: out of diamond, hex empty", tip);
            r.Equal(1, Ours().Count(n => n.titleText.StartsWith(craft.Name)), "one notice for the rocket");

            Storage drillStorage = drill.GetComponent<Storage>();
            GameObject diamond = ElementLoader.FindElementByHash(SimHashes.Diamond).substance.SpawnResource(drill.transform.position, 500f, 293f, byte.MaxValue, 0);
            drillStorage.Store(diamond, true);
            yield return Kit.Until(() => craft.HasTag(GameTags.RocketDrilling), 60f, ok);
            r.Check(ok[0], "Drillcone drills once it has diamond", "");
            yield return Kit.GameSeconds(3f);
            r.Check(Find(craft, "idle") == null, "idle notice cleared while drilling", string.Join(" | ", Ours().Select(n => n.titleText)));

            HarvestablePOIStates.Instance poiSmi = poi.GetSMI<HarvestablePOIStates.Instance>();
            poiSmi.poiCapacity = 0f;
            yield return Kit.Until(() => !craft.HasTag(GameTags.RocketDrilling), 60f, ok);
            EmptyHex(craft.Location);
            yield return Kit.Until(() => Find(craft, "idle") != null, 120f, ok);
            r.Check(ok[0], "idle notice once the POI is empty", string.Join(" | ", Ours().Select(n => n.titleText)));
            idle = Find(craft, "idle");
            tip = idle?.ToolTip(null, idle.tooltipData) ?? "";
            o.Append("  tooltip: ").Append(tip.Replace("\n", " / ")).Append('\n');
            r.Check(tip.Contains(poi.Name) && tip.Contains("depleted"), "idle reason: POI depleted", tip);
            Kit.Pause();
        }

        private static IEnumerator Save(Report r, StringBuilder o)
        {
            Clustercraft craft = TestCraft();
            if (!r.Require(craft != null, "the test rocket (after first)", "")) yield break;
            RocketClusterDestinationSelector sel = craft.ModuleInterface.GetClusterDestinationSelector();
            sel.Repeat = false;
            sel.SetDestination(craft.Location);
            yield return Kit.Frames(5);
            r.Equal(0, Ours().Count(n => n.titleText.StartsWith(craft.Name)), "no notice before the save (no arrival)");
            Kit.Pause();
            string saved = SaveLoader.Instance.Save(Kit.SaveDir + "RocketNotices.sav", false, false);
            o.Append("  saved ").Append(saved).Append(" with '").Append(craft.Name).Append("' waiting at ").Append(H(craft.Location)).Append('\n');
        }

        private static IEnumerator Loaded(Report r)
        {
            Clustercraft craft = TestCraft();
            if (!r.Require(craft != null, "the test rocket in the loaded save", "")) yield break;
            Kit.Unpause();
            yield return Kit.GameSeconds(4f);
            Notification idle = Find(craft, "idle");
            string tip = idle?.ToolTip(null, idle.tooltipData) ?? "";
            r.Check(idle != null && tip.Contains("cargo bays are full"), "idle notice rebuilt on load", string.Join(" | ", Ours().Select(n => n.titleText)) + " / " + tip);
            r.Check(Find(craft, "arrived") == null, "no arrival notice on load", "");
        }

        private static void EmptyHex(AxialI location)
        {
            StarmapHexCellInventory hex = ClusterGrid.Instance.AddOrGetHexCellInventory(location);
            hex.Items.Clear();
            hex.Trigger((int)GameHashes.OnStorageChange);
        }

        private static IEnumerator After(Report r, StringBuilder o, RocketNotices feature)
        {
            Clustercraft craft = TestCraft();
            if (!r.Require(craft != null, "the test rocket (run first)", "")) yield break;
            Notification idle = Find(craft, "idle");
            if (!r.Require(idle != null, "idle notice up", string.Join(" | ", Ours().Select(n => n.titleText)))) yield break;

            NotificationScreen.Instance.OnClick(NotificationScreen.Instance.entriesByMessage[idle.titleText]);
            yield return Kit.Frames(10);
            KSelectable selected = ClusterMapSelectTool.Instance.GetSelected();
            r.Check(ClusterMapScreen.Instance.gameObject.activeInHierarchy, "click opens the starmap", "");
            r.Check(selected != null && selected.gameObject == craft.gameObject, "click selects the rocket", selected?.name ?? "nothing");
            r.Check(Find(craft, "idle") != null, "idle notice stays after a click", "");
            ManagementMenu.Instance.CloseClusterMap();
            yield return Kit.Frames(5);

            TestLab.SetOpt("RocketNotices=false", o);
            yield return Kit.Frames(5);
            r.Equal(0, Ours().Count, "notices after turning the option off");
            TestLab.SetOpt("RocketNotices=true", o);
            Kit.Unpause();
            yield return Kit.GameSeconds(3f);
            r.Check(Find(craft, "idle") != null, "idle notice back after turning the option on", string.Join(" | ", Ours().Select(n => n.titleText)));
            r.Check(Find(craft, "arrived") == null, "no arrival notice on turning on", "");

            // Cargo bay full and something it could take in the hex: still idle, reason cargo full.
            Storage bay = craft.GetAllHexCellCollectorModules()[0].storage;
            bay.Store(ElementLoader.FindElementByHash(SimHashes.Sand).substance.SpawnResource(craft.transform.position, bay.RemainingCapacity(), 293f, byte.MaxValue, 0), true);
            ClusterGrid.Instance.AddOrGetHexCellInventory(craft.Location).AddItem(ElementLoader.FindElementByHash(SimHashes.Sand), 100f);
            yield return Kit.GameSeconds(4f);
            Notification full = Find(craft, "idle");
            string tip = full?.ToolTip(null, full.tooltipData) ?? "";
            r.Check(full != null && tip.Contains("cargo bays are full"), "idle reason: cargo bays full", tip);

            HarvestablePOIClusterGridEntity poi = craft.GetPOIAtCurrentLocation()?.GetComponent<HarvestablePOIClusterGridEntity>();
            if (r.Require(poi != null, "rocket at the POI", ""))
            {
                HarvestablePOIStates.Instance poiSmi = poi.GetSMI<HarvestablePOIStates.Instance>();
                poiSmi.poiCapacity = poiSmi.configuration.GetMaxCapacity();
                bool[] ok = new bool[1];
                yield return Kit.Until(() => Find(craft, "idle") == null, 60f, ok);
                r.Check(ok[0] && craft.HasTag(GameTags.RocketDrilling), "idle notice cleared when the POI refills", "drilling=" + craft.HasTag(GameTags.RocketDrilling));
            }

            // Round trip to the next empty hex: leaving clears everything, arriving posts nothing.
            AxialI next = AxialUtil.GetRing(craft.Location, 1).First(h => ClusterGrid.Instance.IsValidCell(h) && ClusterGrid.Instance.cellContents[h].Count == 0);
            RocketClusterDestinationSelector sel = craft.ModuleInterface.GetClusterDestinationSelector();
            sel.Repeat = true;
            sel.SetDestination(next);
            yield return Kit.GameSeconds(2f);
            r.Equal(0, Ours().Count(n => n.titleText.StartsWith(craft.Name)), "notices once the rocket leaves");
            craft.GetComponent<ClusterTraveler>().AdvancePathOneStep();
            yield return Kit.GameSeconds(4f);
            r.Check(craft.Location == next, "rocket reached the next hex", H(craft.Location));
            r.Equal(0, Ours().Count(n => n.titleText.StartsWith(craft.Name)), "notices for a round-trip rocket");
        }
    }
}
