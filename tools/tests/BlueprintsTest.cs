// GravitasToolkit Blueprints, stage A (core, no UI): file format, share text, malformed input, library operations in a
// temporary folder, and capture -> save -> load -> equality on a few buildings spawned next to the camera.
// Run:  <toolbox>\harness\oniprobe.ps1 test tools\tests\BlueprintsTest.cs                       (all parts)
//       <toolbox>\harness\oniprobe.ps1 test tools\tests\BlueprintsTest.cs OniTests.BlueprintsTest.Run format    (no colony changes)
//       ... Run library   (temporary folder under %TEMP%; the real BlueprintLibrary is not touched)
//       ... Run capture   (spawns 3 Tiles and a Signal Switch near the camera, captures them, removes them)
// Never writes into Documents\Klei\OxygenNotIncluded\BlueprintLibrary.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using GravitasToolkit.Features.Blueprints;
using UnityEngine;

namespace OniTests
{
    public static class BlueprintsTest
    {
        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("Blueprints", output);
            GravitasToolkit.Core.Feature feature = Kit.Feature("Blueprints");
            if (!r.Require(feature != null && feature.Active, "feature is active",
                feature == null ? "not registered" : "wanted=" + feature.Wanted + " broken=" + feature.Broken))
            {
                r.Summary();
                yield break;
            }
            string mode = string.IsNullOrEmpty(arg) ? "all" : arg;
            if (mode == "all" || mode == "format")
            {
                FormatTests(r);
            }
            if (mode == "all" || mode == "library")
            {
                LibraryTests(r);
            }
            if (mode == "all" || mode == "capture")
            {
                yield return CaptureTests(r);
            }
            r.Summary();
        }

        // ---- Format and share text ---------------------------------------------------------------------

        private static Blueprint Sample()
        {
            Blueprint bp = new Blueprint
            {
                Name = "Sample",
                Notes = "Line one\nline two",
                Creator = "Tester",
                StartAsteroid = "Terra Asteroid",
                StartAsteroidId = "STRINGS.WORLDS.TERRA.NAME",
                SavedGame = "U60-763796",
                SavedCycle = 141,
                SavedUtc = new System.DateTime(2026, 11, 20, 15, 2, 11, System.DateTimeKind.Utc),
                SavedMod = "GravitasToolkit test",
                Width = 6,
                Height = 4,
            };
            bp.Parts.Add(new BlueprintPart { PrefabId = "Tile", X = 0, Y = 0, Materials = new[] { "SandStone" } });
            bp.Parts.Add(new BlueprintPart { PrefabId = "GasConduitBridge", X = 2, Y = 2, Orientation = Orientation.R90, Materials = new[] { "Granite" } });
            bp.Parts.Add(new BlueprintPart { PrefabId = "GasConduit", X = 3, Y = 3, Materials = new[] { "Granite" }, Connections = 3 });
            bp.Parts.Add(new BlueprintPart
            {
                PrefabId = "BatterySmart", X = 4, Y = 1, Materials = new[] { "Copper" },
                Settings = new Dictionary<string, string> { { "ActivationRange.activate", "20" }, { "ActivationRange.deactivate", "80" } },
            });
            bp.Parts.Add(new BlueprintPart
            {
                PrefabId = "SomeModBuilding", X = 5, Y = 0, Materials = new[] { "Copper" }, Name = "Mini Fridge", Planned = true,
                Width = 1, Height = 2, StoredLayer = BlueprintLayer.Buildings, Dlc = new[] { "DLC3_ID" }, Facade = "Some_Facade",
            });
            bp.ContextPalette = new[] { "SandStone", "Water" };
            bp.ContextCells = new byte[bp.Width * bp.Height];
            for (int i = 0; i < bp.ContextCells.Length; i++)
            {
                bp.ContextCells[i] = Blueprint.NoContext;
            }
            bp.ContextCells[1] = 0;
            bp.ContextCells[bp.Width * 3 + 5] = 1;
            bp.Carried.Add(new CarriedEntry { Layer = BlueprintLayer.GasPipes, X = 3, Y = 3, Element = "Oxygen" });
            bp.Ports.Add(new EdgePort { Layer = BlueprintLayer.GasPipes, X = 3, Y = 3, Side = PortSide.Up, Label = "Oxygen out" });
            return bp;
        }

