// AutoEject (Teleporter, Spaced Out). arg:
//   "setup:<senderWorld>:<receiverWorld>"  places a WarpReceiver and a WarpPortal (the Teleporter) near Duplicants,
//                                          at cells where a 3x3 floor building fits; reports the cells
//   "run[:<seconds>]"                      assigns the nearest Duplicant to the portal, runs at speed 3, watches states
using System.Collections;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class TeleporterTest
    {
        static int Place(string prefab, int world, Report r)
        {
            var dupe = Kit.Dupes().FirstOrDefault(d => d.GetMyWorldId() == world);
            int near = dupe != null ? Grid.PosToCell(dupe) : Grid.InvalidCell;
            int cell = Kit.FindPlaceableCell("Generator", near, 30);
            r.Info(prefab + " world " + world + " near " + near + " -> cell " + cell);
            if (!Grid.IsValidCell(cell)) return cell;
            GameObject go = Util.KInstantiate(Assets.GetPrefab(prefab), Grid.CellToPosCBC(cell, Grid.SceneLayer.Building));
            go.SetActive(true);
            return cell;
        }

        static string State(WarpPortal p) => p.warpPortalSMI.GetCurrentState().name;

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("Teleporter " + arg, output);
            string[] a = arg.Split(':');
            if (a[0] == "setup")
            {
                Place("WarpReceiver", int.Parse(a[2]), r);
                Place("WarpPortal", int.Parse(a[1]), r);
                yield return Kit.Frames(5);
                r.Summary();
                yield break;
            }
            float secs = a.Length > 1 ? float.Parse(a[1]) : 200f;
            WarpPortal portal = Object.FindObjectsByType<WarpPortal>(FindObjectsSortMode.None).FirstOrDefault();
            if (!r.Require(portal != null, "portal exists")) { r.Summary(); yield break; }
            int world = portal.GetMyWorldId();
            var dupe = Kit.Dupes().Where(d => d.GetMyWorldId() == world)
                .OrderBy(d => (d.transform.position - portal.transform.position).sqrMagnitude).First();
            portal.assignable.Assign(dupe.assignableProxy.Get());
            r.Info("assigned " + dupe.name + " (world " + world + ") state=" + State(portal));
            SpeedControlScreen.Instance.SetSpeed(2);
            Kit.Unpause();
            float t0 = Time.realtimeSinceStartup, waitingAt = -1f;
            string last = "";
            while (Time.realtimeSinceStartup - t0 < secs)
            {
                string s = State(portal);
                if (s != last) { r.Info((Time.realtimeSinceStartup - t0).ToString("F1") + " s: " + s); last = s; }
                if (s.Contains("waiting") && waitingAt < 0) waitingAt = Time.realtimeSinceStartup;
                if (s.Contains("recharging") || dupe.GetMyWorldId() != world) break;
                yield return null;
            }
            yield return Kit.RealSeconds(2f);
            Kit.Pause();
            r.Info("dupe world now " + dupe.GetMyWorldId() + " portal state " + State(portal));
            r.Check(dupe.GetMyWorldId() != world, "Duplicant teleported without the button");
            r.Summary();
        }
    }
}
