// NoManualDelivery behaviour. args:
//  "set:<cell>:<0|1>"   tick (1) / untick (0) Allow Duplicant Deliveries through the side screen's toggle
//  "ui:<cell>"          select, report side-screen title, checkbox label, tooltip, status items
using System.Collections;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class NmdTest
    {
        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("Nmd " + arg, output);
            string[] a = arg.Split(':');
            if (a[0] == "sweeper")
            {
                // sweeper:<generatorCell>:<seconds> Auto-Sweeper next to an automation-only Coal Generator, coal on the floor
                GameObject gen = Grid.Objects[int.Parse(a[1]), (int)ObjectLayer.Building];
                gen.GetComponent<Storage>().ConsumeAllIgnoringDisease();
                gen.GetComponent<Automatable>().SetAutomationOnly(true);
                int c = Kit.FindPlaceableCell("SolidTransferArm", Grid.OffsetCell(int.Parse(a[1]), 3, 0), 4);
                var arm = Kit.SpawnBuilding("SolidTransferArm", c, out string fail);
                if (!r.Require(arm != null, "sweeper at " + c, fail)) { r.Summary(); yield break; }
                yield return Kit.Frames(3);
                Kit.Focus(arm, 8f);
                yield return Kit.Frames(3);
                int start = arm.GetComponent<Building>().GetPowerInputCell();
                var path = new System.Collections.Generic.List<int> { start };
                int cc = start;
                for (int i = 0; i < 14; i++) { cc = Grid.CellBelow(cc); path.Add(cc); if (Grid.Objects[cc, (int)ObjectLayer.Wire] != null) break; }
                yield return Kit.DragUtility("Wire", path);
                var coal = GameUtil.KInstantiate(Assets.GetPrefab(SimHashes.Carbon.CreateTag()), Grid.CellToPosCBC(Grid.OffsetCell(c, 1, 0), Grid.SceneLayer.Ore), Grid.SceneLayer.Ore);
                coal.GetComponent<PrimaryElement>().Mass = 100f;
                coal.SetActive(true);
                Kit.Unpause();
                SpeedControlScreen.Instance.SetSpeed(2);
                bool[] ok = { false };
                var st = gen.GetComponent<Storage>();
                yield return Kit.Until(() => st.MassStored() > 0f, float.Parse(a[2]), ok);
                Kit.Pause();
                r.Info("arm op=" + arm.GetComponent<Operational>().IsOperational + " status=[" + string.Join("; ", Kit.StatusItems(arm).ToArray()) + "]");
                r.Check(ok[0], "the Auto-Sweeper delivered coal to the automation-only generator", "stored " + st.MassStored());
                r.Summary();
                yield break;
            }
            if (a[0] == "plant")
            {
                // plant:<nearCell>:<seedTag>:<seconds> builds a Planter Box, sets automation-only, orders the seed
                int c = Kit.FindPlaceableCell("PlanterBox", int.Parse(a[1]), 25);
                var box = Kit.SpawnBuilding("PlanterBox", c, out string fail);
                if (!r.Require(box != null, "planter box at " + c, fail)) { r.Summary(); yield break; }
                yield return Kit.Frames(5);
                box.GetComponent<Automatable>().SetAutomationOnly(true);
                box.GetComponent<Prioritizable>().SetMasterPriority(new PrioritySetting(PriorityScreen.PriorityClass.basic, 9));
                var plot = box.GetComponent<PlantablePlot>();
                plot.CreateOrder(new Tag(a[2]), Tag.Invalid);
                yield return Kit.Frames(3);
                var fc = plot.fetchChore;
                r.Check(fc != null, "seed order placed");
                if (fc != null)
                {
                    r.Check(fc.automatable == null && !fc.GetPreconditions().Any(p => p.condition.id == ChorePreconditions.instance.IsAllowedByAutomation.id), "seed delivery not automation-only");
                }
                r.Info("status=[" + string.Join("; ", Kit.StatusItems(box).ToArray()) + "]");
                Kit.Unpause();
                SpeedControlScreen.Instance.SetSpeed(2);
                bool[] ok = { false };
                yield return Kit.Until(() => plot.Occupant != null, float.Parse(a[3]), ok);
                Kit.Pause();
                r.Check(ok[0], "a Duplicant planted the seed while deliveries are automation-only", plot.Occupant != null ? plot.Occupant.name : "empty");
                r.Summary();
                yield break;
            }
            GameObject go = Grid.Objects[int.Parse(a[1]), (int)ObjectLayer.Building];
            Kit.Deselect();
            yield return Kit.Frames(2);
            Kit.Focus(go, 8f);
            Kit.Select(go);
            yield return Kit.Frames(5);
            var ss = Kit.SideScreen<AutomatableSideScreen>();
            if (!r.Require(ss != null, "Automatable side screen shown")) { r.Summary(); yield break; }
            if (a[0] == "set")
            {
                ss.allowManualToggle.isOn = a[2] == "1";   // fires onValueChanged like a click
                yield return Kit.Frames(3);
            }
            var row = ss.allowManualToggle.transform.parent;
            r.Info("automationOnly=" + go.GetComponent<Automatable>().GetAutomationOnly());
            r.Info("title=" + ss.GetTitle() + " | label=" + row.GetComponentInChildren<LocText>(true).text + " | tooltip=" + row.GetComponent<ToolTip>().GetMultiString(0));
            r.Info("status=[" + string.Join("; ", Kit.StatusItems(go).ToArray()) + "]");
            r.Summary();
        }
    }
}
