// Steps for the specs of Blueprints, the frame rate meter (PerfMonitor) and Dupe Life's Social need, grief and memorials
// (tools/acceptance/Blueprints.feature, PerfMonitor.feature, DupeLifeSocialNeed.feature, DupeLifeGrief.feature). They
// drive the mod's own windows and tools as a click on them does: the capture tool by a drag of the virtual mouse, the
// blueprint viewer's buttons, the placement tool by the virtual mouse and the game's rotate key, the meter by a click.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using GravitasToolkit.Core;
using GravitasToolkit.Features.Blueprints;
using GravitasToolkit.Features.Blueprints.Ui;
using GravitasToolkit.Features.DupeLife;
using GravitasToolkit.Features.DupeLife.Events;
using GravitasToolkit.Features.DupeLife.Life;
using GravitasToolkit.Features.DupeLife.Social;
using GravitasToolkit.Features.PerfMonitor;
using OniKit.Ui;
using OniTests.Acceptance;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace OniTests
{
    public static class BlueprintPerfLifeSteps
    {
        private static string Plain(BuildingDef def) => Names.Plain(def.Name);

        private static string Plain(Element element) => Names.Plain(element.name);

        /// <summary>Centres the camera on a lab cell at a fixed zoom, so the virtual mouse's world clicks land on screen.</summary>
        private static void LookAt(int cell)
        {
            CameraController cc = CameraController.Instance;
            Vector3 p = Grid.CellToPosCCC(cell, Grid.SceneLayer.Move);
            cc.SnapTo(new Vector3(p.x, p.y, cc.transform.position.z), 12f);
        }

        private static bool HasDigit(string s) => !string.IsNullOrEmpty(s) && s.Any(char.IsDigit);

        // ================================================================ Blueprints

        private const string LibraryKey = "bpl.library";

        /// <summary>
        /// The blueprint library pointed at a new folder in the instance's own state folder (the harness's run, never the
        /// player's Documents\Klei\...\BlueprintLibrary), deleted after the scenario with the library pointed back.
        /// The Blueprints windows' session state (selection, expanded folders, Place tab switches) is put back too.
        /// </summary>
        [Given("an empty blueprint library")]
        public static void EmptyLibrary()
        {
            ScenarioContext.SetupOnly("pointing the blueprint library at a test folder");
            if (ScenarioContext.Values.ContainsKey(LibraryKey)) return;
            string dir = Path.Combine(Kit.StateDir, "acceptance-blueprints-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            string real = Path.GetFullPath(Path.Combine(Util.RootFolder(), BlueprintLibrary.FolderName));
            Expect.That(!Path.GetFullPath(dir).StartsWith(real, StringComparison.OrdinalIgnoreCase), "the test library would sit inside the player's library");
            Directory.CreateDirectory(dir);
            string selected = BpHost.SelectedPath;
            var expanded = new List<string>(BpHost.Expanded);
            BpPlaceOptions o = BpHost.PlaceOptions;
            bool apply = o.ApplySettings, dig = o.DigOpenSpace, outline = o.OutlineOnly, mirror = o.Mirror, keep = o.KeepPlacing;
            BpHost.SelectedPath = null;
            BlueprintLibrary.UseRootForTests(dir);
            ScenarioContext.Values[LibraryKey] = dir;
            ScenarioContext.OnCleanup(() =>
            {
                CloseBlueprintWindows();
                BlueprintLibrary.UseRootForTests(null);
                BpHost.SelectedPath = selected;
                BpHost.Expanded.Clear();
                foreach (string e in expanded) BpHost.Expanded.Add(e);
                o.ApplySettings = apply;
                o.DigOpenSpace = dig;
                o.OutlineOnly = outline;
                o.Mirror = mirror;
                o.KeepPlacing = keep;
                try { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
                catch (Exception e) { ScenarioContext.Note("could not delete the test library " + dir + ": " + e.Message); }
            });
            ScenarioContext.Note("blueprint library at " + dir);
        }

        /// <summary>Stops placing or capturing and closes the dialog, the viewer and the selector, leaving the toolbar button.</summary>
        private static void CloseBlueprintWindows()
        {
            try
            {
                BlueprintPlacer.Instance.Cancel();
                if (BpCaptureTool.IsActive && SelectTool.Instance != null) SelectTool.Instance.Activate();
                if (BpHost.DialogOpen) BpHost.Dialog.Close();
                if (BpHost.ViewerOpen) BpHost.CloseViewer(false);
                if (BpHost.SelectorVisible) BpHost.CloseSelector();
                BpHost.ClearStatus();
            }
            catch (Exception e)
            {
                ScenarioContext.Note("closing the Blueprints windows: " + e.Message);
            }
        }

        private static string LibraryDir() =>
            ScenarioContext.Values.TryGetValue(LibraryKey, out object d) ? (string)d : throw new Exception("no test library: \"Given an empty blueprint library\" first");

        /// <summary>Makes an element known to the colony for the scenario, as finding it would; taken back after when it was not.</summary>
        private static void DiscoverForScenario(Tag tag)
        {
            DiscoveredResources found = DiscoveredResources.Instance;
            if (found.IsDiscovered(tag)) return;
            var categoriesBefore = new HashSet<Tag>(found.DiscoveredCategories.Keys);
            found.Discover(tag);
            ScenarioContext.OnCleanup(() =>
            {
                found.Discovered.Remove(tag);
                found.newDiscoveries.Remove(tag);
                foreach (Tag category in found.DiscoveredCategories.Keys.ToList())
                {
                    found.DiscoveredCategories[category].Remove(tag);
                    if (found.DiscoveredCategories[category].Count == 0 && !categoriesBefore.Contains(category)) found.DiscoveredCategories.Remove(category);
                }
            });
        }

        /// <summary>
        /// A blueprint file written into the test library, as a capture or a shared file would bring it. Table columns:
        /// part (the building's name), x and y (its origin cell, 0,0 the blueprint's bottom left), material, and an
        /// optional settings column of "key=value" pairs separated by ";" (the file's keys, such as Capacity.max=500).
        /// The materials become known to the colony for the scenario.
        /// </summary>
        [Given("a blueprint {string} of {int} by {int} cells in the library:")]
        public static void BlueprintInLibrary(string name, int w, int h, DataTable table)
        {
            ScenarioContext.SetupOnly("writing a blueprint file");
            LibraryDir();
            var bp = new Blueprint { Name = name, Creator = "Acceptance", Width = w, Height = h, SavedCycle = GameClock.Instance.GetCycle() };
            foreach (Dictionary<string, string> row in table.Records())
            {
                BuildingDef def = Names.Building(row["part"]);
                Element material = Names.Element(row["material"]);
                DiscoverForScenario(material.tag);
                var part = new BlueprintPart
                {
                    PrefabId = def.PrefabID,
                    X = int.Parse(row["x"], CultureInfo.InvariantCulture),
                    Y = int.Parse(row["y"], CultureInfo.InvariantCulture),
                    Materials = new[] { material.tag.Name },
                };
                if (row.TryGetValue("settings", out string settings) && !string.IsNullOrWhiteSpace(settings))
                {
                    part.Settings = new Dictionary<string, string>();
                    foreach (string pair in settings.Split(';'))
                    {
                        int eq = pair.IndexOf('=');
                        if (eq > 0) part.Settings[pair.Substring(0, eq).Trim()] = pair.Substring(eq + 1).Trim();
                    }
                }
                bp.Parts.Add(part);
            }
            LibraryResult saved = BlueprintLibrary.Save(BlueprintLibrary.Root, name, bp, out LibraryEntry entry);
            Expect.That(saved.Ok && entry != null, "the blueprint \"" + name + "\" was not written: " + saved.Error + " " + saved.Detail);
        }

        private static LibraryEntry Entry(string name)
        {
            BlueprintLibrary.Refresh();
            return BlueprintLibrary.Find(name + BlueprintFormat.FileSuffix) as LibraryEntry;
        }

        // ---------------------------------------------------------------- capture

        /// <summary>
        /// The selector's Capture button (BpHost.StartCapture), a drag of the virtual mouse from the lab's bottom-left
        /// inside cell to its top-right one, then Save in the window the capture opens in, and the Save dialog: the name
        /// typed in its name field, and its Save button.
        /// </summary>
        [When("the player captures the lab with the Blueprints tool and saves it as {string}")]
        public static IEnumerator CapturesTheLab(string name)
        {
            LibraryDir();
            ScenarioContext.OnCleanup(OniProbe.VirtualInput.ReleaseAll);
            int from = Lab.Cell(1, 1), to = Lab.Cell(Lab.W - 2, Lab.H - 2);
            LookAt(Lab.Cell(Lab.W / 2, Lab.H / 2));
            yield return Kit.Frames(3);
            BpHost.StartCapture();
            yield return Kit.Frames(3);
            Expect.That(BpCaptureTool.IsActive, "the Blueprints capture tool did not start (active tool: "
                + (PlayerController.Instance.ActiveTool == null ? "none" : PlayerController.Instance.ActiveTool.name) + "; status: " + BpHost.StatusText + ")");
            int mid = Lab.Cell(Lab.W / 2, Lab.H / 2);
            yield return OniProbe.VirtualInput.RunSequence(new[]
            {
                "cell:" + from, "wait:3", "down:Mouse0", "wait:3", "cell:" + mid, "wait:3", "cell:" + to, "wait:3", "up:Mouse0", "wait:3", "release",
            }, new System.Text.StringBuilder());
            yield return Wait.Until(() => BpHost.ViewerOpen, 5f, "the captured blueprint's window (the capture tool's card says: "
                + (BpCaptureTool.Instance != null ? BpCaptureTool.Instance.NoticeLine ?? "nothing" : "no tool") + ")");
            Button("Save").Press();
            yield return Wait.Until(() => BpHost.DialogOpen, 5f, "the Save dialog");
            BpDialog dialog = BpHost.Dialog;
            TMP_InputField field = Expect.NotNull(dialog.Body.GetComponentsInChildren<TMP_InputField>(true).FirstOrDefault(), "a name field in the Save dialog");
            field.text = name;
            yield return Kit.Frames(2);
            UiButton save = dialog.Footer.GetComponentsInChildren<UiButton>(true).FirstOrDefault(b => b.Label != null && b.Label.text == BlueprintsUiText.Save);
            Expect.That(save != null, "the Save dialog has no Save button: " + string.Join(" | ", Kit.Texts(dialog.Footer.gameObject).ToArray()));
            Expect.That(!save.Disabled, "the Save button is disabled: " + string.Join(" | ", Kit.Texts(dialog.Body.gameObject).ToArray()));
            save.Press();
            yield return Wait.Until(() => !BpHost.DialogOpen, 5f, "the Save dialog to close");
        }

        /// <summary>A button of the blueprint's window by its text.</summary>
        private static UiButton Button(string text)
        {
            UiButton[] all = BpHost.Viewer.GetComponentsInChildren<UiButton>();
            UiButton button = all.FirstOrDefault(b => b.Label != null && b.Label.text == text);
            Expect.That(button != null, "the blueprint's window has no " + text + " button: " + string.Join(" | ", Kit.Texts(BpHost.Viewer.gameObject).ToArray()));
            Expect.That(!button.Disabled, "the " + text + " button is disabled");
            return button;
        }

        /// <summary>A virtual input position over a cell of the drawing in the blueprint's window.</summary>
        private static string OnDrawing(float x, float y)
        {
            BpViewer v = BpHost.Viewer;
            Rect r = v.viewport.rect;
            Vector3 world = v.viewport.TransformPoint(new Vector3(r.xMin + v.ox + (x + 0.5f) * v.cs, r.yMax - v.oy - (v.Blueprint.Height - y - 0.5f) * v.cs));
            Vector2 p = OniProbe.Coords.ToTopLeft(RectTransformUtility.WorldToScreenPoint(v.viewport.GetComponentInParent<Canvas>().worldCamera, world));
            return "move:" + p.x.ToString("F1", CultureInfo.InvariantCulture) + ":" + p.y.ToString("F1", CultureInfo.InvariantCulture);
        }

        /// <summary>Opens the blueprint, presses Edit, drags the virtual mouse over the cells of the drawing, presses Save.</summary>
        [When("the player opens the blueprint {string}, presses Edit, drags from cell {int}, {int} to cell {int}, {int} and saves")]
        public static IEnumerator RemovesParts(string name, int x0, int y0, int x1, int y1)
        {
            ScenarioContext.OnCleanup(OniProbe.VirtualInput.ReleaseAll);
            BpHost.OpenBlueprint(Entry(name));
            yield return Wait.Until(() => BpHost.ViewerOpen, 5f, "the blueprint's window");
            yield return Kit.Frames(3);
            Button("Edit").Press();
            yield return Kit.Frames(3);
            yield return OniProbe.VirtualInput.RunSequence(new[]
            {
                OnDrawing(x0, y0), "wait:3", "down:Mouse0", "wait:3", OnDrawing((x0 + x1) / 2f, (y0 + y1) / 2f), "wait:3", OnDrawing(x1, y1), "wait:3", "up:Mouse0", "wait:3", "release",
            }, new System.Text.StringBuilder());
            Button("Save").Press();
            yield return Kit.Frames(3);
        }

        private const string WorldKey = "bpl.world";
        private const string BuildingsKey = "bpl.buildings";

        /// <summary>A button of the edit room's bar by its object name.</summary>
        private static UiButton RoomButton(string name)
        {
            UiButton button = Resources.FindObjectsOfTypeAll<UiButton>().FirstOrDefault(b => b.name == name && b.gameObject.activeInHierarchy
                && b.GetComponentsInParent<Transform>().Any(t => t.name == "BlueprintsRoom"));
            Expect.That(button != null, "the edit room has no " + name + " button");
            Expect.That(!button.Disabled, "the edit room's " + name + " button is disabled");
            return button;
        }

        [When("the player opens the blueprint {string} in the edit room")]
        public static IEnumerator OpensRoom(string name)
        {
            ScenarioContext.OnCleanup(() => BpEditRoom.Current?.Leave());
            ScenarioContext.Values[WorldKey] = ClusterManager.Instance.activeWorldId;
            ScenarioContext.Values[BuildingsKey] = Components.BuildingCompletes.Count;
            BpHost.OpenBlueprint(Entry(name));
            yield return Wait.Until(() => BpHost.ViewerOpen, 5f, "the blueprint's window");
            yield return Kit.Frames(3);
            int parts = BpHost.Viewer.Blueprint.Parts.Count;
            Button("Edit").Press();
            yield return Wait.Until(() => BpEditRoom.Ready, 10f, "the edit room");
            Expect.Equal(parts, BpEditRoom.Current.State.Parts.Count, "the parts standing in the edit room");
        }

        /// <summary>A drag of the virtual mouse over the room, the cells counted from the blueprint's own corner.</summary>
        [When("the player drags the room's Remove tool from cell {int}, {int} to cell {int}, {int}")]
        public static IEnumerator RemovesInRoom(int x0, int y0, int x1, int y1)
        {
            ScenarioContext.OnCleanup(OniProbe.VirtualInput.ReleaseAll);
            int[] cells = Components.BuildingCompletes.Items.Select(b => Grid.PosToCell(b)).Where(BpEditRoom.Current.Holds).ToArray();
            int left = cells.Min(Grid.CellColumn);
            int bottom = cells.Min(Grid.CellRow);
            RoomButton("Remove").Press();
            yield return Kit.Frames(3);
            yield return OniProbe.VirtualInput.RunSequence(new[]
            {
                "cell:" + Grid.XYToCell(left + x0, bottom + y0), "wait:3", "down:Mouse0", "wait:3", "cell:" + Grid.XYToCell(left + x1, bottom + y1), "wait:5", "up:Mouse0", "wait:5", "release",
            }, new System.Text.StringBuilder());
            yield return Wait.Until(() => !BpEditRoom.Current.Working && BpEditRoom.Current.CanUndo, 5f, "the parts to go");
        }

        [When("the player saves the edit room")]
        public static IEnumerator SavesRoom()
        {
            RoomButton("Save").Press();
            yield return Wait.Until(() => !BpEditRoom.IsOpen, 10f, "the edit room to close");
            yield return Kit.Frames(5);
        }

        [Then("the colony is shown again and nothing of the room is left")]
        public static void ColonyBack()
        {
            Expect.Equal((int)ScenarioContext.Values[WorldKey], ClusterManager.Instance.activeWorldId, "the world on screen");
            Expect.Equal((int)ScenarioContext.Values[BuildingsKey], Components.BuildingCompletes.Count, "the colony's buildings");
            Expect.That(!SaveGame.Instance.GetComponentsInChildren<BpRoomEntity>(true).Any() && UnityEngine.Object.FindObjectsOfType<BpRoomEntity>().Length == 0, "the edit room's world is still there");
        }

        [Then("the blueprint file {string} is {int} by {int} cells and holds only a {building}")]
        public static void FileHoldsOnly(string name, int w, int h, BuildingDef def)
        {
            LoadResult loaded = BlueprintLibrary.Load(Expect.NotNull(Entry(name), "the blueprint " + name));
            Expect.That(loaded.Ok, "the blueprint file \"" + name + "\" does not load: " + loaded.Error + " " + loaded.Detail);
            Expect.Equal(def.PrefabID, string.Join(", ", loaded.Blueprint.Parts.Select(p => p.PrefabId).ToArray()), "the parts of the blueprint");
            Expect.Equal(w + "x" + h, loaded.Blueprint.Width + "x" + loaded.Blueprint.Height, "the blueprint's size");
        }

        [Then("the blueprint file {string} holds a {building}")]
        public static void FileHolds(string name, BuildingDef def)
        {
            LibraryEntry entry = Entry(name);
            Expect.That(entry != null, "the library has no blueprint \"" + name + "\"; files: "
                + string.Join(", ", Directory.GetFiles(LibraryDir(), "*", SearchOption.AllDirectories).Select(Path.GetFileName).ToArray()));
            string path = entry.FullPath;
            Expect.That(File.Exists(path) && Path.GetFullPath(path).StartsWith(Path.GetFullPath(LibraryDir()), StringComparison.OrdinalIgnoreCase),
                "the blueprint \"" + name + "\" is not a file in the library folder (" + path + ")");
            LoadResult loaded = BlueprintLibrary.Load(entry);
            Expect.That(loaded.Ok, "the blueprint file \"" + name + "\" does not load: " + loaded.Error + " " + loaded.Detail);
            Expect.That(loaded.Blueprint.Parts.Any(p => p.PrefabId == def.PrefabID), "the blueprint \"" + name + "\" (" + loaded.Blueprint.Width + "x"
                + loaded.Blueprint.Height + ") holds no " + Plain(def) + "; it holds "
                + string.Join(", ", loaded.Blueprint.Parts.Select(p => p.PrefabId).Distinct().ToArray()));
        }

        // ---------------------------------------------------------------- placing

        [When("the player places the blueprint {string} at {int} cell(s) along the lab floor")]
        public static IEnumerator Places(string name, int x) => Place(name, x, false, false, null, null);

        [When("the player places the blueprint {string} at {int} cell(s) along the lab floor, mirrored with the rotate key")]
        public static IEnumerator PlacesMirrored(string name, int x) => Place(name, x, true, false, null, null);

        [When("the player places the blueprint {string} at {int} cell(s) along the lab floor with Dig open space switched on")]
        public static IEnumerator PlacesDigging(string name, int x) => Place(name, x, false, true, null, null);

        [When("the player places the blueprint {string} at {int} cell(s) along the lab floor with {element} swapped for {element} in its Materials tab")]
        public static IEnumerator PlacesSwapped(string name, int x, Element from, Element to) => Place(name, x, false, false, from, to);

        /// <summary>
        /// Opens the blueprint in the viewer (a click on its row in the selector), sets the Place tab's switches and the
        /// Materials tab's swap as their own click handlers do, presses Place, moves the virtual mouse so the blueprint's
        /// bottom-left cell sits <paramref name="x"/> cells along the lab floor (the cursor holds the blueprint's centre
        /// cell, PlacementPlan.OriginFor), presses the game's rotate key when asked, and clicks.
        /// </summary>
        private static IEnumerator Place(string name, int x, bool mirror, bool dig, Element from, Element to)
        {
            LibraryEntry entry = Entry(name);
            Expect.That(entry != null, "the library has no blueprint \"" + name + "\"");
            ScenarioContext.OnCleanup(OniProbe.VirtualInput.ReleaseAll);
            ScenarioContext.OnCleanup(RemoveLabOrders);
            BpPlaceOptions o = BpHost.PlaceOptions;
            o.ApplySettings = true;
            o.DigOpenSpace = dig;
            o.OutlineOnly = false;
            o.Mirror = false;
            o.KeepPlacing = false;
            BpHost.OpenBlueprint(entry);
            yield return Kit.Frames(5);
            BpViewer viewer = BpHost.Viewer;
            Expect.That(viewer != null, "the blueprint \"" + name + "\" does not open in the viewer (status: " + BpHost.StatusText + ")");
            if (from != null)
            {
                Expect.That(viewer.Blueprint.Parts.Any(p => p.Materials.Contains(from.tag.Name)), "the blueprint \"" + name + "\" uses no " + Plain(from));
                viewer.Materials.Swaps[from.tag.Name] = to.tag;
                viewer.PlacementChanged();
            }
            int cx = x + viewer.Blueprint.Width / 2, cy = 1 + viewer.Blueprint.Height / 2;
            int cursor = Lab.Cell(cx, cy);
            LookAt(cursor);
            yield return Kit.Frames(3);
            viewer.placeButton.Press();
            yield return Kit.Frames(3);
            BlueprintPlacer placer = BlueprintPlacement.Placer;
            Expect.That(placer != null && placer.IsPlacing, "pressing Place did not start placing the blueprint" + (viewer != null && viewer.PlaceError != null ? ": " + viewer.PlaceError : ""));
            Vector3 at = Grid.CellToPosCCC(cursor, Grid.SceneLayer.Move);
            yield return Kit.HoverAt(at);
            if (mirror)
            {
                string key = RotateKey();
                yield return Kit.PressKey(key);
                yield return Kit.Frames(3);
                Expect.That(placer.mirrored, "the rotate key (" + key + ") did not mirror the blueprint while placing it");
            }
            yield return Kit.ClickWorld(at);
            yield return Kit.Frames(10);
            Expect.That(!placer.IsPlacing, "the click did not place the blueprint (still placing; the cursor card says: "
                + string.Join(" | ", placer.HoverText.Take(placer.HoverCount).ToArray()) + ")");
            PlacementResult result = BpHost.LastResult;
            ScenarioContext.Note("placed \"" + name + "\": " + (result == null ? "no result" : result.Placed + " ordered, " + result.Blocked + " blocked, "
                + result.SkippedAlreadyThere + " already there, " + result.ToDig + " to dig"));
        }

        /// <summary>The key bound to the game's Rotate Building action (O unless the player changed it), as a Unity key name.</summary>
        private static string RotateKey()
        {
            foreach (BindingEntry b in GameInputMapping.KeyBindings)
                if (b.mAction == global::Action.RotateBuilding && b.mModifier == Modifier.None && b.mKeyCode != KKeyCode.None) return b.mKeyCode.ToString();
            return "O";
        }

        /// <summary>Cancels every construction order and dig order left in the lab (a placement's), as the Cancel tool does.</summary>
        private static void RemoveLabOrders()
        {
            if (!Lab.Exists) return;
            var seen = new HashSet<GameObject>();
            for (int y = 0; y < Lab.H; y++)
                for (int x = 0; x < Lab.W; x++)
                {
                    int cell = Lab.Cell(x, y);
                    for (int layer = 0; layer < (int)ObjectLayer.NumLayers; layer++)
                    {
                        GameObject go = Grid.Objects[cell, layer];
                        if (go == null || !seen.Add(go)) continue;
                        if (go.GetComponent<Constructable>() != null || layer == (int)ObjectLayer.DigPlacer) go.Trigger((int)GameHashes.Cancel);
                    }
                }
        }

        private static string WhatIsAt(int cell, ObjectLayer layer)
        {
            GameObject go = Grid.Objects[cell, (int)layer];
            if (go == null) return "nothing";
            return go.GetProperName() + (go.GetComponent<Constructable>() != null ? " (an order)" : "");
        }

        private static Constructable OrderAt(int x, BuildingDef def)
        {
            GameObject go = Grid.Objects[Lab.Cell(x, 1), (int)def.ObjectLayer];
            Constructable c = go != null ? go.GetComponent<Constructable>() : null;
            return c != null && go.GetComponent<Building>() != null && go.GetComponent<Building>().Def == def ? c : null;
        }

        [Then("a {building} construction order stands {int} cell(s) along the lab floor")]
        public static void OrderStands(BuildingDef def, int x)
        {
            Expect.That(OrderAt(x, def) != null, "no " + Plain(def) + " order " + x + " cells along the lab floor: the cell holds " + WhatIsAt(Lab.Cell(x, 1), def.ObjectLayer));
        }

        [Then("a {building} construction order of {element} stands {int} cell(s) along the lab floor")]
        public static void OrderOfStands(BuildingDef def, Element element, int x)
        {
            Constructable order = OrderAt(x, def);
            Expect.That(order != null, "no " + Plain(def) + " order " + x + " cells along the lab floor: the cell holds " + WhatIsAt(Lab.Cell(x, 1), def.ObjectLayer));
            IList<Tag> mats = order.SelectedElementsTags;
            Expect.That(mats != null && mats.Count > 0 && mats[0] == element.tag, "the " + Plain(def) + " order is in "
                + (mats == null || mats.Count == 0 ? "nothing" : mats[0].ProperNameStripLink()) + ", not " + Plain(element));
        }

        [Then("nothing is ordered {int} cell(s) along the lab floor")]
        public static void NothingOrderedAt(int x)
        {
            int cell = Lab.Cell(x, 1);
            GameObject go = Grid.Objects[cell, (int)ObjectLayer.Building];
            Expect.That(go == null || go.GetComponent<Constructable>() == null, "an order stands " + x + " cells along the lab floor: " + WhatIsAt(cell, ObjectLayer.Building));
        }

        [Then("nothing is ordered on the {building} in the lab")]
        public static void NothingOrderedOn(BuildingDef def)
        {
            GameObject building = ScenarioContext.Get("the " + Plain(def));
            Building b = building.GetComponent<Building>();
            foreach (int cell in b.PlacementCells)
            {
                GameObject go = Grid.Objects[cell, (int)def.ObjectLayer];
                Expect.That(go == building, "the " + Plain(def) + "'s cell holds " + WhatIsAt(cell, def.ObjectLayer));
                GameObject replacement = def.ReplacementLayer != ObjectLayer.NumLayers ? Grid.Objects[cell, (int)def.ReplacementLayer] : null;
                Expect.That(replacement == null || replacement.GetComponent<Constructable>() == null, "an order replaces the " + Plain(def) + ": " + replacement.GetProperName());
            }
        }

        /// <summary>A Duplicant builds the order; the building it makes, named "the &lt;building&gt;", is removed after the scenario.</summary>
        [Then("the {building} built {int} cell(s) along the lab floor holds at most {float} kg within {int} minute(s)")]
        public static IEnumerator BuiltHoldsAtMost(BuildingDef def, int x, float kg, int minutes)
        {
            int cell = Lab.Cell(x, 1);
            Func<GameObject> built = () =>
            {
                GameObject go = Grid.Objects[cell, (int)def.ObjectLayer];
                return go != null && go.GetComponent<BuildingComplete>() != null && go.GetComponent<Building>().Def == def ? go : null;
            };
            yield return Wait.GameTime(minutes * 60f, () => built() != null, () => "no " + Plain(def) + " was built " + x + " cells along the lab floor: the cell holds "
                + WhatIsAt(cell, def.ObjectLayer) + "; the Duplicant is " + Doing("the Duplicant"));
            GameObject b = built();
            ScenarioContext.Add("the " + Plain(def), b);
            IUserControlledCapacity cap = Expect.NotNull(b.GetComponent<IUserControlledCapacity>(), "a capacity setting on the " + Plain(def));
            yield return Wait.GameTime(5f, () => Mathf.Abs(cap.UserMaxCapacity - kg) < 0.5f, (string)null);
            Expect.That(Mathf.Abs(cap.UserMaxCapacity - kg) < 0.5f, "the " + Plain(def) + " built from the blueprint holds at most "
                + cap.UserMaxCapacity.ToString("0.#", CultureInfo.InvariantCulture) + " kg, not " + kg.ToString("0.#", CultureInfo.InvariantCulture) + " kg");
        }

        private static string Doing(string name)
        {
            if (!ScenarioContext.Objects.TryGetValue(name, out GameObject go) || go == null) return "not there";
            Chore ch = go.GetComponent<ChoreDriver>()?.GetCurrentChore();
            return ch == null ? "idle" : ch.choreType.Id;
        }

        // ================================================================ PerfMonitor (frame rate meter)

        private static PerfMeter Meter()
        {
            PerfMeter meter = PerfMeter.Current;
            return meter != null && meter.gameObject.activeInHierarchy ? meter : null;
        }

        private static bool WindowOpen() => PerfOverlay.Current != null && PerfOverlay.Current.WindowOpen;

        [Then("the colony meters show the frame rate")]
        public static IEnumerator MetersShowFrameRate()
        {
            yield return Wait.Until(() => Meter() != null && HasDigit(Meter().Label.text), 10f, "the frame rate in the colony meters ("
                + (Meter() == null ? "no frame rate meter" : "it shows \"" + Meter().Label.text + "\"") + ")");
            Expect.That(Meter().transform.parent != null && Meter().GetComponentInParent<MeterScreen>() != null, "the frame rate meter is not among the colony meters");
        }

        /// <summary>A left click on the meter, as the EventSystem delivers it (pointer enter, down, up, click).</summary>
        private static IEnumerator ClickMeter()
        {
            PerfMeter meter = Meter();
            Expect.That(meter != null, "the colony meters have no frame rate meter");
            var ped = new PointerEventData(UnityEngine.EventSystems.EventSystem.current) { button = PointerEventData.InputButton.Left, clickCount = 1, pointerPress = meter.gameObject };
            ExecuteEvents.Execute(meter.gameObject, ped, ExecuteEvents.pointerEnterHandler);
            ExecuteEvents.Execute(meter.gameObject, ped, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(meter.gameObject, ped, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(meter.gameObject, ped, ExecuteEvents.pointerClickHandler);
            ExecuteEvents.Execute(meter.gameObject, ped, ExecuteEvents.pointerExitHandler);
            yield return Kit.Frames(5);
        }

        private static void CloseWindowAfter()
        {
            ScenarioContext.OnCleanup(() =>
            {
                if (WindowOpen()) PerfOverlay.Current.Window.Close();
                // Opened with the option off (the control run): the feature that would remove it is not running.
                if (PerfMeter.Current == null && PerfOverlay.Current != null) PerfOverlay.RemoveCurrent();
            });
        }

        /// <summary>Opened as the meter's click opens it (PerfOverlay.ToggleFromMeter); closed after the scenario.</summary>
        [Given("the player has opened the Performance window")]
        public static IEnumerator WindowIsOpen()
        {
            CloseWindowAfter();
            if (!WindowOpen()) PerfOverlay.ToggleFromMeter();
            yield return Kit.Frames(5);
            Expect.That(WindowOpen(), "the Performance window did not open");
        }

        [When("the player clicks the frame rate meter")]
        public static IEnumerator ClicksMeter()
        {
            CloseWindowAfter();
            return ClickMeter();
        }

        [Then("the Performance window is open")]
        public static void IsOpen()
        {
            Expect.That(WindowOpen(), PerfOverlay.Current == null ? "there is no Performance window" : "the Performance window is closed (" + PerfOverlay.Current.State() + ")");
        }

        [Then("the Performance window is closed")]
        public static void IsClosed()
        {
            Expect.That(!WindowOpen(), "the Performance window is still open (" + PerfOverlay.Current?.State() + ")");
        }

        private static readonly string[] TabNames = { "Colony", "Frame", "Hitches" };

        private static int TabIndex(string tab)
        {
            int i = Array.FindIndex(TabNames, t => string.Equals(t, tab, StringComparison.OrdinalIgnoreCase));
            if (i < 0) throw new Exception("no tab " + tab + " (Colony, Frame or Hitches)");
            return i;
        }

        /// <summary>A click on the frame rate meter, then on the tab's button in the window's tab bar.</summary>
        [When("the player opens the {word} tab of the Performance window from the frame rate meter")]
        public static IEnumerator OpensTab(string tab)
        {
            int index = TabIndex(tab);
            CloseWindowAfter();
            if (!WindowOpen()) yield return ClickMeter();
            Expect.That(WindowOpen(), "a click on the frame rate meter did not open the Performance window");
            PerfWindow window = PerfOverlay.Current.Window;
            window.tabs[index].Press();
            yield return Kit.Frames(5);
            Expect.Equal(index, window.Tab, "the Performance window's tab after clicking " + TabNames[index]);
        }

        /// <summary>
        /// The tab's first figures hold numbers, not the dash or "measuring" placeholders: Colony its frame rate now;
        /// Frame its frame rate and frame time; Hitches its average and slowest-1 % frame rates (20 s of play first).
        /// The game runs meanwhile, at speed 3.
        /// </summary>
        [Then("the Performance window's {word} tab shows readings within {int} seconds")]
        public static IEnumerator TabShowsReadings(string tab, int seconds)
        {
            int index = TabIndex(tab);
            Func<string> shown = () =>
            {
                PerfWindow w = PerfOverlay.Current?.Window;
                if (w == null || !w.Open) return null;
                switch (index)
                {
                    case 0: return w.Colony.nowValue[0].text;
                    case 1: return w.frame.boxValue[0].text + " | " + w.frame.boxValue[1].text;
                    default: return w.Hitches.boxValue[0].text + " | " + w.Hitches.boxValue[1].text;
                }
            };
            Func<bool> ready = () =>
            {
                string s = shown();
                return s != null && s.Split('|').All(HasDigit);
            };
            float end = Time.realtimeSinceStartup + seconds;
            try
            {
                while (!ready())
                {
                    Expect.That(Time.realtimeSinceStartup < end, "no readings in the " + TabNames[index] + " tab after " + seconds + " s: it shows \"" + (shown() ?? "nothing: the window is closed") + "\"");
                    Kit.Unpause();
                    yield return null;
                }
            }
            finally
            {
                Kit.Pause();
            }
            ScenarioContext.Note(TabNames[index] + " tab: " + shown());
        }

        // ================================================================ Dupe Life: the Social need

        private static MinionIdentity Dupe(string name) => ScenarioContext.Get(name).GetComponent<MinionIdentity>();

        private static LifeRecord Record(string name)
        {
            MinionIdentity m = Dupe(name);
            return Expect.NotNull(LifeRecord.Of(m), "a Dupe Life record on " + m.GetProperName());
        }

        private static string Need(LifeRecord r) =>
            "Social " + r.Social.ToString("0.#", CultureInfo.InvariantCulture) + ", " + r.LowDays + " low day end(s) in a row";

        private static void SetNeed(string name, float value, int lowDays)
        {
            ScenarioContext.SetupOnly("setting the Social need");
            Record(name).SetSocialForTest(value, lowDays);
            ScenarioContext.Values["social noted: " + name] = value;
        }

        private static float Noted(string name) =>
            ScenarioContext.Values.TryGetValue("social noted: " + name, out object v) ? (float)v : throw new Exception("no Social need set for " + name);

        [Given("the Duplicant's Social need is at {int}")]
        public static void DuplicantNeedAt(int value) => SetNeed("the Duplicant", value, 0);

        [Given("the two Duplicants' Social need is at {int}")]
        public static void TwoNeedAt(int value)
        {
            SetNeed("the first Duplicant", value, 0);
            SetNeed("the second Duplicant", value, 0);
        }

        [Given("the Social need loses {int} points per cycle")]
        public static void NeedLoses(int points) => GermBalanceSteps.SetValueOption(nameof(Options.DupeLifeSocialDrain), points);

        [Given("the Duplicant's Social need has been low for two cycles")]
        public static void LowForTwoCycles() => SetNeed("the Duplicant", 10f, 2);

        [Then("the two Duplicants' Social need rises within {int} seconds")]
        public static IEnumerator TwoNeedRises(int seconds)
        {
            string[] names = { "the first Duplicant", "the second Duplicant" };
            yield return Wait.GameTime(seconds, () => names.All(n => Record(n).Social > Noted(n) + 1f),
                () => string.Join("; ", names.Select(n => Dupe(n).GetProperName() + ": " + Need(Record(n)) + " (was " + Noted(n).ToString("0", CultureInfo.InvariantCulture) + ")").ToArray()));
        }

        [Then("the Duplicant's Social need has drained by a cycle's worth")]
        public static void NeedDrained()
        {
            LifeRecord r = Record("the Duplicant");
            float before = Noted("the Duplicant");
            float want = Mathf.Max(0f, before - LifeOptions.SocialDrainPerDay);
            Expect.That(r.Day > (int)ScenarioContext.Values["cycle"], Dupe("the Duplicant").GetProperName() + " has not closed its day (day " + r.Day + ")");
            Expect.That(r.Social <= want + 5f, Dupe("the Duplicant").GetProperName() + " has " + Need(r) + " after the cycle ended; it had "
                + before.ToString("0", CultureInfo.InvariantCulture) + ", want about " + want.ToString("0", CultureInfo.InvariantCulture));
        }

        [Then("the Duplicant is lonely")]
        public static void IsLonely()
        {
            LifeRecord r = Record("the Duplicant");
            Expect.That(r.IsLonely, Dupe("the Duplicant").GetProperName() + " is not lonely: " + Need(r));
        }

        // ================================================================ Dupe Life: grief and memorials

        /// <summary>The Duplicant dies as the game kills one (DeathMonitor, generic death): it plays its death and falls.</summary>
        [When("the first Duplicant dies")]
        public static IEnumerator FirstDies()
        {
            MinionIdentity m = Dupe("the first Duplicant");
            ScenarioContext.Values["the dead Duplicant"] = m.GetProperName();
            ScenarioContext.Values["the dead Duplicant's id"] = SocialLedger.IdOf(m);
            DeathMonitor.Instance death = Expect.NotNull(m.GetSMI<DeathMonitor.Instance>(), "a death monitor on " + m.GetProperName());
            death.Kill(Db.Get().Deaths.Generic);
            yield return Wait.GameTime(60f, () =>
            {
                OniProbe.Ui.CloseDialogs();
                if (SpeedControlScreen.Instance.IsPaused) Kit.Unpause();
                return m == null || m.HasTag(GameTags.Dead);
            }, () => m.GetProperName() + " has not died");
        }

        [Then("the second Duplicant grieves for the first within {int} seconds")]
        public static IEnumerator Grieves(int seconds)
        {
            MinionIdentity survivor = Dupe("the second Duplicant");
            string dead = (string)ScenarioContext.Values["the dead Duplicant"];
            SocialLedger ledger = SocialLedger.instance;
            Func<bool> logged = () => ledger != null && ledger.Log.Any(e => e.Kind == LogKind.Grief && e.NameA == survivor.GetProperName() && e.NameB == dead);
            Func<bool> lost = () => LifeRecord.Of(survivor)?.Met(LifeEvent.FriendDied) == true;
            yield return Wait.GameTime(seconds, () => logged() && lost(), () => survivor.GetProperName() + (lost() ? " lost a friend today" : " has not lost a friend today")
                + "; the colony's log " + (logged() ? "tells" : "does not tell") + " of " + survivor.GetProperName() + "'s grief for " + dead);
        }

        /// <summary>The Colony life screen's Memorials order set to Friends (its own button); put back after.</summary>
        [Given("the colony holds memorials for friends")]
        public static void MemorialsForFriends()
        {
            ScenarioContext.SetupOnly("setting the memorial order");
            LifePlanner planner = Expect.NotNull(LifePlanner.Instance, "the colony's Dupe Life planner");
            GuestOrder before = planner.Memorials;
            planner.SetMemorials(GuestOrder.Friends);
            ScenarioContext.OnCleanup(() => { if (planner != null) planner.SetMemorials(before); });
        }

        [Then("a memorial for the first Duplicant is planned with the second Duplicant invited within {int} seconds")]
        public static IEnumerator MemorialPlanned(int seconds)
        {
            string dead = (string)ScenarioContext.Values["the dead Duplicant"];
            int guest = SocialLedger.IdOf(Dupe("the second Duplicant"));
            Func<PlannedEvent> memorial = () => LifePlanner.Instance?.Plans.FirstOrDefault(p => p.Kind == EventKind.Memorial && p.Name == dead);
            yield return Wait.GameTime(seconds, () => memorial() != null && (memorial().Everyone || memorial().Guests.Contains(guest)), () =>
            {
                PlannedEvent p = memorial();
                return p == null ? "no memorial for " + dead + " is planned; plans: " + string.Join(", ", (LifePlanner.Instance?.Plans ?? new List<PlannedEvent>()).Select(x => x.Kind + " " + x.Name).ToArray())
                    : "the memorial for " + dead + " invites " + p.Guests.Count + " guest(s), not " + Dupe("the second Duplicant").GetProperName();
            });
        }
    }
}
