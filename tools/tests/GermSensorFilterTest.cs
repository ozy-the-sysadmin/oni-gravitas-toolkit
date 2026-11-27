// GermSensorFilter: a germ sensor with Slimelung unticked reads no germs where there is only Slimelung and still reads Food
// Poisoning; the list survives a save and load and is copied with Copy Settings; the option off restores the base game's
// reading. Run "<steps>" (';'-separated):
//   setup        near the camera: a Germ Sensor (cell), a second Germ Sensor, and a Liquid Pipe Germ Sensor on a Liquid
//                Pipe segment; cells to germsensor.txt in the state folder
//   filter       Slimelung unticked on the Germ Sensor through its side screen row (the player's path) and on the pipe
//                sensor; cell and pipe filled with Slimelung: both read 0 while the cell and pipe hold Slimelung; Food
//                Poisoning: both read it; Copy Settings to the second sensor carries the list
//   off          option off: Slimelung read again by both; option back on: 0 again
//   save         Slimelung in the cell, saves ToolkitTest\GermSensor.sav (then Load, in a new test call)
//   loaded       after Load: lists kept, Slimelung still ignored, Food Poisoning still read
//   shots:<name> the Germ Sensor selected, its side screens screenshot to <state>\germshots\<name>.png
//   scale:<f>    sets the game's UI scale (every KCanvasScaler.SetUserScale; not saved)
// Load: ToolkitTests.GermSensorFilterTest.Load (pause first).
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using GravitasToolkit.Features;
using UnityEngine;
using static ToolkitTests.TestLab;

namespace ToolkitTests
{
    public static class GermSensorFilterTest
    {
        private static string StateFile => Path.Combine(Kit.StateDir, "germsensor.txt");
        private static string SavePath => Kit.SaveDir + "GermSensor.sav";

        private static int cellSensor, secondSensor, pipeSensor;

        private static byte Slime => Db.Get().Diseases.GetIndex(Db.Get().Diseases.SlimeGerms.id);
        private static byte Food => Db.Get().Diseases.GetIndex(Db.Get().Diseases.FoodGerms.id);

        private static int cellGerm = Sim.InvalidDiseaseIdx;

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("GermSensorFilter " + arg, output);
            var feature = Kit.Feature("GermSensorFilter");
            if (!r.Require(feature != null && feature.Active, "feature active", feature == null ? "missing" : feature.Broken ? "broken" : "off"))
            {
                r.Summary();
                yield break;
            }
            foreach (string step in arg.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                IEnumerator body;
                if (step == "setup") body = Setup(r);
                else if (step == "filter") body = Filter(r);
                else if (step == "off") body = Off(r, output);
                else if (step == "save") body = Save(r);
                else if (step == "loaded") body = Loaded(r);
                else if (step.StartsWith("shots:")) body = Shots(r, step.Substring(6));
                else if (step.StartsWith("scale:")) body = Scale(F(step.Substring(6)));
                else { r.Check(false, "known step", step); continue; }
                while (body.MoveNext()) yield return body.Current;
            }
            r.Summary();
        }

        public static string Load(string arg)
        {
            if (!File.Exists(SavePath)) return "ERR no " + SavePath + "\nRESULT FAIL";
            if (!SpeedControlScreen.Instance.IsPaused) return "ERR pause first\nRESULT FAIL";
            cellSensor = 0;
            LoadScreen.DoLoad(SavePath);
            return "loading " + SavePath + "\nRESULT PASS 1/1";
        }

        private static GameObject At(int cell) => Grid.Objects[cell, (int)ObjectLayer.Building];

        private static bool ReadState(Report r)
        {
            if (cellSensor != 0) return true;
            if (!r.Require(File.Exists(StateFile), "state file from setup")) return false;
            int[] v = Array.ConvertAll(File.ReadAllText(StateFile).Split(','), int.Parse);
            cellSensor = v[0];
            secondSensor = v[1];
            pipeSensor = v[2];
            return r.Require(At(cellSensor) != null && At(secondSensor) != null && At(pipeSensor) != null, "the three sensors");
        }

        /// <summary>Keeps the Germ Sensor's cell holding the germ under test while the game runs.</summary>
        private static void TopUp()
        {
            if (cellGerm == Sim.InvalidDiseaseIdx) return;
            if (Grid.DiseaseIdx[cellSensor] != cellGerm || Grid.DiseaseCount[cellSensor] < 20000)
                SimMessages.ReplaceElement(cellSensor, SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1f, 293f, (byte)cellGerm, 50000);
        }

