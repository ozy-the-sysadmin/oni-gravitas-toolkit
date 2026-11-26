using System.Collections;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class B11Diag3
    {
        // Watches the D1 Remote Worker for a few game seconds: cell, nav type, path, active transition, links from its cell.
        public static IEnumerator Run(string arg, StringBuilder o)
        {
            RemoteWorkerSM rob = Object.FindObjectsOfType<RemoteWorkerSM>().Where(x => x.GetMyWorldId() == 2).OrderBy(x => x.transform.position.x).FirstOrDefault();
            if (rob == null) { o.Append("no robot\nRESULT FAIL 1/1\n"); yield break; }
            Navigator nav = rob.GetComponent<Navigator>();
            NavGrid grid = nav.NavGrid;
            SpeedControlScreen.Instance.SetSpeed(0);
            Kit.Unpause();
            string last = "";
            for (int i = 0; i < 400; i++)
            {
                int cell = Grid.PosToCell(nav);
                var tr = nav.transitionDriver;
                string s = "cell " + cell + " xy " + Grid.CellToXY(cell) + " nav " + nav.CurrentNavType + " moving " + nav.IsMoving() + " pathLen " + (nav.path.nodes?.Count ?? -1)
                    + " target " + (nav.target == null ? "-" : nav.target.name) + " targetCell " + (nav.target == null ? -1 : Grid.PosToCell(nav.target))
                    + " trans " + (tr.GetTransition == null ? "-" : tr.GetTransition.start + "->" + tr.GetTransition.end + " " + tr.GetTransition.x + "," + tr.GetTransition.y + " " + tr.GetTransition.anim + " loop=" + tr.GetTransition.isLooping)
                    + " floorValid " + grid.NavTable.IsValid(cell, NavType.Floor) + " ladderValid " + grid.NavTable.IsValid(cell, NavType.Ladder);
                if (s != last) { o.Append("t=").Append(GameClock.Instance.GetTime().ToString("0.0")).Append(' ').Append(s).Append('\n'); last = s; }
                if (o.Length > 6000) break;
                yield return null;
            }
            Kit.Pause();
            int c = Grid.PosToCell(nav);
            o.Append("links from cell:");
            for (int i = c * grid.maxLinksPerCell; i < (c + 1) * grid.maxLinksPerCell; i++)
            {
                NavGrid.Link l = grid.Links[i];
                if (l.link == Grid.InvalidCell) break;
                o.Append(' ').Append(l.startNavType).Append("->").Append(l.endNavType).Append('@').Append(Grid.CellToXY(l.link));
            }
            o.Append("\nRESULT PASS 1/1\n");
        }
    }
}
