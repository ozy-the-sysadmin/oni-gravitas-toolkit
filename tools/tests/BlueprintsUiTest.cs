// GravitasToolkit Blueprints, stage B (UI): opens the selector through the toolbar entry point, runs library operations
// through the UI layer (BpLibraryOps, the same calls the menus make) in a TEMPORARY library folder, opens a blueprint
// in the viewer, switches layers and tabs, and reads the UI state back.
// Run:  <toolbox>\harness\oniprobe.ps1 test tools\tests\BlueprintsUiTest.cs
//       <toolbox>\harness\oniprobe.ps1 test tools\tests\BlueprintsUiTest.cs OniTests.BlueprintsUiTest.Run selector   (selector only)
//       ... Run viewer    (viewer only)
// Never writes into Documents\Klei\OxygenNotIncluded\BlueprintLibrary (UseRootForTests points it at %TEMP%).
// The viewer's saved geometry (Options.BlueprintsWindow) is restored at the end.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using GravitasToolkit.Features.Blueprints;
using GravitasToolkit.Features.Blueprints.Ui;
using UnityEngine;

namespace OniTests
{
    public static class BlueprintsUiTest
    {
        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("BlueprintsUi", output);
            GravitasToolkit.Core.Feature feature = Kit.Feature("Blueprints");
            if (!r.Require(feature != null && feature.Active, "feature is active"))
            {
                r.Summary();
                yield break;
            }
            string mode = string.IsNullOrEmpty(arg) ? "all" : arg;
            string temp = Path.Combine(Path.GetTempPath(), "GravitasToolkitBpUiTest_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(temp);
            BlueprintsWindowState saved = GravitasToolkit.Core.Options.Instance.BlueprintsWindow;
            GravitasToolkit.Core.Options.Instance.BlueprintsWindow = new BlueprintsWindowState();
            BlueprintLibrary.UseRootForTests(temp);
            try
            {
                r.Check(GameObject.Find("BlueprintsButton") != null, "toolbar button exists at the end of the tool row");
                if (mode == "all" || mode == "selector")
                {
                    yield return Selector(r);
                }
                if (mode == "all" || mode == "viewer")
                {
                    yield return Viewer(r);
                }
            }
            finally
            {
                BpHost.CloseAll();
                BpHost.CreateToolbarButton(ToolMenu.Instance);
                BlueprintLibrary.UseRootForTests(null);
                GravitasToolkit.Core.Options.Instance.BlueprintsWindow = saved;
                try
                {
                    Directory.Delete(temp, true);
                }
                catch (Exception)
                {
                }
            }
            r.Summary();
        }

        private static Blueprint Sample(string name)
        {
            Blueprint bp = new Blueprint { Name = name, Creator = "Tester", Width = 6, Height = 4, SavedCycle = 12 };
            for (int x = 0; x < 6; x++)
            {
                bp.Parts.Add(new BlueprintPart { PrefabId = "Tile", X = x, Y = 0, Materials = new[] { "SandStone" } });
            }
            bp.Parts.Add(new BlueprintPart { PrefabId = "GasConduit", X = 1, Y = 2, Materials = new[] { "Granite" }, Connections = 2 });
            bp.Parts.Add(new BlueprintPart { PrefabId = "GasConduit", X = 2, Y = 2, Materials = new[] { "Granite" }, Connections = 1 });
            bp.Parts.Add(new BlueprintPart { PrefabId = "SomeMissingModBuilding", X = 4, Y = 1, Materials = new[] { "Copper" }, Name = "Mini Fridge", Width = 1, Height = 2 });
            bp.Touch();
            return bp;
        }

