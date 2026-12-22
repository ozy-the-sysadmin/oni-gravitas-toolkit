// Steps for the settings of the overlay, label and card options (tools/acceptance/): GeyserOverlay, LogicLabels,
// BuildingRanges, DebrisCard, MaterialFinder, Darkness and SweepByType. Each changes one setting as the options screen
// does and reads what the player then sees.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GravitasToolkit.Core;
using GravitasToolkit.Features;
using OniTests.Acceptance;
using UnityEngine;

namespace OniTests
{
    public static class OverlaySettingsSteps
    {
        /// <summary>Sets one setting as the options screen does; put back after the scenario.</summary>
        private static void Set(string option, object value)
        {
            object old = typeof(Options).GetProperty(option).GetValue(Options.Instance);
            ScenarioContext.OnCleanup(() => TestLab.SetOpt(option + "=" + old, null));
            TestLab.SetOpt(option + "=" + value, null);
        }

        // ---------------------------------------------------------------- GeyserOverlay, LogicLabels

        [Given("the Geysers overlay is set to write no names")]
        public static void NoGeyserNames() => Set(nameof(Options.GeyserOverlayNames), false);

        [Then("the Geysers overlay outlines the geyser and writes no name")]
        public static IEnumerator OutlineWithoutName()
        {
            Vector2 at = ScenarioContext.Get("the geyser").transform.GetPosition();
            yield return Wait.Until(() => UnityEngine.Object.FindObjectsOfType<KBatchedAnimController>()
                .Any(k => k.name == "GravitasToolkitGeyserOutline" && Vector2.Distance(k.transform.GetPosition(), at) < 0.5f), 10f, "the geyser's outline");
            Expect.That(OverlayLabel("geyser") == null, "the Geysers overlay still writes a name");
        }

        private static LocText OverlayLabel(string kind)
        {
            string name = kind == "geyser" ? "GravitasToolkitGeyserLabel"
                : kind == "automation" ? "GravitasToolkitLogicLabel"
                : throw new Exception("an overlay label is geyser or automation, not " + kind);
            return OverlayScreen.Instance.powerLabelParent.GetComponentsInChildren<LocText>(false).FirstOrDefault(l => l.gameObject.name == name);
        }

        /// <summary>With the overlay open: its label's size before the change is kept for the Then step.</summary>
        [When("the player sets the {word} overlay's label size to {int} %")]
        public static IEnumerator SetsLabelSize(string kind, int percent)
        {
            LocText label = Expect.NotNull(OverlayLabel(kind), "a label in the overlay");
            ScenarioContext.Values["the overlay label's size"] = label.rectTransform.localScale.y;
            Set(kind == "geyser" ? nameof(Options.GeyserOverlayNameSize) : nameof(Options.LogicLabelsSize), percent);
            yield return Kit.Frames(5);
        }

        [Then("the {word} overlay's labels are {int} % as large as before")]
        public static void LabelsAsLarge(string kind, int percent)
        {
            float before = (float)ScenarioContext.Values["the overlay label's size"];
            float now = Expect.NotNull(OverlayLabel(kind), "a label in the overlay").rectTransform.localScale.y;
            Expect.That(Mathf.Abs(now / before - percent / 100f) < 0.02f, "the label is " + (100f * now / before).ToString("0") + " % as large as before");
        }

        // ---------------------------------------------------------------- BuildingRanges

        [Given("building ranges are set to show only while placing")]
        public static void RangesOnlyWhilePlacing() => Set(nameof(Options.BuildingRangesSelected), false);

        [Then("the selected {building} shows no area")]
        public static void SelectedShowsNoArea(BuildingDef def)
        {
            GameObject go = ScenarioContext.Get("the " + Names.Plain(def.Name));
            Expect.That(Kit.Selected == go, "the " + Names.Plain(def.Name) + " is not selected");
            Expect.That(go.GetComponent<RangeVisualizer>() == null, "the selected " + Names.Plain(def.Name) + " shows an area");
        }

        [When("the player takes a {building} in hand to place it")]
        public static IEnumerator TakesInHand(BuildingDef def)
        {
            ScenarioContext.OnCleanup(() => SelectTool.Instance.Activate());
            BuildTool.Instance.Activate(def, def.DefaultElements());
            yield return Kit.Frames(5);
        }

        [Then("the {building} in hand shows the area it will act on")]
        public static void InHandShowsArea(BuildingDef def)
        {
            GameObject preview = Expect.NotNull(BuildTool.Instance.visualizer, "a " + Names.Plain(def.Name) + " in hand");
            Expect.That(preview.GetComponent<RangeVisualizer>() != null, "the " + Names.Plain(def.Name) + " in hand shows no area");
        }

        // ---------------------------------------------------------------- DebrisCard

        private static readonly SimHashes[] LooseKinds =
        {
            SimHashes.SandStone, SimHashes.Dirt, SimHashes.Cuprite, SimHashes.Algae, SimHashes.Carbon, SimHashes.Sand, SimHashes.Granite, SimHashes.IgneousRock,
        };

        /// <summary>On the cell "the player points at the loose items" points at.</summary>
        [Given("{int} kinds of loose items piled on one cell of the lab")]
        public static IEnumerator PiledKinds(int kinds)
        {
            ScenarioContext.SetupOnly("dropping items");
            if (kinds > LooseKinds.Length) throw new Exception("at most " + LooseKinds.Length + " kinds of loose items");
            int cell = Lab.NextFloorCell(1);
            ScenarioContext.Values["the loose items' cell"] = cell;
            foreach (SimHashes id in LooseKinds.Take(kinds))
            {
                Element element = ElementLoader.FindElementByHash(id);
                ScenarioContext.Add("the loose " + Names.Plain(element.name),
                    element.substance.SpawnResource(Grid.CellToPosCCC(cell, Grid.SceneLayer.Ore), 10f, 293f, byte.MaxValue, 0, prevent_merge: true));
            }
            yield return Kit.Frames(5);
        }

