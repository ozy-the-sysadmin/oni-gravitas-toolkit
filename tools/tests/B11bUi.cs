// Batch 11b: AchievementTracker (ach:*), RenameAsteroids (ren:*), PipPlantNotice (pip:*). arg: ';'-separated steps.
// Entry points: OniTests.TestLab.Load <name> (LoadScreen.DoLoad of a ToolkitTest save in the same session).
// Steps:
//   save:<name> (ToolkitTest\<name>.sav)  | opt:<Prop>=<v> | run:<s> (speed 3, real s) | pause
//   ach:open / ach:close   the button's toggle
//   ach:rows     visible rows in display order (and the order rule)  | ach:win    window rect, scroll position, camera zoom
//   ach:pin:<id,id> / ach:unpin:<id,id|all>
//   ach:earn     pin BasicComforts, instant-build the missing beds/outhouses, follow HUD "Earned!" until it drops off
//   ach:fail     pin NoFarmTilesAndKCal, plant a seed in a new Planter Box, follow the HUD for 15 s
//   ach:sandbox:<on|off>  SaveGame.sandboxEnabled (throwaway colony only) and what window/HUD say
//   ren:map (open starmap) | ren:unmap | ren:sel:<worldId> | ren:type:<text> (field + Enter) | ren:check:<name|orig>
//   ren:rocket | ren:dupe
//   pip:setup    spawn an adult Pip and 3 Mealwood seeds on natural floor near the Printing Pod (refuses without a spot)
//   pip:add:<n>  n more Pips at the same spot (needs setup)
//   pip:watch:<s>  run speed 3 until a "Pip Planted a Seed" notice (or s real seconds), print it
//   pip:notes    the notice group: count, label, tooltip, plants      | pip:away   camera to another place/world
//   pip:after    camera / selection after a click on the notice      | pip:expire:<s> run s real seconds and report the notice
//   pip:pausehold:<s>  paused for s real seconds, notice must stay
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using GravitasToolkit.Features;
using UnityEngine;
using static OniTests.TestLab;
using UnityEngine.UI;

