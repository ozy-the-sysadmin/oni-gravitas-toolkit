// Batch 10, section 8: "all options off" vs "no mod". References no GravitasToolkit type, so it runs in both launches.
//   dump:<label>   writes %TEMP%\ToolkitProbe\b10dump_<label>.txt (sorted lines, diff them outside the game)
//   rqopen         opens the Research screen once and counts ResearchEntry.QueueStateChanged calls
//   nomod:main     after loading B10_main.sav without the mod: Incubator ports, lab state, effects
//   nomod:rq       after loading B10_rq.sav without the mod: research target
// Entry point Load <save name> loads a ToolkitTest save in the session.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace ToolkitTests
{
    public static class B10Dump
    {
        private static string Dir => Kit.StateDir;
        private static string SaveDir => Kit.SaveDir;

        public static string Load(string arg)
        {
            string path = SaveDir + arg + ".sav";
            if (!File.Exists(path)) return "ERR no " + path + "\nRESULT FAIL";
            LoadScreen.DoLoad(path);
            return "loading " + path + "\nRESULT PASS 1/1";
        }

        private static readonly string[] Prefabs =
        {
            "Minion", "StoredMinion", "SuitLocker", "JetSuitLocker", "LeadSuitLocker", "OxygenMaskLocker", "SuitMarker", "JetSuitMarker",
            "CanisterFiller", "LiquidBottler", "BottleEmptier", "Refrigerator", "RationBox", "ScoutRover", "MorbRover", "FetchDrone",
            "RemoteWorker", "RemoteWorkerDock", "RemoteWorkTerminal", "AirFilter", "ResearchCenter", "AdvancedResearchCenter",
            "EggIncubator", "ManualGenerator", "Generator", "StorageLocker", "StorageLockerSmart", "SolidConduitInbox",
            "SolidConduitOutbox", "Compost", "Telepad", "ExteriorWall", "TravelTube", "LogicSwitch", "FarmTile", "PlanterBox",
            "CookingStation", "RockCrusher", "SuperComputer", "WashBasin", "Shower", "ModularLaunchpadPortSolid",
        };

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("B10Dump " + arg, o);
            string[] p = arg.Split(':');
            switch (p[0])
            {
                case "dump": Dump(p[1], o, r); break;
                case "rqopen": yield return RqOpen(o, r); break;
                case "nomod": yield return NoMod(p[1], o, r); break;
            }
            r.Summary();
        }

        private static string Comps(GameObject go)
        {
            if (go == null) return "(none)";
            return string.Join(",", go.GetComponents<Component>().Select(c => c == null ? "null" : c.GetType().FullName));
        }

        private static void Dump(string label, StringBuilder o, Report r)
        {
            var lines = new List<string>();
            // Build menu
            foreach (PlanScreen.PlanInfo pi in TUNING.BUILDINGS.PLANORDER)
                foreach (var kv in pi.buildingAndSubcategoryData)
                {
                    BuildingDef def = Assets.GetBuildingDef(kv.Key);
                    lines.Add("plan " + pi.category + " " + kv.Key + " sub=" + kv.Value + " show=" + (def != null && def.ShouldShowInBuildMenu()) + " avail=" + (def != null && def.IsAvailable()) + " dlc=" + (def != null && Game.IsCorrectDlcActiveForCurrentSave(def)));
                }
            foreach (BuildingDef def in Assets.BuildingDefs)
                lines.Add("def " + def.PrefabID + " show=" + def.ShowInBuildMenu + " deprecated=" + def.Deprecated + " rot=" + def.PermittedRotations + " rule=" + def.BuildLocationRule + " w=" + def.GeneratorWattageRating
                    + " outs=" + (def.LogicOutputPorts == null ? "-" : string.Join("/", def.LogicOutputPorts.Select(x => x.id + "@" + x.cellOffset))) + " ins=" + (def.LogicInputPorts == null ? "-" : string.Join("/", def.LogicInputPorts.Select(x => x.id + "@" + x.cellOffset))));
            // Tech tree
            foreach (Tech t in Db.Get().Techs.resources)
                lines.Add("tech " + t.Id + " tier=" + t.tier + " items=" + string.Join(",", t.unlockedItemIDs.OrderBy(x => x)) + " techitems=" + string.Join(",", t.unlockedItems.Select(x => x.Id).OrderBy(x => x)));
            // Db resource sets
            foreach (FieldInfo f in typeof(Db).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                object v = f.GetValue(Db.Get());
                if (v is ResourceSet rs)
                {
                    lines.Add("dbcount " + f.Name + " " + rs.Count);
                    for (int i = 0; i < rs.Count; i++) lines.Add("db " + f.Name + " " + rs.GetResource(i).Id);
                }
            }
            // Overlays
            foreach (var kv in OverlayScreen.Instance.modeInfos) lines.Add("overlaymode " + kv.Value.mode.GetType().FullName + " " + kv.Value.mode.ViewMode());
            foreach (KIconToggleMenu.ToggleInfo ti in OverlayMenu.Instance.overlayToggleInfos) lines.Add("overlaybutton " + ti.text);
            foreach (OverlayLegend.OverlayInfo oi in OverlayLegend.Instance.overlayInfoList) lines.Add("legend " + oi.name + " " + oi.mode);
            lines.Add("statusoverlaymap " + StatusItem.overlayBitfieldMap.Count);
            lines.Add("simdebugcolourfuncs " + SimDebugView.Instance.getColourFuncs.Count);
            // Prefab components
            foreach (string id in Prefabs)
            {
                GameObject pf = Assets.TryGetPrefab(new Tag(id));
                lines.Add("prefab " + id + " " + Comps(pf));
                if (pf != null)
                {
                    lines.Add("prefabstorages " + id + " " + pf.GetComponents<Storage>().Length + " deliveries " + pf.GetComponents<ManualDeliveryKG>().Length);
                    LogicPorts lp = pf.GetComponent<LogicPorts>();
                    if (lp != null) lines.Add("prefabports " + id + " out=" + (lp.outputPortInfo == null ? "-" : string.Join("/", lp.outputPortInfo.Select(x => x.id + "@" + x.cellOffset))) + " in=" + (lp.inputPortInfo == null ? "-" : string.Join("/", lp.inputPortInfo.Select(x => x.id + "@" + x.cellOffset))));
                }
            }
            GameObject rw = Assets.TryGetPrefab(new Tag("RemoteWorker"));
            if (rw != null)
            {
                Navigator nav = rw.GetComponent<Navigator>();
                lines.Add("remoteworker probeX=" + nav.maxProbeRadiusX + " navgrid=" + nav.NavGridName + " anims=" + string.Join(",", rw.GetComponent<KBatchedAnimController>().AnimFiles.Select(a => a.name)));
            }
            lines.Add("savegame " + Comps(SaveGame.Instance.gameObject));
            lines.Add("game " + Comps(Game.Instance.gameObject));
            // Scheduler
            var s = SimAndRenderScheduler.instance;
            foreach (FieldInfo f in typeof(SimAndRenderScheduler).GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                object mgr = f.GetValue(s);
                if (mgr == null) continue;
                FieldInfo hf = mgr.GetType().BaseType?.GetField("updaterHandles", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                    ?? mgr.GetType().GetField("updaterHandles", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (hf == null) continue;
                var dict = (IDictionary)hf.GetValue(mgr);
                lines.Add("sched " + f.Name + " total " + dict.Count);
                var byType = new Dictionary<string, int>();
                foreach (object k in dict.Keys) { string n = k.GetType().FullName; byType[n] = byType.TryGetValue(n, out int c) ? c + 1 : 1; }
                foreach (var kv in byType) lines.Add("sched " + f.Name + " " + kv.Key + " " + kv.Value);
            }
            // Remote dock work targets
            lines.Add("remotedocktargets " + Components.RemoteDockWorkTargets.GlobalCount);
            // Rooms present in the colony
            var rooms = new Dictionary<string, int>();
            foreach (Room room in Game.Instance.roomProber.rooms) rooms[room.roomType.Id] = rooms.TryGetValue(room.roomType.Id, out int n) ? n + 1 : 1;
            foreach (var kv in rooms) lines.Add("roomcount " + kv.Key + " " + kv.Value);
            // Live objects by prefab, and component types used on live objects (sampled)
            var live = new Dictionary<string, int>();
            var compTypes = new Dictionary<string, int>();
            foreach (KPrefabID k in UnityEngine.Object.FindObjectsByType<KPrefabID>(FindObjectsSortMode.None))
            {
                string id = k.PrefabTag.Name;
                live[id] = live.TryGetValue(id, out int n) ? n + 1 : 1;
                foreach (Component c in k.GetComponents<Component>()) { if (c == null) continue; string tn = c.GetType().FullName; compTypes[tn] = compTypes.TryGetValue(tn, out int m) ? m + 1 : 1; }
            }
            foreach (var kv in live) lines.Add("live " + kv.Key + " " + kv.Value);
            foreach (var kv in compTypes) lines.Add("livecomp " + kv.Key + " " + kv.Value);
            // Harmony patch owners
            var owners = new Dictionary<string, int>();
            foreach (MethodBase m in Harmony.GetAllPatchedMethods())
            {
                Patches info = Harmony.GetPatchInfo(m);
                foreach (string ow in info.Owners) owners[ow] = owners.TryGetValue(ow, out int n) ? n + 1 : 1;
            }
            foreach (var kv in owners) lines.Add("harmony " + kv.Key + " " + kv.Value);
            // Assets
            lines.Add("prefabcount " + Assets.Prefabs.Count);
            foreach (KPrefabID k in Assets.Prefabs) lines.Add("asset " + k.PrefabTag.Name);
            lines.Add("codexentries " + CodexCache.entries.Count);
            lines.Sort(StringComparer.Ordinal);
            Directory.CreateDirectory(Dir);
            string path = Path.Combine(Dir, "b10dump_" + label + ".txt");
            File.WriteAllLines(path, lines.ToArray());
            o.Append("  wrote ").Append(lines.Count).Append(" lines to ").Append(path).Append('\n');
            r.Check(lines.Count > 1000, "dump written");
        }

        private static int qsc;
        private static void Count() => qsc++;

        private static IEnumerator RqOpen(StringBuilder o, Report r)
        {
            var h = new Harmony("b10.dump.count");
            h.Patch(AccessTools.Method(typeof(ResearchEntry), nameof(ResearchEntry.QueueStateChanged)), prefix: new HarmonyMethod(typeof(B10Dump).GetMethod(nameof(Count), BindingFlags.Static | BindingFlags.NonPublic)));
            qsc = 0;
            try
            {
                ManagementMenu.Instance.CloseAll();
                yield return null;
                if (Components.ResearchCenters.Count == 0) o.Append("  (no research center: screen may not open)\n");
                ManagementMenu.Instance.ToggleResearch();
                float t = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t < 1.5f) yield return null;
                bool open = ManagementMenu.Instance.researchScreen.IsScreenActive();
                int badges = 0;
                foreach (var kv in ManagementMenu.Instance.researchScreen.entryMap)
                    foreach (Transform c in kv.Value.transform) if (c.name.Contains("GravitasToolkit") && c.gameObject.activeSelf) badges++;
                o.Append("  research screen open=").Append(open).Append(" QueueStateChanged calls on first open: ").Append(qsc).Append(" active mod badges: ").Append(badges).Append(" target=").Append(Research.Instance.GetTargetResearch()?.tech.Id ?? "none").Append('\n');
                r.Check(badges == 0, "no badges");
                ManagementMenu.Instance.CloseAll();
            }
            finally { h.UnpatchAll("b10.dump.count"); }
        }

        private static GameObject Obj(string key)
        {
            string file = Path.Combine(Dir, "b10obj.txt");
            if (!File.Exists(file)) return null;
            foreach (string line in File.ReadAllLines(file))
            {
                int eq = line.IndexOf('=');
                if (eq > 0 && line.Substring(0, eq) == key)
                {
                    KPrefabID k = KPrefabIDTracker.Get().GetInstance(int.Parse(line.Substring(eq + 1)));
                    return k == null ? null : k.gameObject;
                }
            }
            return null;
        }

        private static IEnumerator NoMod(string which, StringBuilder o, Report r)
        {
            yield return null;
            if (which == "main")
            {
                GameObject inc = Obj("INC");
                if (r.Require(inc != null, "Incubator from the saved lab"))
                {
                    LogicPorts lp = inc.GetComponent<LogicPorts>();
                    o.Append("  INC ports out=").Append(lp.outputPortInfo == null ? "-" : string.Join("/", lp.outputPortInfo.Select(x => x.id.ToString()))).Append(" in=").Append(lp.inputPortInfo == null ? "-" : string.Join("/", lp.inputPortInfo.Select(x => x.id + "@" + x.cellOffset))).Append(" occupant=").Append(inc.GetComponent<EggIncubator>().Occupant?.name ?? "none").Append(" operational=").Append(inc.GetComponent<Operational>().IsOperational).Append('\n');
                    r.Check(lp.outputPortInfo == null || lp.outputPortInfo.Length == 0, "Incubator: no output port without the mod");
                    r.Check(lp.inputPortInfo != null && lp.inputPortInfo.Length == 1, "Incubator: enable port only");
                }
                GameObject mg = Obj("MG");
                if (mg != null) o.Append("  MG W=").Append(mg.GetComponent<Generator>().WattageRating).Append(" worker=").Append(mg.GetComponent<ManualGenerator>().worker?.GetProperName() ?? "-").Append('\n');
                int sites = 0;
                foreach (Constructable c in UnityEngine.Object.FindObjectsByType<Constructable>(FindObjectsSortMode.None)) if (c.name.Contains("Backwall")) sites++;
                o.Append("  backwall construction sites without the mod: ").Append(sites).Append('\n');
                r.Check(true, "B10_main loaded without the mod");
            }
            else if (which == "rq")
            {
                o.Append("  target=").Append(Research.Instance.GetTargetResearch()?.tech.Id ?? "none").Append(" queue=").Append(string.Join(",", Research.Instance.queuedTech.Select(q => q.tech.Id))).Append(" savegame comps: ").Append(Comps(SaveGame.Instance.gameObject)).Append('\n');
                r.Check(Research.Instance.GetTargetResearch() != null, "only the first target is researched (a target present)");
            }
        }
    }
}
