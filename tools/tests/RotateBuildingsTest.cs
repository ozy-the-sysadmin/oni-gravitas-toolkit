// RotateBuildings. args, ';'-separated:
//  "list"   which defs the feature changed (FlipH / R360) and that excluded kinds stayed unrotatable
//  "tool"   build tool: mirror and rotate offered with the option on, withheld (and copy orientation reset) with it off
//  "build"  every changed def built mirrored or turned in open space at the top of the world: ports and footprint
//           mirrored, the game run a while, then everything removed again (rocket-interior buildings skipped: they
//           need a rocket)
//  "offsets"  generators, emitters, Compost, distiller, fabricators and the Grooming Station built unturned and
//             mirrored: the offsets used without Rotatable are mirrored, the critter spot inside the station
//  "plain:<id,id>"  those defs built unturned the same way, to compare errors with the game's own
//  "keep:<save>"    a mirrored Electrolyzer and a turned Switch left in the colony, saved as <test saves>\<save>.sav
//  "kept:turned"    after loading that save: both still mirrored / turned, the Electrolyzer's ports mirrored
//  "kept:plain"     after loading it without the mod: both there, unturned, the game running
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OniTests
{
    public static class RotateBuildingsTest
    {
        static HashSet<string> Changed()
        {
            var f = typeof(GravitasToolkit.Features.RotateBuildings).GetField("changed",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            return (HashSet<string>)f.GetValue(null);
        }

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("RotateBuildings " + arg, output);
            foreach (string step in arg.Split(';'))
            {
                IEnumerator e = null;
                switch (step)
                {
                    case "list": List(r, output); break;
                    case "tool": e = Tool(r, output); break;
                    case "build": e = Build(r, output, null); break;
                    case "offsets": e = Offsets(r, output); break;
                    case "off":TestLab.SetOpt("RotateBuildings=False", output); break;
                    case "on": TestLab.SetOpt("RotateBuildings=True", output); break;
                    default:
                        if (step.StartsWith("plain:")) e = Build(r, output, new HashSet<string>(step.Substring(6).Split(',')));
                        else if (step.StartsWith("keep:")) e = Keep(r, output, step.Substring(5));
                        else if (step.StartsWith("kept:")) Kept(r, output, step.Substring(5) == "turned");
                        else r.Check(false, "known step " + step);
                        break;
                }
                if (e != null) while (e.MoveNext()) yield return e.Current;
            }
            r.Summary();
        }

        static void List(Report r, StringBuilder o)
        {
            var changed = Changed();
            var defs = Assets.BuildingDefs.Where(d => changed.Contains(d.PrefabID)).ToList();
            foreach (var g in defs.GroupBy(d => d.PermittedRotations))
                o.Append("  ").Append(g.Key).Append(" (").Append(g.Count()).Append("): ")
                    .Append(string.Join(" ", g.Select(d => d.PrefabID).OrderBy(s => s).ToArray())).Append('\n');
            r.Check(defs.Count > 150, "many defs changed", defs.Count.ToString());
            r.Check(defs.All(d => d.BuildingComplete.GetComponent<Rotatable>() != null
                && d.BuildingComplete.GetComponent<Rotatable>().permittedRotations == d.PermittedRotations), "complete prefabs carry the rotation");
            r.Check(defs.Where(d => d.BuildingUnderConstruction != null).All(d => d.BuildingUnderConstruction.GetComponent<Rotatable>() != null), "construction prefabs carry the rotation");
            foreach (string id in new[] { "Electrolyzer", "StorageLocker", "MicrobeMusher", "LiquidPump", "CeilingLight" })
                r.Equal("FlipH", Assets.GetBuildingDef(id).PermittedRotations.ToString(), id);
            foreach (string id in new[] { "LogicSwitch", "LogicTemperatureSensor", "GasVent", "LiquidVent" })
                r.Equal("R360", Assets.GetBuildingDef(id).PermittedRotations.ToString(), id);
            foreach (string id in new[] { "Tile", "Door", "Ladder", "FirePole", "Wire", "GasConduit", "TravelTube", "ExteriorWall", "ThermalBlock", "LaunchPad", "ModularLaunchpadPortGas", "Headquarters",
                "RailGun", "WarpConduitSender", "LiquidPumpingStation", "SweepBotStation", "WaterCooler", "ItemPedestal", "DevLifeSupport", "LadderFast", "GravitasToolkit_SteelLadder" })
            {
                BuildingDef d = Assets.GetBuildingDef(id);
                if (d != null) r.Check(!changed.Contains(id), id + " left alone", d.PermittedRotations.ToString());
            }
            r.Check(!defs.Any(d => d.AttachmentSlotTag.IsValid), "no rocket module changed");
            BuildingDef air = Assets.GetBuildingDef("AirFilter");
            r.Info("AirFilter " + air.PermittedRotations + " (BetterAirFilters active=" + Kit.Feature("BetterAirFilters").Active + ")");
            r.Check(Kit.Feature("RotateBuildings").Active, "feature active");
        }

        static IEnumerator Tool(Report r, StringBuilder o)
        {
            var cases = new[] { ("Electrolyzer", 2), ("LogicSwitch", 4) };
            try
            {
                foreach (bool on in new[] { true, false })
                {
                    TestLab.SetOpt("RotateBuildings=" + on, o);
                    foreach (var (id, n) in cases)
                    {
                        BuildingDef def = Assets.GetBuildingDef(id);
                        BuildTool.Instance.Activate(def, def.DefaultElements().ToArray());
                        yield return Kit.Frames(3);
                        r.Equal(on, BuildTool.Instance.CanRotate(), id + " can rotate, option " + on);
                        var seen = new HashSet<string>();
                        for (int i = 0; i < 4; i++)
                        {
                            BuildTool.Instance.TryRotate();
                            yield return Kit.Frames(2);
                            seen.Add(BuildTool.Instance.GetBuildingOrientation.ToString());
                        }
                        r.Equal(on ? n : 1, seen.Count, id + " orientations, option " + on);
                        BuildTool.Instance.SetToolOrientation(id == "Electrolyzer" ? Orientation.FlipH : Orientation.R90);
                        yield return Kit.Frames(2);
                        r.Equal(on, BuildTool.Instance.GetBuildingOrientation != Orientation.Neutral, id + " copy orientation kept, option " + on);
                        SelectTool.Instance.Activate();
                        yield return Kit.Frames(2);
                    }
                }
            }
            finally
            {
                TestLab.SetOpt("RotateBuildings=True", o);
                SelectTool.Instance.Activate();
            }
        }

        // Offsets the feature mirrors at spawn: built unturned and mirrored side by side, the mirrored x must be the negative.
        static IEnumerator Offsets(Report r, StringBuilder o)
        {
            string[] ids = { "Generator", "PetroleumGenerator", "FertilizerMaker", "Compost", "EthanolDistillery", "EggCracker", "MetalRefinery", "RanchStation" };
            WorldContainer world = ClusterManager.Instance.activeWorld;
            int y = (int)world.maximumBounds.y - 12, x = (int)world.minimumBounds.x + 3;
            var built = new List<GameObject>();
            try
            {
                foreach (string id in ids)
                {
                    BuildingDef def = Assets.GetBuildingDef(id);
                    if (def == null) { r.Info(id + ": not in this game"); continue; }
                    int w = def.WidthInCells, h = def.HeightInCells;
                    var pair = new GameObject[2];
                    for (int k = 0; k < 2; k++)
                    {
                        int guard = 0;
                        while (!Free(x, y, w + 1, h, world.id) && guard++ < 300) { x += 2; if (x > world.maximumBounds.x - 12) { x = (int)world.minimumBounds.x + 3; y -= 9; } }
                        pair[k] = TestLab.Build(id, Grid.XYToCell(x + w / 2, y), null, x + "," + y, k == 0 ? Orientation.Neutral : Orientation.FlipH);
                        built.Add(pair[k]);
                        x += w + 3;
                    }
                    yield return Kit.Frames(3);
                    GameObject n = pair[0], m = pair[1];
                    var gen = n.GetComponent<EnergyGenerator>();
                    if (gen != null)
                    {
                        var a = gen.formula.outputs; var b = m.GetComponent<EnergyGenerator>().formula.outputs;
                        r.Check(a.Length == b.Length && a.Select((it, i) => b[i].emitOffset.x == -it.emitOffset.x && b[i].emitOffset.y == it.emitOffset.y).All(z => z)
                            && a.Any(it => it.emitOffset.x != 0), id + " exhaust mirrored", string.Join(" ", b.Select(it => it.emitOffset.ToString()).ToArray()));
                        r.Check(Assets.GetPrefab(new Tag(id)).GetComponent<EnergyGenerator>().formula.outputs.Select((it, i) => it.emitOffset.x == a[i].emitOffset.x).All(z => z), id + " prefab untouched");
                    }
                    if (n.GetComponent<BuildingElementEmitter>() != null)
                        r.Equal(-n.GetComponent<BuildingElementEmitter>().modifierOffset.x, m.GetComponent<BuildingElementEmitter>().modifierOffset.x, id + " emitter mirrored");
                    if (n.GetComponent<ElementDropper>() != null)
                        r.Equal(-n.GetComponent<ElementDropper>().emitOffset.x, m.GetComponent<ElementDropper>().emitOffset.x, id + " drop mirrored");
                    if (n.GetComponent<AlgaeDistillery>() != null)
                        r.Equal(-n.GetComponent<AlgaeDistillery>().emitOffset.x, m.GetComponent<AlgaeDistillery>().emitOffset.x, id + " waste mirrored");
                    if (n.GetComponent<ComplexFabricator>() != null)
                        r.Equal(-n.GetComponent<ComplexFabricator>().outputOffset.x, m.GetComponent<ComplexFabricator>().outputOffset.x, id + " product mirrored");
                    var ranchN = n.GetSMI<RanchStation.Instance>();
                    if (ranchN != null)
                    {
                        int cn = ranchN.GetTargetRanchCell(), cm = m.GetSMI<RanchStation.Instance>().GetTargetRanchCell();
                        r.Check(Grid.Objects[cn, (int)ObjectLayer.Building] == n, id + " critter spot inside the unturned station", cn.ToString());
                        r.Check(Grid.Objects[cm, (int)ObjectLayer.Building] == m, id + " critter spot inside the mirrored station", cm.ToString());
                    }
                }
            }
            finally
            {
                foreach (GameObject g in built) if (g != null) Util.KDestroyGameObject(g);
            }
        }

        static readonly string[] KeepIds = { "Electrolyzer", "LogicSwitch", "Generator" };

        static IEnumerator Keep(Report r, StringBuilder o, string save)
        {
            WorldContainer world = ClusterManager.Instance.activeWorld;
            int y = (int)world.maximumBounds.y - 12, x = (int)world.minimumBounds.x + 3;
            while (!Free(x, y, 11, 3, world.id) && x < world.maximumBounds.x - 15) x++;
            r.Check(Free(x, y, 11, 3, world.id), "room for the kept buildings", x + "," + y);
            GameObject e = TestLab.Build("Electrolyzer", Grid.XYToCell(x + 1, y), o, "left", Orientation.FlipH);
            GameObject s = TestLab.Build("LogicSwitch", Grid.XYToCell(x + 4, y), o, "middle", Orientation.R90);
            GameObject g = TestLab.Build("Generator", Grid.XYToCell(x + 8, y), o, "right", Orientation.FlipH);
            yield return Kit.Frames(5);
            r.Check(e != null && s != null && g != null, "built");
            o.Append("  saved ").Append(SaveLoader.Instance.Save(Kit.SaveDir + save + ".sav", false, false)).Append('\n');
        }

        static void Kept(Report r, StringBuilder o, bool turned)
        {
            foreach (string id in KeepIds)
            {
                var found = Components.BuildingCompletes.Items.Where(b => b != null && b.Def.PrefabID == id
                    && Grid.CellToXY(Grid.PosToCell(b)).y >= ClusterManager.Instance.activeWorld.maximumBounds.y - 13).ToList();
                r.Check(found.Count == 1, id + " in the save", found.Count.ToString());
                if (found.Count != 1) continue;
                Rotatable rot = found[0].GetComponent<Rotatable>();
                Orientation got = rot != null ? rot.GetOrientation() : Orientation.Neutral;
                Orientation want = !turned ? Orientation.Neutral : id == "LogicSwitch" ? Orientation.R90 : Orientation.FlipH;
                r.Equal(want, got, id + " orientation");
                if (id == "Generator")
                {
                    int prefabX = Assets.GetPrefab(new Tag(id)).GetComponent<EnergyGenerator>().formula.outputs[0].emitOffset.x;
                    r.Equal(turned ? -prefabX : prefabX, found[0].GetComponent<EnergyGenerator>().formula.outputs[0].emitOffset.x, "Generator exhaust side");
                }
                if (id == "Electrolyzer" && turned)
                {
                    BuildingDef def = found[0].Def;
                    int origin = Grid.PosToCell(found[0]);
                    r.Equal(Grid.OffsetCell(origin, new CellOffset(-def.UtilityInputOffset.x, def.UtilityInputOffset.y)),
                        found[0].GetComponent<Building>().GetUtilityInputCell(), "Electrolyzer input port mirrored");
                }
            }
        }

        static bool Free(int x0, int y0, int w, int h, int world)
        {
            for (int y = y0 - 1; y <= y0 + h; y++)
                for (int x = x0 - 1; x <= x0 + w; x++)
                {
                    int c = Grid.XYToCell(x, y);
                    if (!Grid.IsValidCell(c) || Grid.WorldIdx[c] != world || Grid.Solid[c] || Grid.Element[c].id == SimHashes.Unobtanium) return false;
                    for (int l = 0; l < (int)ObjectLayer.NumLayers; l++)
                        if (Grid.Objects[c, l] != null) return false;
                }
            return true;
        }

        static IEnumerator Build(Report r, StringBuilder o, HashSet<string> plain)
        {
            var changed = Changed();
            var defs = Assets.BuildingDefs.Where(d => plain != null ? plain.Contains(d.PrefabID)
                : changed.Contains(d.PrefabID) && !d.BuildingComplete.HasTag(GameTags.RocketInteriorBuilding)).OrderBy(d => d.PrefabID).ToList();
            WorldContainer world = ClusterManager.Instance.activeWorld;
            int left = (int)world.minimumBounds.x + 3, right = (int)world.maximumBounds.x - 3;
            int y = (int)world.maximumBounds.y - 12;
            int x = left, rowH = 0, placed = 0, portsOk = 0, portsChecked = 0, skipped = 0;
            var built = new List<GameObject>();
            var bad = new List<string>();
            try
            {
                foreach (BuildingDef def in defs)
                {
                    int w = def.WidthInCells, h = def.HeightInCells;
                    int tries = 0;
                    while (tries++ < 400)
                    {
                        if (x + w + 1 > right) { x = left; y -= rowH + 2; rowH = 0; }
                        if (y < world.minimumBounds.y + 10) break;
                        if (Free(x, y, w + 1, h, world.id)) break;
                        x += 2;
                    }
                    // Origin is the bottom row's centre cell (left of centre for an even width): keep both mirrors in the slot.
                    int cell = Grid.XYToCell(x + w / 2, y);
                    if (tries >= 400 || y < world.minimumBounds.y + 10 || !Free(x, y, w + 1, h, world.id)) { skipped++; continue; }
                    Orientation orient = plain != null ? Orientation.Neutral : def.PermittedRotations == PermittedRotations.R360 ? Orientation.R90 : Orientation.FlipH;
                    GameObject go = TestLab.Build(def.PrefabID, cell, null, x + "," + y, orient);
                    if (go == null) { bad.Add(def.PrefabID + " not built"); x += w + 2; continue; }
                    built.Add(go);
                    placed++;
                    if (go.GetComponent<Rotatable>()?.GetOrientation() != orient) bad.Add(def.PrefabID + " orientation " + go.GetComponent<Rotatable>()?.GetOrientation());
                    if (orient == Orientation.FlipH)
                    {
                        Building b = go.GetComponent<Building>();
                        if (def.InputConduitType != ConduitType.None)
                        {
                            portsChecked++;
                            int want = Grid.OffsetCell(cell, new CellOffset(-def.UtilityInputOffset.x, def.UtilityInputOffset.y));
                            if (b.GetUtilityInputCell() == want) portsOk++; else bad.Add(def.PrefabID + " input port " + b.GetUtilityInputCell() + " want " + want);
                        }
                        if (def.RequiresPowerInput)
                        {
                            portsChecked++;
                            int want = Grid.OffsetCell(cell, new CellOffset(-def.PowerInputOffset.x, def.PowerInputOffset.y));
                            if (b.GetPowerInputCell() == want) portsOk++; else bad.Add(def.PrefabID + " power port " + b.GetPowerInputCell() + " want " + want);
                        }
                        foreach (CellOffset p in def.PlacementOffsets)
                        {
                            int c = Grid.OffsetCell(cell, new CellOffset(-p.x, p.y));
                            if (Grid.Objects[c, (int)def.ObjectLayer] != go) { bad.Add(def.PrefabID + " footprint " + p); break; }
                        }
                    }
                    x += w + 2;
                    rowH = Mathf.Max(rowH, h);
                }
                o.Append("  placed ").Append(placed).Append(" of ").Append(defs.Count).Append(", skipped (no room) ").Append(skipped)
                    .Append(", ports ").Append(portsOk).Append('/').Append(portsChecked).Append('\n');
                foreach (string s in bad) o.Append("  ! ").Append(s).Append('\n');
                r.Check(placed == defs.Count, "every def placed", placed + "/" + defs.Count);
                r.Check(bad.Count == 0, "orientation, ports and footprint mirrored", bad.Count + " problems");
                float t0 = GameClock.Instance.GetTime();
                yield return TestLab.RunFor(8f, 3);
                r.Info("game ran " + (GameClock.Instance.GetTime() - t0).ToString("F1") + " s");
                int alive = built.Count(g => g != null);
                r.Equal(built.Count, alive, "buildings still there after the run");
                yield return Kit.Frames(5);
            }
            finally
            {
                foreach (GameObject g in built) if (g != null) Util.KDestroyGameObject(g);
            }
        }
    }
}