namespace OniTests
{
    public static class B11bUi
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static string SaveDir => Kit.SaveDir;
        private static string Dir => Kit.StateDir;
        private static string PipFile => Path.Combine(Dir, "b11bpip.txt");
        private const string PipTitle = "Pip Planted a Seed";

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("B11bUi " + arg, o);
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                o.Append("> ").Append(step).Append('\n');
                string[] p = step.Split(':');
                IEnumerator e = null;
                switch (p[0])
                {
                    case "save":
                        if (!r.Require(p[1].StartsWith("B11b_"), "throwaway save name starts with B11b_")) break;
                        o.Append("  saved ").Append(SaveLoader.Instance.Save(SaveDir + p[1] + ".sav", false, false)).Append('\n');
                        break;
                    case "opt": SetOpt(p[1], o); yield return Kit.Frames(3); break;
                    case "run": SpeedControlScreen.Instance.SetSpeed(2); Kit.Unpause(); e = Kit.RealSeconds(F(p[1])); break;
                    case "pause": Kit.Pause(); break;
                    case "ach": e = Ach(p, o, r); break;
                    case "ren": e = Ren(p, step, o, r); break;
                    case "pip": e = Pip(p, o, r); break;
                    default: r.Check(false, "known step " + step); break;
                }
                if (e != null) yield return e;
            }
            r.Summary();
        }

        /// <summary>Screen rect (top-left origin, pixels) of a UI RectTransform on any canvas.</summary>
        private static Rect ScreenRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            Canvas canvas = rt.GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, c[0]);
            Vector2 b = RectTransformUtility.WorldToScreenPoint(cam, c[2]);
            return new Rect(Mathf.Min(a.x, b.x), Screen.height - Mathf.Max(a.y, b.y), Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y));
        }

        private static string R(Rect x) => "x " + x.xMin.ToString("0", Inv) + ".." + x.xMax.ToString("0", Inv) + " y " + x.yMin.ToString("0", Inv) + ".." + x.yMax.ToString("0", Inv)
            + " centre " + x.center.x.ToString("0", Inv) + "," + x.center.y.ToString("0", Inv);

        // ================================================================== AchievementTracker

        private static IEnumerator Ach(string[] p, StringBuilder o, Report r)
        {
            AchievementTracker f = Kit.Feature("AchievementTracker") as AchievementTracker;
            if (!r.Require(f != null, "AchievementTracker registered")) yield break;
            AchievementTrackerData data = AchievementTrackerData.Instance;
            ColonyAchievementTracker tracker = SaveGame.Instance.ColonyAchievementTracker;
            switch (p[1])
            {
                case "open":
                    if (f.window == null || !f.window.IsOpen) f.ToggleWindow();
                    yield return Kit.RealSeconds(1.5f);
                    r.Check(f.window != null && f.window.IsOpen, "window open");
                    o.Append("  paused=").Append(Kit.Paused).Append('\n');
                    break;
                case "close":
                    if (f.window != null && f.window.IsOpen) f.ToggleWindow();
                    yield return Kit.Frames(3);
                    r.Check(f.window == null, "window closed");
                    break;
                case "rows":
                {
                    if (!r.Require(f.window != null && f.window.IsOpen, "window open for ach:rows")) break;
                    f.window.Refresh();
                    var shown = f.window.rows.Where(x => x.Root != null && x.Root.activeSelf).OrderBy(x => x.Root.transform.GetSiblingIndex()).ToList();
                    o.Append("  visible rows ").Append(shown.Count).Append(" of ").Append(f.window.rows.Count).Append(" tab=").Append(AchievementTrackerWindow.tab).Append('\n');
                    int prevRank = -1; float prevFrac = 2f; bool orderOk = true;
                    for (int i = 0; i < shown.Count; i++)
                    {
                        var row = shown[i];
                        int rank = AchievementTrackerWindow.Rank(row);
                        if (rank < prevRank || (rank == prevRank && rank <= 1 && row.Info.Fraction > prevFrac + 1e-4f)) orderOk = false;
                        if (rank != prevRank) prevFrac = 2f;
                        prevRank = rank; prevFrac = rank <= 1 ? row.Info.Fraction : prevFrac;
                        if (i < 14 || i == shown.Count - 1)
                            o.Append("   ").Append(i).Append(' ').Append(row.Info.Id).Append(' ').Append(row.Info.State).Append(row.ShownPinned ? " PINNED" : "").Append(' ').Append(Mathf.RoundToInt(row.Info.Fraction * 100f)).Append("%\n");
                    }
                    r.Check(orderOk, "order: pinned in progress, then in progress closest first, then earned, failed");
                    var counts = shown.GroupBy(x => x.Info.State).Select(g => g.Key + "=" + g.Count()).ToArray();
                    o.Append("  shown by state: ").Append(string.Join(" ", counts)).Append('\n');
                    break;
                }
                case "win":
                {
                    if (!r.Require(f.window != null && f.window.IsOpen, "window open for ach:win")) break;
                    Rect w = ScreenRect((RectTransform)f.window.screen.transform.GetChild(0));
                    ScrollRect sr = f.window.screen.GetComponentInChildren<ScrollRect>();
                    o.Append("  window ").Append(R(ScreenRect((RectTransform)f.window.screen.transform))).Append('\n');
                    if (sr != null) o.Append("  scroll ").Append(R(ScreenRect((RectTransform)sr.transform))).Append(" verticalNormalized=").Append(sr.verticalNormalizedPosition.ToString("0.000", Inv)).Append('\n');
                    o.Append("  camera ortho=").Append(Camera.main.orthographicSize.ToString("0.000", Inv)).Append(" pos=").Append(Camera.main.transform.position).Append(" consumeScroll=").Append(f.window.screen.ConsumeMouseScroll).Append('\n');
                    break;
                }
                case "pin":
                case "unpin":
                {
                    if (!r.Require(data != null, "pin data present")) break;
                    if (p[1] == "unpin" && p[2] == "all") data.PinnedIds.Clear();
                    else foreach (string id in p[2].Split(',')) data.SetPinned(id, p[1] == "pin");
                    f.OnWindowPinsChanged();
                    if (f.window != null) { f.window.OnPinsChanged(); f.window.Refresh(); }
                    yield return Kit.RealSeconds(1.2f);
                    o.Append("  pins=[").Append(string.Join(",", data.PinnedIds.ToArray())).Append("] hud=").Append(f.hud.Visible).Append(" ticking=").Append(f.ticking).Append('\n');
                    break;
                }
                case "earn":
                    yield return Earn(f, data, tracker, o, r);
                    break;
                case "fail":
                    yield return Fail(f, data, tracker, o, r);
                    break;
                case "sandbox":
                {
                    bool before = SaveGame.Instance.sandboxEnabled;
                    SaveGame.Instance.sandboxEnabled = p[2] == "on";
                    if (f.window != null && f.window.IsOpen) f.ToggleWindow();
                    yield return Kit.Frames(2);
                    f.ToggleWindow();
                    f.dirty = true;
                    yield return Kit.RealSeconds(1.5f);
                    bool banner = f.window != null && f.window.screen != null && f.window.screen.GetComponentsInChildren<LocText>().Any(t => t.text.Contains("Platform achievements cannot be unlocked"));
                    string hudHeader = f.hud.header != null ? f.hud.header.text : "-";
                    o.Append("  sandbox ").Append(before).Append(" -> ").Append(SaveGame.Instance.sandboxEnabled).Append(" banner=").Append(banner).Append(" hudHeader=").Append(hudHeader).Append('\n');
                    r.Check(banner == (p[2] == "on" || Game.Instance.debugWasUsed), "window banner shown iff platform unlocks are blocked");
                    break;
                }
                default: r.Check(false, "known ach step " + p[1]); break;
            }
        }

        private static int PodCell()
        {
            GameObject pod = Kit.Find("Headquarters", ClusterManager.Instance.activeWorldId).FirstOrDefault() ?? Kit.FindOne("Headquarters");
            return pod != null ? Grid.PosToCell(pod) : -1;
        }

        private static string HudLine(AchievementTracker f)
        {
            if (!f.hud.Visible) return "(HUD hidden)";
            return string.Join(" | ", f.hud.root.GetComponentsInChildren<LocText>().Select(t => OniProbe.Ui.StripTags(t.text)).ToArray());
        }

        private static IEnumerator Earn(AchievementTracker f, AchievementTrackerData data, ColonyAchievementTracker tracker, StringBuilder o, Report r)
        {
            const string id = "BasicComforts";
            if (!r.Require(tracker.achievements.TryGetValue(id, out ColonyAchievementStatus st) && !st.success && !st.failed, "BasicComforts not yet earned in this colony")) yield break;
            int pod = PodCell();
            if (!r.Require(pod >= 0, "Printing Pod found")) yield break;
            data.SetPinned(id, true);
            f.OnWindowPinsChanged();
            yield return Kit.RealSeconds(1.5f);
            o.Append("  before: ").Append(HudLine(f)).Append('\n');
            int dupes = Components.LiveMinionIdentities.Items.Count(m => m != null && m.GetMyWorldId() == ClusterManager.Instance.activeWorldId);
            dupes = Math.Max(dupes, Components.LiveMinionIdentities.Count);
            foreach (string def in new[] { "Outhouse", "Bed" })
            {
                int have = Components.BuildingCompletes.Items.Count(b => b != null && b.PrefabID().Name == def);
                for (int i = have; i < dupes; i++)
                {
                    int cell = Kit.FindPlaceableCell(def, pod, 25);
                    if (!r.Require(cell >= 0, "a place for " + def)) yield break;
                    GameObject b = Kit.SpawnBuilding(def, cell, out string fail);
                    if (!r.Require(b != null, "built " + def, fail)) yield break;
                    yield return Kit.Frames(2);
                }
            }
            o.Append("  Duplicants=").Append(dupes).Append(" built beds/outhouses up to that\n");
            Kit.Unpause();
            SpeedControlScreen.Instance.SetSpeed(0);
            float t0 = Time.realtimeSinceStartup;
            float earnedAt = -1, goneAt = -1;
            string earnedHud = null;
            while (Time.realtimeSinceStartup - t0 < 40f)
            {
                yield return null;
                bool ok = tracker.achievements[id].success;
                if (ok && earnedAt < 0) earnedAt = Time.realtimeSinceStartup - t0;
                string hud = HudLine(f);
                if (earnedHud == null && hud.Contains("Earned!")) { earnedHud = hud; o.Append("  at ").Append((Time.realtimeSinceStartup - t0).ToString("0.0", Inv)).Append(" s: ").Append(hud).Append('\n'); }
                if (earnedHud != null && !data.IsPinned(id)) { goneAt = Time.realtimeSinceStartup - t0; break; }
            }
            o.Append("  game success at ").Append(earnedAt.ToString("0.0", Inv)).Append(" s, HUD \"Earned!\" ").Append(earnedHud != null).Append(", unpinned at ").Append(goneAt.ToString("0.0", Inv)).Append(" s; HUD now ").Append(HudLine(f)).Append('\n');
            r.Check(earnedAt >= 0, "the game records BasicComforts as earned");
            r.Check(earnedHud != null, "HUD shows Earned!");
            r.Check(goneAt > 0 && goneAt - earnedAt > 6f && goneAt - earnedAt < 14f, "it drops off about 8 s later", (goneAt - earnedAt).ToString("0.0", Inv) + " s");
        }

        private static IEnumerator Fail(AchievementTracker f, AchievementTrackerData data, ColonyAchievementTracker tracker, StringBuilder o, Report r)
        {
            const string id = "NoFarmTilesAndKCal";
            if (!r.Require(tracker.achievements.TryGetValue(id, out ColonyAchievementStatus st) && !st.failed && !st.success, "Locavore still possible in this colony")) yield break;
            int pod = PodCell();
            if (!r.Require(pod >= 0, "Printing Pod found")) yield break;
            data.SetPinned(id, true);
            f.OnWindowPinsChanged();
            yield return Kit.RealSeconds(1.5f);
            o.Append("  before: ").Append(HudLine(f)).Append('\n');
            int cell = Kit.FindPlaceableCell("PlanterBox", pod, 25);
            if (!r.Require(cell >= 0, "a place for a Planter Box")) yield break;
            GameObject box = Kit.SpawnBuilding("PlanterBox", cell, out string fail);
            if (!r.Require(box != null, "built Planter Box", fail)) yield break;
            yield return Kit.Frames(3);
            GameObject seed = GameUtil.KInstantiate(Assets.GetPrefab(new Tag("BasicSingleHarvestPlantSeed")), Grid.CellToPosCCC(cell, Grid.SceneLayer.Ore), Grid.SceneLayer.Ore);
            seed.SetActive(true);
            yield return Kit.Frames(2);
            PlantablePlot plot = box.GetComponent<PlantablePlot>();
            plot.ForceDeposit(seed);
            yield return Kit.Frames(3);
            o.Append("  planted: ").Append(plot.Occupant != null ? plot.Occupant.GetProperName() : "nothing").Append('\n');
            Kit.Unpause();
            SpeedControlScreen.Instance.SetSpeed(0);
            float t0 = Time.realtimeSinceStartup, failedAt = -1;
            while (Time.realtimeSinceStartup - t0 < 20f)
            {
                yield return null;
                if (failedAt < 0 && tracker.achievements[id].failed) { failedAt = Time.realtimeSinceStartup - t0; o.Append("  game failed it at ").Append(failedAt.ToString("0.0", Inv)).Append(" s\n"); }
            }
            o.Append("  HUD after 20 s: ").Append(HudLine(f)).Append(" pinned=").Append(data.IsPinned(id)).Append('\n');
            r.Check(failedAt >= 0, "the game records Locavore as failed");
            r.Check(data.IsPinned(id) && HudLine(f).Contains("No longer possible"), "the pin stays, shown as no longer possible");
        }

        // ================================================================== RenameAsteroids

        private static GameObject WorldObject(int id)
        {
            WorldContainer w = ClusterManager.Instance.GetWorld(id);
            return w != null ? w.gameObject : null;
        }

        private static IEnumerator Ren(string[] p, string step, StringBuilder o, Report r)
        {
            RenameAsteroids f = Kit.Feature("RenameAsteroids") as RenameAsteroids;
            if (!r.Require(f != null, "RenameAsteroids registered")) yield break;
            DetailsScreen ds = DetailsScreen.Instance;
            switch (p[1])
            {
                case "map":
                    ManagementMenu.Instance.OpenClusterMap();
                    yield return Kit.RealSeconds(1f);
                    o.Append("  starmap open=").Append(ClusterMapScreen.Instance != null && ClusterMapScreen.Instance.gameObject.activeInHierarchy).Append('\n');
                    break;
                case "unmap":
                    ManagementMenu.Instance.CloseClusterMap();
                    yield return Kit.Frames(5);
                    break;
                case "sel":
                {
                    GameObject go = WorldObject(int.Parse(p[2]));
                    if (!r.Require(go != null, "world " + p[2] + " exists")) break;
                    ClusterGridEntity ent = go.GetComponent<ClusterGridEntity>();
                    if (ClusterMapScreen.Instance != null && ClusterMapScreen.Instance.gameObject.activeInHierarchy && ent != null) ClusterMapSelectTool.Instance.Select(go.GetComponent<KSelectable>());
                    else Kit.Select(go);
                    yield return Kit.Frames(5);
                    EditableTitleBar t = ds.TabTitle;
                    o.Append("  details target=").Append(ds.target != null ? ds.target.name : "-").Append(" title=\"").Append(t.titleText.text).Append("\" pencil=").Append(t.editNameButton.gameObject.activeSelf)
                        .Append(" charLimit=").Append(t.inputField.characterLimit).Append('\n');
                    break;
                }
                case "type":
                {
                    if (!r.Require(ds.target != null && ds.TabTitle.editNameButton.gameObject.activeSelf, "something renamable is selected")) break;
                    string text = step.Substring(step.IndexOf("type:", StringComparison.Ordinal) + 5);
                    EditableTitleBar t = ds.TabTitle;
                    t.inputField.text = text; // the field applies its character limit like typing would
                    string inField = t.inputField.text;
                    o.Append("  typed ").Append(text.Length).Append(" chars, field holds ").Append(inField.Length).Append(": \"").Append(inField).Append("\"\n");
                    t.inputField.onEndEdit.Invoke(inField);
                    yield return Kit.Frames(5);
                    o.Append("  title now \"").Append(t.titleText.text).Append("\"\n");
                    break;
                }
                case "check":
                {
                    if (!r.Require(ds.target != null, "an asteroid is selected")) break;
                    AsteroidGridEntity a = ds.target.GetComponent<AsteroidGridEntity>();
                    AsteroidNameHolder h = ds.target.GetComponent<AsteroidNameHolder>();
                    if (!r.Require(a != null && h != null, "selected object is an asteroid with a name holder")) break;
                    string want = p[2] == "orig" ? a.m_name : step.Substring(step.IndexOf("check:", StringComparison.Ordinal) + 6);
                    int wid = ds.target.GetComponent<WorldContainer>().id;
                    o.Append("  Name=\"").Append(a.Name).Append("\" proper=\"").Append(a.GetProperName()).Append("\" stored=\"").Append(h.customName).Append("\" title=\"").Append(ds.TabTitle.titleText.text).Append("\"\n");
                    r.Equal(want, a.Name, "ClusterGridEntity.Name");
                    r.Equal(want, a.GetProperName(), "GetProperName (KSelectable)");
                    r.Check(!h.customName.Contains("<") && h.customName.Length <= RenameAsteroids.MaxLength, "stored name has no tags and is at most 30 chars", "\"" + h.customName + "\"");
                    if (WorldSelector.Instance != null && WorldSelector.Instance.worldRows.TryGetValue(wid, out MultiToggle row))
                    {
                        string texts = string.Join(" | ", Kit.Texts(row.gameObject).ToArray());
                        o.Append("  world selector row: ").Append(texts).Append('\n');
                        r.Check(texts.Contains(want), "world selector row shows the name");
                    }
                    else o.Append("  world selector: no row for world ").Append(wid).Append('\n');
                    if (ClusterNameDisplayScreen.Instance != null)
                    {
                        var entry = ClusterNameDisplayScreen.Instance.m_entries.FirstOrDefault(x => x.grid_entity == a);
                        if (entry != null) { string lt = string.Join(" | ", Kit.Texts(entry.display_go).ToArray()); o.Append("  starmap label: ").Append(lt).Append(" (active=").Append(entry.display_go.activeInHierarchy).Append(")\n"); r.Check(lt.Contains(want), "starmap label shows the name"); }
                    }
                    r.Check(ds.TabTitle.titleText.text.Contains(want), "details title shows the name");
                    break;
                }
                case "rocket":
                {
                    Clustercraft craft = Components.Clustercrafts.Items.FirstOrDefault(c => c != null);
                    if (!r.Require(craft != null, "a rocket exists")) break;
                    var names = ClusterManager.Instance.WorldContainers.Where(w => w.GetComponent<AsteroidGridEntity>() != null).Select(w => w.GetComponent<AsteroidGridEntity>().Name).ToList();
                    string old = craft.Name;
                    ClusterMapSelectTool.Instance.Select(craft.GetComponent<KSelectable>());
                    yield return Kit.Frames(5);
                    EditableTitleBar t = ds.TabTitle;
                    o.Append("  rocket \"").Append(old).Append("\" pencil=").Append(t.editNameButton.gameObject.activeSelf).Append(" charLimit=").Append(t.inputField.characterLimit).Append('\n');
                    if (!r.Require(ds.target == craft.gameObject && t.editNameButton.gameObject.activeSelf, "rocket selected with its pencil")) break;
                    t.inputField.text = "B11 Rocket";
                    t.inputField.onEndEdit.Invoke("B11 Rocket");
                    yield return Kit.Frames(5);
                    var after = ClusterManager.Instance.WorldContainers.Where(w => w.GetComponent<AsteroidGridEntity>() != null).Select(w => w.GetComponent<AsteroidGridEntity>().Name).ToList();
                    o.Append("  rocket now \"").Append(craft.Name).Append("\"\n");
                    r.Equal("B11 Rocket", craft.Name, "rocket renamed");
                    r.Check(names.SequenceEqual(after), "no asteroid name changed");
                    craft.SetRocketName(old);
                    yield return Kit.Frames(3);
                    o.Append("  rocket name restored to \"").Append(craft.Name).Append("\"\n");
                    break;
                }
                case "dupe":
                {
                    MinionIdentity m = Kit.Dupes().FirstOrDefault();
                    if (!r.Require(m != null, "a Duplicant exists")) break;
                    if (ManagementMenu.Instance != null) ManagementMenu.Instance.CloseClusterMap();
                    yield return Kit.Frames(3);
                    Kit.Select(m.gameObject);
                    yield return Kit.Frames(5);
                    EditableTitleBar t = ds.TabTitle;
                    o.Append("  Duplicant ").Append(m.GetProperName()).Append(" pencil=").Append(t.editNameButton.gameObject.activeSelf).Append(" charLimit=").Append(t.inputField.characterLimit)
                        .Append(" (saved original ").Append(RenameAsteroids.originalCharacterLimit).Append(")\n");
                    r.Check(t.inputField.characterLimit != RenameAsteroids.MaxLength || RenameAsteroids.originalCharacterLimit == int.MinValue, "Duplicant title has the game's own limit, not the asteroid one",
                        "limit=" + t.inputField.characterLimit);
                    string old = m.GetProperName();
                    t.inputField.text = "B11Dupe";
                    t.inputField.onEndEdit.Invoke("B11Dupe");
                    yield return Kit.Frames(5);
                    r.Equal("B11Dupe", m.GetProperName(), "Duplicant rename still works");
                    m.SetName(old);
                    yield return Kit.Frames(2);
                    o.Append("  restored ").Append(m.GetProperName()).Append('\n');
                    break;
                }
                default: r.Check(false, "known ren step " + p[1]); break;
            }
        }

        // ================================================================== PipPlantNotice

        private static NotificationScreen.Entry PipEntry()
        {
            NotificationScreen s = NotificationScreen.Instance;
            if (s == null) return null;
            foreach (var kv in s.entriesByMessage) if (kv.Key == PipTitle && kv.Value != null) return kv.Value;
            return null;
        }

        private static List<GameObject> Pips() => Components.Brains.Items.Where(b => b != null && b.PrefabID().Name == "Squirrel").Select(b => b.gameObject).ToList();

        private static string NoteLine()
        {
            NotificationScreen.Entry e = PipEntry();
            if (e == null) return "no notice";
            string label = e.label != null ? string.Join(" | ", Kit.Texts(e.label).ToArray()) : "-";
            return "notice count=" + e.notifications.Count + " label=\"" + label + "\"";
        }

        private static IEnumerator Pip(string[] p, StringBuilder o, Report r)
        {
            PipPlantNotice f = Kit.Feature("PipPlantNotice") as PipPlantNotice;
            if (!r.Require(f != null, "PipPlantNotice registered")) yield break;
            switch (p[1])
            {
                case "setup":
                {
                    int pod = PodCell();
                    if (!r.Require(pod >= 0, "Printing Pod found")) break;
                    // A flat run of 7 open cells over natural solid ground, revealed, with head room, near the pod.
                    Grid.CellToXY(pod, out int px, out int py);
                    int found = -1;
                    int runLen = p.Length > 2 ? int.Parse(p[2]) : 7;
                    for (int d = 0; d < 40 && found < 0; d++)
                        for (int dy = -12; dy <= 12 && found < 0; dy++)
                            foreach (int dx in new[] { -d, d })
                            {
                                int start = Grid.XYToCell(px + dx, py + dy);
                                bool ok = true;
                                for (int k = 0; k < runLen && ok; k++)
                                {
                                    int c = Grid.OffsetCell(start, k, 0);
                                    int below = Grid.CellBelow(c), above = Grid.CellAbove(c);
                                    ok = Grid.IsValidCell(c) && Grid.IsValidCell(below) && Grid.IsValidCell(above) && Grid.WorldIdx[c] == Grid.WorldIdx[pod]
                                        && !Grid.Solid[c] && !Grid.Solid[above] && Grid.Element[c].IsGas && Grid.IsVisible(c)
                                        && Grid.Solid[below] && !Grid.Foundation[below] && Grid.Objects[below, (int)ObjectLayer.Building] == null
                                        && Grid.Objects[c, (int)ObjectLayer.Building] == null && Grid.Objects[c, (int)ObjectLayer.Plants] == null;
                                }
                                if (ok) { found = start; break; }
                            }
                    if (!r.Require(found >= 0, "a flat natural floor near the pod")) break;
                    int pipCell = Grid.OffsetCell(found, runLen / 2, 0);
                    GameObject pip = GameUtil.KInstantiate(Assets.GetPrefab(new Tag("Squirrel")), Grid.CellToPosCBC(pipCell, Grid.SceneLayer.Creatures), Grid.SceneLayer.Creatures);
                    pip.SetActive(true);
                    foreach (int k in new[] { 0, 1, runLen - 1 })
                    {
                        int c = Grid.OffsetCell(found, k, 0);
                        GameObject seed = GameUtil.KInstantiate(Assets.GetPrefab(new Tag("BasicSingleHarvestPlantSeed")), Grid.CellToPosCCC(c, Grid.SceneLayer.Ore), Grid.SceneLayer.Ore);
                        seed.SetActive(true);
                    }
                    Directory.CreateDirectory(Dir);
                    File.WriteAllText(PipFile, pipCell.ToString(Inv));
                    yield return Kit.Frames(5);
                    Grid.CellToXY(found, out int fx, out int fy);
                    o.Append("  floor run at ").Append(fx).Append(',').Append(fy).Append(" (cell ").Append(found).Append(") ground ").Append(Grid.Element[Grid.CellBelow(found)].name)
                        .Append("; Pip at cell ").Append(pipCell).Append(", seeds at +0,+1,+6\n");
                    Force(o);
                    break;
                }
                case "add":
                {
                    if (!r.Require(File.Exists(PipFile), "pip:setup ran (spot known)")) break;
                    int cell = int.Parse(File.ReadAllText(PipFile).Trim(), Inv);
                    for (int i = 0; i < int.Parse(p[2]); i++)
                    {
                        GameObject pip = GameUtil.KInstantiate(Assets.GetPrefab(new Tag("Squirrel")), Grid.CellToPosCBC(cell, Grid.SceneLayer.Creatures), Grid.SceneLayer.Creatures);
                        pip.SetActive(true);
                    }
                    foreach (int k in new[] { -2, 2, 4 })
                    {
                        int c = Grid.OffsetCell(cell, k, 0);
                        GameObject seed = GameUtil.KInstantiate(Assets.GetPrefab(new Tag("BasicSingleHarvestPlantSeed")), Grid.CellToPosCCC(c, Grid.SceneLayer.Ore), Grid.SceneLayer.Ore);
                        seed.SetActive(true);
                    }
                    yield return Kit.Frames(5);
                    Force(o);
                    break;
                }
                case "watch":
                {
                    int before = PipEntry()?.notifications.Count ?? 0;
                    SpeedControlScreen.Instance.SetSpeed(2);
                    Kit.Unpause();
                    float t0 = Time.realtimeSinceStartup, next = 0f;
                    int want = p.Length > 3 ? int.Parse(p[3]) : before + 1;
                    while (Time.realtimeSinceStartup - t0 < F(p[2]))
                    {
                        yield return null;
                        int now = PipEntry()?.notifications.Count ?? 0;
                        if (now >= want) break;
                        if (Time.realtimeSinceStartup - t0 > next)
                        {
                            next += 10f;
                            foreach (GameObject pip in Pips())
                            {
                                ChoreDriver drv = pip.GetComponent<ChoreDriver>();
                                Chore c = drv != null ? drv.GetCurrentChore() : null;
                                var mon = pip.GetSMI<SeedPlantingMonitor.Instance>();
                                o.Append("   t=").Append((Time.realtimeSinceStartup - t0).ToString("0", Inv)).Append(" pip cell ").Append(Grid.PosToCell(pip)).Append(" chore=").Append(c != null ? c.choreType.Id : "-")
                                    .Append(" nextSearch-in=").Append(mon != null ? (mon.nextSearchTime - Time.time).ToString("0", Inv) : "-").Append('\n');
                            }
                        }
                    }
                    o.Append("  after ").Append((Time.realtimeSinceStartup - t0).ToString("0.0", Inv)).Append(" s: ").Append(NoteLine()).Append('\n');
                    r.Check((PipEntry()?.notifications.Count ?? 0) >= want, "notice count reached " + want);
                    break;
                }
                case "notes":
                {
                    NotificationScreen.Entry e = PipEntry();
                    if (!r.Require(e != null, "a Pip notice is shown")) break;
                    o.Append("  ").Append(NoteLine()).Append('\n');
                    Notification n0 = e.notifications[0];
                    o.Append("  type=").Append(n0.Type).Append(" playSound=").Append(n0.playSound).Append(" expires=").Append(n0.expires).Append(" clearOnClick=").Append(n0.clearOnClick)
                        .Append(" age=").Append((KTime.Instance.UnscaledGameTime - n0.Time).ToString("0.0", Inv)).Append(" lifetime=").Append(NotificationScreen.Instance.lifetime).Append('\n');
                    o.Append("  tooltip: ").Append(n0.ToolTip(e.notifications, n0.tooltipData).Replace("\n", " / ")).Append('\n');
                    foreach (Notification n in e.notifications)
                    {
                        Transform t = n.clickFocus;
                        o.Append("   plant ").Append(t != null ? t.gameObject.GetProperName() + " cell " + Grid.PosToCell(t.gameObject) + " world " + t.gameObject.GetMyWorldId() : "gone").Append('\n');
                    }
                    if (e.label != null) o.Append("  label ").Append(R(ScreenRect((RectTransform)e.label.transform))).Append('\n');
                    break;
                }
                case "away":
                {
                    var other = ClusterManager.Instance.WorldContainers.FirstOrDefault(w => w.id != ClusterManager.Instance.activeWorldId && w.IsDiscovered && !w.IsModuleInterior);
                    if (other != null) ClusterManager.Instance.SetActiveWorld(other.id);
                    else CameraController.Instance.SetPosition(CameraController.Instance.transform.position + new Vector3(80, 40, 0));
                    Kit.Deselect();
                    yield return Kit.Frames(5);
                    o.Append("  active world ").Append(ClusterManager.Instance.activeWorldId).Append(" camera ").Append(Camera.main.transform.position).Append(" ").Append(NoteLine()).Append('\n');
                    break;
                }
                case "after":
                {
                    KSelectable sel = SelectTool.Instance.selected;
                    o.Append("  selected=").Append(sel != null ? sel.GetProperName() + " cell " + Grid.PosToCell(sel.gameObject) : "-").Append(" active world ").Append(ClusterManager.Instance.activeWorldId)
                        .Append(" camera ").Append(Camera.main.transform.position).Append(" ").Append(NoteLine()).Append('\n');
                    bool plant = sel != null && sel.HasTag(GameTags.Plant);
                    r.Check(plant, "a plant is selected after the click");
                    if (plant)
                    {
                        Vector3 cam = Camera.main.transform.position, pos = sel.transform.position;
                        r.Check(Vector2.Distance(new Vector2(cam.x, cam.y), new Vector2(pos.x, pos.y)) < 8f && sel.gameObject.GetMyWorldId() == ClusterManager.Instance.activeWorldId,
                            "camera went to the plant", "cam " + cam + " plant " + pos);
                    }
                    break;
                }
                case "expire":
                {
                    SpeedControlScreen.Instance.SetSpeed(2);
                    Kit.Unpause();
                    float t0 = Time.realtimeSinceStartup, goneAt = -1;
                    while (Time.realtimeSinceStartup - t0 < F(p[2]))
                    {
                        yield return null;
                        if (PipEntry() == null) { goneAt = Time.realtimeSinceStartup - t0; break; }
                    }
                    o.Append("  gone after ").Append(goneAt.ToString("0.0", Inv)).Append(" s unpaused; ").Append(NoteLine()).Append('\n');
                    break;
                }
                case "pausehold":
                {
                    if (!r.Require(PipEntry() != null, "a notice is shown before pausing")) break;
                    Kit.Pause();
                    yield return Kit.RealSeconds(F(p[2]));
                    r.Check(PipEntry() != null, "notice stays while paused", NoteLine());
                    break;
                }
                default: r.Check(false, "known pip step " + p[1]); break;
            }
        }

        private static void Force(StringBuilder o)
        {
            int n = 0;
            foreach (GameObject pip in Pips())
            {
                var mon = pip.GetSMI<SeedPlantingMonitor.Instance>();
                if (mon != null) { mon.nextSearchTime = 0f; n++; }
            }
            o.Append("  forced seed search on ").Append(n).Append(" Pip(s)\n");
        }
    }
}
