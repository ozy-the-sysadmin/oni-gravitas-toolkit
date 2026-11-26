// LogicLabels: spawns one of each kind of logic building that gets a label near a cell, sets distinctive settings,
// and lists the label texts drawn while the automation overlay is open.
// arg: "spawn:<cell>" | "labels"
using System.Collections;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class LogicLabelsTest
    {
        static readonly string[] Defs =
        {
            "LogicGateBUFFER", "LogicGateFILTER", "LogicTimerSensor", "LogicTimeOfDaySensor", "LogicCounter",
            "LogicElementSensorGas", "LogicPressureSensorGas", "LogicCritterCountSensor", "BatterySmart", "LogicRibbonReader",
        };

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("LogicLabels " + arg, output);
            string[] a = arg.Split(':');
            if (a[0] == "spawn")
            {
                int near = int.Parse(a[1]);
                int k = 0;
                // "spawn:<cell>:<i>" spawns only Defs[i] (at its usual place).
                int only = a.Length > 2 ? int.Parse(a[2]) : -1;
                foreach (string id in Defs)
                {
                    if (only >= 0 && k != only) { k++; continue; }
                    // Spread out: each kind tried 3 cells right of the previous one, two rows.
                    int cell = Grid.OffsetCell(near, 3 * (k % 5), 3 * (k / 5));
                    k++;
                    GameObject go = Grid.IsValidCell(cell) ? Kit.SpawnBuilding(id, cell, out string fail) : null;
                    r.Info(id + " -> " + (go != null ? "cell " + cell : "not placed"));
                    if (go == null) continue;
                    yield return Kit.Frames(1);
                    var buf = go.GetComponent<LogicGateBuffer>(); if (buf != null) buf.DelayAmount = 2.5f;
                    var fil = go.GetComponent<LogicGateFilter>(); if (fil != null) fil.DelayAmount = 7f;
                    var tim = go.GetComponent<LogicTimerSensor>(); if (tim != null) { tim.onDuration = 30f; tim.offDuration = 90f; }
                    var cnt = go.GetComponent<LogicCounter>(); if (cnt != null) cnt.maxCount = 7;
                    var rib = go.GetComponent<LogicRibbonReader>(); if (rib != null) rib.selectedBit = 2;
                    var flt = go.GetComponent<Filterable>(); if (flt != null) flt.SelectedTag = SimHashes.ChlorineGas.CreateTag();
                }
            }
            else
            {
                var ll = GravitasToolkit.Features.LogicLabels.instance;
                for (int i = 0; i < ll.pool.Count && i < ll.used; i++)
                {
                    var t = ll.pool[i];
                    Vector3 p = t.rectTransform.position;
                    r.Info("label '" + t.text + "' at cell " + Grid.PosToCell(new Vector3(p.x, p.y - 0.85f, 0f)));
                }
                r.Info("used=" + ll.used + " pool=" + ll.pool.Count);
            }
            r.Summary();
        }
    }
}

