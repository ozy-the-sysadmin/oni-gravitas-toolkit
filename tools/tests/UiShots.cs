// Leaves GravitasToolkit windows open for `probe.ps1 send screenshot` (test session 1, 2026-11-22). ';'-separated steps:
//   bp:setup:<x0>,<y0>,<x1>,<y1>  temporary library (Kit.StateDir\bpshots), a capture of that area of world 0 saved as
//                                 "Base/Start room", a small sample "Lock" at the top, selector shown with Base expanded
//   bp:view                       opens "Base/Start room" in the viewer       bp:tab:<steps|mats|place|details>
//   bp:close                      closes the Blueprints windows and points the library back at the real folder
//   opt:open | opt:expand:<FeatureId> | opt:close    the GravitasToolkit options screen (nothing is applied or written)
// Never writes into the real BlueprintLibrary.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using GravitasToolkit.Core;
using GravitasToolkit.Features.Blueprints;
using GravitasToolkit.Features.Blueprints.Ui;

namespace ToolkitTests
{
    public static class UiShots
    {
        private static string Temp => Path.Combine(Kit.StateDir, "bpshots");

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("UiShots " + arg, output);
            foreach (string step in arg.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] p = step.Split(':');
                switch (p[0] + ":" + p[1])
                {
                    case "bp:setup":
                    {
                        if (Directory.Exists(Temp)) Directory.Delete(Temp, true);
                        Directory.CreateDirectory(Temp);
                        BlueprintLibrary.UseRootForTests(Temp);
                        int[] v = Array.ConvertAll(p[2].Split(','), int.Parse);
                        CaptureResult cap = BlueprintCapture.Capture(0, v[0], v[1], v[2], v[3]);
                        r.Info("captured " + cap.Blueprint.Width + "x" + cap.Blueprint.Height + " parts " + cap.PartCount);
                        BlueprintLibrary.CreateFolder(BlueprintLibrary.Root, "Base", out LibraryFolder folder);
                        r.Check(BlueprintLibrary.Save(folder, "Start room", cap.Blueprint, out _).Ok, "saved Start room");
                        Blueprint lockBp = new Blueprint { Name = "Lock", Creator = "Tester", Width = 3, Height = 4, SavedCycle = 1 };
                        for (int x = 0; x < 3; x++)
                        {
                            lockBp.Parts.Add(new BlueprintPart { PrefabId = "Tile", X = x, Y = 0, Materials = new[] { "Granite" } });
                        }
                        lockBp.Parts.Add(new BlueprintPart { PrefabId = "Door", X = 1, Y = 1, Materials = new[] { "Granite" } });
                        lockBp.Touch();
                        BlueprintLibrary.Save(BlueprintLibrary.Root, "Lock", lockBp, out _);
                        BpHost.Expanded.Add("Base");
                        BpHost.ShowSelector();
                        yield return Kit.Frames(5);
                        r.Check(BpHost.SelectorVisible, "selector shown");
                        break;
                    }
                    case "bp:view":
                    {
                        LibraryEntry entry = BlueprintLibrary.Find("Base/Start room" + BlueprintFormat.FileSuffix) as LibraryEntry;
                        if (!r.Check(entry != null, "entry found")) break;
                        BpHost.OpenBlueprint(entry);
                        yield return Kit.Frames(5);
                        r.Check(BpHost.Viewer != null, "viewer open");
                        break;
                    }
                    case "bp:tab":
                        BpHost.Viewer?.SetTab(p[2]);
                        yield return Kit.Frames(3);
                        break;
                    case "bp:close":
                        BpHost.CloseAll();
                        BpHost.CreateToolbarButton(ToolMenu.Instance);
                        BlueprintLibrary.UseRootForTests(null);
                        yield return Kit.Frames(3);
                        break;
                    case "opt:open":
                        OptionsScreenHooks.Open();
                        yield return Kit.Frames(5);
                        r.Check(OptionsScreen.current != null, "options screen open");
                        break;
                    case "opt:expand":
                    {
                        OptionsScreen screen = OptionsScreen.current;
                        var card = screen?.cards.FirstOrDefault(c => c.Entry.Id == p[2]);
                        if (r.Check(card != null, "card " + p[2]))
                        {
                            screen.ToggleExpanded(card);
                            yield return Kit.Frames(3);
                        }
                        break;
                    }
                    case "opt:close":
                        OptionsScreen.current?.screen.Deactivate();
                        yield return Kit.Frames(3);
                        break;
                    default:
                        r.Check(false, "unknown step " + step);
                        break;
                }
            }
            r.Summary();
        }
    }
}