        private static void FillPipe(byte germ)
        {
            ConduitFlow flow = Game.Instance.liquidConduitFlow;
            ConduitFlow.ConduitContents now = flow.GetContents(pipeSensor);
            if (now.mass > 0f) flow.RemoveElement(pipeSensor, now.mass);
            flow.AddElement(pipeSensor, SimHashes.DirtyWater, 5f, 300f, germ, 40000);
        }

        /// <summary>Puts <paramref name="germ"/> in the cell and the pipe and runs long enough for eight samples.</summary>
        private static IEnumerator Expose(byte germ)
        {
            cellGerm = germ;
            FillPipe(germ);
            TopUp();
            yield return RunFor(2.5f, 1, TopUp);
        }

        private static float CellReading => At(cellSensor).GetComponent<LogicDiseaseSensor>().CurrentValue;
        private static float PipeReading => At(pipeSensor).GetComponent<ConduitDiseaseSensor>().CurrentValue;

        private static IEnumerator Setup(Report r)
        {
            Kit.Pause();
            int near = Kit.CameraCell();
            cellSensor = Kit.FindPlaceableCell("LogicDiseaseSensor", near, 25);
            if (!r.Require(Kit.SpawnBuilding("LogicDiseaseSensor", cellSensor, out string f1) != null, "Germ Sensor built", f1)) yield break;
            secondSensor = Kit.FindPlaceableCell("LogicDiseaseSensor", Grid.OffsetCell(cellSensor, 3, 0), 25);
            if (!r.Require(Kit.SpawnBuilding("LogicDiseaseSensor", secondSensor, out string f2) != null, "second Germ Sensor built", f2)) yield break;
            pipeSensor = Kit.FindPlaceableCell("LiquidConduit", Grid.OffsetCell(cellSensor, -4, 0), 25);
            if (!r.Require(Kit.SpawnBuilding("LiquidConduit", pipeSensor, out string f3) != null, "Liquid Pipe built", f3)) yield break;
            if (!r.Require(Kit.SpawnBuilding("LiquidConduitDiseaseSensor", pipeSensor, out string f4) != null, "Liquid Pipe Germ Sensor built", f4)) yield break;
            yield return Kit.Frames(5);
            File.WriteAllText(StateFile, cellSensor + "," + secondSensor + "," + pipeSensor);
            foreach (int c in new[] { cellSensor, secondSensor, pipeSensor })
            {
                GermSensorExclusions ex = At(c).GetComponent<GermSensorExclusions>();
                r.Check(ex != null && ex.IsEmpty, At(c).PrefabID().Name + " has an empty germ list");
            }
            yield return Expose(Slime);
            r.AtLeast(1000f, CellReading, "nothing unticked: Germ Sensor reads Slimelung");
            r.AtLeast(1000f, PipeReading, "nothing unticked: pipe sensor reads Slimelung");
        }

        private static IEnumerator Filter(Report r)
        {
            if (!ReadState(r)) yield break;
            Kit.Pause();
            GameObject sensor = At(cellSensor);
            Kit.Focus(sensor, 8f);
            Kit.Select(sensor);
            yield return Kit.Frames(6);
            GermSensorSideScreen screen = Kit.SideScreen<GermSensorSideScreen>();
            if (!r.Require(screen != null, "germ type list on the Germ Sensor")) yield break;
            r.Equal(Db.Get().Diseases.Count, screen.rows.Count, "one row per germ type");
            screen.OnRowClicked(new Tag(Db.Get().Diseases.SlimeGerms.Id));
            yield return Kit.Frames(2);
            GermSensorExclusions ex = sensor.GetComponent<GermSensorExclusions>();
            r.Check(ex.Excludes(Db.Get().Diseases.SlimeGerms.IdHash), "row click unticks Slimelung");
            MultiToggle toggle = screen.rows.First(kv => kv.Key.Name == Db.Get().Diseases.SlimeGerms.Id).Value.GetComponent<HierarchyReferences>().GetReference<MultiToggle>("Toggle");
            r.Equal(0, toggle.CurrentState, "Slimelung box unticked");
            At(pipeSensor).GetComponent<GermSensorExclusions>().Set(Db.Get().Diseases.SlimeGerms.IdHash, true);

            yield return Expose(Slime);
            r.AtLeast(1000f, Grid.DiseaseCount[cellSensor], "the cell holds Slimelung");
            r.Equal(0f, CellReading, "Slimelung unticked: Germ Sensor reads 0");
            r.Equal(0f, PipeReading, "Slimelung unticked: pipe sensor reads 0");

            yield return Expose(Food);
            r.AtLeast(1000f, CellReading, "Food Poisoning: Germ Sensor reads it");
            r.AtLeast(1000f, PipeReading, "Food Poisoning: pipe sensor reads it");

            GameObject second = At(secondSensor);
            second.Trigger((int)GameHashes.CopySettings, sensor);
            r.Check(second.GetComponent<GermSensorExclusions>().Excludes(Db.Get().Diseases.SlimeGerms.IdHash), "Copy Settings carries the list");
            Kit.Deselect();
        }

