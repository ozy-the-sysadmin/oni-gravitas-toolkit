// Steps for GeyserOverlay, ReplacementTileJoins and RoomSeriesColours (tools/acceptance/). What an overlay or a tile
// shows is read from the live objects the game draws (labels, outline copies, the tile renderer's joins, the overlay's
// cell colours), never from pixels.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GravitasToolkit.Features;
using OniTests.Acceptance;
using UnityEngine;

namespace OniTests
{
    public static class DisplaySpecsSteps
    {
        private static string Plain(BuildingDef def) => Names.Plain(def.Name);

        private static bool SameColour(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) < 0.02f && Mathf.Abs(a.g - b.g) < 0.02f && Mathf.Abs(a.b - b.b) < 0.02f;

        private static string Rgb(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

        // ---------------------------------------------------------------- GeyserOverlay

        /// <summary>Rock over the geyser's cells and one cell around them, inside the lab: a geyser not dug out yet.</summary>
        [Given("the geyser is buried in {element}")]
        public static IEnumerator GeyserBuried(Element element)
        {
            ScenarioContext.SetupOnly("burying the geyser");
            GameObject go = ScenarioContext.Get("the geyser");
            int origin = Grid.PosToCell(go);
            var cells = new HashSet<int>();
            CellOffset[] offsets = go.TryGetComponent(out OccupyArea area) ? area.OccupiedCellsOffsets : new[] { new CellOffset(0, 0) };
            foreach (CellOffset o in offsets)
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int c = Grid.OffsetCell(origin, o.x + dx, o.y + dy);
                        Grid.CellToXY(c, out int x, out int y);
                        if (x > Lab.X0 && x < Lab.X0 + Lab.W - 1 && y > Lab.Y0 && y < Lab.Y0 + Lab.H - 1) cells.Add(c);
                    }
            foreach (int c in cells) SimMessages.ReplaceAndDisplaceElement(c, element.id, CellEventLogger.Instance.SandBoxTool, 1000f, 293f);
            yield return Wait.Until(() => cells.All(c => Grid.Element[c].id == element.id), 10f, "the geyser buried in " + Names.Plain(element.name));
        }

        /// <summary>The overlay's button must be in the overlay menu; pressing it opens the overlay.</summary>
        [When("the player opens the Geysers overlay")]
        public static IEnumerator OpensGeysersOverlay()
        {
            OverlayMenu menu = Expect.NotNull(OverlayMenu.Instance, "the overlay menu");
            Expect.That(menu.overlayToggleInfos.OfType<OverlayMenu.OverlayToggleInfo>().Any(t => t.simView == GeyserOverlay.ModeId),
                "the overlay menu has no Geysers overlay button");
            Kit.Focus(ScenarioContext.Get("the geyser"));
            InterfaceSpecsSteps.OpenOverlay(GeyserOverlay.ModeId);
            yield return Kit.Frames(5);
        }

        /// <summary>The legend's word for the geyser's state, as the game's state machine has it now.</summary>
        private static string StateWord(Geyser geyser)
        {
            Geyser.StatesInstance smi = geyser.smi;
            if (smi.IsInsideState(smi.sm.erupt)) return "Erupting";
            return smi.IsInsideState(smi.sm.dormant) ? "Dormant" : "Active";
        }

