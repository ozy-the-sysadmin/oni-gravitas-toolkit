// Batch 15: the B15 save loaded with `start -WithoutGravitasToolkit`. References no GravitasToolkit type.
// Steps: sched (hours of "B15 Exercise", its Duplicants, unknown group ids) | robot (robots, booster items and where they are)
using System;
using System.Collections;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class B15NoMod
    {
        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("B15NoMod " + arg, o);
            foreach (string step in arg.Split(';').Select(s => s.Trim()).Where(s => s.Length > 0))
            {
                o.Append("> ").Append(step).Append('\n');
                if (step == "sched")
                {
                    var groups = Db.Get().ScheduleGroups;
                    foreach (Schedule s in ScheduleManager.Instance.GetSchedules())
                    {
                        var sb = new StringBuilder();
                        int unknown = 0;
                        foreach (ScheduleBlock b in s.GetBlocks())
                        {
                            string g = b.GroupId;
                            char ch = g == groups.Worktime.Id ? 'W' : g == groups.Recreation.Id ? 'R' : g == groups.Sleep.Id ? 'S' : g == groups.Hygene.Id ? 'H' : '?';
                            if (ch == '?') unknown++;
                            sb.Append(ch);
                        }
                        if (s.name == "B15 Exercise")
                        {
                            o.Append("  ").Append(s.name).Append(": ").Append(sb).Append(" Duplicants ").Append(string.Join(", ", s.GetAssigned().Select(x => x.Get()).Where(x => x != null).Select(x => x.GetProperName()).ToArray())).Append('\n');
                            r.Check(unknown == 0, "B15 Exercise: every hour a known group (Exercise hours load as Work)");
                        }
                        else if (unknown > 0) r.Check(false, "schedule " + s.name + " has unknown group ids");
                    }
                }
                else if (step == "robot")
                {
                    foreach (string id in new[] { "ScoutRover", "MorbRover", "FetchDrone" })
                        foreach (KPrefabID k in Components.Pickupables.Items.Where(x => x != null && x.PrefabID().Name == id).Select(x => x.GetComponent<KPrefabID>()))
                        {
                            string comps = string.Join(",", k.GetComponents<Storage>().Select(st => (st.storageID.IsValid ? st.storageID.Name : "carry") + ":" + st.items.Count).ToArray());
                            o.Append("  ").Append(id).Append(" @").Append(Grid.CellToXY(Grid.PosToCell(k))).Append(" w").Append(k.gameObject.GetMyWorldId()).Append(" storages ").Append(comps).Append(" dead ").Append(k.HasTag(GameTags.Dead)).Append('\n');
                        }
                    foreach (Pickupable pk in Components.Pickupables.Items.Where(x => x != null && x.PrefabID().Name.StartsWith("Booster_")))
                    {
                        o.Append("  booster ").Append(pk.PrefabID().Name).Append(" @").Append(Grid.CellToXY(Grid.PosToCell(pk))).Append(" stored ").Append(pk.storage == null ? "no" : pk.storage.gameObject.PrefabID().Name)
                            .Append(" assigned ").Append(pk.HasTag(GameTags.Assigned)).Append('\n');
                    }
                }
                else r.Check(false, "known step " + step);
                yield return null;
            }
            r.Summary();
        }
    }
}
