// "All options off" = the base game (test session 1, 2026-11-22; audit added in its follow-up).
// Run(arg), synchronous:
//   "write"  writes GravitasToolkit's config.json (PLib's path, i.e. the running profile: the run home in background mode) with every
//            toggle off and DupeGeneration = Never, for an "all options off" launch;
//   "delete" removes the file, so the next launch uses the defaults;
//   "show"   lists the options still on.
// Audit(arg, output), in a launch made after "write":
//   ""       checks that nothing of GravitasToolkit is left: no restart-required feature patched, no GravitasToolkit component on any prefab,
//            live object or the SaveGame object, no GravitasToolkit storage on robots, no GravitasToolkit building def, the Deodorizer as in the
//            base game; prints the Harmony patch count per owner and which features still patch (live-toggle ones, inert).
//   "live"   then turns the live-toggle features that keep colony data on through the mod's own path (Options.Instance +
//            ApplyOptions, nothing written to disk) and checks their components reach the prefabs, the objects already in
//            the colony and the SaveGame object; a restart-required feature turned on stays inactive. Everything is turned
//            back off at the end.
// Data kept while off (2026-11-22, "Keeping data when off"), all in an all-off launch:
//   Seed -> Load "AllOffKeep" -> Kept -> Load "AllOffKeep2" -> Restored. Seed gives each live feature data, turns it off and
//   saves; Kept checks the data came back with the options off, only where it was, inert, and saves again; Restored turns
//   the options on and checks the data is used.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using PeterHan.PLib.Options;
using GravitasToolkit.Core;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class AllOff
    {
        public static string Run(string arg)
        {
            string path = Kit.GravitasToolkitConfig;
            StringBuilder sb = new StringBuilder("config " + path + "\n");
            if (arg == "delete")
            {
                if (File.Exists(path)) File.Delete(path);
                return sb.Append("deleted").ToString();
            }
            Options o = arg == "show" ? Options.Instance : (POptions.ReadSettings<Options>() ?? new Options());
            int n = 0;
            foreach (PropertyInfo p in typeof(Options).GetProperties().Where(p => p.GetCustomAttribute<OptionAttribute>() != null && p.CanWrite))
            {
                if (p.PropertyType == typeof(bool) && (bool)p.GetValue(o))
                {
                    if (arg == "show") { sb.AppendLine("on: " + p.Name); continue; }
                    p.SetValue(o, false);
                    n++;
                }
            }
            if (arg == "show")
            {
                return sb.Append("DupeGeneration=" + o.DupeGeneration).ToString();
            }
            o.DupeGeneration = GravitasToolkit.Features.DupeGeneration.DupeEditingMode.Never;
            POptions.WriteSettings(o);
            return sb.Append("switched off " + n + " toggles, DupeGeneration=Never; written").ToString();
        }

        private static bool Ours(Component c) => c != null && (c.GetType().Namespace ?? "").StartsWith("GravitasToolkit", StringComparison.Ordinal);

        private static bool OurStorage(Component c) => c is Storage s && s.storageID.IsValid && s.storageID.Name.StartsWith("GravitasToolkit", StringComparison.Ordinal);

        private static List<string> Leftovers(GameObject go)
        {
            var found = new List<string>();
            foreach (Component c in go.GetComponents<Component>())
            {
                if (Ours(c) || OurStorage(c)) found.Add(c.GetType().Name + (c is Storage s ? "(" + s.storageID.Name + ")" : ""));
            }
            return found;
        }

        private static List<string> OptionalNames(GameObject go)
        {
            SaveLoadRoot root = go != null ? go.GetComponent<SaveLoadRoot>() : null;
            return root != null ? root.m_optionalComponentTypeNames : new List<string>();
        }

        // ---- Data kept while off: Seed (all-off colony) -> Load "AllOffKeep" -> Kept -> Load "AllOffKeep2" -> Restored ----

        private const string SkillId = "Mining1";
        private const string TechId = "FarmingTech";
        private const string CompostKind = "PrickleFlowerSeed";
        private const string AsteroidName = "Kept Rock";
        private const float Freshness = 40f;
        private static readonly string[] SeedBuildings = { RationBoxConfig.ID, RefrigeratorConfig.ID, SuitLockerConfig.ID, SuitMarkerConfig.ID, LiquidBottlerConfig.ID, GasBottlerConfig.ID, ObjectDispenserConfig.ID };
        private static string SeedFile => Path.Combine(Kit.StateDir, "alloff-keep.txt");

        /// <summary>"Load AllOffKeep" / "Load AllOffKeep2": loads a save written by Seed or Kept, in this session.</summary>

        /// <summary>
        /// In an all-off colony: turns the live features on, gives each one data on one object (first Duplicant, first of
        /// each building, first asteroid, the SaveGame object; GymScheduleData added by hand as its option needs a restart),
        /// turns everything off again and saves to AllOffKeep.sav. The seeded objects are listed in alloff-keep.txt.
        /// </summary>
        public static IEnumerator Seed(string arg, StringBuilder o)
        {
            Report r = new Report("AllOff.Seed", o);
            var lines = new List<string>();
            try
            {
                foreach (string p in LiveProps) Set(p, true);
                FeatureRegistry.ApplyOptions();
                yield return Kit.Frames(5);
                MinionIdentity dupe = Kit.Dupes().OrderBy(d => d.GetProperName()).FirstOrDefault();
                if (dupe != null)
                {
                    dupe.GetComponent<GravitasToolkit.Features.SkillQueueList>().SkillIds.Add(SkillId);
                    lines.Add("dupe|" + dupe.GetProperName());
                }
                GravitasToolkit.Features.ResearchQueueData.Instance.TargetIds.Add(TechId);
                GravitasToolkit.Features.CritterInventoryPins.Instance.SetPinned(0, new GravitasToolkit.Features.CritterKind(new Tag("Hatch"), true), true);
                GravitasToolkit.Features.AchievementTrackerData.Instance.SetPinned(Db.Get().ColonyAchievements.resources[0].Id, true);
                GravitasToolkit.Features.FilterableCompostData.Instance.Set(new Tag(CompostKind), true);
                SaveGame.Instance.gameObject.AddOrGet<GravitasToolkit.Features.GymScheduleData>().Add(0, ScheduleManager.Instance.GetSchedules()[0].name, 3);
                GameObject pod = Kit.Find("Headquarters").FirstOrDefault();
                foreach (string id in SeedBuildings)
                {
                    GameObject b = Kit.Find(id).OrderBy(Kit.Cell).FirstOrDefault();
                    if (b == null && pod != null)
                    {
                        // A young colony has none: one beside the Printing Pod.
                        int cell = Kit.FindPlaceableCell(id, Kit.Cell(pod), 25);
                        b = cell != Grid.InvalidCell ? Kit.SpawnBuilding(id, cell, out string fail) : null;
                        if (b != null) r.Info("spawned " + id + " at " + cell);
                    }
                    if (b == null) { r.Info("no " + id + " in this colony: not seeded"); continue; }
                    b.GetComponent<GravitasToolkit.Features.FoodFreshnessFilter>()?.SetSliderValue(Freshness, 0);
                    GravitasToolkit.Features.AutoSuitDock dock = b.GetComponent<GravitasToolkit.Features.AutoSuitDock>();
                    if (dock != null) dock.wantsSuit = false;
                    GravitasToolkit.Features.AutoSuitCheckpoint checkpoint = b.GetComponent<GravitasToolkit.Features.AutoSuitCheckpoint>();
                    if (checkpoint != null) checkpoint.autoDeliver = false;
                    GravitasToolkit.Features.BottlerAutoDropper dropper = b.GetComponent<GravitasToolkit.Features.BottlerAutoDropper>();
                    if (dropper != null) dropper.autoDrop = true;
                    GravitasToolkit.Features.DispenserDropGuardSetting guard = b.GetComponent<GravitasToolkit.Features.DispenserDropGuardSetting>();
                    if (guard != null) guard.protectDrops = true;
                    lines.Add("building|" + id + "|" + Kit.Cell(b));
                }
                if (DlcManager.FeatureClusterSpaceEnabled())
                {
                    AsteroidGridEntity rock = Kit.Find("Asteroid").Select(a => a.GetComponent<AsteroidGridEntity>()).Where(a => a != null).OrderBy(a => a.m_name).FirstOrDefault();
                    if (rock != null)
                    {
                        rock.GetComponent<GravitasToolkit.Features.AsteroidNameHolder>().SetCustomName(AsteroidName);
                        lines.Add("asteroid|" + rock.m_name);
                    }
                }
            }
            finally
            {
                foreach (string p in LiveProps) Set(p, false);
                FeatureRegistry.ApplyOptions();
            }
            yield return Kit.Frames(3);
            File.WriteAllLines(SeedFile, lines);
            r.Info("seeded: " + string.Join("; ", lines));
            string saved = SaveLoader.Instance.Save(Kit.SaveDir + "AllOffKeep.sav", false, false);
            r.Check(File.Exists(saved), "saved AllOffKeep.sav", saved);
            r.Summary();
        }

        /// <summary>After "Load AllOffKeep" with every option off: the data is there, only on the seeded objects, inert. Saves AllOffKeep2.sav.</summary>
        public static IEnumerator Kept(string arg, StringBuilder o)
        {
            Report r = new Report("AllOff.Kept", o);
            yield return Kit.Frames(5);
            r.Check(FeatureRegistry.All.All(f => !f.Active), "every feature off");
            CheckData(r, on: false);
            // Nothing added where the save had no data.
            // Every Duplicant got an (empty) queue while the option was on in Seed and keeps it: inert data, as designed.
            r.Info("Duplicants with a SkillQueueList: " + Kit.Dupes().Count(d => d.GetComponent<GravitasToolkit.Features.SkillQueueList>() != null) + " of " + Kit.Dupes().Count);
            string saved = SaveLoader.Instance.Save(Kit.SaveDir + "AllOffKeep2.sav", false, false);
            r.Check(File.Exists(saved), "saved again with everything off: AllOffKeep2.sav", saved);
            r.Summary();
        }

        /// <summary>After "Load AllOffKeep2" (saved with everything off): turning the live options on brings the data back.</summary>
        public static IEnumerator Restored(string arg, StringBuilder o)
        {
            Report r = new Report("AllOff.Restored", o);
            yield return Kit.Frames(5);
            try
            {
                foreach (string p in LiveProps) Set(p, true);
                FeatureRegistry.ApplyOptions();
                yield return Kit.Frames(5);
                CheckData(r, on: true);
            }
            finally
            {
                foreach (string p in LiveProps) Set(p, false);
                FeatureRegistry.ApplyOptions();
            }
            r.Summary();
        }

        private static void CheckData(Report r, bool on)
        {
            string[] lines = File.Exists(SeedFile) ? File.ReadAllLines(SeedFile) : new string[0];
            r.Check(lines.Length > 0, "seed list read", SeedFile);
            GameObject save = SaveGame.Instance.gameObject;
            var rq = save.GetComponent<GravitasToolkit.Features.ResearchQueueData>();
            r.Check(rq != null && rq.TargetIds.Contains(TechId), "research queue kept", rq == null ? "no component" : string.Join(",", rq.TargetIds));
            var pins = save.GetComponent<GravitasToolkit.Features.CritterInventoryPins>();
            r.Check(pins != null && pins.IsPinned(0, new GravitasToolkit.Features.CritterKind(new Tag("Hatch"), true)), "critter pin kept");
            var ach = save.GetComponent<GravitasToolkit.Features.AchievementTrackerData>();
            r.Check(ach != null && ach.PinnedIds.Count == 1, "achievement pin kept", ach == null ? "no component" : ach.PinnedIds.Count.ToString());
            var compost = save.GetComponent<GravitasToolkit.Features.FilterableCompostData>();
            r.Check(compost != null && compost.Contains(new Tag(CompostKind)), "compost choice kept");
            var gym = save.GetComponent<GravitasToolkit.Features.GymScheduleData>();
            r.Check(gym != null && gym.Count == 1, "Exercise hours list kept (GymSchedule needs a restart, stays off)", gym == null ? "no component" : gym.Count.ToString());
            foreach (string line in lines)
            {
                string[] p = line.Split('|');
                if (p[0] == "dupe")
                {
                    MinionIdentity d = Kit.Dupes().FirstOrDefault(x => x.GetProperName() == p[1]);
                    var q = d != null ? d.GetComponent<GravitasToolkit.Features.SkillQueueList>() : null;
                    // Turned on, a Duplicant with a free point learns the queued skill at once.
                    bool learned = on && d != null && d.GetComponent<MinionResume>().HasMasteredSkill(SkillId);
                    r.Check(q != null && (q.SkillIds.Contains(SkillId) || learned), "skill queue kept on " + p[1] + (learned ? " (learned on turn-on)" : ""));
                }
                else if (p[0] == "building")
                {
                    GameObject b = Kit.Find(p[1]).FirstOrDefault(x => Kit.Cell(x).ToString() == p[2]);
                    if (b == null) { r.Check(false, "seeded " + p[1] + " found at " + p[2]); continue; }
                    var f = b.GetComponent<GravitasToolkit.Features.FoodFreshnessFilter>();
                    var dock = b.GetComponent<GravitasToolkit.Features.AutoSuitDock>();
                    var cp = b.GetComponent<GravitasToolkit.Features.AutoSuitCheckpoint>();
                    var drop = b.GetComponent<GravitasToolkit.Features.BottlerAutoDropper>();
                    var guard = b.GetComponent<GravitasToolkit.Features.DispenserDropGuardSetting>();
                    bool kept = (f != null && f.GetSliderValue(0) == Freshness) || (dock != null && !dock.wantsSuit)
                        || (cp != null && !cp.autoDeliver) || (drop != null && drop.autoDrop) || (guard != null && guard.protectDrops);
                    r.Check(kept, p[1] + " setting kept", Leftovers(b).Count + " GravitasToolkit components");
                    if (f != null) r.Check(on == (f.GetSliderMax(0) > 0f), "freshness slider " + (on ? "shown" : "hidden") + " on " + p[1]);
                }
                else if (p[0] == "asteroid")
                {
                    AsteroidGridEntity a = Kit.Find("Asteroid").Select(x => x.GetComponent<AsteroidGridEntity>()).FirstOrDefault(x => x != null && x.m_name == p[1]);
                    r.Check(a != null && a.GetComponent<GravitasToolkit.Features.AsteroidNameHolder>() != null, "asteroid name holder kept on " + p[1]);
                    if (a != null) r.Check((a.Name == AsteroidName) == on, "asteroid shows " + (on ? "its custom name" : "the game's name"), a.Name);
                }
            }
        }

        private static bool RestartToEnable(Feature f) =>
            Traverse.Create(f).Property("RestartToEnable").GetValue<bool>();

        public static IEnumerator Audit(string arg, StringBuilder o)
        {
            Report r = new Report("AllOff.Audit " + arg, o);
            yield return null;

            // Features: none wanted; every restart-required one left unpatched.
            var wanted = FeatureRegistry.All.Where(f => f.Wanted).Select(f => f.Id).ToList();
            r.Check(wanted.Count == 0, "no feature wanted", string.Join(",", wanted));
            var restartInstalled = FeatureRegistry.All.Where(f => RestartToEnable(f) && f.Installed).Select(f => f.Id).ToList();
            var restartIds = FeatureRegistry.All.Where(RestartToEnable).Select(f => f.Id).ToList();
            r.Info("restart-required features (" + restartIds.Count + "): " + string.Join(",", restartIds));
            r.Check(restartInstalled.Count == 0, "restart-required features off at start install nothing", string.Join(",", restartInstalled));

            // Harmony: patches per owner, and which feature classes still patch (live-toggle features, inert by design).
            var owners = new Dictionary<string, int>();
            var byClass = new Dictionary<string, int>();
            foreach (MethodBase m in Harmony.GetAllPatchedMethods())
            {
                Patches info = Harmony.GetPatchInfo(m);
                foreach (Patch p in info.Prefixes.Concat(info.Postfixes).Concat(info.Transpilers).Concat(info.Finalizers))
                {
                    owners[p.owner] = owners.TryGetValue(p.owner, out int n) ? n + 1 : 1;
                    if (p.owner.StartsWith("GravitasToolkit", StringComparison.Ordinal) || p.owner.StartsWith("GravitasToolkit", StringComparison.Ordinal))
                    {
                        string cls = p.PatchMethod.DeclaringType?.FullName ?? "?";
                        byClass[cls] = byClass.TryGetValue(cls, out int k) ? k + 1 : 1;
                    }
                }
            }
            // As B10Dump counts them (session 1's 242 / 20 / 4): patched methods per owner.
            var methods = new Dictionary<string, int>();
            foreach (MethodBase m in Harmony.GetAllPatchedMethods())
            {
                foreach (string ow in Harmony.GetPatchInfo(m).Owners) methods[ow] = methods.TryGetValue(ow, out int n) ? n + 1 : 1;
            }
            foreach (var kv in owners.OrderBy(x => x.Key)) r.Info("harmony " + kv.Key + " patches=" + kv.Value + " methods=" + methods[kv.Key]);
            r.Info("GravitasToolkit patches by class: " + string.Join(", ", byClass.OrderByDescending(x => x.Value).Select(x => x.Key.Replace("GravitasToolkit.", "") + "=" + x.Value)));
            foreach (string id in restartIds)
            {
                string cls = FeatureRegistry.All.First(f => f.Id == id).GetType().FullName;
                byClass.TryGetValue(cls, out int c);
                // BuildableVacillator keeps its ActivateChore fix for Vacillators already built (acts on those only);
                // HolidayDecorations registers Festive Spirit, which Duplicants in a save may have (its skins and
                // artworks, kept registered but locked, are patches of the SeasonalSkins helper class).
                int allowed = id == "BuildableVacillator" || id == "HolidayDecorations" ? 1 : 0;
                r.Check(c <= allowed, "no patch from " + id + (allowed > 0 ? " beyond its keep-existing fix" : ""), c + " patches");
            }
            byClass.TryGetValue("OniKit.PrefabComponents", out int keepPatches);
            r.Check(keepPatches == 2, "keep-saved-data patches installed (LoadInternal transpiler, SaveGame postfix)", keepPatches.ToString());

            // Prefabs and defs.
            var prefabLeft = new List<string>();
            foreach (KPrefabID k in Assets.Prefabs)
            {
                // GravitasToolkit's own two buildings stay registered (hidden) so ones a colony already has keep working; their parts are theirs.
                if (k == null || k.PrefabTag.Name.StartsWith("GravitasToolkit_", StringComparison.Ordinal)) continue;
                List<string> left = Leftovers(k.gameObject);
                if (left.Count > 0) prefabLeft.Add(k.PrefabTag.Name + ":" + string.Join("+", left));
            }
            r.Check(prefabLeft.Count == 0, "no GravitasToolkit component or storage on any prefab", string.Join(" ", prefabLeft.Take(20)));
            // Our two buildings stay registered so ones already built load; off they must be offered nowhere.
            var defs = Assets.BuildingDefs.Where(d => d.PrefabID.StartsWith("GravitasToolkit", StringComparison.Ordinal)).ToList();
            var planned = new HashSet<string>(TUNING.BUILDINGS.PLANORDER.SelectMany(p => p.buildingAndSubcategoryData.Select(kv => kv.Key)));
            var researched = new HashSet<string>(Db.Get().Techs.resources.SelectMany(t => t.unlockedItemIDs));
            var offered = defs.Where(d => d.ShowInBuildMenu || planned.Contains(d.PrefabID) || researched.Contains(d.PrefabID)).Select(d => d.PrefabID).ToList();
            r.Info("GravitasToolkit building defs (hidden): " + string.Join(",", defs.Select(d => d.PrefabID)));
            r.Check(offered.Count == 0, "no GravitasToolkit building offered (build menu, plan order, research)", string.Join(",", offered));
            // Off features only declare their saved components: the game adds one while loading only where a save has it.
            List<string> minionOptional = OptionalNames(Assets.GetPrefab(new Tag("Minion")));
            r.Check(minionOptional.Contains(typeof(GravitasToolkit.Features.SkillQueueList).ToString()), "Minion prefab keeps a saved SkillQueueList", string.Join(",", minionOptional));
            List<string> saveOptional = OptionalNames(SaveGame.Instance.gameObject);
            r.Check(saveOptional.Contains(typeof(GravitasToolkit.Features.ResearchQueueData).ToString())
                && saveOptional.Contains(typeof(GravitasToolkit.Features.GymScheduleData).ToString()), "SaveGame keeps saved ResearchQueueData and GymScheduleData", string.Join(",", saveOptional));
            // RotateBuildings makes defs mirrorable whatever its option (only its build tool follows the option), so a
            // Deodorizer without BetterAirFilters is FlipH on the floor; BetterAirFilters' own change is R360 on any side.
            BuildingDef air = Assets.GetBuildingDef(AirFilterConfig.ID);
            r.Check(air != null && air.PermittedRotations != PermittedRotations.R360 && air.BuildLocationRule == BuildLocationRule.OnFloor,
                "Deodorizer floor-only as in the base game", air == null ? "no def" : air.PermittedRotations + " " + air.BuildLocationRule);
            r.Check(!Kit.Feature("RotateBuildings").Active, "RotateBuildings' build tool held back (defs keep their mirror so saved orientations load)");
            BuildingDef wireBridge = Assets.GetBuildingDef(WireBridgeConfig.ID);
            BuildingDef tile = Assets.GetBuildingDef(TileConfig.ID);
            r.Check(wireBridge != null && wireBridge.ReplacementLayer == ObjectLayer.NumLayers && tile != null
                && !tile.ReplacementTags.Contains(WireBridgeHighWattageConfig.ID), "power bridges not replaceable, as in the base game (ReplacePowerBridges)");

            r.Check(SmelledFlowersMorale() == 0f, "Smelled Flowers as in the base game (no morale)", SmelledFlowersMorale().ToString());

            // The colony: SaveGame and every live object.
            List<string> saveLeft = Leftovers(SaveGame.Instance.gameObject);
            r.Check(saveLeft.Count == 0, "no GravitasToolkit component on the SaveGame object", string.Join(",", saveLeft));
            var liveLeft = new Dictionary<string, int>();
            foreach (KPrefabID k in KPrefabIDTracker.Get().prefabIdMap.Values.ToList())
            {
                if (k == null) continue;
                foreach (string c in Leftovers(k.gameObject)) liveLeft[c] = liveLeft.TryGetValue(c, out int n) ? n + 1 : 1;
            }
            r.Check(liveLeft.Count == 0, "no GravitasToolkit component on any live object", string.Join(" ", liveLeft.Select(x => x.Key + "x" + x.Value)));

            if (arg == "live")
            {
                yield return Live(r);
            }
            r.Summary();
        }

        private static float SmelledFlowersMorale() =>
            Db.Get().effects.Get("SmelledFlowers").SelfModifiers.Where(m => m.AttributeId == Db.Get().Attributes.QualityOfLife.Id).Sum(m => m.Value);

        private static void Set(string prop, bool on)
        {
            typeof(Options).GetProperty(prop).SetValue(Options.Instance, on);
        }

        private static readonly string[] LiveProps = { "SkillQueue", "ResearchQueue", "CritterInventory", "AchievementTracker", "FilterableCompost", "WasteNotFreshness", "AutoSuitDelivery", "BottlerAutoDrop", "DispenserDropGuard", "RenameAsteroids", "BetterAirFilters", "RobotBoosters", "GermOverlayFilter", "GermSensorFilter", "PollenMood", "GermsAbsorbed" };

        private static IEnumerator Live(Report r)
        {
            try
            {
                foreach (string p in LiveProps) Set(p, true);
                FeatureRegistry.ApplyOptions();
                yield return Kit.Frames(5);
                r.Check(Kit.Feature("SkillQueue").Active && Kit.Feature("ResearchQueue").Active && Kit.Feature("WasteNot").Active, "live features active after turning on");
                r.Check(!Kit.Feature("BetterAirFilters").Active && !Kit.Feature("RobotBoosters").Active, "restart-required features stay inactive until a restart");
                GameObject minionPrefab = Assets.GetPrefab(new Tag("Minion"));
                r.Check(minionPrefab.GetComponent<GravitasToolkit.Features.SkillQueueList>() != null, "Minion prefab gets SkillQueueList");
                var dupes = Kit.Dupes();
                r.Check(dupes.Count > 0 && dupes.All(d => d.GetComponent<GravitasToolkit.Features.SkillQueueList>() != null), "every live Duplicant gets SkillQueueList", dupes.Count + " Duplicants");
                GameObject save = SaveGame.Instance.gameObject;
                r.Check(save.GetComponent<GravitasToolkit.Features.ResearchQueueData>() != null && GravitasToolkit.Features.ResearchQueueData.Instance != null, "SaveGame gets ResearchQueueData");
                r.Check(save.GetComponent<GravitasToolkit.Features.CritterInventoryPins>() != null, "SaveGame gets CritterInventoryPins");
                r.Check(save.GetComponent<GravitasToolkit.Features.AchievementTrackerData>() != null, "SaveGame gets AchievementTrackerData");
                r.Check(save.GetComponent<GravitasToolkit.Features.FilterableCompostData>() != null, "SaveGame gets FilterableCompostData");
                r.Check(Assets.GetPrefab(new Tag(RefrigeratorConfig.ID)).GetComponent<GravitasToolkit.Features.FoodFreshnessFilter>() != null
                    && Assets.GetPrefab(new Tag(RationBoxConfig.ID)).GetComponent<GravitasToolkit.Features.FoodFreshnessFilter>() != null, "food storage prefabs get the freshness slider");
                r.Check(Assets.GetPrefab(new Tag(SuitLockerConfig.ID)).GetComponent<GravitasToolkit.Features.AutoSuitDock>() != null
                    && Assets.GetPrefab(new Tag(SuitMarkerConfig.ID)).GetComponent<GravitasToolkit.Features.AutoSuitCheckpoint>() != null, "suit dock and checkpoint prefabs get their parts");
                r.Check(Assets.GetPrefab(new Tag(LiquidBottlerConfig.ID)).GetComponent<GravitasToolkit.Features.BottlerAutoDropper>() != null, "Bottle Filler prefab gets the auto-dropper");
                r.Check(Assets.GetPrefab(new Tag(ObjectDispenserConfig.ID)).GetComponent<GravitasToolkit.Features.DispenserDropGuardSetting>() != null, "Automatic Dispenser prefab gets Protect Drops");
                r.Check(Assets.GetPrefab(new Tag(LogicDiseaseSensorConfig.ID)).GetComponent<GravitasToolkit.Features.GermSensorExclusions>() != null
                    && Assets.GetPrefab(new Tag(GasConduitDiseaseSensorConfig.ID)).GetComponent<GravitasToolkit.Features.GermSensorExclusions>() != null, "germ sensor prefabs get the germ list");
                r.Check(SmelledFlowersMorale() == 1f, "Smelled Flowers gets +1 morale", SmelledFlowersMorale().ToString());
                r.Check(minionPrefab.GetComponent<GravitasToolkit.Features.AbsorbedGerms>() != null && dupes.All(d => d.GetComponent<GravitasToolkit.Features.AbsorbedGerms>() != null), "Minion prefab and every live Duplicant get AbsorbedGerms");
                r.Check(ColonyDiagnosticUtility.Instance.GetDiagnostic(GravitasToolkit.Features.SicknessDiagnostic.DiagnosticId, ClusterManager.Instance.activeWorldId) != null, "the Sickness diagnostic joins the world");
                foreach (string id in new[] { RationBoxConfig.ID, RefrigeratorConfig.ID, SuitLockerConfig.ID, SuitMarkerConfig.ID, LiquidBottlerConfig.ID, ObjectDispenserConfig.ID })
                {
                    List<GameObject> built = Kit.Find(id);
                    if (built.Count > 0)
                    {
                        r.Check(built.All(b => Leftovers(b).Count > 0), "built " + id + " get the component too", built.Count + " found");
                    }
                }
                if (DlcManager.FeatureClusterSpaceEnabled())
                {
                    var asteroids = Kit.Find("Asteroid");
                    r.Check(asteroids.Count > 0 && asteroids.All(a => a.GetComponent<GravitasToolkit.Features.AsteroidNameHolder>() != null), "asteroids get the name holder", asteroids.Count + " asteroids");
                }
                // Spawned after the toggle: from the prefab.
                yield return Kit.Frames(5);
            }
            finally
            {
                foreach (string p in LiveProps) Set(p, false);
                FeatureRegistry.ApplyOptions();
            }
            yield return Kit.Frames(3);
            r.Check(FeatureRegistry.All.All(f => !f.Active), "all inactive again");
            r.Check(ColonyDiagnosticUtility.Instance.GetDiagnostic(GravitasToolkit.Features.SicknessDiagnostic.DiagnosticId, ClusterManager.Instance.activeWorldId) == null, "the Sickness diagnostic leaves the world again");
        }
    }
}