        [Then("the Geysers overlay labels the geyser with its kind and outlines it in the colour of its state")]
        public static IEnumerator GeyserLabelledAndOutlined()
        {
            GameObject go = ScenarioContext.Get("the geyser");
            Geyser geyser = go.GetComponent<Geyser>();
            Vector3 at = go.transform.GetPosition();
            GameObject prefab = Assets.GetPrefab(go.GetComponent<KPrefabID>().PrefabTag);
            string kind = Names.Plain(prefab.GetProperName());
            List<LegendEntry> legend = OverlayScreen.Instance.currentModeInfo.mode.GetCustomLegendData() ?? new List<LegendEntry>();

            Func<List<LocText>> labels = () => OverlayScreen.Instance.powerLabelParent.GetComponentsInChildren<LocText>(false)
                .Where(l => l.isActiveAndEnabled && l.gameObject.name == "GravitasToolkitGeyserLabel").ToList();
            Func<LocText> label = () => labels().FirstOrDefault(l =>
            {
                Vector3 p = l.rectTransform.position;
                return Mathf.Abs(p.x - at.x) < 2f && p.y < at.y && p.y > at.y - 4f;
            });
            Func<List<KBatchedAnimController>> outline = () => UnityEngine.Object.FindObjectsOfType<KBatchedAnimController>()
                .Where(k => k.name == "GravitasToolkitGeyserOutline" && Vector2.Distance(k.transform.GetPosition(), at) < 0.5f).ToList();
            Func<LegendEntry> wanted = () => legend.FirstOrDefault(e => string.Equals(Names.Plain(e.name), StateWord(geyser), StringComparison.OrdinalIgnoreCase));
            Func<bool> shown = () =>
            {
                LocText l = label();
                List<KBatchedAnimController> copies = outline();
                LegendEntry state = wanted();
                return l != null && Names.Plain(l.text) == kind && copies.Count > 0 && state != null
                    && copies.All(k => SameColour(k.HighlightColour, state.colour));
            };
            float end = Time.realtimeSinceStartup + 10f;
            while (!shown() && Time.realtimeSinceStartup < end) yield return Kit.Frames(10);

            LocText seen = label();
            Expect.That(seen != null, "no label under the geyser (" + labels().Count + " geyser label(s) on screen)");
            Expect.That(Names.Plain(seen.text) == kind, "the geyser's label reads \"" + Names.Plain(seen.text) + "\", not its kind \"" + kind + "\"");
            List<KBatchedAnimController> drawn = outline();
            Expect.That(drawn.Count > 0, "the geyser has no outline");
            LegendEntry colour = wanted();
            Expect.That(colour != null, "the overlay's legend has no \"" + StateWord(geyser) + "\" entry; it lists "
                + string.Join(", ", legend.Select(e => Names.Plain(e.name)).ToArray()));
            KBatchedAnimController off = drawn.FirstOrDefault(k => !SameColour(k.HighlightColour, colour.colour));
            Expect.That(off == null, "the geyser is " + StateWord(geyser) + " but its outline is " + (off == null ? "" : Rgb(off.HighlightColour))
                + ", not the legend's " + Rgb(colour.colour));
            ScenarioContext.Note(kind + ", " + StateWord(geyser) + ", " + drawn.Count + " outline copies");
        }

        // ---------------------------------------------------------------- ReplacementTileJoins

        /// <summary>Three finished tiles side by side on the lab floor: "the left Tile", "the Mesh Tile", "the right Tile".</summary>
        [Given("a finished {building} with a finished {building} on each side")]
        public static IEnumerator TileBetween(BuildingDef middle, BuildingDef sides)
        {
            ScenarioContext.SetupOnly("placing tiles");
            int cell = Lab.NextFloorCell(3);
            Place(sides.PrefabID, Grid.CellLeft(cell), "the left " + Plain(sides));
            Place(middle.PrefabID, cell, "the " + Plain(middle));
            Place(sides.PrefabID, Grid.CellRight(cell), "the right " + Plain(sides));
            yield return Kit.Frames(5);
        }

        private static void Place(string prefabId, int cell, string name)
        {
            var log = new System.Text.StringBuilder();
            GameObject go = TestLab.Build(prefabId, cell, log, name);
            if (go == null) throw new Exception("could not place " + name + ": " + log.ToString().Trim());
            ScenarioContext.Add(name, go);
        }

