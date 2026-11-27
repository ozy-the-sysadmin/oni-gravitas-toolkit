// GermOverlayFilter: a click on a germ row of the germ overlay legend hides that germ type on cells, buildings (and their
// storage) and pipe contents; another click shows it; the option off shows everything and takes the handlers away.
// Run "<steps>" (';'-separated):
//   setup         Slimelung in a gas cell near the camera (kept topped up while the game runs), a Storage Locker with
//                 Slimelung on itself and a stored item with Food Poisoning, a Liquid Pipe segment holding polluted water
//                 with Slimelung; cells and ids to germoverlay.txt in the state folder
//   check         germ overlay on; cell, locker and pipe drawn in Slimelung's colour; hide Slimelung by a virtual mouse
//                 click on its legend row: cell transparent, locker in Food Poisoning's colour (the stored item wins), pipe
//                 drawn without germs, the row's swatch hollow; hiding Food Poisoning leaves Slimelung drawn (matched by
//                 type, not colour); a second click shows Slimelung again
//   off           Slimelung hidden, option off: all drawn again, no handler left on the legend rows; option back on
//   shots:<name>  germ overlay open with Slimelung hidden, legend screenshot to <state>\germshots\<name>.png
//   scale:<f>     sets the game's UI scale (every KCanvasScaler.SetUserScale; not saved)
//   close         shows every type, closes the overlay, scale 1
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using GravitasToolkit.Features;
using UnityEngine;
using UnityEngine.UI;
using static ToolkitTests.TestLab;

namespace ToolkitTests
{
    public static class GermOverlayFilterTest
    {
        private static string StateFile => Path.Combine(Kit.StateDir, "germoverlay.txt");

        private static int gasCell, lockerCell, pipeCell;

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("GermOverlayFilter " + arg, output);
            var feature = Kit.Feature("GermOverlayFilter");
            if (!r.Require(feature != null && feature.Active, "feature active", feature == null ? "missing" : feature.Broken ? "broken" : "off"))
            {
                r.Summary();
                yield break;
            }
            foreach (string step in arg.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                IEnumerator body;
                if (step == "setup") body = Setup(r);
                else if (step == "check") body = Check(r);
                else if (step == "off") body = Off(r, output);
                else if (step.StartsWith("shots:")) body = Shots(r, step.Substring(6));
                else if (step.StartsWith("scale:")) body = Scale(F(step.Substring(6)));
                else if (step == "close") body = Close();
                else { r.Check(false, "known step", step); continue; }
                while (body.MoveNext()) yield return body.Current;
            }
            r.Summary();
        }

        private static readonly Type RowType = typeof(GermOverlayFilter).GetNestedType("GermLegendRow", BindingFlags.NonPublic | BindingFlags.Public);

        private static byte Slime => Db.Get().Diseases.GetIndex(Db.Get().Diseases.SlimeGerms.id);

        private static byte Food => Db.Get().Diseases.GetIndex(Db.Get().Diseases.FoodGerms.id);

        private static Color32 ColourOf(byte idx) => GlobalAssets.Instance.colorSet.GetColorByName(Db.Get().Diseases[idx].overlayColourName);

        private static void TopUp()
        {
            if (!Grid.IsValidCell(gasCell)) return;
            if (Grid.DiseaseIdx[gasCell] != Slime || Grid.DiseaseCount[gasCell] < 50000)
                SimMessages.ReplaceElement(gasCell, SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1f, 293f, Slime, 100000);
        }