        private static void FormatTests(Report r)
        {
            Blueprint bp = Sample();
            string json = BlueprintFormat.Serialize(bp);
            r.Info("sample file: " + json.Length + " chars");
            LoadResult back = BlueprintFormat.Parse(json);
            r.Check(back.Ok, "sample parses", back.Error + " " + back.Detail);
            r.Check(back.Ok && back.Blueprint.ContentEquals(bp), "save -> load -> equal");
            r.Equal(0, back.DroppedParts, "nothing dropped");
            r.Check(back.Ok && back.Blueprint.ContextAt(5, 3) == "Water", "context cell read back (top row)");
            r.Check(back.Ok && back.Blueprint.Parts[4].Planned && back.Blueprint.Parts[4].StoredLayer == BlueprintLayer.Buildings, "planned and stored layer kept");

            string text = BlueprintFormat.ToShareText(bp);
            r.Check(text.StartsWith(BlueprintFormat.TextPrefix, StringComparison.Ordinal), "share text has its prefix", text.Substring(0, Math.Min(12, text.Length)));
            r.Info("share text: " + text.Length + " chars");
            LoadResult fromText = BlueprintFormat.FromShareText(text);
            r.Check(fromText.Ok && fromText.Blueprint.ContentEquals(bp), "text round trip equal", fromText.Error + " " + fromText.Detail);
            string wrapped = text.Substring(0, text.Length / 2) + "\r\n  " + text.Substring(text.Length / 2);
            r.Check(BlueprintFormat.FromShareText(wrapped).Ok, "text with a line break inside still reads");
            // A cut text fails either in the inflater (TextDamaged) or as cut-off JSON (NotJson); never as a blueprint.
            LoadError cut = BlueprintFormat.FromShareText(text.Substring(0, text.Length - 9)).Error;
            r.Check(cut == LoadError.TextDamaged || cut == LoadError.NotJson, "cut text is refused", cut.ToString());
            r.Equal(LoadError.NotBlueprintText, BlueprintFormat.FromShareText("hello").Error, "plain text is not blueprint text");
            r.Equal(LoadError.NewerVersion, BlueprintFormat.FromShareText("ONIBP2:AAAA").Error, "newer text version is named");
            r.Equal(LoadError.TooLarge, BlueprintFormat.FromShareText(BlueprintFormat.TextPrefix + Bomb()).Error, "zip bomb stops at the cap");

            r.Equal(LoadError.NotJson, BlueprintFormat.Parse("not json").Error, "not JSON");
            r.Equal(LoadError.NotABlueprint, BlueprintFormat.Parse("{}").Error, "empty object is not a blueprint");
            r.Equal(LoadError.NotABlueprint, BlueprintFormat.Parse("[1,2]").Error, "array is not a blueprint");
            r.Equal(LoadError.NewerVersion, BlueprintFormat.Parse("{\"format\":\"oni-blueprint\",\"version\":2,\"size\":{\"w\":1,\"h\":1}}").Error, "newer major version");
            r.Check(BlueprintFormat.Parse("{\"format\":\"oni-blueprint\",\"version\":1.4,\"size\":{\"w\":1,\"h\":1}}").Ok, "newer minor version reads");
            r.Equal(LoadError.Damaged, BlueprintFormat.Parse("{\"format\":\"oni-blueprint\",\"version\":1,\"size\":{\"w\":0,\"h\":1}}").Error, "zero size");
            r.Equal(LoadError.Damaged, BlueprintFormat.Parse("{\"format\":\"oni-blueprint\",\"version\":1,\"size\":{\"w\":300,\"h\":1}}").Error, "size over 256");
            StringBuilder deep = new StringBuilder("{\"format\":\"oni-blueprint\",\"version\":1,\"size\":{\"w\":1,\"h\":1},\"x\":");
            for (int i = 0; i < 40; i++)
            {
                deep.Append('[');
            }
            r.Equal(LoadError.NotJson, BlueprintFormat.Parse(deep.ToString()).Error, "nesting over the depth limit");
            string mixed = "{\"format\":\"oni-blueprint\",\"version\":1,\"size\":{\"w\":4,\"h\":4},\"parts\":["
                + "{\"id\":\"Tile\",\"x\":0,\"y\":0,\"el\":[\"SandStone\"]},"
                + "{\"id\":\"Tile\",\"x\":9,\"y\":0},"
                + "{\"id\":\"Tile\",\"x\":1.5,\"y\":0},"
                + "{\"x\":1,\"y\":1},"
                + "{\"id\":\"Tile\",\"x\":1,\"y\":0,\"rot\":\"R45\"},"
                + "{\"id\":\"GasConduit\",\"x\":1,\"y\":1,\"conn\":99},"
                + "{\"id\":\"" + new string('a', 300) + "\",\"x\":1,\"y\":1},"
                + "{\"id\":\"Door\",\"x\":2,\"y\":0,\"set\":{\"Door.state\":\"Opened\",\"Bad\":5},\"unknownField\":{\"a\":1}},"
                + "7,null],\"context\":{\"palette\":[\"Water\"],\"rows\":[\"..9.\"]}}";
            LoadResult partial = BlueprintFormat.Parse(mixed);
            r.Check(partial.Ok, "a file with bad parts still loads", partial.Error + " " + partial.Detail);
            r.Equal(2, partial.Ok ? partial.Blueprint.Parts.Count : -1, "the two good parts are kept");
            r.Equal(8, partial.DroppedParts, "the eight bad parts are counted");
            r.Check(partial.Ok && partial.Blueprint.Parts[1].Settings.Count == 1, "a non-string setting is dropped, the other kept");
            r.Check(partial.Ok && partial.Blueprint.ContextCells == null, "a context with a bad symbol is dropped");

            StringBuilder many = new StringBuilder("{\"format\":\"oni-blueprint\",\"version\":1,\"size\":{\"w\":1,\"h\":1},\"parts\":[");
            for (int i = 0; i <= BlueprintFormat.MaxParts; i++)
            {
                many.Append(i == 0 ? "" : ",").Append("{}");
            }
            r.Equal(LoadError.Damaged, BlueprintFormat.Parse(many.Append("]}").ToString()).Error, "over 20000 parts");

            string temp = Path.Combine(Path.GetTempPath(), "gravitastoolkit-bp-header-" + Guid.NewGuid().ToString("N") + BlueprintFormat.FileSuffix);
            try
            {
                File.WriteAllText(temp, json);
                BlueprintHeader header = BlueprintFormat.ReadHeader(temp);
                r.Check(header.Error == LoadError.None && header.Width == 6 && header.Height == 4 && header.PartCount == 5
                    && header.SavedCycle == 141 && header.Creator == "Tester", "streamed header",
                    header.Error + " " + header.Width + "x" + header.Height + " parts=" + header.PartCount + " cycle=" + header.SavedCycle);
            }
            finally
            {
                File.Delete(temp);
            }
        }