        /// <summary>
        /// The build tool holding the building (what its build menu button hands out), clicked with the virtual mouse on the
        /// old building's cell: without Instant Build that places a construction order over it, as the player's click does.
        /// </summary>
        [When("the player orders a {building} over the {building}")]
        public static IEnumerator OrdersOver(BuildingDef def, BuildingDef old)
        {
            Expect.That(!Game.Instance.SandboxModeActive && !DebugHandler.InstantBuildMode, "Instant Build is on: the order would be built at once");
            Expect.That(def.ReplacementLayer != ObjectLayer.NumLayers, "the " + Plain(def) + " cannot replace anything");
            int cell = Grid.PosToCell(ScenarioContext.Get("the " + Plain(old)));
            ScenarioContext.Values["the replaced spot"] = cell;
            ScenarioContext.OnCleanup(() =>
            {
                OniProbe.VirtualInput.ReleaseAll();
                if (PlanScreen.Instance != null)
                {
                    PlanScreen.Instance.CloseRecipe(false);
                    PlanScreen.Instance.CloseCategoryPanel(false);
                }
                if (PlayerController.Instance != null && SelectTool.Instance != null) PlayerController.Instance.ActivateTool(SelectTool.Instance);
            });
            CameraController cc = CameraController.Instance;
            Vector3 p = Grid.CellToPosCCC(cell, Grid.SceneLayer.Move);
            cc.SnapTo(new Vector3(p.x, p.y, cc.transform.position.z), 12f);
            // Through the build menu, as the player picks it: the build tool reads the menu's priority and material.
            PlanScreen.PlanInfo plan = TUNING.BUILDINGS.PLANORDER.FirstOrDefault(i => i.buildingAndSubcategoryData != null && i.buildingAndSubcategoryData.Any(kv => kv.Key == def.PrefabID));
            Expect.That(plan.buildingAndSubcategoryData != null, "no build menu lists the " + Plain(def));
            PlanScreen screen = Expect.NotNull(PlanScreen.Instance, "the build menu");
            screen.OpenCategoryByName(HashCache.Get().Get(plan.category));
            yield return Kit.Frames(5);
            Expect.That(screen.activeCategoryBuildingToggles.TryGetValue(def, out PlanBuildingToggle toggle) && toggle != null, "the build menu shows no " + Plain(def));
            screen.OnSelectBuilding(toggle.gameObject, def);
            yield return Kit.Frames(5);
            // The game hands over the build tool once a material with enough stock is picked; the sealed lab's colony
            // may have none, so the step takes it with the card's material (an order needs no stock to be placed).
            if (PlayerController.Instance.ActiveTool != BuildTool.Instance)
            {
                BuildTool.Instance.Activate(def, def.DefaultElements());
                yield return Kit.Frames(3);
            }
            Expect.That(PlayerController.Instance.ActiveTool == BuildTool.Instance, "the " + Plain(def) + " is not in hand after picking it in the build menu");
            BuildTool.Instance.lastDragCell = -1;
            yield return Kit.ClickWorld(p);
            yield return Kit.Frames(5);
            GameObject order = Grid.Objects[cell, (int)def.ReplacementLayer];
            Expect.That(order != null && order.GetComponent<Constructable>() != null,
                "no " + Plain(def) + " order stands over the " + Plain(old) + " (its replacement layer holds " + (order == null ? "nothing" : order.GetProperName()) + ")");
            ScenarioContext.Add("the " + Plain(def) + " under construction", order);
        }

        /// <summary>The joins the game's tile renderer draws for the order (BlockTileRenderer.GetConnectionBits on its layer).</summary>
        [Then("the {building} under construction joins the {building} on each side")]
        public static IEnumerator OrderJoinsRow(BuildingDef def, BuildingDef sides)
        {
            GameObject order = ScenarioContext.Get("the " + Plain(def) + " under construction");
            int cell = Grid.PosToCell(order);
            Grid.CellToXY(cell, out int x, out int y);
            Rendering.BlockTileRenderer renderer = Expect.NotNull(World.Instance.blockTileRenderer, "the tile renderer");
            Rendering.BlockTileRenderer.Bits both = Rendering.BlockTileRenderer.Bits.Left | Rendering.BlockTileRenderer.Bits.Right;
            Func<Rendering.BlockTileRenderer.Bits> bits = () => renderer.GetConnectionBits(x, y, (int)def.ReplacementLayer);
            yield return Kit.Frames(3);
            Rendering.BlockTileRenderer.Bits seen = bits();
            Expect.That((seen & both) == both, "the " + Plain(def) + " under construction is drawn joined to " + Joins(seen)
                + "; not to the " + Plain(sides) + " on its " + ((seen & both) == 0 ? "left and right" : (seen & Rendering.BlockTileRenderer.Bits.Left) == 0 ? "left" : "right"));
        }

