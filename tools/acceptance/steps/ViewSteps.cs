// Steps for the options that only change how the world is drawn (tools/acceptance/): Darkness and ClassicMagma. They
// read the rendered frame, as the player sees it: the lab's cells are found on the screen from the camera, and each
// check compares averages over many cells (never single pixels) against a clear margin.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using OniTests.Acceptance;
using UnityEngine;

namespace OniTests
{
    /// <summary>The frame as the game drew it (UI included), read back as pixels.</summary>
    public sealed class DrawnFrame
    {
        private readonly Color32[] pixels;
        private readonly int width, height;
        private readonly float scaleX, scaleY;

        // UnityEngine.ScreenCapture lives in a module the test build does not reference: found by name.
        private static readonly System.Reflection.MethodInfo CaptureScreenshot =
            Type.GetType("UnityEngine.ScreenCapture, UnityEngine.ScreenCaptureModule")?.GetMethod("CaptureScreenshot", new[] { typeof(string) })
            ?? throw new Exception("no UnityEngine.ScreenCapture.CaptureScreenshot(string) in this game");

        private DrawnFrame(Color32[] pixels, int width, int height)
        {
            this.pixels = pixels;
            this.width = width;
            this.height = height;
            scaleX = width / (float)Screen.width;
            scaleY = height / (float)Screen.height;
        }