        /// <summary>Base64url of 9 MB of zeros, raw-deflated (a few kB of text).</summary>
        private static string Bomb()
        {
            byte[] zeros = new byte[1024 * 1024];
            using (MemoryStream ms = new MemoryStream())
            {
                using (DeflateStream d = new DeflateStream(ms, CompressionMode.Compress, true))
                {
                    for (int i = 0; i < 9; i++)
                    {
                        d.Write(zeros, 0, zeros.Length);
                    }
                }
                return Convert.ToBase64String(ms.ToArray()).Replace('+', '-').Replace('/', '_').TrimEnd('=');
            }
        }

        // ---- Library ----------------------------------------------------------------------------------

        private static void LibraryTests(Report r)
        {
            string root = Path.Combine(Path.GetTempPath(), "gravitastoolkit-bp-library-" + Guid.NewGuid().ToString("N"));
            BlueprintLibrary.UseRootForTests(root);
            int changes = 0;
            System.Action onChanged = () => changes++;
            BlueprintLibrary.Changed += onChanged;
            try
            {
                BlueprintLibrary.Refresh();
                r.Check(Directory.Exists(root), "refresh creates the root");
                LibraryFolder top = BlueprintLibrary.Root;

                r.Equal(LibraryError.EmptyName, BlueprintLibrary.ValidateName("  "), "empty name");
                r.Equal(LibraryError.TooLong, BlueprintLibrary.ValidateName(new string('x', 65)), "long name");
                r.Equal(LibraryError.IllegalCharacter, BlueprintLibrary.ValidateName("a/b"), "slash");
                r.Equal(LibraryError.IllegalCharacter, BlueprintLibrary.ValidateName("a\tb"), "control character");
                r.Equal(LibraryError.EndsWithDotOrSpace, BlueprintLibrary.ValidateName("abc."), "trailing dot");
                r.Equal(LibraryError.ReservedName, BlueprintLibrary.ValidateName("com3"), "device name");
                r.Equal(LibraryError.ReservedName, BlueprintLibrary.ValidateName("NUL.txt"), "device name with extension");
                r.Equal(LibraryError.None, BlueprintLibrary.ValidateName("Plumbing (old)"), "ordinary name");

                r.Check(BlueprintLibrary.CreateFolder(top, "Plumbing", out LibraryFolder plumbing).Ok && plumbing != null, "create folder");
                r.Equal(LibraryError.NameClash, BlueprintLibrary.CreateFolder(top, "PLUMBING", out _).Error, "clash is case-insensitive");
                r.Check(BlueprintLibrary.CreateFolder(top, "Power", out LibraryFolder power).Ok, "second folder");

                Blueprint bp = Sample();
                r.Check(BlueprintLibrary.Save(plumbing, "Lock", bp, out LibraryEntry lockEntry).Ok && lockEntry != null, "save blueprint");
                r.Check(File.Exists(Path.Combine(root, "Plumbing", "Lock" + BlueprintFormat.FileSuffix)), "file is <name>.blueprint.json in the folder");
                r.Equal(LibraryError.NameClash, BlueprintLibrary.Save(plumbing, "lock", bp, out _).Error, "save clash refused");
                BlueprintHeader header = BlueprintLibrary.GetHeader(lockEntry);
                r.Check(header.Width == 6 && header.PartCount == 5, "header from the library");
                LoadResult loaded = BlueprintLibrary.Load(lockEntry);
                r.Check(loaded.Ok && loaded.Blueprint.Name == "Lock", "load takes the file name");

                r.Check(BlueprintLibrary.Rename(lockEntry, "Liquid lock").Ok, "rename blueprint");
                LibraryEntry renamed = BlueprintLibrary.Find("Plumbing/Liquid lock" + BlueprintFormat.FileSuffix) as LibraryEntry;
                r.Check(renamed != null && renamed == lockEntry, "rename keeps the node");
                LoadResult afterRename = renamed != null ? BlueprintFormat.ReadFile(renamed.FullPath) : null;
                r.Check(afterRename != null && afterRename.Ok && afterRename.Blueprint.Name == "Liquid lock", "stored name follows the file name");
                r.Check(BlueprintLibrary.Rename(plumbing, "plumbing").Ok && Directory.Exists(Path.Combine(root, "plumbing")), "case-only folder rename");

                r.Check(BlueprintLibrary.Save(power, "Liquid lock", bp, out LibraryEntry clash).Ok, "same name in another folder is fine");
                r.Check(BlueprintLibrary.Move(renamed, power, out string movedName).Ok && movedName == "Liquid lock (2)", "move clash gets (2)", movedName);
                r.Equal(LibraryError.IntoItself, BlueprintLibrary.Move(power, power, out _).Error, "folder into itself refused");
                r.Equal(LibraryError.NotFound, BlueprintLibrary.Move(top, power, out _).Error, "the root cannot be moved");
                r.Check(BlueprintLibrary.CreateFolder(power, "Inner", out LibraryFolder inner).Ok, "nested folder");
                r.Equal(LibraryError.IntoItself, BlueprintLibrary.Move(power, inner, out _).Error, "folder into its child refused");

                r.Check(BlueprintLibrary.Duplicate(clash, out LibraryEntry copy).Ok && copy != null && copy.Name.EndsWith("(3)", StringComparison.Ordinal),
                    "duplicate gets the next free name", copy == null ? "null" : copy.Name);

                r.Check(BlueprintLibrary.Delete(power, out TrashTicket ticket).Ok && !Directory.Exists(Path.Combine(root, "Power")), "delete folder");
                r.Check(BlueprintLibrary.Find("Power") == null, "deleted folder left the tree");
                r.Check(BlueprintLibrary.Undelete(ticket, out LibraryNode back).Ok && back != null && back.IsFolder
                    && File.Exists(Path.Combine(root, "Power", "Liquid lock" + BlueprintFormat.FileSuffix)), "undo delete restores contents");
                r.Equal(LibraryError.UndoExpired, BlueprintLibrary.Undelete(ticket, out _).Error, "undo only once");

                LibraryEntry victim = BlueprintLibrary.Find("Power/Liquid lock" + BlueprintFormat.FileSuffix) as LibraryEntry;
                r.Check(victim != null && BlueprintLibrary.Delete(victim, out TrashTicket late).Ok, "delete a blueprint");
                BlueprintLibrary.CloseSession();
                r.Check(!Directory.Exists(Path.Combine(root, ".bp-trash")) || Directory.GetFileSystemEntries(Path.Combine(root, ".bp-trash")).Length == 0,
                    "closing the session empties the trash");

                string text = BlueprintLibrary.ExportText(copy, out LibraryResult exported);
                r.Check(exported.Ok && text != null, "export as text");
                r.Check(BlueprintLibrary.ImportText(text, BlueprintLibrary.Root, out LibraryEntry pasted).Ok && pasted != null, "import from text",
                    pasted == null ? "" : pasted.Name);
                r.Equal(LibraryError.TextDamaged, BlueprintLibrary.ImportText(text.Substring(0, 20) + "*", BlueprintLibrary.Root, out _).Error, "damaged text refused");

                File.WriteAllText(Path.Combine(root, "Dropped" + BlueprintFormat.FileSuffix), BlueprintFormat.Serialize(bp));
                File.WriteAllText(Path.Combine(root, "Broken" + BlueprintFormat.FileSuffix), "{ this is not json");
                File.WriteAllText(Path.Combine(root, "notes.txt"), "ignored");
                BlueprintLibrary.Refresh();
                LibraryEntry dropped = BlueprintLibrary.Find("Dropped" + BlueprintFormat.FileSuffix) as LibraryEntry;
                LibraryEntry broken = BlueprintLibrary.Find("Broken" + BlueprintFormat.FileSuffix) as LibraryEntry;
                r.Check(dropped != null && BlueprintLibrary.Load(dropped).Ok, "a file dropped in by hand appears and loads");
                r.Check(broken != null && BlueprintLibrary.Load(broken).Error == LoadError.NotJson, "a broken file is listed with its error");
                r.Check(BlueprintLibrary.Find("notes.txt") == null, "other files are ignored");

                LibraryFolder deep = BlueprintLibrary.Root;
                bool deepOk = true;
                for (int i = 0; i < BlueprintLibrary.MaxDepth && deepOk; i++)
                {
                    deepOk = BlueprintLibrary.CreateFolder(deep, "d" + i, out deep).Ok;
                }
                r.Check(deepOk, "folders nest 8 deep");
                r.Equal(LibraryError.TooDeep, deep != null ? BlueprintLibrary.CreateFolder(deep, "too deep", out _).Error : LibraryError.None, "a ninth level is refused");

                List<LibraryNode> sorted = BlueprintLibrary.Children(BlueprintLibrary.Root, LibrarySort.Name);
                r.Check(sorted.Count > 0 && sorted[0].IsFolder, "folders sort first");
                r.Check(BlueprintLibrary.Search("liquid").Count >= 2, "search finds blueprints in every folder");
                r.Check(changes > 0, "change event raised", changes.ToString());
            }
            finally
            {
                BlueprintLibrary.Changed -= onChanged;
                BlueprintLibrary.UseRootForTests(null);
                try
                {
                    Directory.Delete(root, true);
                }
                catch (Exception e)
                {
                    r.Info("could not remove " + root + ": " + e.Message);
                }
            }
        }