        /// <summary>The finished tiles' own frames, on the tile layer: open towards the order, or closed.</summary>
        private static IEnumerator SidesOpen(BuildingDef sides, bool open)
        {
            yield return Kit.Frames(5);
            int cell = (int)ScenarioContext.Values["the replaced spot"];
            Grid.CellToXY(cell, out int x, out int y);
            Rendering.BlockTileRenderer renderer = World.Instance.blockTileRenderer;
            Rendering.BlockTileRenderer.Bits left = renderer.GetConnectionBits(x - 1, y, (int)sides.TileLayer);
            Rendering.BlockTileRenderer.Bits right = renderer.GetConnectionBits(x + 1, y, (int)sides.TileLayer);
            Expect.Equal(open, (left & Rendering.BlockTileRenderer.Bits.Right) != 0, "the left " + Plain(sides) + " is drawn open towards the replaced tile");
            Expect.Equal(open, (right & Rendering.BlockTileRenderer.Bits.Left) != 0, "the right " + Plain(sides) + " is drawn open towards the replaced tile");
            left = renderer.GetDecorConnectionBits(x - 1, y, (int)sides.TileLayer);
            right = renderer.GetDecorConnectionBits(x + 1, y, (int)sides.TileLayer);
            Expect.Equal(open, (left & Rendering.BlockTileRenderer.Bits.Right) != 0, "the left " + Plain(sides) + "'s trim runs on over the replaced tile");
            Expect.Equal(open, (right & Rendering.BlockTileRenderer.Bits.Left) != 0, "the right " + Plain(sides) + "'s trim runs on over the replaced tile");
        }

        [Then("the {building} on each side joins the {building} under construction")]
        public static IEnumerator RowJoinsOrder(BuildingDef sides, BuildingDef def) => SidesOpen(sides, true);

        [When("the player cancels the {building} under construction")]
        public static IEnumerator CancelsOrder(BuildingDef def)
        {
            ScenarioContext.Get("the " + Plain(def) + " under construction").Trigger((int)GameHashes.Cancel);
            yield return Kit.Frames(5);
        }

        [Then("the {building} on each side is framed again")]
        public static IEnumerator RowFramedAgain(BuildingDef sides) => SidesOpen(sides, false);

        private static string Joins(Rendering.BlockTileRenderer.Bits bits) => bits == 0 ? "nothing" : bits.ToString();

        // ---------------------------------------------------------------- RoomSeriesColours

        /// <summary>The overlay's legend entry for the room type: its first line is the type's name.</summary>
        private static LegendEntry RoomEntry(List<LegendEntry> legend, string type) =>
            legend.FirstOrDefault(e => e != null && string.Equals(Names.Plain((e.name ?? "").Split('\n')[0]), type, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// The colour the room overlay paints a cell of the lab (the game shades rooms only while the mouse is over the
        /// world, so the virtual mouse rests on the lab), against the legend's entries.
        /// </summary>
        [Then("the room overlay colours the lab as its legend's {string}, unlike a {string}")]
        public static IEnumerator LabColouredAs(string type, string other)
        {
            Vector3 centre = Grid.CellToPosCCC(Lab.Cell(Lab.W / 2, Lab.H / 2), Grid.SceneLayer.Move);
            CameraController cc = CameraController.Instance;
            cc.SnapTo(new Vector3(centre.x, centre.y, cc.transform.position.z), 10f);
            ScenarioContext.OnCleanup(OniProbe.VirtualInput.ReleaseMouse);
            yield return Kit.HoverAt(centre, 10);

            List<LegendEntry> legend = OverlayScreen.Instance.currentModeInfo.mode.GetCustomLegendData() ?? new List<LegendEntry>();
            LegendEntry mine = RoomEntry(legend, type), theirs = RoomEntry(legend, other);
            Expect.That(mine != null && theirs != null, "the room overlay's legend lacks " + (mine == null ? "\"" + type + "\"" : "\"" + other + "\""));
            Func<SimDebugView, int, Color> colour = Expect.NotNull(
                SimDebugView.Instance.getColourFuncs.TryGetValue(OverlayModes.Rooms.ID, out var f) ? f : null, "the room overlay's cell colours");
            int cell = Lab.Cell(Lab.W / 2, Lab.H - 2);
            float end = Time.realtimeSinceStartup + 10f;
            while (!SameColour(colour(SimDebugView.Instance, cell), mine.colour) && Time.realtimeSinceStartup < end) yield return null;
            Color seen = colour(SimDebugView.Instance, cell);
            Expect.That(SameColour(seen, mine.colour), "the room overlay paints the lab " + Rgb(seen) + "; the legend gives " + type + " " + Rgb(mine.colour));
            Expect.That(!SameColour(mine.colour, theirs.colour), "the room overlay gives a " + type + " the same colour as a " + other + ", " + Rgb(mine.colour));
        }
    }
}
