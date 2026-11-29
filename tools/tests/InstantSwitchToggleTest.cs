// Worked example: GravitasToolkit InstantSwitchToggle. Shift + left click on a Switch flips it without selecting it;
// a plain click still selects it; while paused the shift-click queues a toggle that applies on unpause.
// Run:  <toolbox>\harness\oniprobe.ps1 test tools\tests\InstantSwitchToggleTest.cs
using System.Collections;
using System.Text;
using UnityEngine;

namespace OniTests
{
    public static class InstantSwitchToggleTest
    {
        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("InstantSwitchToggle", output);
            GravitasToolkit.Core.Feature feature = Kit.Feature("InstantSwitchToggle");
            if (!r.Require(feature != null && feature.Active, "feature is active",
                feature == null ? "not registered" : "wanted=" + feature.Wanted + " broken=" + feature.Broken + " conflict=" + feature.ConflictWith))
            {
                r.Summary();
                yield break;
            }

            // A Switch in the active world, or one built for the test next to the camera.
            GameObject go = Kit.Find("LogicSwitch", Kit.ActiveWorld).Find(_ => true);
            if (go == null || arg == "spawn")
            {
                int cell = Kit.FindPlaceableCell("LogicSwitch", Kit.CameraCell());
                go = Kit.SpawnBuilding("LogicSwitch", cell, out string fail);
                if (!r.Require(go != null, "spawned a LogicSwitch", "cell=" + cell + " " + fail))
                {
                    r.Summary();
                    yield break;
                }
                yield return Kit.Frames(5);
                r.Info("spawned " + Kit.Describe(go));
            }
            else
            {
                r.Info("using " + Kit.Describe(go));
            }
            LogicSwitch sw = go.GetComponent<LogicSwitch>();
            Vector3 at = go.transform.position + new Vector3(0f, 0.5f, 0f);   // centre of the 1x1 building's cell

            Kit.Deselect();
            Kit.Focus(go, 8f);
            Kit.Unpause();
            yield return Kit.Frames(5);

            // 1. Shift+click while running flips the switch at once and does not select it.
            bool before = sw.IsSwitchedOn;
            yield return Kit.ClickWorld(at, "Mouse0", "LeftShift");
            yield return Kit.Frames(3);
            r.Equal(!before, sw.IsSwitchedOn, "shift+click toggled the switch");
            r.Check(Kit.Selected != go, "shift+click did not select it", "selected=" + (Kit.Selected == null ? "none" : Kit.Selected.name));

            // 2. Again: back to the original state.
            yield return Kit.ClickWorld(at, "Mouse0", "LeftShift");
            yield return Kit.Frames(3);
            r.Equal(before, sw.IsSwitchedOn, "second shift+click toggled it back");

            // 3. A plain click selects it and does not toggle.
            yield return Kit.ClickWorld(at);
            yield return Kit.Frames(5);
            r.Check(Kit.Selected == go, "plain click selected it", "selected=" + (Kit.Selected == null ? "none" : Kit.Selected.name));
            r.Equal(before, sw.IsSwitchedOn, "plain click did not toggle");
            r.Info("side screens: " + string.Join(", ", Kit.SideScreens().ConvertAll(s => s.GetType().Name).ToArray()));
            Kit.Deselect();

            // 4. Paused: the shift+click queues a toggle (status item shown), applied after unpause.
            Kit.Pause();
            yield return Kit.Frames(2);
            yield return Kit.ClickWorld(at, "Mouse0", "LeftShift");
            yield return Kit.Frames(3);
            r.Check(sw.ToggleRequested, "paused shift+click queued a toggle");
            r.Equal(before, sw.IsSwitchedOn, "paused: state unchanged until unpause");
            r.Check(Kit.StatusItems(go).Exists(s => s.StartsWith("PlayerControlledToggleSideScreen")), "pending status item shown",
                string.Join(" | ", Kit.StatusItems(go).ToArray()));
            Kit.Unpause();
            bool[] done = new bool[1];
            yield return Kit.Until(() => sw.IsSwitchedOn != before, 10f, done);
            r.Check(done[0], "queued toggle applied after unpause");
            r.Check(!sw.ToggleRequested, "request cleared after it applied");

            // Leave it as found.
            if (sw.IsSwitchedOn != before)
            {
                yield return Kit.ClickWorld(at, "Mouse0", "LeftShift");
                yield return Kit.Frames(3);
            }
            r.Equal(before, sw.IsSwitchedOn, "restored the original state");
            r.Summary();
        }
    }
}