        /// <summary>
        /// Captures the next rendered frame into <c>ScenarioContext.Values[key]</c>. Moono writes the frame to a PNG a few
        /// frames after the call (it has no CaptureScreenshotAsTexture); the file is read once its size stops changing.
        /// </summary>
        public static IEnumerator Capture(string key)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(Kit.StateDir, "acceptance-frame-" + System.DateTime.Now.Ticks.ToString(CultureInfo.InvariantCulture) + ".png");
            Directory.CreateDirectory(Kit.StateDir);
            CaptureScreenshot.Invoke(null, new object[] { path });
            byte[] png = null;
            long last = -1;
            float until = Time.realtimeSinceStartup + 15f;
            while (png == null && Time.realtimeSinceStartup < until)
            {
                yield return null;
                png = OniProbe.Shots.ReadWhenComplete(path, ref last);
            }
            OniProbe.Shots.TryDelete(path);
            Expect.That(png != null, "the game wrote no picture of its frame within 15 s (minimised with no rendering, or headless?)");
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Expect.That(OniProbe.Shots.LoadPng(tex, png), "the picture of the frame could not be read");
                ScenarioContext.Values[key] = new DrawnFrame(tex.GetPixels32(), tex.width, tex.height);
            }
            finally
            {
                UnityEngine.Object.Destroy(tex);
            }
        }

        /// <summary>The frame's pixel rectangle of the middle half of a cell (rows bottom-up, as the texture).</summary>
        private RectInt Inner(int cell)
        {
            Vector3 lo = Camera.main.WorldToScreenPoint(Grid.CellToPos(cell) + new Vector3(0.25f, 0.25f, 0f));
            Vector3 hi = Camera.main.WorldToScreenPoint(Grid.CellToPos(cell) + new Vector3(0.75f, 0.75f, 0f));
            int x0 = Mathf.Clamp(Mathf.RoundToInt(lo.x * scaleX), 0, width - 1), x1 = Mathf.Clamp(Mathf.RoundToInt(hi.x * scaleX), 0, width);
            int y0 = Mathf.Clamp(Mathf.RoundToInt(lo.y * scaleY), 0, height - 1), y1 = Mathf.Clamp(Mathf.RoundToInt(hi.y * scaleY), 0, height);
            return new RectInt(x0, y0, Math.Max(1, x1 - x0), Math.Max(1, y1 - y0));
        }

        private static float Luma(Color32 c) => (c.r + c.g + c.b) / 3f;

        /// <summary>Mean brightness (0 to 255) of the middle half of the cell.</summary>
        public float Brightness(int cell)
        {
            RectInt r = Inner(cell);
            double sum = 0;
            for (int y = r.yMin; y < r.yMax; y++)
                for (int x = r.xMin; x < r.xMax; x++)
                    sum += Luma(pixels[y * width + x]);
            return (float)(sum / (r.width * r.height));
        }

        /// <summary>The mean colour of the middle half of the cell.</summary>
        public Color Colour(int cell)
        {
            RectInt r = Inner(cell);
            double rr = 0, gg = 0, bb = 0;
            for (int y = r.yMin; y < r.yMax; y++)
                for (int x = r.xMin; x < r.xMax; x++)
                {
                    Color32 c = pixels[y * width + x];
                    rr += c.r;
                    gg += c.g;
                    bb += c.b;
                }
            double n = r.width * r.height * 255.0;
            return new Color((float)(rr / n), (float)(gg / n), (float)(bb / n));
        }

        /// <summary>The cell is on the screen, not under the game's own panels at the screen's edges.</summary>
        public bool Visible(int cell)
        {
            Vector3 s = Camera.main.WorldToScreenPoint(Grid.CellToPosCCC(cell, Grid.SceneLayer.Move));
            return s.x > Screen.width * 0.15f && s.x < Screen.width * 0.85f && s.y > Screen.height * 0.15f && s.y < Screen.height * 0.85f;
        }
    }

    public static class ViewSteps
    {
        private const string FrameKey = "view steps: frame";

        private static DrawnFrame Frame() =>
            ScenarioContext.Values.TryGetValue(FrameKey, out object v) ? (DrawnFrame)v : throw new Exception("no frame: \"When the player looks at the lab\" first");

        private static string F(float v) => v.ToString("0.0", CultureInfo.InvariantCulture);

        /// <summary>The lab's open cells, walls and floor left out.</summary>
        private static IEnumerable<int> Inside()
        {
            for (int y = 1; y < Lab.H - 1; y++)
                for (int x = 1; x < Lab.W - 1; x++)
                    yield return Lab.Cell(x, y);
        }

        /// <summary>
        /// The camera on the lab, as the player scrolls to it: the whole lab in view, nothing selected, no overlay, a
        /// moment for the view to settle; then the frame as drawn.
        /// </summary>
        [When("the player looks at the lab")]
        public static IEnumerator LooksAtLab()
        {
            Expect.That(Lab.Exists, "no lab: \"Given a lab\" first");
            Kit.Deselect();
            if (OverlayScreen.Instance.mode != OverlayModes.None.ID) OverlayScreen.Instance.ToggleOverlay(OverlayModes.None.ID);
            if (ClusterManager.Instance.activeWorldId != Lab.World) ClusterManager.Instance.SetActiveWorld(Lab.World);
            Vector3 centre = (Grid.CellToPos(Lab.Cell(0, 0)) + Grid.CellToPos(Lab.Cell(Lab.W, Lab.H))) / 2f;
            CameraController cc = CameraController.Instance;
            // The lab's width over about half the screen.
            float size = Mathf.Max(Lab.H * 0.9f, Lab.W * Screen.height / (float)Screen.width);
            cc.SnapTo(new Vector3(centre.x, centre.y, cc.transform.position.z), size);
            yield return Kit.Frames(30);
            yield return DrawnFrame.Capture(FrameKey);
        }

        // ---------------------------------------------------------------- Darkness

        [Then("the lab's unlit cells are drawn at most {int} % as bright as its lit cells")]
        public static void UnlitDarker(int percent)
        {
            DrawnFrame frame = Frame();
            GameObject lamp = ScenarioContext.Get("the Lamp");
            var lampCells = new HashSet<int> { Grid.PosToCell(lamp), Grid.CellAbove(Grid.PosToCell(lamp)) };
            List<int> cells = Inside().Where(c => !lampCells.Contains(c) && frame.Visible(c)).ToList();
            List<int> lit = cells.Where(c => Grid.LightIntensity[c] >= 400).ToList();
            List<int> dark = cells.Where(c => Grid.LightIntensity[c] == 0).ToList();
            Expect.That(lit.Count >= 4, "only " + lit.Count + " cell(s) of the lab get 400 lux or more from the Lamp: is it on? (light at the lamp "
                + Grid.LightIntensity[Grid.PosToCell(lamp)] + " lux)");
            Expect.That(dark.Count >= 4, "only " + dark.Count + " cell(s) of the lab get no light at all");
            float litB = lit.Average(c => frame.Brightness(c)), darkB = dark.Average(c => frame.Brightness(c));
            ScenarioContext.Note("lit cells (" + lit.Count + ") drawn at " + F(litB) + ", unlit cells (" + dark.Count + ") at " + F(darkB)
                + " (0-255), darkness strength " + GravitasToolkit.Core.Options.Instance.DarknessStrength + " %");
            Expect.That(litB > 1f, "the lab's lit cells are drawn black (" + F(litB) + ")");
            Expect.That(darkB <= litB * percent / 100f, "the unlit cells are drawn at " + F(100f * darkB / litB) + " % of the lit cells' brightness ("
                + F(darkB) + " against " + F(litB) + ")");
        }

        [Then("the cells near the Duplicant are drawn at least {int} % brighter than the far end of the lab")]
        public static void NearDuplicantBrighter(int percent)
        {
            DrawnFrame frame = Frame();
            GameObject dupe = ScenarioContext.Get("the Duplicant");
            int head = Grid.CellAbove(Grid.PosToCell(dupe));
            Grid.CellToXY(head, out int hx, out int hy);
            List<int> cells = Inside().Where(c => frame.Visible(c) && Grid.LightIntensity[c] == 0).ToList();
            // Around the head, not where the Duplicant itself is drawn (its own column and the one beside it on each side).
            List<int> near = cells.Where(c => { Grid.CellToXY(c, out int x, out int y); int d = Math.Max(Math.Abs(x - hx), Math.Abs(y - hy)); return d <= 3 && Math.Abs(x - hx) >= 2; }).ToList();
            List<int> far = cells.Where(c => { Grid.CellToXY(c, out int x, out int y); return Math.Abs(x - hx) >= 9; }).ToList();
            Expect.That(near.Count >= 3, "only " + near.Count + " unlit cell(s) of the lab near the Duplicant's head (it stands at x " + hx + " of the lab's " + Lab.X0 + " to " + (Lab.X0 + Lab.W - 1) + ")");
            Expect.That(far.Count >= 3, "only " + far.Count + " cell(s) of the lab 9 or more cells from the Duplicant");
            float nearB = near.Average(c => frame.Brightness(c)), farB = far.Average(c => frame.Brightness(c));
            ScenarioContext.Note("near the Duplicant (" + near.Count + " cells) drawn at " + F(nearB) + ", far end (" + far.Count + " cells) at " + F(farB) + " (0-255)");
            Expect.That(nearB >= farB * (1f + percent / 100f), "the cells near the Duplicant are drawn at " + F(nearB) + ", the far end at " + F(farB)
                + ": " + F(100f * (nearB / Math.Max(farB, 0.01f) - 1f)) + " % brighter");
        }

        // ---------------------------------------------------------------- Classic magma

        private const string MagmaRowsKey = "view steps: magma rows";

        /// <summary>The lab's bottom rows filled with molten magma, well above its freezing point.</summary>
        [Given("a pool of magma {int} cells deep in the lab")]
        public static IEnumerator MagmaPool(int rows)
        {
            ScenarioContext.SetupOnly("pouring magma");
            Expect.That(rows >= 2 && rows < Lab.H - 2, "a pool of 2 to " + (Lab.H - 3) + " rows fits the lab");
            Element magma = ElementLoader.FindElementByHash(SimHashes.Magma);
            float kg = magma.defaultValues.mass > 0 ? magma.defaultValues.mass : 1000f;
            var cells = new List<int>();
            for (int y = 1; y <= rows; y++)
                for (int x = 1; x < Lab.W - 1; x++)
                {
                    int cell = Lab.Cell(x, y);
                    cells.Add(cell);
                    SimMessages.ReplaceAndDisplaceElement(cell, SimHashes.Magma, CellEventLogger.Instance.SandBoxTool, kg, 1800f);
                }
            ScenarioContext.Values[MagmaRowsKey] = rows;
            yield return Wait.Until(() => cells.All(c => Grid.Element[c].id == SimHashes.Magma), 10f, "the lab's bottom rows to be magma");
            ScenarioContext.Note(cells.Count + " cells of magma, " + F(kg) + " kg each");
        }

        /// <summary>The pool's cells below its surface row, above the floor row (where loose debris lies) and away from the walls.</summary>
        private static List<int> MagmaBody(DrawnFrame frame)
        {
            int rows = ScenarioContext.Values.TryGetValue(MagmaRowsKey, out object v) ? (int)v : throw new Exception("no magma: \"Given a pool of magma\" first");
            var body = new List<int>();
            for (int y = 2; y < rows; y++)
                for (int x = 2; x < Lab.W - 2; x++)
                {
                    int cell = Lab.Cell(x, y);
                    if (Grid.Element[cell].id == SimHashes.Magma && frame.Visible(cell)) body.Add(cell);
                }
            return body;
        }

        [Then("the magma is drawn glowing orange or red")]
        public static void MagmaGlows()
        {
            DrawnFrame frame = Frame();
            List<int> body = MagmaBody(frame);
            Expect.That(body.Count >= 6, "only " + body.Count + " cell(s) of the pool are still magma on the screen");
            Color mean = new Color(body.Average(c => frame.Colour(c).r), body.Average(c => frame.Colour(c).g), body.Average(c => frame.Colour(c).b));
            ScenarioContext.Note("the magma's mean colour: " + ColorUtility.ToHtmlStringRGB(mean));
            Expect.That(mean.r > 0.35f && mean.r > mean.g * 1.3f && mean.r > mean.b * 1.6f,
                "the magma is drawn #" + ColorUtility.ToHtmlStringRGB(mean) + ", not a glowing orange or red");
        }

        /// <summary>
        /// The crust is a net of bright seams about two cells wide, so cells along a row are drawn unevenly; the smooth
        /// liquid is shaded by depth only, so a row's cells are drawn alike. Measured as the spread (standard deviation)
        /// of the cells' brightness along each row of the pool's body, averaged over its rows.
        /// </summary>
        [Then("the magma is drawn smooth: its cells along a row differ in brightness by under {float} on average")]
        public static void MagmaSmooth(float limit)
        {
            DrawnFrame frame = Frame();
            List<int> body = MagmaBody(frame);
            Expect.That(body.Count >= 6, "only " + body.Count + " cell(s) of the pool are still magma on the screen");
            var spreads = new List<float>();
            foreach (IGrouping<int, int> row in body.GroupBy(c => Grid.CellToXY(c).y))
            {
                List<float> b = row.Select(c => frame.Brightness(c)).ToList();
                if (b.Count < 4) continue;
                float mean = b.Average();
                spreads.Add((float)Math.Sqrt(b.Average(v => (v - mean) * (v - mean))));
            }
            Expect.That(spreads.Count > 0, "no row of the pool has 4 cells of magma on the screen");
            float spread = spreads.Average();
            ScenarioContext.Note("the magma's cells along a row differ by " + F(spread) + " (brightness spread, 0-255) over " + spreads.Count + " row(s): "
                + string.Join(", ", spreads.Select(F).ToArray()));
            Expect.That(spread < limit, "the magma is drawn with a pattern: its cells along a row differ in brightness by " + F(spread) + " on average (the crust's seams)");
        }
    }
}
