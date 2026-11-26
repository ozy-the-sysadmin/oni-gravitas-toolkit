// AutosaveDragFix. Starts a Dig drag with the virtual mouse, requests an autosave (Game.StartDelayedSave(isAutoSave:
// true), what GameClock.DoAutoSave calls) a few frames after the button went down, before the game counts it as a
// drag, keeps dragging across 6 cells, releases. Reports how many cells got a dig order and when the save file appeared.
// The save goes to save_files\ToolkitTest\auto_save\ToolkitTest_dragtest_<n>.sav (deleted by the caller afterwards).
// arg: "<n>" (file suffix) | "cleanup" (cancels the dig orders the test made)
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class AutosaveDragTest
    {
        static List<int> lastCells = new List<int>();

        static bool Diggable(int c) => Grid.IsValidCell(c) && Grid.Solid[c] && !Grid.Foundation[c] && Grid.IsVisible(c)
            && !global::Diggable.Undiggable(Grid.Element[c]) && Grid.Objects[c, 7] == null
            && Grid.Objects[c, (int)ObjectLayer.Building] == null;

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("AutosaveDrag " + arg, output);
            if (arg == "cleanup")
            {
                int n = 0;
                foreach (int c in lastCells)
                {
                    GameObject d = Grid.Objects[c, 7];
                    if (d != null) { d.Trigger((int)GameHashes.Cancel); n++; }
                }
                r.Info("cancelled " + n);
                r.Summary();
                yield break;
            }
            // A run of 6 diggable cells near the camera centre.
            int centre = Kit.CameraCell();
            Vector2I c0 = Grid.CellToXY(centre);
            int start = Grid.InvalidCell;
            WorldContainer wc = ClusterManager.Instance.GetWorld(Grid.WorldIdx[centre]);
            for (int y = (int)wc.maximumBounds.y - 1; y > (int)wc.minimumBounds.y && start == Grid.InvalidCell; y--)
            for (int x = (int)wc.minimumBounds.x + 1; x < (int)wc.maximumBounds.x - 7; x++)
            {
                int s = Grid.XYToCell(x, y);
                if (!Grid.IsValidCell(s) || Grid.WorldIdx[s] != Grid.WorldIdx[centre]) continue;
                bool ok = true;
                for (int i = 0; i < 6 && ok; i++) ok = Diggable(Grid.OffsetCell(s, i, 0));
                if (ok) { start = s; break; }
            }
            if (!r.Require(start != Grid.InvalidCell, "found 6 diggable cells")) { r.Summary(); yield break; }
            Vector3 mid = Grid.CellToPosCCC(Grid.OffsetCell(start, 3, 0), Grid.SceneLayer.Move);
            CameraController.Instance.SnapTo(new Vector3(mid.x, mid.y, CameraController.Instance.transform.position.z), 8f);
            yield return Kit.Frames(5);
            lastCells.Clear();
            for (int i = 0; i < 6; i++) lastCells.Add(Grid.OffsetCell(start, i, 0));

            string dir = Path.Combine(SaveLoader.GetSavePrefixAndCreateFolder(), "ToolkitTest", "auto_save");
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, "ToolkitTest_dragtest_" + arg + ".sav");
            if (File.Exists(file)) File.Delete(file);

            PlayerController.Instance.ActivateTool(DigTool.Instance);
            yield return Kit.Frames(3);
            var inv = CultureInfo.InvariantCulture;
            string Move(int c) { Vector2 p = ToolkitProbe.Coords.ToTopLeft(ToolkitProbe.Coords.CellToScreen(c)); return "move:" + p.x.ToString("F1", inv) + ":" + p.y.ToString("F1", inv); }
            // The game starts its save coroutine only when the save indicator's "working_pre" animation ends
            // (Game.activatePreCB). The test stands in for that callback so it decides when the coroutine starts:
            // "pre...": the save is requested before the button goes down, and gets going just after the press is seen
            //           (CanDrag true, IsDragging not yet: under 0.3 s and 6 px);
            // "post...": the press is seen first, then the save is requested and gets going at once.
            bool pre = arg.StartsWith("pre");
            Game game = Game.Instance;
            Game.SavingPreCB originalPre = game.activatePreCB;
            Game.CansaveCB pending = null;
            game.activatePreCB = cb => { if (pre) pending = cb; else cb(); };
            try
            {
                yield return ToolkitProbe.VirtualInput.RunSequence(new[] { Move(lastCells[0]), "wait:3" }, new StringBuilder());
                if (pre) game.StartDelayedSave(file, isAutoSave: true, updateSavePointer: false);
                yield return ToolkitProbe.VirtualInput.RunSequence(new[] { "down:Mouse0" }, new StringBuilder());
                bool[] seen = new bool[1];
                yield return Kit.Until(() => PlayerController.Instance.CanDrag(), 5f, seen);
                r.Info("press seen=" + seen[0] + "; IsDragging=" + PlayerController.Instance.IsDragging() + " CanDrag=" + PlayerController.Instance.CanDrag());
                if (pre) { if (pending != null) pending(); else r.Info("save was not waiting on the indicator callback"); }
                else if (arg != "nosave") game.StartDelayedSave(file, isAutoSave: true, updateSavePointer: false);
            }
            finally
            {
                game.activatePreCB = originalPre;
            }
            float requested = Time.realtimeSinceStartup;
            var steps = new List<string>();
            for (int i = 1; i < 6; i++) { steps.Add(Move(lastCells[i])); steps.Add("waitms:150"); }
            yield return ToolkitProbe.VirtualInput.RunSequence(steps.ToArray(), new StringBuilder());
            bool savedBeforeRelease = File.Exists(file);
            yield return ToolkitProbe.VirtualInput.RunSequence(new[] { "up:Mouse0", "wait:3", "release" }, new StringBuilder());
            float released = Time.realtimeSinceStartup;
            yield return Kit.Frames(5);
            int marked = 0;
            foreach (int c in lastCells) if (Grid.Objects[c, 7] != null) marked++;
            bool[] res = new bool[1];
            yield return Kit.Until(() => File.Exists(file), 60f, res);
            r.Info("save file appeared " + (res[0] ? (Time.realtimeSinceStartup - released).ToString("F1") + " s after release" : "never (60 s)") + "; existed before release: " + savedBeforeRelease
                + "; drag lasted " + (released - requested).ToString("F1") + " s");
            r.Check(marked == 6, "all 6 dragged cells marked for digging", marked + "/6");
            r.Check(res[0] && !savedBeforeRelease, "autosave ran, after the release");
            yield return Kit.Frames(10);
            SelectTool.Instance.Activate();
            r.Summary();
        }
    }
}


