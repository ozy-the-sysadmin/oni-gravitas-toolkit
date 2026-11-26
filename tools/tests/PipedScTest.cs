// PipedSuperComputer: pipe ending at the port feeds Water and stops hand delivery; a pipe passing through is not
// drained; wrong liquid -> status, not consumed; no pipe -> hand delivery. arg: building cell.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class PipedScTest
    {
        static ConduitFlow Flow => Game.Instance.liquidConduitFlow;

        static void Connect(List<int> cells, bool openEnds)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                UtilityConnections con = 0;
                if (i > 0) con |= UtilityConnections.Right;          // cells go right-to-left
                if (i < cells.Count - 1) con |= UtilityConnections.Left;
                Game.Instance.liquidConduitSystem.SetConnections(con, cells[i], true);
            }
            Game.Instance.liquidConduitSystem.ForceRebuildNetworks();
        }

        // No research left to select in this colony: mark it selected so the building is operational (the consumer only runs then).
        static void ForceResearch(GameObject sc)
        {
            sc.GetComponent<ConduitConsumer>().OperatingRequirement = Operational.State.Functional;
        }

        static float Water(Storage s) => s.GetMassAvailable(GameTags.Water);

        static string State(GameObject sc, ManualDeliveryKG md, ConduitConsumer cc)
        {
            return "paused=" + md.IsPaused + " consumerOn=" + cc.IsConnected + "/" + cc.isOn + " water=" + Water(sc.GetComponent<Storage>()).ToString("F1") +
                " fetch=" + (md.fetchList != null) + " status=[" + string.Join("; ", Kit.StatusItems(sc).ToArray()) + "]";
        }

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("PipedSC " + arg, output);
            int cell = int.Parse(arg);
            GameObject sc = Grid.Objects[cell, (int)ObjectLayer.Building];
            var md = sc.GetComponent<ManualDeliveryKG>();
            var cc = sc.GetComponent<ConduitConsumer>();
            var st = sc.GetComponent<Storage>();
            int port = sc.GetComponent<Building>().GetUtilityInputCell();
            r.Info("port " + port + " start: " + State(sc, md, cc));
            r.Check(Grid.Objects[port, (int)ObjectLayer.LiquidConduit] == null, "no pipe at start");
            r.Check(!md.IsPaused, "no pipe: hand delivery active");

            // 1. Pipe ending at the port, carrying Water.
            int left1 = Grid.OffsetCell(port, -1, 0), left2 = Grid.OffsetCell(port, -2, 0), right1 = Grid.OffsetCell(port, 1, 0);
            var pipe = new List<int> { port, left1, left2 };
            Kit.Focus(sc, 8f);
            yield return Kit.Frames(3);
            yield return Kit.DragUtility("LiquidConduit", new List<int> { left2, left1, port });
            r.Check(pipe.All(c => Grid.Objects[c, (int)ObjectLayer.LiquidConduit] != null), "pipe built by drag", "conns at port " + Game.Instance.liquidConduitSystem.GetConnections(port, false));
            // Empty most of the stored water so the intake has room.
            st.ConsumeIgnoringDisease(GameTags.Water, Mathf.Max(0f, Water(st) - 5f));
            Kit.Unpause();
            float before = Water(st);
            for (int i = 0; i < 6; i++)
            {
                Flow.AddElement(left2, SimHashes.Water, 10f, 300f, byte.MaxValue, 0);
                ForceResearch(sc);
                yield return Kit.GameSeconds(1f, 10f);
            }
            r.Info("ending pipe: " + State(sc, md, cc));
            r.Check(md.IsPaused, "ending pipe: hand delivery paused");
            r.Check(Water(st) > before + 20f, "ending pipe: water taken from the pipe", before.ToString("F1") + " -> " + Water(st).ToString("F1"));

            // 2. Wrong liquid.
            for (int i = 0; i < 6; i++)
            {
                Flow.AddElement(left2, SimHashes.DirtyWater, 10f, 300f, byte.MaxValue, 0);
                ForceResearch(sc);
                yield return Kit.GameSeconds(1f, 10f);
            }
            r.Info("wrong liquid: " + State(sc, md, cc) + " port contents " + Flow.GetContents(port).element + " " + Flow.GetContents(port).mass);
            r.Check(Kit.StatusItems(sc).Any(s => s.Contains("Wrong Liquid")), "wrong liquid: status shown");
            r.Check(st.GetMassAvailable(SimHashes.DirtyWater.CreateTag()) == 0f, "wrong liquid: not taken into storage");
            r.Check(Flow.GetContents(port).element == SimHashes.DirtyWater, "wrong liquid: stays in the pipe");
            // Clear the pipe.
            foreach (int c in pipe) Flow.RemoveElement(c, 1000f);
            yield return Kit.GameSeconds(2f, 10f);

            // 3. Pipe passing through: extend to the right of the port (inside the building footprint is fine).
            var through = new List<int> { right1, port, left1, left2 };
            foreach (int c in pipe) { var g = Grid.Objects[c, (int)ObjectLayer.LiquidConduit]; if (g != null) Util.KDestroyGameObject(g); }
            yield return Kit.Frames(5);
            yield return Kit.DragUtility("LiquidConduit", new List<int> { left2, left1, port, right1 });
            r.Info("conns at port " + Game.Instance.liquidConduitSystem.GetConnections(port, false));
            yield return Kit.GameSeconds(2f, 10f);
            float before3 = Water(st);
            for (int i = 0; i < 5; i++)
            {
                Flow.AddElement(left2, SimHashes.Water, 10f, 300f, byte.MaxValue, 0);
                ForceResearch(sc);
                yield return Kit.GameSeconds(1f, 10f);
            }
            r.Info("pass-through: " + State(sc, md, cc));
            r.Check(!md.IsPaused, "pass-through: hand delivery active");
            r.Check(Water(st) <= before3 + 0.01f, "pass-through: not drained", before3.ToString("F1") + " -> " + Water(st).ToString("F1"));

            // 4. Remove the pipes: hand delivery again.
            foreach (int c in through)
            {
                var go = Grid.Objects[c, (int)ObjectLayer.LiquidConduit];
                if (go != null) Util.KDestroyGameObject(go);
            }
            yield return Kit.GameSeconds(2f, 10f);
            r.Info("no pipe: " + State(sc, md, cc));
            r.Check(!md.IsPaused, "pipe removed: hand delivery active");
            Kit.Pause();
            cc.OperatingRequirement = Operational.State.Operational;
            r.Summary();
        }
    }
}