        [Given("the compact hover card is set to at most {int} rows")]
        public static void CardRows(int rows) => Set(nameof(Options.DebrisCardMaxRows), rows);

        [Then("the compact hover card lists {int} rows and counts the rest")]
        public static IEnumerator CardListsRows(int rows)
        {
            DebrisCard card = DebrisCard.instance;
            Func<bool> cut = () => card.rows.Count > rows
                && Kit.HoverText().Contains(string.Format(DebrisCard.MoreRowsFormat, card.rows.Count - rows));
            float end = Time.realtimeSinceStartup + 10f;
            while (!cut() && Time.realtimeSinceStartup < end) yield return null;
            Expect.That(cut(), "the hover card counts no rows left out after " + rows + "; it reads: " + Kit.HoverText().Replace("\n", " / "));
            // Column 1 is the row's name; the line that counts the rest has one too.
            int names = card.placed.Count(p => p.column == 1);
            Expect.That(names == rows + 1, "the card lists " + (names - 1) + " rows");
        }

        // ---------------------------------------------------------------- MaterialFinder

        [Given("the material finder's highlight is set to steady")]
        public static void SteadyHighlight() => Set(nameof(Options.MaterialFinderSteady), true);

        /// <summary>Sampled over more than one beat of the pulse (0.8 s).</summary>
        [Then("the Materials overlay's highlight does not pulse")]
        public static IEnumerator DoesNotPulse()
        {
            Color highlight = MaterialFinder.highlightPulse, cells = MaterialFinder.cellPulse;
            float end = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                Expect.That(MaterialFinder.highlightPulse == highlight && MaterialFinder.cellPulse == cells, "the highlight's colour changes");
            }
        }

        // ---------------------------------------------------------------- Darkness

        private const string LitBefore = "the lit cells' brightness before";

        private static float LitBrightness()
        {
            DrawnFrame frame = ViewSteps.Frame();
            int lamp = Grid.PosToCell(ScenarioContext.Get("the Lamp"));
            List<int> lit = Enumerable.Range(1, Lab.W - 2).SelectMany(x => Enumerable.Range(1, Lab.H - 2).Select(y => Lab.Cell(x, y)))
                .Where(c => c != lamp && c != Grid.CellAbove(lamp) && frame.Visible(c) && Grid.LightIntensity[c] >= 400).ToList();
            Expect.That(lit.Count >= 4, "only " + lit.Count + " cell(s) of the lab get 400 lux or more from the Lamp: is it on?");
            return lit.Average(c => frame.Brightness(c));
        }

        [When("the player raises the light for full brightness to {int} lux and looks again")]
        public static IEnumerator RaisesFullLux(int lux)
        {
            ScenarioContext.Values[LitBefore] = LitBrightness();
            Set(nameof(Options.DarknessFullLux), lux);
            yield return ViewSteps.LooksAtLab();
        }

        [Then("the lab's lit cells are drawn at least {int} % darker than before")]
        public static void LitCellsDarker(int percent)
        {
            float before = (float)ScenarioContext.Values[LitBefore], now = LitBrightness();
            string seen = "the lit cells are drawn at " + now.ToString("0.0") + " after " + before.ToString("0.0") + " (0-255)";
            ScenarioContext.Note(seen);
            Expect.That(now <= before * (1f - percent / 100f), seen);
        }

        // ---------------------------------------------------------------- SweepByType

        [Given("the Sweep tool's filter is set to open with {word} ticked")]
        public static void FilterOpensWith(string start)
        {
            Set(nameof(Options.SweepByTypeStart), start == "everything" ? SweepFilterStart.Everything
                : start == "nothing" ? SweepFilterStart.Nothing
                : throw new Exception("the filter opens with everything or nothing ticked, not " + start));
            ScenarioContext.OnCleanup(() =>
            {
                SweepByType.sweepAll = true;
                SweepByType.recheckAll = false;
                SweepByType.titleDirty = true;
                SelectTool.Instance.Activate();
            });
        }

        private static IEnumerator OpenSweepTool()
        {
            SelectTool.Instance.Activate();
            yield return Kit.Frames(2);
            ClearTool.Instance.Activate();
            yield return Kit.Frames(10);
            Expect.That(SweepByType.panel != null && SweepByType.panel.activeInHierarchy, "the Sweep tool shows no filter panel");
        }

        private static IEnumerator SweepFloor()
        {
            for (int x = 1; x <= Lab.W - 2; x++) ClearTool.Instance.OnDragTool(Lab.Cell(x, 1), 0);
            yield return Kit.Frames(3);
        }

        [When("the player puts the Sweep tool away, takes it again and sweeps the lab floor")]
        public static IEnumerator SweepsAgain()
        {
            yield return OpenSweepTool();
            yield return SweepFloor();
        }

        [When("the player opens the Sweep tool, ticks only {element} and sweeps the lab floor")]
        public static IEnumerator SweepsOnly(Element element)
        {
            yield return OpenSweepTool();
            TreeFilterableSideScreen screen = SweepByType.screen;
            TreeFilterableSideScreenElement box = screen.tagRowMap.Values.SelectMany(r => r.rowElements)
                .FirstOrDefault(e => e != null && e.GetElementTag() == element.tag);
            Expect.That(box != null, "the filter has no " + Names.Plain(element.name) + " row");
            Expect.That(!screen.IsTagAllowed(element.tag), Names.Plain(element.name) + " is ticked as the tool opens");
            box.CheckBoxClicked();
            yield return SweepFloor();
        }
    }
}