        private static IEnumerator Setup(Report r)
        {
            Kit.Pause();
            int near = Kit.CameraCell();
            lockerCell = Kit.FindPlaceableCell("StorageLocker", near, 25);
            GameObject locker = Kit.SpawnBuilding("StorageLocker", lockerCell, out string lf);
            if (!r.Require(locker != null, "Storage Locker built", lf)) yield break;
            pipeCell = Kit.FindPlaceableCell("LiquidConduit", Grid.OffsetCell(lockerCell, 4, 0), 25);
            GameObject pipe = Kit.SpawnBuilding("LiquidConduit", pipeCell, out string pf);
            if (!r.Require(pipe != null, "Liquid Pipe built", pf)) yield break;
            gasCell = Grid.CellAbove(Grid.CellAbove(Grid.CellAbove(lockerCell)));
            if (Grid.Solid[gasCell]) gasCell = Grid.CellAbove(lockerCell);
            yield return Kit.Frames(5);

            locker.GetComponent<PrimaryElement>().AddDisease(Slime, 200000, "test");
            GameObject item = SpawnKg(SimHashes.Sand, lockerCell, 50f);
            item.GetComponent<PrimaryElement>().AddDisease(Food, 20000, "test");
            yield return Kit.Frames(3);
            locker.GetComponent<Storage>().Store(item, true);
            Game.Instance.liquidConduitFlow.AddElement(pipeCell, SimHashes.DirtyWater, 5f, 300f, Slime, 100000);
            TopUp();
            yield return RunFor(1f, 1, TopUp);
            File.WriteAllText(StateFile, gasCell + "," + lockerCell + "," + pipeCell);
            TopUpLocker();
            r.Info("gas cell " + gasCell + " (" + Grid.Element[gasCell].id + "), locker " + lockerCell + ", pipe " + pipeCell);
            r.Equal((int)Slime, (int)Grid.DiseaseIdx[gasCell], "gas cell carries Slimelung");
            r.Equal((int)Slime, (int)locker.GetComponent<PrimaryElement>().DiseaseIdx, "locker carries Slimelung");
            r.Equal((int)Slime, (int)Game.Instance.liquidConduitFlow.GetContents(pipeCell).diseaseIdx, "pipe contents carry Slimelung");
        }

        private static bool Load(Report r)
        {
            if (gasCell != 0) return true;
            if (!r.Require(File.Exists(StateFile), "state file from setup")) return false;
            int[] v = Array.ConvertAll(File.ReadAllText(StateFile).Split(','), int.Parse);
            gasCell = v[0];
            lockerCell = v[1];
            pipeCell = v[2];
            return true;
        }

        private static GameObject Locker => Grid.Objects[lockerCell, (int)ObjectLayer.Building];

        private static GameObject Pipe => Grid.Objects[pipeCell, (int)ObjectLayer.LiquidConduit];

        private static Color CellColour()
        {
            TopUp();
            return SimDebugView.GetDiseaseColour(SimDebugView.Instance, gasCell);
        }

        /// <summary>The overlay colour the game gives an object this frame (the germ overlay's own update, run now).</summary>
        private static Color32 ObjectColour(GameObject go)
        {
            TopUpLocker();
            GameComps.DiseaseContainers.UpdateOverlayColours();
            return go.GetComponent<KBatchedAnimController>().OverlayColour;
        }

        /// <summary>Germs on a building and its items die or settle while the game runs: put them back before a reading.</summary>
        private static void TopUpLocker()
        {
            GameObject locker = Locker;
            if (locker == null) return;
            PrimaryElement own = locker.GetComponent<PrimaryElement>();
            if (own.DiseaseIdx != Slime || own.DiseaseCount < 100000) own.AddDisease(Slime, 200000, "test");
            foreach (GameObject item in locker.GetComponent<Storage>().items)
            {
                PrimaryElement pe = item != null ? item.GetComponent<PrimaryElement>() : null;
                if (pe != null && (pe.DiseaseIdx != Food || pe.DiseaseCount < 10000)) pe.AddDisease(Food, 20000, "test");
            }
        }

        private static string LockerState()
        {
            GameObject locker = Locker;
            PrimaryElement own = locker.GetComponent<PrimaryElement>();
            var items = locker.GetComponent<Storage>().items.Where(i => i != null).Select(i => i.PrefabID().Name + " " + i.GetComponent<PrimaryElement>().DiseaseIdx + "x" + i.GetComponent<PrimaryElement>().DiseaseCount);
            return own.ElementID + " " + own.DiseaseIdx + "x" + own.DiseaseCount + "; items " + string.Join(", ", items.ToArray());
        }

