// PipedSodaFountain: gas port at (0,1); a gas pipe ending at the port feeds Carbon Dioxide (up to the 4 kg the hand
// delivery keeps) and stands hand delivery down; a wrong gas is not taken, blocks the pipe and shows a status; a pipe
// passing through is not drained; no pipe -> hand delivery. arg: fountain origin cell, or empty for the first one found.
// The fountain must be powered (the intake, like the water input, only runs while operational).
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class PipedSodaTest
    {
        static ConduitFlow Flow => Game.Instance.gasConduitFlow;

        static readonly Tag Co2 = SimHashes.CarbonDioxide.CreateTag();

        static float Gas(Storage s) => s.GetMassAvailable(Co2);

        static string State(GameObject f, ManualDeliveryKG md)
        {
            return "paused=" + md.IsPaused + " op=" + f.GetComponent<Operational>().IsOperational + " co2=" + Gas(f.GetComponent<Storage>()).ToString("F2") +
                " fetch=" + (md.fetchList != null) + " status=[" + string.Join("; ", Kit.StatusItems(f).ToArray()) + "]";
        }

        static void RemovePipes(IEnumerable<int> cells)
        {
            foreach (int c in cells)
            {
                var g = Grid.Objects[c, (int)ObjectLayer.GasConduit];
                if (g != null) Util.KDestroyGameObject(g);
            }
        }

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("PipedSoda " + arg, output);
            r.Check(Kit.Feature("PipedSodaFountain").Active, "feature active");

            // 0. Prefabs.
            BuildingDef def = Assets.GetBuildingDef(SodaFountainConfig.ID);
            var intakePrefab = def.BuildingComplete.GetComponent<GravitasToolkit.Features.PipedSodaFountain.GasIntake>();
            r.Check(intakePrefab != null && intakePrefab.GetSecondaryConduitOffset(ConduitType.Gas) == new CellOffset(0, 1), "complete prefab: gas port at (0,1)");
            r.Check(def.BuildingPreview.GetComponent<ConduitSecondaryInput>() != null, "preview: port shown while placing");
            r.Check(def.BuildingUnderConstruction.GetComponent<ConduitSecondaryInput>() != null, "construction site: port shown");
            r.Check(def.BuildingComplete.GetComponents<ConduitConsumer>().Length == 1, "still one ConduitConsumer (water)");

            GameObject f = string.IsNullOrEmpty(arg) ? Kit.FindOne(SodaFountainConfig.ID) : Grid.Objects[int.Parse(arg), (int)ObjectLayer.Building];
            if (f == null || f.GetComponent<SodaFountain>() == null)
            {
                r.Check(false, "a Soda Fountain to test on");
                r.Summary();
                yield break;
            }
            var md = f.GetComponent<ManualDeliveryKG>();
            var st = f.GetComponent<Storage>();
            int origin = Grid.PosToCell(f);
            int port = Grid.OffsetCell(origin, 0, 1);
            r.Info("fountain " + origin + " port " + port + " start: " + State(f, md));
            r.Check(Grid.Objects[port, (int)ObjectLayer.GasConduit] == null, "no gas pipe at start");
            r.Check(!md.IsPaused, "no pipe: hand delivery active");
            bool op = f.GetComponent<Operational>().IsOperational;
            if (!op) r.Info("fountain not operational: intake checks are skipped (power it)");

            // 1. Pipe ending at the port (from the left), carrying Carbon Dioxide.
            int left1 = Grid.OffsetCell(port, -1, 0), left2 = Grid.OffsetCell(port, -2, 0), right1 = Grid.OffsetCell(port, 1, 0);
            var pipe = new List<int> { port, left1, left2 };
            Kit.Focus(f, 8f);
            yield return Kit.Frames(3);
            yield return Kit.DragUtility("GasConduit", new List<int> { left2, left1, port });
            r.Check(pipe.All(c => Grid.Objects[c, (int)ObjectLayer.GasConduit] != null), "pipe built by drag", "conns at port " + Game.Instance.gasConduitSystem.GetConnections(port, false));
            st.ConsumeIgnoringDisease(Co2, Gas(st));
            Kit.Unpause();
            for (int i = 0; i < 8; i++)
            {
                Flow.AddElement(left2, SimHashes.CarbonDioxide, 1f, 300f, byte.MaxValue, 0);
                yield return Kit.GameSeconds(1f, 10f);
            }
            r.Info("ending pipe: " + State(f, md));
            r.Check(md.IsPaused, "ending pipe: hand delivery paused");
            r.Check(md.fetchList == null, "ending pipe: no CO2 errand");
            if (op)
            {
                r.Check(Gas(st) > 3.9f && Gas(st) <= 4.01f, "ending pipe: topped up to 4 kg from the pipe", Gas(st).ToString("F2"));
            }

            // 2. Wrong gas. The CO2 still in the pipe is removed first, or it reaches the port ahead of the oxygen.
            foreach (int c in pipe) Flow.RemoveElement(c, 1000f);
            st.ConsumeIgnoringDisease(Co2, Gas(st));
            for (int i = 0; i < 4; i++)
            {
                Flow.AddElement(left2, SimHashes.Oxygen, 1f, 300f, byte.MaxValue, 0);
                yield return Kit.GameSeconds(1f, 10f);
            }
            yield return Kit.GameSeconds(1.5f, 10f);   // the status follows on the next 1 s sim tick
            r.Info("wrong gas: " + State(f, md) + " port " + Flow.GetContents(port).element + " " + Flow.GetContents(port).mass);
            r.Check(Kit.StatusItems(f).Any(s => s.Contains("Wrong Gas")), "wrong gas: status shown");
            r.Check(st.GetMassAvailable(SimHashes.Oxygen.CreateTag()) == 0f, "wrong gas: not taken into storage");
            r.Check(Flow.GetContents(port).element == SimHashes.Oxygen, "wrong gas: stays in the pipe");
            foreach (int c in pipe) Flow.RemoveElement(c, 1000f);
            st.ConsumeIgnoringDisease(Co2, Gas(st));
            yield return Kit.GameSeconds(2f, 10f);

            // 3. Empty pipe with an empty fountain: "Empty Pipe" status, still no hand delivery.
            r.Info("empty: " + State(f, md));
            r.Check(Kit.StatusItems(f).Any(s => s.Contains("Empty Pipe")), "empty pipe: status shown");
            r.Check(md.IsPaused, "empty pipe: hand delivery stays paused");

            // 4. Pipe passing through the port (on to the water-port cell): not drained, hand delivery active.
            RemovePipes(pipe);
            yield return Kit.Frames(5);
            yield return Kit.DragUtility("GasConduit", new List<int> { left2, left1, port, right1 });
            yield return Kit.GameSeconds(2f, 10f);
            float before = Gas(st);
            for (int i = 0; i < 4; i++)
            {
                Flow.AddElement(left2, SimHashes.CarbonDioxide, 1f, 300f, byte.MaxValue, 0);
                yield return Kit.GameSeconds(1f, 10f);
            }
            r.Info("pass-through: " + State(f, md));
            r.Check(!md.IsPaused, "pass-through: hand delivery active");
            r.Check(Gas(st) <= before + 0.01f, "pass-through: not drained", before.ToString("F2") + " -> " + Gas(st).ToString("F2"));

            // 5. No pipe: hand delivery again.
            RemovePipes(new[] { left2, left1, port, right1 });
            yield return Kit.GameSeconds(2f, 10f);
            r.Info("no pipe: " + State(f, md));
            r.Check(!md.IsPaused, "pipe removed: hand delivery active");
            r.Check(!Kit.StatusItems(f).Any(s => s.Contains("Wrong Gas") || s.Contains("Empty Pipe")), "pipe removed: statuses cleared");
            Kit.Pause();
            r.Summary();
        }
    }
}
