// MaterialFinder (batch 4). arg is a ';'-separated list of steps:
//   open | close            Materials overlay on / off (None)
//   stats                   materials in the picker with counts and mass
//   pick:<Tag>|pick:none    as a click on the material's icon (none = Show all)
//   state                   picked tag, matches, mass, summary text, panel, cell flags, buttons shown in grid
//   next                    the Next button (camera + selection)
//   search:<text>           sets the search field text (as typing would)
//   list                    up to 30 matches with prefab, cell, world
//   tint                    counts KBatchedAnimControllers with a non-clear HighlightColour / on the overlay layer, all worlds
//   find:<cell>             runs the Find Material user-menu action of the building at cell (Building layer)
//   menu:<cell>             selects it and lists the user-menu buttons
using System;
using System.Collections;
using System.Linq;
using System.Text;
using GravitasToolkit.Features;
using UnityEngine;

namespace ToolkitTests
{
    public static class MaterialFinderTest
    {
        public static IEnumerator Run(string arg, StringBuilder o)
        {
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                o.Append("> ").Append(step).Append('\n');
                string cmd = step, val = "";
                int c = step.IndexOf(':');
                if (c > 0) { cmd = step.Substring(0, c); val = step.Substring(c + 1); }
                switch (cmd)
                {
                    case "open":
                        OverlayScreen.Instance.ToggleOverlay(OverlayModes.TileMode.ID);
                        yield return Kit.Frames(10);
                        break;
                    case "close":
                        OverlayScreen.Instance.ToggleOverlay(OverlayModes.None.ID);
                        yield return Kit.Frames(10);
                        break;
                    case "stats":
                        foreach (var kv in MaterialFinder.stats.OrderByDescending(k => k.Value.count))
                            o.Append("  ").Append(kv.Key.Name).Append(" n=").Append(kv.Value.count).Append(" kg=").Append(kv.Value.mass.ToString("F0")).Append('\n');
                        break;
                    case "pick":
                        MaterialFinder.OnMaterialClicked(val == "none" ? Tag.Invalid : new Tag(val));
                        yield return Kit.Frames(5);
                        break;
                    case "next":
                        MaterialFinder.GoToNext();
                        yield return Kit.Frames(30);
                        o.Append("  selected: ").Append(Kit.Selected == null ? "null" : Kit.Describe(Kit.Selected)).Append('\n');
                        break;
                    case "search":
                        if (MaterialFinder.searchField != null) MaterialFinder.searchField.text = val;
                        yield return Kit.Frames(5);
                        o.Append("  visible icons: ").Append(MaterialFinder.gridButtons.Count(b => b.Value != null && b.Value.activeSelf))
                            .Append(" of ").Append(MaterialFinder.gridButtons.Count).Append('\n');
                        break;
                    case "list":
                        foreach (var b in MaterialFinder.matches.Take(30))
                            if (b != null) o.Append("  ").Append(b.PrefabID().Name).Append(" cell=").Append(Grid.PosToCell(b)).Append(" w=").Append(b.GetMyWorldId()).Append('\n');
                        break;
                    case "state":
                        State(o);
                        break;
                    case "tint":
                        int hi = 0, layer = 0;
                        foreach (var k in UnityEngine.Object.FindObjectsByType<KBatchedAnimController>(FindObjectsSortMode.None))
                        {
                            if (k.HighlightColour != Color.clear && k.HighlightColour != new Color(0, 0, 0, 0)) hi++;
                            if (k.gameObject.layer != 0 && k.gameObject.layer == LayerMask.NameToLayer("MaskedOverlay")) layer++;
                        }
                        o.Append("  highlighted=").Append(hi).Append(" onOverlayLayer=").Append(layer).Append('\n');
                        break;
                    case "menu":
                    {
                        int cell = int.Parse(val);
                        GameObject go = Grid.Objects[cell, (int)ObjectLayer.Building];
                        if (go == null) go = Grid.Objects[cell, (int)ObjectLayer.Pickupables];
                        if (go == null) { o.Append("  nothing at cell\n"); break; }
                        Kit.Select(go);
                        yield return Kit.Frames(5);
                        var ums = UnityEngine.Object.FindObjectsByType<UserMenuScreen>(FindObjectsSortMode.None).FirstOrDefault(u => u.isActiveAndEnabled);
                        o.Append("  ").Append(Kit.Describe(go)).Append('\n');
                        if (ums != null)
                            foreach (var b in ums.buttonInfos)
                                o.Append("  button: ").Append(b.text).Append(" icon=").Append(b.iconName).Append(" sprite=")
                                    .Append(ums.icons != null && ums.icons.Any(s => s != null && s.name == b.iconName)).Append('\n');
                        break;
                    }
                    case "find":
                    {
                        int cell = int.Parse(val);
                        GameObject go = Grid.Objects[cell, (int)ObjectLayer.Building];
                        if (go == null) go = Grid.Objects[cell, (int)ObjectLayer.Pickupables];
                        Tag t = MaterialFinder.MaterialOf(go);
                        o.Append("  MaterialOf=").Append(t.IsValid ? t.Name : "invalid").Append('\n');
                        MaterialFinder.FindFrom(t);
                        yield return Kit.Frames(15);
                        State(o);
                        break;
                    }
                    case "decon":
                    {
                        // decon:<cell> instant deconstruction as with the Deconstruct tool in instant-build mode
                        GameObject go = Grid.Objects[int.Parse(val), (int)ObjectLayer.Building];
                        if (go == null) { o.Append("  nothing\n"); break; }
                        o.Append("  ").Append(Kit.Describe(go)).Append('\n');
                        bool ib = DebugHandler.InstantBuildMode;
                        DebugHandler.InstantBuildMode = true;
                        go.GetComponent<Deconstructable>().QueueDeconstruction(true);
                        DebugHandler.InstantBuildMode = ib;
                        yield return Kit.Frames(40);
                        State(o);
                        break;
                    }
                    case "build":
                    {
                        // build:<Def>:<Material>[:<cell>] finished building with that material near the camera
                        string[] p = val.Split(':');
                        BuildingDef def = Assets.GetBuildingDef(p[0]);
                        int cell = p.Length > 2 ? int.Parse(p[2]) : Kit.FindPlaceableCell(p[0], Kit.CameraCell());
                        Tag[] mats = def.DefaultElements().ToArray();
                        mats[0] = new Tag(p[1]);
                        GameObject go = def.Build(cell, Orientation.Neutral, null, mats, 293.15f, playsound: false, timeBuilt: GameClock.Instance.GetTime());
                        yield return Kit.Frames(20);
                        o.Append("  built ").Append(go == null ? "null" : Kit.Describe(go)).Append('\n');
                        State(o);
                        break;
                    }
                    case "opt":
                    {
                        int eq = val.IndexOf('=');
                        var opts = GravitasToolkit.Core.Options.Instance;
                        var prop = opts.GetType().GetProperty(val.Substring(0, eq));
                        prop.SetValue(opts, bool.Parse(val.Substring(eq + 1)));
                        GravitasToolkit.Core.FeatureRegistry.ApplyOptions();
                        o.Append("  ").Append(prop.Name).Append('=').Append(prop.GetValue(opts)).Append('\n');
                    }
                        yield return Kit.Frames(10);
                        break;
                    case "drop":
                    {
                        // drop:<Element>:<kg>[:<cell>] a loose chunk near the camera
                        string[] p = val.Split(':');
                        Element el = ElementLoader.GetElement(new Tag(p[0]));
                        int cell = p.Length > 2 ? int.Parse(p[2]) : Kit.CameraCell();
                        GameObject go = el.substance.SpawnResource(Grid.CellToPosCCC(cell, Grid.SceneLayer.Ore), float.Parse(p[1]), 293f, byte.MaxValue, 0);
                        yield return Kit.Frames(10);
                        o.Append("  dropped ").Append(Kit.Describe(go)).Append('\n');
                        break;
                    }
                    case "world":
                        ClusterManager.Instance.SetActiveWorld(int.Parse(val));
                        yield return Kit.Frames(20);
                        State(o);
                        break;
                    default:
                        o.Append("  unknown step\n");
                        break;
                }
            }
            o.Append("RESULT PASS 1/1\n");
        }