        // ---- Capture ----------------------------------------------------------------------------------

        private static IEnumerator CaptureTests(Report r)
        {
            int near = Kit.CameraCell();
            int first = Kit.FindPlaceableCell("Tile", near);
            List<GameObject> spawned = new List<GameObject>();
            if (!r.Require(Grid.IsValidCell(first), "found a free cell for tiles", "near " + near))
            {
                yield break;
            }
            for (int i = 0; i < 3; i++)
            {
                GameObject tile = Kit.SpawnBuilding("Tile", Grid.OffsetCell(first, i, 0), out string fail);
                if (tile != null)
                {
                    spawned.Add(tile);
                }
                else
                {
                    r.Info("tile " + i + " not spawned: " + fail);
                }
            }
            int switchCell = Kit.FindPlaceableCell("LogicSwitch", Grid.CellAbove(first));
            GameObject sw = Kit.SpawnBuilding("LogicSwitch", switchCell, out string swFail);
            if (sw != null)
            {
                spawned.Add(sw);
            }
            yield return Kit.Frames(5);
            if (!r.Require(spawned.Count >= 2 && sw != null, "spawned tiles and a switch", swFail))
            {
                Cleanup(spawned);
                yield break;
            }
            LogicSwitch logic = sw.GetComponent<LogicSwitch>();
            if (logic.IsSwitchedOn)
            {
                logic.ToggledByPlayer();
            }
            yield return Kit.Frames(2);

            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            foreach (GameObject go in spawned)
            {
                Grid.CellToXY(Grid.PosToCell(go), out int x, out int y);
                minX = Math.Min(minX, x);
                minY = Math.Min(minY, y);
                maxX = Math.Max(maxX, x);
                maxY = Math.Max(maxY, y);
            }
            int world = Grid.WorldIdx[first];
            CaptureResult preview = BlueprintCapture.Preview(world, minX, minY, maxX, maxY);
            CaptureResult capture = BlueprintCapture.Capture(world, minX, minY, maxX, maxY);
            Blueprint bp = capture.Blueprint;
            r.Info("captured " + bp.Width + "x" + bp.Height + ", " + bp.Parts.Count + " parts, cut " + capture.CutByEdge + ", name '" + bp.Name + "'");
            r.Equal(preview.PartCount, capture.PartCount, "preview counts match the capture");
            r.Check(capture.CountByLayer[(int)BlueprintLayer.Tiles] >= spawned.Count - 1, "tiles captured on the Tiles layer");
            BlueprintPart swPart = bp.Parts.Find(p => p.PrefabId == "LogicSwitch");
            r.Check(swPart != null && swPart.Settings != null && swPart.Settings.TryGetValue("LogicSwitch.on", out string on) && on == "0",
                "switch setting captured (off)");
            r.Check(bp.Parts.TrueForAll(p => p.Materials.Length > 0 && p.Materials[0].Length > 0), "every part has a material");
            r.Check(!string.IsNullOrEmpty(bp.SavedGame) && bp.SavedGame.StartsWith("U", StringComparison.Ordinal), "game version recorded", bp.SavedGame);

            LoadResult back = BlueprintFormat.Parse(BlueprintFormat.Serialize(bp));
            r.Check(back.Ok && back.Blueprint.ContentEquals(bp), "capture -> save -> load -> equal");
            LoadResult viaText = BlueprintFormat.FromShareText(BlueprintFormat.ToShareText(bp));
            r.Check(viaText.Ok && viaText.Blueprint.ContentEquals(bp), "capture -> text -> equal");

            BlueprintAnalysis analysis = BlueprintAnalysis.For(bp);
            r.Equal(bp.Parts.Count, analysis.Parts.Count, "every part resolved");
            r.Check(analysis.Parts[0].Def != null, "defs found");
            r.Info("availability lines: " + analysis.Availability.Count + ", unavailable parts: " + analysis.UnavailableCount());
            r.Info("mirror: " + (analysis.MirrorCheck().Feasible ? "possible" : "blocked by " + string.Join(", ", analysis.MirrorCheck().BlockingNames.ToArray())));
            r.Info("materials: " + analysis.MaterialTotals().Count + " rows; flows: power " + analysis.Flows.PowerUsedW + " W used");
            BlueprintDrawing drawing = BlueprintDrawing.For(bp);
            r.Equal(bp.Parts.Count, drawing.Ordered.Count, "one drawable per part");
            bool tileOk = false;
            foreach (Drawable d in drawing.Ordered)
            {
                if (d.Kind == DrawableKind.Tile)
                {
                    tileOk |= d.AtlasItem >= 0;
                }
            }
            r.Check(tileOk, "a tile drawable found its atlas item");

            Blueprint mirrored = BlueprintTransforms.Mirror(bp);
            r.Equal(bp.Parts.Count, mirrored.Parts.Count, "mirror keeps every part");

            Dictionary<string, string> turnOn = new Dictionary<string, string> { { "LogicSwitch.on", "1" } };
            r.Equal(0, SettingsConverters.ApplyAll(sw, turnOn), "settings apply without failure");
            yield return Kit.Frames(2);
            r.Check(logic.IsSwitchedOn, "applied setting turned the switch on");
            r.Check(SettingsConverters.DescribeAll(turnOn).Count == 1, "the setting describes as one line");

            Cleanup(spawned);
        }

        private static void Cleanup(List<GameObject> spawned)
        {
            foreach (GameObject go in spawned)
            {
                if (go != null)
                {
                    Util.KDestroyGameObject(go);
                }
            }
        }
    }
}