        private static bool SameRgb(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b;

        private static string Rgb(Color32 c) => c.r + "," + c.g + "," + c.b + "," + c.a;

        private static IEnumerator OpenOverlay()
        {
            Kit.Focus(Locker, 12f);
            if (OverlayScreen.Instance.GetMode() != OverlayModes.Disease.ID)
                OverlayScreen.Instance.ToggleOverlay(OverlayModes.Disease.ID, false);
            yield return Kit.Frames(10);
        }

        private static GameObject LegendRow(byte idx)
        {
            string name = Db.Get().Diseases[idx].Name;
            return OverlayLegend.Instance.activeUnitObjs.FirstOrDefault(u => u.GetComponentInChildren<LocText>()?.text == name);
        }

        /// <summary>A left click on the row through the harness's virtual mouse (the game's own input and event system).</summary>
        private static IEnumerator ClickRow(GameObject row)
        {
            RectTransform rect = row.rectTransform();
            Vector3[] corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            Canvas canvas = row.GetComponentInParent<Canvas>().rootCanvas;
            Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
            Vector2 b = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
            Vector2 p = ToolkitProbe.Coords.ToTopLeft(new Vector3(a.x + (b.x - a.x) * 0.6f, (a.y + b.y) / 2f, 0f));
            string at = p.x.ToString("F1", Inv) + ":" + p.y.ToString("F1", Inv);
            yield return ToolkitProbe.VirtualInput.RunSequence(new[] { "move:" + at, "wait:3", "click:Mouse0", "wait:2", "release" }, new StringBuilder());
            yield return Kit.Frames(3);
        }

        private static IEnumerator Check(Report r)
        {
            if (!Load(r)) yield break;
            Kit.Pause();
            yield return OpenOverlay();
            Color32 slime = ColourOf(Slime), food = ColourOf(Food);
            r.Info("Slimelung " + Rgb(slime) + ", Food Poisoning " + Rgb(food));
            TopUpLocker();
            r.Info("locker " + LockerState());

            r.AtLeast(0.01f, CellColour().a, "shown: cell drawn");
            r.Check(SameRgb(slime, ObjectColour(Locker)), "shown: locker in Slimelung's colour", Rgb(ObjectColour(Locker)));
            r.Check(SameRgb(slime, ObjectColour(Pipe)), "shown: pipe in Slimelung's colour", Rgb(ObjectColour(Pipe)));

            int rows = OverlayLegend.Instance.activeUnitObjs.Count(u => u.GetComponent(RowType) != null);
            r.Equal(Db.Get().Diseases.Count, rows, "a click handler on every germ row");
            GameObject row = LegendRow(Slime);
            if (!r.Require(row != null, "Slimelung row in the legend")) yield break;
            Image icon = row.transform.Find("Icon").GetComponent<Image>();
            Sprite swatch = icon.sprite;
            yield return ClickRow(row);
            r.Check(GermOverlayFilter.IsHidden(Slime), "click on the Slimelung row hides it");
            r.Equal(0f, CellColour().a, "hidden: cell transparent");
            Color32 lockerHidden = ObjectColour(Locker);
            r.Check(SameRgb(food, lockerHidden), "hidden: locker shows its stored item's Food Poisoning", Rgb(lockerHidden));
            Color32 pipeHidden = ObjectColour(Pipe);
            r.Check(!SameRgb(slime, pipeHidden), "hidden: pipe not in Slimelung's colour", Rgb(pipeHidden));
            r.Check(icon.sprite != swatch, "hidden: hollow swatch", icon.sprite == null ? "null" : icon.sprite.name);
            r.Check(row.GetComponentInChildren<LocText>().color != Color.white, "hidden: dimmed name");

            GermOverlayFilter.Toggle(Food);
            r.Check(GermOverlayFilter.IsHidden(Food) && GermOverlayFilter.IsHidden(Slime), "both hidden");
            Color32 lockerNone = ObjectColour(Locker);
            r.Check(!SameRgb(food, lockerNone) && !SameRgb(slime, lockerNone), "both hidden: locker drawn without germs", Rgb(lockerNone));
            GermOverlayFilter.Toggle(Food);

            yield return ClickRow(row);
            r.Check(!GermOverlayFilter.IsHidden(Slime), "second click shows Slimelung");
            r.AtLeast(0.01f, CellColour().a, "shown again: cell drawn");
            r.Check(SameRgb(slime, ObjectColour(Locker)), "shown again: locker in Slimelung's colour");
            r.Check(SameRgb(slime, ObjectColour(Pipe)), "shown again: pipe in Slimelung's colour");
            r.Check(icon.sprite == swatch, "shown again: filled swatch");

            // Only the hidden type: hiding Food Poisoning leaves Slimelung on the cell.
            GermOverlayFilter.Toggle(Food);
            r.AtLeast(0.01f, CellColour().a, "Food Poisoning hidden: Slimelung cell still drawn");
            GermOverlayFilter.Toggle(Food);
        }

        private static IEnumerator Off(Report r, StringBuilder output)
        {
            if (!Load(r)) yield break;
            Kit.Pause();
            yield return OpenOverlay();
            if (!GermOverlayFilter.IsHidden(Slime)) GermOverlayFilter.Toggle(Slime);
            r.Equal(0f, CellColour().a, "before off: cell hidden");
            try
            {
                SetOpt("GermOverlayFilter=false", output);
                yield return Kit.Frames(3);
                r.Check(!GermOverlayFilter.IsHidden(Slime), "off: nothing hidden");
                r.AtLeast(0.01f, CellColour().a, "off: cell drawn");
                r.Check(SameRgb(ColourOf(Slime), ObjectColour(Locker)), "off: locker in Slimelung's colour");
                int left = OverlayLegend.Instance.activeUnitObjs.Concat(OverlayLegend.Instance.inactiveUnitObjs).Count(u => u.GetComponent(RowType) != null);
                r.Equal(0, left, "off: no click handler left on legend rows");
                GameObject row = LegendRow(Slime);
                yield return ClickRow(row);
                r.Check(!GermOverlayFilter.IsHidden(Slime), "off: a click on the row does nothing");
            }
            finally
            {
                SetOpt("GermOverlayFilter=true", output);
            }
            yield return Kit.Frames(3);
            r.Equal(Db.Get().Diseases.Count, OverlayLegend.Instance.activeUnitObjs.Count(u => u.GetComponent(RowType) != null), "on again: handlers back on the open legend");
        }

        private static IEnumerator Shots(Report r, string name)
        {
            if (!Load(r)) yield break;
            Kit.Pause();
            yield return OpenOverlay();
            if (!GermOverlayFilter.IsHidden(Slime)) GermOverlayFilter.Toggle(Slime);
            yield return Kit.Frames(6);
            string dir = Path.Combine(Kit.StateDir, "germshots");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, name + ".png");
            if (File.Exists(path)) File.Delete(path);
            Type type = Type.GetType("UnityEngine.ScreenCapture, UnityEngine.ScreenCaptureModule");
            type.GetMethod("CaptureScreenshot", new[] { typeof(string) }).Invoke(null, new object[] { path });
            yield return Kit.Frames(4);
            RectTransform legend = OverlayLegend.Instance.rectTransform();
            Vector3[] c = new Vector3[4];
            legend.GetWorldCorners(c);
            r.Info("shot " + path + " legend screen rect " + K(c[0].x) + "," + K(c[0].y) + " - " + K(c[2].x) + "," + K(c[2].y) + " screen " + Screen.width + "x" + Screen.height);
        }

        private static IEnumerator Scale(float f)
        {
            foreach (KCanvasScaler s in UnityEngine.Object.FindObjectsOfType<KCanvasScaler>()) s.SetUserScale(f);
            yield return Kit.Frames(5);
        }

        private static IEnumerator Close()
        {
            foreach (int i in Enumerable.Range(0, Db.Get().Diseases.Count))
                if (GermOverlayFilter.IsHidden(i)) GermOverlayFilter.Toggle(i);
            if (OverlayScreen.Instance.GetMode() != OverlayModes.None.ID)
                OverlayScreen.Instance.ToggleOverlay(OverlayModes.None.ID, false);
            yield return Scale(1f);
        }
    }
}
