// Batch 11a: references no GravitasToolkit type, so it runs with or without the mod.
//   dump:<tag>   component lists and capacities of the nine storage prefabs -> the probe state folder (Kit.StateDir)\b11dump_<tag>.txt
//   check        a colony saved with Exercise hours, a built Vacillator and 3x storage, loaded WITHOUT the mod:
//                schedules, Duplicant assignments, the B11 lab's storages (b11obj.txt instance ids), Vacillators.
//   run:<s>      run the game that long (speed 3), paused after.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OniTests
{
    public static class B11NoMod
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static string Dir => Kit.StateDir;
        private static readonly string[] Prefabs = { "StorageLocker", "StorageLockerSmart", "ObjectDispenser", "StorageTile", "RationBox", "Refrigerator", "MiniFridge", "LiquidReservoir", "GasReservoir" };
        private static string K(float v) => v.ToString("0.###", Inv);

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("B11NoMod " + arg, o);
            foreach (string raw in arg.Split(';'))
            {
                string[] p = raw.Trim().Split(':');
                if (p[0].Length == 0) continue;
                o.Append("> ").Append(raw.Trim()).Append('\n');
                switch (p[0])
                {
                    case "dump": Dump(p.Length > 1 ? p[1] : "x", o, r); break;
                    case "check": Check(o, r); break;
                    case "run":
                    {
                        SpeedControlScreen.Instance.SetSpeed(2);
                        Kit.Unpause();
                        float t0 = GameClock.Instance.GetTime(), dl = Time.realtimeSinceStartup + 120f;
                        float s = float.Parse(p[1], Inv);
                        while (GameClock.Instance.GetTime() - t0 < s && Time.realtimeSinceStartup < dl) yield return null;
                        Kit.Pause();
                        break;
                    }
                    default: r.Check(false, "known step " + raw); break;
                }
            }
            r.Summary();
        }

        private static void Dump(string tag, StringBuilder o, Report r)
        {
            var lines = new List<string>();
            foreach (string id in Prefabs)
            {
                GameObject pf = Assets.TryGetPrefab(new Tag(id));
                if (pf == null) { lines.Add(id + ": absent"); continue; }
                var comps = pf.GetComponents<Component>().Where(c => c != null).Select(c => c.GetType().FullName).OrderBy(x => x, StringComparer.Ordinal);
                lines.Add(id + " components: " + string.Join(",", comps.ToArray()));
                Storage st = pf.GetComponent<Storage>();
                lines.Add(id + " capacityKg=" + (st == null ? "-" : K(st.capacityKg)) + " storageFullMargin=" + (st == null ? "-" : K(st.storageFullMargin)));
                ConduitConsumer cc = pf.GetComponent<ConduitConsumer>();
                if (cc != null) lines.Add(id + " ConduitConsumer.capacityKG=" + K(cc.capacityKG));
                StorageTile.Def def = pf.GetDef<StorageTile.Def>();
                if (def != null) lines.Add(id + " StorageTile.Def.MaxCapacity=" + K(def.MaxCapacity));
                BuildingDef bd = Assets.GetBuildingDef(id);
                if (bd != null && bd.BuildingComplete != null)
                {
                    var descs = new List<Descriptor>();
                    foreach (IGameObjectEffectDescriptor d in bd.BuildingComplete.GetComponents<IGameObjectEffectDescriptor>()) { try { descs.AddRange(d.GetDescriptors(bd.BuildingComplete) ?? new List<Descriptor>()); } catch { } }
                    lines.Add(id + " capacity descriptors: " + string.Join(" / ", descs.Where(d => (d.text ?? "").ToLowerInvariant().Contains("capacity")).Select(d => d.text).ToArray()));
                }
            }
            File.WriteAllLines(Path.Combine(Dir, "b11dump_" + tag + ".txt"), lines.ToArray());
            o.Append("  wrote ").Append(lines.Count).Append(" lines to b11dump_").Append(tag).Append(".txt\n");
            r.Check(lines.Count > 9, "dump written");
        }

        private static GameObject Obj(string key)
        {
            string f = Path.Combine(Dir, "b11obj.txt");
            if (!File.Exists(f)) return null;
            foreach (string line in File.ReadAllLines(f))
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

        private static string Status(GameObject go)
        {
            var list = new List<string>();
            StatusItemGroup g = go?.GetComponent<KSelectable>()?.GetStatusItemGroup();
            if (g != null) foreach (StatusItemGroup.Entry e in g) list.Add(e.item.Id + ": " + OniProbe.Ui.StripTags(e.GetName()));
            return string.Join(" | ", list.ToArray());
        }

        private static void Check(StringBuilder o, Report r)
        {
            var groups = Db.Get().ScheduleGroups;
            int unknown = 0;
            foreach (Schedule s in ScheduleManager.Instance.GetSchedules())
            {
                var sb = new StringBuilder();
                foreach (ScheduleBlock b in s.GetBlocks())
                {
                    if (groups.TryGet(b.GroupId) == null) { unknown++; sb.Append('?'); continue; }
                    sb.Append(b.GroupId == groups.Worktime.Id ? 'W' : b.GroupId == groups.Sleep.Id ? 'S' : b.GroupId == groups.Recreation.Id ? 'R' : b.GroupId == groups.Hygene.Id ? 'H' : '*');
                }
                if (s.name.Contains("B11")) o.Append("  ").Append(s.name).Append(": ").Append(sb).Append(" assigned ").Append(s.GetAssigned().Count).Append('\n');
            }
            r.Check(unknown == 0, "no schedule block with an unknown group id", unknown.ToString());
            int unassigned = Kit.Dupes().Count(m => ScheduleManager.Instance.GetSchedule(m.GetComponent<Schedulable>()) == null);
            r.Check(unassigned == 0, "every Duplicant is assigned to a schedule", unassigned + " without");
            r.Check(Assets.TryGetPrefab(new Tag("GravitasToolkit_GeneShuffler")) == null, "no GravitasToolkit_GeneShuffler prefab without the mod");
            int vac = UnityEngine.Object.FindObjectsOfType<KPrefabID>().Count(k => k != null && k.PrefabTag.Name.StartsWith("GravitasToolkit_GeneShuffler"));
            r.Check(vac == 0, "built Vacillators gone", vac.ToString());
            foreach (string k in new[] { "SB", "SB2", "SB3", "SM", "OD", "FR", "RB", "GR", "ST" })
            {
                GameObject go = Obj(k);
                if (go == null) { o.Append("  ").Append(k).Append(" missing\n"); continue; }
                Storage st = go.GetComponent<Storage>();
                IUserControlledCapacity uc = go.GetComponent<IUserControlledCapacity>() ?? (IUserControlledCapacity)go.GetSMI<StorageTile.Instance>();
                ConduitConsumer cc = go.GetComponent<ConduitConsumer>();
                o.Append("  ").Append(k).Append(" cap=").Append(K(st.capacityKg)).Append(" stored=").Append(K(st.MassStored())).Append(uc == null ? "" : " user=" + K(uc.UserMaxCapacity)).Append(cc == null ? "" : " conduitCap=" + K(cc.capacityKG)).Append(" | ").Append(Status(go)).Append('\n');
            }
            GameObject bin = Obj("SB");
            if (bin != null)
            {
                FilteredStorage fs = bin.GetComponent<StorageLocker>().filteredStorage;
                bin.GetComponent<TreeFilterable>().UpdateFilters(new HashSet<Tag> { SimHashes.SandStone.CreateTag() });
                float req = fs.fetchList == null ? 0f : fs.fetchList.GetRemaining().Values.Sum();
                bin.GetComponent<TreeFilterable>().UpdateFilters(new HashSet<Tag>());
                r.Check(bin.GetComponent<Storage>().MassStored() > 49999f, "the 50 t bin keeps its 50 t", K(bin.GetComponent<Storage>().MassStored()));
                r.Check(req <= 0.001f, "no new deliveries requested", K(req));
                r.Check(fs.IsFull(), "meter full");
                r.Check(Status(bin).Replace(",", "").Contains("50000") && Status(bin).Replace(",", "").Contains("20000"), "status 50,000/20,000 kg", Status(bin));
            }
            else r.Check(false, "B11 lab bin found");
            GameObject sm = Obj("SM");
            if (sm != null) r.Check(sm.GetComponent<LogicPorts>().GetOutputValue(FilteredStorage.FULL_PORT_ID) == 1, "Smart Bin over capacity: signal on", Status(sm));
        }
    }
}