        private static void State(StringBuilder o)
        {
            o.Append("  overlay=").Append(OverlayScreen.Instance.GetMode()).Append(" session=").Append(MaterialFinder.sessionOpen)
                .Append(" world=").Append(MaterialFinder.sessionWorld).Append(" selected=").Append(MaterialFinder.selected.IsValid ? MaterialFinder.selected.Name : "-")
                .Append(" matches=").Append(MaterialFinder.matches.Count).Append(" ids=").Append(MaterialFinder.matchIds.Count)
                .Append(" mass=").Append(MaterialFinder.matchMass.ToString("F1")).Append(" step=").Append(MaterialFinder.stepIndex)
                .Append(" cellsActive=").Append(MaterialFinder.cellsActive).Append(" natural=").Append(MaterialFinder.naturalElement != null)
                .Append(" panel=").Append(MaterialFinder.panel != null && MaterialFinder.panel.activeInHierarchy)
                .Append(" icons=").Append(MaterialFinder.gridButtons.Count).Append(" stats=").Append(MaterialFinder.stats.Count).Append('\n');
            o.Append("  summary: ").Append(MaterialFinder.summaryText == null ? "null" : MaterialFinder.summaryText.text.Replace("\n", " | ")).Append('\n');
            if (MaterialFinder.panel != null)
            {
                var rt = MaterialFinder.panel.GetComponent<RectTransform>();
                Vector3[] corners = new Vector3[4];
                rt.GetWorldCorners(corners);
                o.Append("  panel rect (screen, bottom-left origin): ").Append(corners[0]).Append(" .. ").Append(corners[2]).Append('\n');
            }
        }
    }
}