        private static IEnumerator Off(Report r, StringBuilder output)
        {
            if (!ReadState(r)) yield break;
            Kit.Pause();
            try
            {
                SetOpt("GermSensorFilter=false", output);
                yield return Expose(Slime);
                r.AtLeast(1000f, CellReading, "off: Germ Sensor reads Slimelung again");
                r.AtLeast(1000f, PipeReading, "off: pipe sensor reads Slimelung again");
                r.Check(At(cellSensor).GetComponent<GermSensorExclusions>().Excludes(Db.Get().Diseases.SlimeGerms.IdHash), "off: list kept");
                Kit.Select(At(cellSensor));
                yield return Kit.Frames(5);
                r.Check(Kit.SideScreen<GermSensorSideScreen>() == null, "off: no germ type list");
                Kit.Deselect();
            }
            finally
            {
                SetOpt("GermSensorFilter=true", output);
            }
            yield return Expose(Slime);
            r.Equal(0f, CellReading, "on again: Germ Sensor ignores Slimelung");
            r.Equal(0f, PipeReading, "on again: pipe sensor ignores Slimelung");
        }

        private static IEnumerator Save(Report r)
        {
            if (!ReadState(r)) yield break;
            yield return Expose(Slime);
            Kit.Pause();
            yield return Kit.Frames(5);
            SaveLoader.Instance.Save(SavePath, false, false);
            r.Check(File.Exists(SavePath), "saved " + SavePath);
        }

        private static IEnumerator Loaded(Report r)
        {
            if (!ReadState(r)) yield break;
            Kit.Pause();
            HashedString slime = Db.Get().Diseases.SlimeGerms.IdHash;
            r.Check(At(cellSensor).GetComponent<GermSensorExclusions>().Excludes(slime), "after load: Germ Sensor list kept");
            r.Check(At(pipeSensor).GetComponent<GermSensorExclusions>().Excludes(slime), "after load: pipe sensor list kept");
            r.Check(At(secondSensor).GetComponent<GermSensorExclusions>().Excludes(slime), "after load: copied list kept");
            yield return Expose(Slime);
            r.Equal(0f, CellReading, "after load: Germ Sensor ignores Slimelung");
            r.Equal(0f, PipeReading, "after load: pipe sensor ignores Slimelung");
            yield return Expose(Food);
            r.AtLeast(1000f, CellReading, "after load: Germ Sensor reads Food Poisoning");
            r.AtLeast(1000f, PipeReading, "after load: pipe sensor reads Food Poisoning");
        }

        private static IEnumerator Shots(Report r, string name)
        {
            if (!ReadState(r)) yield break;
            Kit.Pause();
            yield return Expose(Slime);
            Kit.Focus(At(cellSensor), 8f);
            Kit.Select(At(cellSensor));
            yield return Kit.Frames(10);
            string dir = Path.Combine(Kit.StateDir, "germshots");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, name + ".png");
            if (File.Exists(path)) File.Delete(path);
            Type type = Type.GetType("UnityEngine.ScreenCapture, UnityEngine.ScreenCaptureModule");
            type.GetMethod("CaptureScreenshot", new[] { typeof(string) }).Invoke(null, new object[] { path });
            yield return Kit.Frames(4);
            GermSensorSideScreen screen = Kit.SideScreen<GermSensorSideScreen>();
            r.Check(screen != null, "germ type list shown");
            if (screen != null)
            {
                Vector3[] c = new Vector3[4];
                screen.rectTransform().GetWorldCorners(c);
                r.Info("shot " + path + " list rect " + K(c[0].x) + "," + K(c[0].y) + " - " + K(c[2].x) + "," + K(c[2].y) + " screen " + Screen.width + "x" + Screen.height);
                foreach (string t in Kit.Texts(screen.gameObject)) r.Info("text: " + t);
            }
        }

        private static IEnumerator Scale(float f)
        {
            foreach (KCanvasScaler s in UnityEngine.Object.FindObjectsOfType<KCanvasScaler>()) s.SetUserScale(f);
            yield return Kit.Frames(5);
        }
    }
}