        private static IEnumerator Selector(Report r)
        {
            BpHost.ToolbarClicked();
            yield return Kit.Frames(3);
            r.Check(BpHost.SelectorVisible, "toolbar button opens the selector");
            r.Check(PinnedResourcesPanel.Instance == null || PinnedResourcesPanel.Instance.GetComponent<CanvasGroup>()?.alpha == 0f,
                "Resources column hidden while the selector shows");

            LibraryFolder root = BlueprintLibrary.Root;
            LibraryFolder folder = BpLibraryOps.NewFolderIn(root);
            r.Check(folder != null && folder.Name == "New folder", "New folder creates \"New folder\"", folder?.Name);
            r.Check(BpLibraryOps.Rename(folder, "Oxygen", true, out string err), "rename folder", err);
            r.Check(!BpLibraryOps.Rename(folder, "bad:name", false, out err) && !string.IsNullOrEmpty(err), "illegal name refused with a message", err);

            LibraryResult saveResult = BlueprintLibrary.Save(root, "Spom", Sample("Spom"), out LibraryEntry entry);
            r.Check(saveResult.Ok && entry != null, "save sample blueprint", saveResult.Message);
            BpLibraryOps.Move(entry, folder);
            LibraryNode moved = BlueprintLibrary.Find("Oxygen/Spom" + BlueprintFormat.FileSuffix);
            r.Check(moved != null, "move into folder");
            r.Check(BpHost.Expanded.Contains("Oxygen"), "destination folder expanded after the move");
            BpLibraryOps.Duplicate((LibraryEntry)moved);
            r.Check(BlueprintLibrary.Find("Oxygen/Spom (2)" + BlueprintFormat.FileSuffix) != null, "duplicate gets \" (2)\"");
            LibraryNode copy = BlueprintLibrary.Find("Oxygen/Spom (2)" + BlueprintFormat.FileSuffix);
            BpLibraryOps.Delete(copy);
            r.Check(BlueprintLibrary.Find("Oxygen/Spom (2)" + BlueprintFormat.FileSuffix) == null, "delete removes the file");
            BpHost.SelectedPath = moved.RelativePath;
            BpLibraryOps.SelectAndShow(moved);
            yield return Kit.Frames(2);
            List<string> texts = Kit.Texts(BpHost.Selector.gameObject);
            r.Check(texts.Contains("Oxygen") && texts.Contains("Spom"), "tree shows the folder and the blueprint", string.Join("|", texts.ToArray()));
            r.Check(texts.Contains("6×4"), "blueprint row shows its size fact", string.Join("|", texts.ToArray()));

            BpHost.ToolbarClicked();
            yield return Kit.Frames(2);
            r.Check(!BpHost.SelectorVisible && BpHost.Root == null, "toolbar button closes the selector and the overlay is destroyed");
        }

        private static IEnumerator Viewer(Report r)
        {
            LibraryFolder root = BlueprintLibrary.Root;
            BlueprintLibrary.Save(root, "Lock", Sample("Lock"), out LibraryEntry entry);
            BpHost.ShowSelector();
            BpHost.OpenBlueprint(entry);
            yield return Kit.Frames(3);
            BpViewer viewer = BpHost.Viewer;
            r.Check(viewer != null, "blueprint opens in the viewer");
            r.Check(!BpHost.SelectorVisible, "selector hides while the viewer is open");
            if (viewer == null)
            {
                yield break;
            }
            r.Check(viewer.Tab == "details", "opens on Details");
            r.Check(viewer.AllSelected, "All layers selected at first");
            viewer.ToggleLayer(BlueprintLayer.GasPipes);
            r.Check(!viewer.AllSelected && viewer.Selection == BlueprintLayers.Bit(BlueprintLayer.GasPipes), "clicking a layer from All selects only it");
            viewer.ToggleLayer(BlueprintLayer.Tiles);
            r.Check(viewer.Selection == (byte)(BlueprintLayers.Bit(BlueprintLayer.GasPipes) | BlueprintLayers.Bit(BlueprintLayer.Tiles)), "a second click adds a layer");
            viewer.ToggleLayer(BlueprintLayer.Buildings);
            r.Check(viewer.AllSelected, "selecting every layer returns to All");
            foreach (string tab in new[] { "steps", "mats", "place", "details" })
            {
                viewer.SetTab(tab);
                yield return Kit.Frames(1);
                r.Check(viewer.Tab == tab, "tab " + tab);
            }
            List<string> texts = Kit.Texts(viewer.gameObject);
            r.Check(texts.Contains("LOCK"), "title shows the name", string.Join("|", texts.ToArray()));
            r.Check(texts.Exists(t => t.Contains("6 × 4")), "Details shows the size");
            r.Check(texts.Contains("Place"), "Place button label is Place with All");
            viewer.ToggleSideBar(false);
            r.Check(!GravitasToolkit.Core.Options.Instance.BlueprintsWindow.SideBarOpen, "side bar collapses");
            viewer.ToggleSideBar(true);
            BpHost.CloseViewer(true);
            yield return Kit.Frames(2);
            r.Check(BpHost.Viewer == null && BpHost.SelectorVisible, "closing the viewer brings the selector back");
            BpHost.CloseSelector();
        }
    }
}
