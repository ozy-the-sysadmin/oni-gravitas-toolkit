// Small diagnostics for batch 3. arg:
//   "status:<cell>[:<layer>]"  status items, descriptors and a few components of the object at the cell (layer: Building default)
//   "run:<seconds>"            unpause at speed 3 for that many real seconds, then pause
using System;
using System.Collections;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class Diag3
    {
        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("Diag3 " + arg, output);
            string[] a = arg.Split(':');
            if (a[0] == "status")
            {
                int cell = int.Parse(a[1]);
                ObjectLayer layer = a.Length > 2 ? (ObjectLayer)Enum.Parse(typeof(ObjectLayer), a[2]) : ObjectLayer.Building;
                GameObject go = Grid.Objects[cell, (int)layer];
                if (!r.Require(go != null, "object at cell")) { r.Summary(); yield break; }
                r.Info(Kit.Describe(go));
                foreach (string s in Kit.StatusItems(go)) r.Info("status " + s);
                foreach (string s in Kit.Descriptors(go)) r.Info("desc " + s);
            }
            else if (a[0] == "cell")
            {
                int c = int.Parse(a[1]);
                r.Info("cell " + c + " element=" + Grid.Element[c].id + " solid=" + Grid.Solid[c] + " foundation=" + Grid.Foundation[c] + " visible=" + Grid.IsVisible(c)
                    + " undiggable=" + Diggable.Undiggable(Grid.Element[c]) + " world=" + Grid.WorldIdx[c]);
                for (int l = 0; l < (int)ObjectLayer.NumLayers; l++) if (Grid.Objects[c, l] != null) r.Info("layer " + (ObjectLayer)l + ": " + Grid.Objects[c, l].name);
            }
            else if (a[0] == "build")
            {
                // Holds the build tool for a def with the virtual mouse at the camera centre (release with input/release
                // and "selecttool").
                BuildingDef def = Assets.GetBuildingDef(a[1]);
                BuildTool.Instance.Activate(def, def.DefaultElements().ToArray());
                ToolkitProbe.VirtualInput.MoveTo(ToolkitProbe.Coords.CellToScreen(Kit.CameraCell()));
                yield return Kit.Frames(10);
                r.Info("build tool active for " + a[1] + "; visualizer has RangeVisualizer=" + (BuildTool.Instance.visualizer != null && BuildTool.Instance.visualizer.GetComponent<RangeVisualizer>() != null));
            }
            else if (a[0] == "selecttool")
            {
                SelectTool.Instance.Activate();
            }
            else if (a[0] == "run")
            {
                SpeedControlScreen.Instance.SetSpeed(2);
                Kit.Unpause();
                yield return Kit.RealSeconds(float.Parse(a[1]));
                Kit.Pause();
            }
            r.Summary();
        }
    }
}

