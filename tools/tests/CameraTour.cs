// Crash hunt: snaps the camera to many places over every asteroid and zoom level, a few frames each.
// arg: "<jumps>[:<seed>]"
using System.Collections;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class CameraTour
    {
        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("CameraTour " + arg, output);
            string[] a = arg.Split(':');
            int n = int.Parse(a[0]);
            var rnd = new System.Random(a.Length > 1 ? int.Parse(a[1]) : 1);
            var worlds = ClusterManager.Instance.WorldContainers;
            float t0 = Time.realtimeSinceStartup;
            for (int i = 0; i < n; i++)
            {
                WorldContainer w = worlds[rnd.Next(worlds.Count)];
                if (!w.IsDiscovered) continue;
                if (ClusterManager.Instance.activeWorldId != w.id) ClusterManager.Instance.SetActiveWorld(w.id);
                float x = w.minimumBounds.x + (float)rnd.NextDouble() * (w.maximumBounds.x - w.minimumBounds.x);
                float y = w.minimumBounds.y + (float)rnd.NextDouble() * (w.maximumBounds.y - w.minimumBounds.y);
                float zoom = new[] { 6f, 8f, 12f, 20f, 40f }[rnd.Next(5)];
                CameraController.Instance.SnapTo(new Vector3(x, y, CameraController.Instance.transform.position.z), zoom);
                yield return Kit.Frames(15);
            }
            r.Info("done in " + (Time.realtimeSinceStartup - t0).ToString("F0") + " s");
            r.Summary();
        }
    }
}
