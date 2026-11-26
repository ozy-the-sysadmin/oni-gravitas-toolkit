// MuteAlerts. arg:
//   "list"            building types with something to mute (broken / notification / icon status items), counts
//   "state:<PrefabId>" for that type: buildings, how many show a damage bar, world status icons registered, notifications
//                      on screen that come from that type; muted rules
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class MuteTest
    {
        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("Mute " + arg, output);
            string[] a = arg.Split(':');
            if (a[0] == "list")
            {
                var counts = new Dictionary<string, int[]>();
                foreach (BuildingComplete b in Components.BuildingCompletes.Items)
                {
                    if (b == null) continue;
                    var hp = b.GetComponent<BuildingHP>();
                    var g = b.GetComponent<KSelectable>()?.GetStatusItemGroup();
                    int notes = 0, icons = 0;
                    if (g != null) foreach (StatusItemGroup.Entry e in g) { if (e.notification != null) notes++; if (e.item != null && e.item.ShouldShowIcon()) icons++; }
                    bool broken = hp != null && hp.NeedsRepairs;
                    if (!broken && notes == 0 && icons == 0) continue;
                    if (!counts.TryGetValue(b.Def.PrefabID, out int[] c)) counts[b.Def.PrefabID] = c = new int[4];
                    c[0]++; if (broken) c[1]++; c[2] += notes; c[3] += icons;
                }
                foreach (var kv in counts.OrderByDescending(k => k.Value[0]).Take(25))
                    r.Info(kv.Key + " n=" + kv.Value[0] + " broken=" + kv.Value[1] + " notifications=" + kv.Value[2] + " icons=" + kv.Value[3]);
            }
            else if (a[0] == "broken")
            {
                foreach (BuildingComplete b in Components.BuildingCompletes.Items.Where(b => b != null && b.Def.PrefabID == a[1]))
                {
                    var hp = b.GetComponent<BuildingHP>();
                    if (hp != null && hp.NeedsRepairs) { r.Info("broken " + a[1] + " cell=" + Grid.PosToCell(b) + " world=" + b.GetMyWorldId() + " hp=" + hp.HitPoints + "/" + hp.MaxHitPoints); break; }
                }
            }
            else if (a[0] == "state")
            {
                string id = a[1];
                var list = Components.BuildingCompletes.Items.Where(b => b != null && b.Def.PrefabID == id).ToList();
                int bars = 0, notes = 0, icons = 0, renderedIcons = 0;
                foreach (var b in list)
                {
                    var hp = b.GetComponent<BuildingHP>();
                    if (hp != null && hp.smi != null && hp.smi.progressBar != null && hp.smi.progressBar.gameObject.activeSelf) bars++;
                    var g = b.GetComponent<KSelectable>()?.GetStatusItemGroup();
                    if (g != null) foreach (StatusItemGroup.Entry e in g) { if (e.notification != null) notes++; if (e.item != null && e.item.ShouldShowIcon()) icons++; }
                    var ren = Game.Instance.statusItemRenderer;
                    if (ren.handleTable.TryGetValue(b.transform.GetInstanceID(), out int idx) && ren.entries[idx].statusItems.Count > 0) renderedIcons++;
                }
                int screenNotes = 0;
                foreach (Notification n in NotificationManager.Instance.notifications)
                {
                    if (n.Notifier != null && list.Any(b => b.gameObject == n.Notifier.gameObject)) screenNotes++;
                }
                r.Info(id + " buildings=" + list.Count + " damage bars shown=" + bars + " notification entries=" + notes + " icon entries=" + icons
                    + " with rendered status icons=" + renderedIcons + " notifications in manager from this type=" + screenNotes);
                r.Info("muted rules: " + string.Join(",", GravitasToolkit.Core.Options.Instance.MutedBuildings));
            }
            r.Summary();
            yield break;
        }
    }
}

