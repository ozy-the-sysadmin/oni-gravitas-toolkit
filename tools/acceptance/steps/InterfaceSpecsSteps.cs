// Steps for the interface and overlay options (tools/acceptance/): ZoomOut, SensorLimits, SandboxUnlock, DrywallHidesPipes,
// DebrisCard, MuteAlerts, GeyserCalculator, BuildingRanges, PipPlantOverlay, LogicLabels, HideAlerts, MaterialProperties,
// GermOverlayFilter, UnifiedRates. What a screen, overlay, card or tooltip shows is read from the live UI objects or from
// the text the game hands them, never from pixels.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using GravitasToolkit.Core;
using GravitasToolkit.Features;
using OniTests.Acceptance;
using PeterHan.PLib.Options;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OniTests
{
    public static class InterfaceSpecsSteps
    {
        private static GameObject TheBuilding(BuildingDef def) => ScenarioContext.Get("the " + Names.Plain(def.Name));

        private static string Plain(string s) => OniProbe.Ui.StripTags(s ?? "");

        private static string List(IEnumerable<string> texts, int max = 12)
        {
            List<string> all = texts.Where(t => !string.IsNullOrEmpty(t)).ToList();
            if (all.Count == 0) return "nothing";
            return string.Join(" | ", all.Take(max).ToArray()) + (all.Count > max ? " | ... (" + all.Count + " texts)" : "");
        }

        /// <summary>The label of a "Name: {0}" string, "Name:", as the game writes it before the value.</summary>
        private static string LabelOf(string format)
        {
            int at = format.IndexOf("{0}", StringComparison.Ordinal);
            return (at > 0 ? format.Substring(0, at) : format).Trim();
        }

        /// <summary>Puts the virtual mouse back after a step that placed it.</summary>
        private static void ReleaseMouseAfter()
        {
            if (ScenarioContext.Values.ContainsKey("mouse placed")) return;
            ScenarioContext.Values["mouse placed"] = true;
            ScenarioContext.OnCleanup(OniProbe.VirtualInput.ReleaseMouse);
        }

        /// <summary>Opens an overlay as its button in the overlay menu does; back to no overlay after the scenario.</summary>
        internal static void OpenOverlay(HashedString mode)
        {
            OverlayScreen screen = Expect.NotNull(OverlayScreen.Instance, "the overlay screen");
            ScenarioContext.OnCleanup(() =>
            {
                if (OverlayScreen.Instance != null && OverlayScreen.Instance.GetMode() != OverlayModes.None.ID)
                    OverlayScreen.Instance.ToggleOverlay(OverlayModes.None.ID, false);
            });
            if (screen.GetMode() != mode) screen.ToggleOverlay(mode, false);
        }

        /// <summary>The camera on the lab's middle, close enough that the whole lab is on screen.</summary>
        private static void LookAtLab()
        {
            Vector3 centre = Grid.CellToPosCCC(Lab.Cell(Lab.W / 2, Lab.H / 2), Grid.SceneLayer.Move);
            CameraController camera = CameraController.Instance;
            camera.SnapTo(new Vector3(centre.x, centre.y, camera.transform.position.z), 10f);
        }

        // ---------------------------------------------------------------- ZoomOut

        /// <summary>What the mouse wheel does over the world: the camera's Zoom Out action, many times over.</summary>
        [When("the player zooms the camera all the way out")]
        public static IEnumerator ZoomAllTheWayOut()
        {
            CameraController camera = Expect.NotNull(CameraController.Instance, "the camera");
            Vector3 position = camera.transform.position;
            float size = Camera.main.orthographicSize;
            ScenarioContext.OnCleanup(() => { if (CameraController.Instance != null) CameraController.Instance.SnapTo(position, size); });
            // The camera zooms only while the mouse is over the game window.
            OniProbe.VirtualInput.MoveTo(new Vector3(Screen.width / 2f, Screen.height / 2f, 0f));
            ReleaseMouseAfter();
            yield return Kit.Frames(2);
            for (int i = 0; i < 60; i++)
            {
                camera.OnKeyDown(new KButtonEvent(null, InputEventType.KeyDown, global::Action.ZoomOut));
                yield return null;
            }
            float target = camera.targetOrthographicSize;
            yield return Wait.Until(() => Camera.main.orthographicSize >= target - 0.5f, 20f,
                "the camera to reach the zoom asked for (" + target.ToString("0.#") + "; it is at " + Camera.main.orthographicSize.ToString("0.#") + ")");
        }

        [Then("the camera is zoomed out past the game's limit of {int}")]
        public static void ZoomedPastLimit(int limit)
        {
            float size = Camera.main.orthographicSize;
            Expect.That(size > limit + 0.5f, "zoomed all the way out, the camera stops at " + size.ToString("0.#") + "; want past " + limit);
        }

        // ---------------------------------------------------------------- SensorLimits

        /// <summary>
        /// Types the number into the threshold field of the building's sensor screen and leaves the field, as the player
        /// does (the field's end-of-edit event, which the game listens to).
        /// </summary>
        [When("the player types {int} as the {building}'s threshold")]
        public static IEnumerator TypesThreshold(int value, BuildingDef def)
        {
            yield return PortRobotSteps.OpensDetails(def);
            ThresholdSwitchSideScreen screen = Kit.SideScreen<ThresholdSwitchSideScreen>();
            Expect.That(screen != null, "the " + Names.Plain(def.Name) + "'s details have no threshold screen; they show "
                + string.Join(", ", Kit.SideScreens().Select(s => s.GetType().Name).ToArray()));
            KNumberInputField input = Expect.NotNull(screen.numberInput, "the threshold field");
            string text = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            input.field.text = text;
            input.field.onEndEdit.Invoke(text);
            yield return Kit.Frames(3);
        }

        [Then("the {building}'s threshold is {int}")]
        public static void ThresholdIs(BuildingDef def, int value)
        {
            IThresholdSwitch sensor = Expect.NotNull(TheBuilding(def).GetComponent<IThresholdSwitch>(), "a threshold on the " + Names.Plain(def.Name));
            Expect.That(Mathf.Abs(sensor.Threshold - value) < 0.5f,
                "the " + Names.Plain(def.Name) + "'s threshold is " + sensor.Threshold.ToString("0.#") + " (the game's maximum is " + sensor.RangeMax.ToString("0.#") + "); want " + value);
        }

        // ---------------------------------------------------------------- SandboxUnlock

        private static void CloseOptionScreens()
        {
            foreach (KScreen s in new KScreen[] { UnityEngine.Object.FindObjectOfType<GameOptionsScreen>(), UnityEngine.Object.FindObjectOfType<OptionsMenuScreen>() })
            {
                if (s != null) s.Deactivate();
            }
            if (PauseScreen.Instance != null) PauseScreen.Instance.Show(false);
        }

        [Given("sandbox is unlocked for the colony")]
        public static void SandboxUnlocked()
        {
            ScenarioContext.SetupOnly("unlocking sandbox");
            bool enabled = SaveGame.Instance.sandboxEnabled, active = Game.Instance.SandboxModeActive;
            SaveGame.Instance.sandboxEnabled = true;
            ScenarioContext.OnCleanup(() =>
            {
                CloseOptionScreens();
                SaveGame.Instance.sandboxEnabled = enabled;
                Game.Instance.SandboxModeActive = active;
                if (TopLeftControlScreen.Instance != null) TopLeftControlScreen.Instance.UpdateSandboxToggleState();
            });
        }

        /// <summary>Pause menu, Options, Game, then the sandbox button (a click on a KButton is its SignalClick).</summary>
        [When("the player presses the sandbox button in the game options")]
        public static IEnumerator PressesSandboxButton()
        {
            PauseScreen.Instance.Show(true);
            yield return Kit.Frames(5);
            PauseScreen.Instance.OnOptions();
            yield return Kit.Frames(5);
            OptionsMenuScreen menu = Expect.NotNull(UnityEngine.Object.FindObjectOfType<OptionsMenuScreen>(), "the options menu");
            menu.OnGameOptions();
            yield return Kit.Frames(8);
            GameOptionsScreen game = UnityEngine.Object.FindObjectOfType<GameOptionsScreen>();
            Expect.That(game != null && game.sandboxButton != null, "the game options have no sandbox button");
            game.sandboxButton.SignalClick(KKeyCode.Mouse0);
            yield return Kit.Frames(5);
            // A locked colony gets the game's warning instead; it is not what this step is for.
            OniProbe.Ui.CloseDialogs();
            CloseOptionScreens();
            yield return Kit.Frames(3);
        }

        [Then("sandbox is locked again for the colony")]
        public static void SandboxLockedAgain()
        {
            Expect.That(!SaveGame.Instance.sandboxEnabled, "the colony still has sandbox unlocked (sandbox mode is " + (Game.Instance.SandboxModeActive ? "on" : "off") + ")");
            Expect.That(!Game.Instance.SandboxModeActive, "sandbox is locked but its tools are still on");
        }

        // ---------------------------------------------------------------- DrywallHidesPipes

        private const string DrywallId = "ExteriorWall";

        private static GameObject DrywallAt(int cell)
        {
            GameObject wall = Grid.Objects[cell, (int)ObjectLayer.Backwall];
            return wall != null && wall.PrefabID() == (Tag)DrywallId ? wall : null;
        }

        /// <summary>
        /// A lab has Drywall behind every inside cell (the toolbox's lab carving builds it). As the player's build tool
        /// places it with sandbox Instant Build: on the next floor cell, in front of that Drywall, finished at once.
        /// </summary>
        [When("the player builds a {building} on the lab's Drywall")]
        public static IEnumerator BuildsOnLabDrywall(BuildingDef def)
        {
            Expect.That(Game.Instance.SandboxModeActive && SandboxToolParameterMenu.instance != null && SandboxToolParameterMenu.instance.settings.InstantBuild,
                "sandbox mode with Instant Build is off: a player builds at once only there");
            int cell = Lab.NextFloorCell(def.WidthInCells);
            Expect.That(DrywallAt(cell) != null, "the lab has no Drywall at the spot (its back wall layer holds "
                + (Grid.Objects[cell, (int)ObjectLayer.Backwall] == null ? "nothing" : Grid.Objects[cell, (int)ObjectLayer.Backwall].GetProperName()) + ")");
            Expect.That(def.IsValidPlaceLocation(null, cell, Orientation.Neutral, out string why), "the player cannot place a " + Names.Plain(def.Name) + " there: " + why);
            GameObject go = def.Build(cell, Orientation.Neutral, null, def.DefaultElements(), 293.15f, playsound: false, timeBuilt: GameClock.Instance.GetTime());
            Expect.That(go != null, "could not build a " + Names.Plain(def.Name));
            ScenarioContext.Add("the " + Names.Plain(def.Name), go);
            yield return Kit.Frames(5);
        }

        /// <summary>Depth is the z of the position: the smaller, the nearer the camera (Grid.GetLayerZ).</summary>
        [Then("the lab's Drywall is drawn in front of the {building}")]
        public static void LabDrywallInFront(BuildingDef def)
        {
            GameObject back = TheBuilding(def);
            GameObject wall = Expect.NotNull(DrywallAt(Grid.PosToCell(back)), "Drywall behind the " + Names.Plain(def.Name));
            float zWall = wall.transform.GetPosition().z, zBack = back.transform.GetPosition().z;
            Expect.That(zWall < zBack, "the Drywall is drawn at depth " + zWall.ToString("0.###") + ", behind the "
                + Names.Plain(def.Name) + " at " + zBack.ToString("0.###"));
        }

        // ---------------------------------------------------------------- DebrisCard

        [Given("loose {element}, {element} and {element} on one cell of the lab")]
        public static IEnumerator LooseItemsOnOneCell(Element a, Element b, Element c)
        {
            ScenarioContext.SetupOnly("dropping items");
            int cell = Lab.NextFloorCell(1);
            ScenarioContext.Values["the loose items' cell"] = cell;
            var names = new List<string>();
            foreach (Element element in new[] { a, b, c })
            {
                GameObject go = element.substance.SpawnResource(Grid.CellToPosCCC(cell, Grid.SceneLayer.Ore), 10f, 293f, byte.MaxValue, 0, prevent_merge: true);
                ScenarioContext.Add("the loose " + Names.Plain(element.name), go);
                names.Add(Plain(go.GetProperName()));
            }
            ScenarioContext.Values["the loose items"] = names;
            yield return Kit.Frames(5);
        }

        [When("the player points at the loose items")]
        public static IEnumerator PointsAtItems()
        {
            int cell = ScenarioContext.Values.TryGetValue("the loose items' cell", out object c) ? (int)c : throw new Exception("no loose items: \"Given loose ... on one cell of the lab\" first");
            LookAtLab();
            yield return Kit.Frames(3);
            ReleaseMouseAfter();
            yield return Kit.HoverAt(Grid.CellToPosCCC(cell, Grid.SceneLayer.Ore), 10);
        }

        [Given("a wire, a liquid pipe and a gas pipe run behind the loose items")]
        public static IEnumerator UtilitiesBehindItems()
        {
            ScenarioContext.SetupOnly("placing buildings");
            int cell = (int)ScenarioContext.Values["the loose items' cell"];
            foreach (string id in new[] { "Wire", "LiquidConduit", "GasConduit" })
            {
                GameObject go = Kit.SpawnBuilding(id, cell, out string fail);
                Expect.That(go != null, "cannot place " + id + ": " + fail);
                ScenarioContext.Add("the " + id, go);
            }
            yield return Kit.Frames(10);
        }

        /// <summary>Clicks on the loose items' cell until the gold row has gone once around the hover window and one further.</summary>
        [When("the player clicks the loose items' cell again and again")]
        public static IEnumerator ClicksThrough()
        {
            int cell = (int)ScenarioContext.Values["the loose items' cell"];
            Vector3 at = Grid.CellToPosCCC(cell, Grid.SceneLayer.Ore);
            Kit.Deselect();
            yield return PointsAtItems();
            var marked = new List<int>();
            int rows = DebrisCard.instance.rows.Count;
            for (int i = 0; i <= rows; i++)
            {
                yield return Kit.ClickWorld(at);
                yield return Kit.HoverAt(at, 5);
                marked.Add(DebrisCard.instance.rows.FindIndex(r => DebrisCard.instance.IsSelected(r, SelectTool.Instance.selected, cell)));
            }
            ScenarioContext.OnCleanup(Kit.Deselect);
            ScenarioContext.Values["the rows clicked"] = marked;
            ScenarioContext.Values["the number of rows"] = rows;
        }

        [Then("each click selects the next row down the hover window, then the top one")]
        public static void RowAfterRow()
        {
            var marked = (List<int>)ScenarioContext.Values["the rows clicked"];
            int rows = (int)ScenarioContext.Values["the number of rows"];
            string order = "rows selected, of " + rows + ": " + string.Join(", ", marked.Select(m => m.ToString()).ToArray());
            Expect.That(rows >= 6, "the hover window has fewer rows than things on the cell; " + order);
            Expect.That(marked[0] >= 0, "the first click selected no row; " + order);
            for (int i = 1; i < marked.Count; i++) Expect.That(marked[i] == (marked[i - 1] + 1) % rows, "a click did not go to the next row; " + order);
        }

        [Then("the hover card lists the loose items in one Debris card")]
        public static IEnumerator OneDebrisCard()
        {
            List<string> names = (List<string>)ScenarioContext.Values["the loose items"];
            // The classic hover card draws a DEBRIS card; the compact hover window a "Debris" group.
            string title = DebrisCard.TitleText;
            string[] titles = { DebrisCard.TitleText, DebrisCard.KindDebris };
            string text = "";
            Func<bool> listed = () =>
            {
                text = Kit.HoverText();
                return titles.Any(t =>
                {
                    int at = text.IndexOf(t, StringComparison.Ordinal);
                    return at >= 0 && names.All(n => text.IndexOf(n, at, StringComparison.OrdinalIgnoreCase) >= 0);
                });
            };
            float end = Time.realtimeSinceStartup + 10f;
            while (!listed() && Time.realtimeSinceStartup < end) yield return null;
            Expect.That(listed(), "the hover card has no \"" + title + "\" card listing " + string.Join(", ", names.ToArray()) + "; it reads: " + text.Replace("\n", " / "));
        }

        // ---------------------------------------------------------------- broken buildings and their alerts (MuteAlerts, HideAlerts)

        private static List<Notification> NotificationsOf(GameObject go)
        {
            Notifier notifier = go.GetComponent<Notifier>();
            NotificationManager manager = NotificationManager.Instance;
            if (notifier == null || manager == null) return new List<Notification>();
            return manager.notifications.Concat(manager.pendingNotifications).Where(n => n != null && n.Notifier == notifier).Distinct().ToList();
        }

        /// <summary>As damage that takes all its hit points does: the game posts its broken-building alert.</summary>
        [Given("the {building} is broken and raises its alert")]
        public static IEnumerator BrokenWithAlert(BuildingDef def)
        {
            ScenarioContext.SetupOnly("breaking a building");
            GameObject go = TheBuilding(def);
            BuildingHP hp = Expect.NotNull(go.GetComponent<BuildingHP>(), "hit points on the " + Names.Plain(def.Name));
            hp.DoDamage(hp.MaxHitPoints);
            yield return Kit.Frames(2);
            // Damage moves a healthy building to "imperfect" and a building at 0 hit points on to "broken": the same
            // event again settles one that stopped half way.
            if (!hp.smi.IsInsideState(hp.smi.sm.damaged)) hp.Trigger((int)GameHashes.BuildingReceivedDamage, hp);
            yield return Wait.Until(() => NotificationManager.Instance.notifications.Any(n => n != null && n.Notifier != null && n.Notifier.gameObject == go), 15f,
                "the broken " + Names.Plain(def.Name) + "'s alert");
            List<Notification> mine = NotificationsOf(go);
            ScenarioContext.Values["the alerts"] = mine;
            ScenarioContext.Values["the alert title"] = mine[0].titleText;
            ScenarioContext.Note("alert \"" + Plain(mine[0].titleText) + "\"");
        }

        // ---------------------------------------------------------------- MuteAlerts

        private static List<KIconButtonMenu.ButtonInfo> ShownButtons()
        {
            UserMenuScreen screen = UnityEngine.Object.FindObjectOfType<UserMenuScreen>();
            return screen != null ? new List<KIconButtonMenu.ButtonInfo>(screen.buttonInfos) : new List<KIconButtonMenu.ButtonInfo>();
        }

        /// <summary>Selects the building and presses Mute Alerts in the buttons under its name (the user menu screen).</summary>
        [When("the player mutes the alerts of the {building}")]
        public static IEnumerator MutesAlerts(BuildingDef def)
        {
            List<string> before = new List<string>(Options.Instance.MutedBuildings ?? new List<string>());
            ScenarioContext.OnCleanup(() =>
            {
                // The muted types are the player's, in the mod's settings: put them back as they were.
                Options.Instance.MutedBuildings = before;
                POptions.WriteSettings(Options.Instance);
                FeatureRegistry.All.First(f => f.Id == "MuteAlerts").OnOptionsChanged();
            });
            yield return PortRobotSteps.OpensDetails(def);
            List<KIconButtonMenu.ButtonInfo> buttons = ShownButtons();
            string label = MuteAlerts.MuteText;
            KIconButtonMenu.ButtonInfo button = buttons.FirstOrDefault(b => string.Equals(Names.Plain(b.text), label, StringComparison.OrdinalIgnoreCase));
            Expect.That(button != null && button.onClick != null, "the " + Names.Plain(def.Name) + " has no \"" + label + "\" button; its buttons: "
                + List(buttons.Select(b => "\"" + Names.Plain(b.text) + "\"")));
            button.onClick();
            yield return Kit.Frames(5);
        }

        [Then("the alert of the {building} is no longer shown")]
        public static IEnumerator AlertNotShown(BuildingDef def)
        {
            GameObject go = TheBuilding(def);
            List<Notification> alerts = (List<Notification>)ScenarioContext.Values["the alerts"];
            Func<List<Notification>> shown = () =>
            {
                NotificationManager manager = NotificationManager.Instance;
                var list = manager.notifications.Concat(manager.pendingNotifications).Where(n => n != null && alerts.Contains(n)).ToList();
                list.AddRange(NotificationsOf(go).Where(n => !list.Contains(n)));
                return list;
            };
            // Unmuted, the game keeps the alert; muted, it is taken down at once. A few seconds show it stays down.
            yield return Wait.GameTime(3f);
            List<Notification> left = shown();
            Expect.That(left.Count == 0, "the " + Names.Plain(def.Name) + "'s alert is still shown: " + List(left.Select(n => "\"" + Plain(n.titleText) + "\"")));
        }

        // ---------------------------------------------------------------- HideAlerts

        private static NotificationScreen.Entry ListEntry(string title)
        {
            NotificationScreen screen = NotificationScreen.Instance;
            return screen != null && screen.entriesByMessage.TryGetValue(title, out NotificationScreen.Entry e) && e != null && e.notifications.Count > 0 ? e : null;
        }

        /// <summary>
        /// Points at the alert's entry in the list (which shows its buttons) and presses the crossed eye. The press is the
        /// button's own click event: a real pointer is for the player.
        /// </summary>
        [When("the player hides that kind of alert for good")]
        public static IEnumerator HidesAlertKind()
        {
            string title = (string)ScenarioContext.Values["the alert title"];
            List<string> before = new List<string>(Options.Instance.HiddenAlerts ?? new List<string>());
            ScenarioContext.OnCleanup(() =>
            {
                // The hidden kinds are the player's, in the mod's settings: show again what this scenario hid.
                foreach (string t in (Options.Instance.HiddenAlerts ?? new List<string>()).Where(t => !before.Contains(t)).ToList())
                    HideAlerts.Show(t);
            });
            yield return Wait.Until(() => ListEntry(title) != null, 15f, "\"" + Plain(title) + "\" in the alert list");
            NotificationScreen.Entry entry = ListEntry(title);
            foreach (IPointerEnterHandler h in entry.label.GetComponents<IPointerEnterHandler>()) h.OnPointerEnter(null);
            yield return Kit.Frames(2);
            Transform group = entry.label.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "GtHideAlerts");
            Button hide = group != null ? group.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "Hide") : null;
            Expect.That(hide != null, "the \"" + Plain(title) + "\" entry has no hide button");
            hide.onClick.Invoke();
            yield return Kit.Frames(5);
        }

        /// <summary>What ScheduleManager plays for a schedule block's alert: one tone after another, counted as they are played.</summary>
        private static int chimeTones;

        private static void CountTone() => chimeTones++;

        [Given("the schedule chime is listened to")]
        public static void ListenToChime()
        {
            var harmony = new HarmonyLib.Harmony("OniTests.ScheduleChime");
            System.Reflection.MethodInfo tone = HarmonyLib.AccessTools.Method(typeof(ScheduleManager), nameof(ScheduleManager.PlayTone));
            harmony.Patch(tone, postfix: new HarmonyLib.HarmonyMethod(typeof(InterfaceSpecsSteps), nameof(CountTone)));
            ScenarioContext.OnCleanup(() => harmony.Unpatch(tone, HarmonyLib.HarmonyPatchType.Postfix, harmony.Id));
        }

        /// <summary>The call the game makes when a schedule goes from Work to Downtime.</summary>
        [When("the schedule's Downtime begins")]
        public static IEnumerator DowntimeBegins()
        {
            Schedule schedule = ScheduleManager.Instance.GetSchedules()[0];
            ScheduleBlock block = schedule.GetBlocks().First(b => b.GroupId == Db.Get().ScheduleGroups.Recreation.Id);
            ScenarioContext.Values["the alert title"] = string.Format(STRINGS.MISC.NOTIFICATIONS.SCHEDULE_CHANGED.NAME, schedule.name, block.name);
            chimeTones = 0;
            ScheduleManager.Instance.PlayScheduleAlarm(schedule, block, false);
            yield return Wait.GameTime(5f);
        }

        [Then("the schedule chime is heard")]
        public static void ChimeHeard() => Expect.That(chimeTones > 0, "no schedule chime was played");

        [Then("the schedule chime is not heard")]
        public static void ChimeNotHeard() => Expect.Equal(0, chimeTones, "tones of the schedule chime played");

        [Then("that kind of alert is no longer in the alert list")]
        public static IEnumerator KindNotInList()
        {
            string title = (string)ScenarioContext.Values["the alert title"];
            yield return Wait.GameTime(3f);
            NotificationScreen.Entry entry = ListEntry(title);
            Expect.That(entry == null, "the alert list still shows \"" + Plain(title) + "\" (" + (entry == null ? 0 : entry.notifications.Count) + " alert(s))");
        }

        // ---------------------------------------------------------------- GeyserCalculator

        [Given("a steam geyser in the lab")]
        public static IEnumerator SteamGeyser()
        {
            ScenarioContext.SetupOnly("placing a geyser");
            string id = "GeyserGeneric_" + GeyserGenericConfig.Steam;
            OccupyArea area = Assets.GetPrefab(new Tag(id)).GetComponent<OccupyArea>();
            int cell = Lab.NextFloorCell(area != null ? area.GetWidthInCells() : 2);
            GameObject go = TestLab.Spawn(id, cell, Grid.SceneLayer.BuildingBack);
            ScenarioContext.Add("the geyser", go);
            yield return Kit.Frames(10);
            Expect.That(go.GetComponent<Geyser>().configuration != null, "the geyser has no configuration");
        }

        [When("the player opens the geyser's details")]
        public static IEnumerator OpensGeyserDetails()
        {
            GameObject go = ScenarioContext.Get("the geyser");
            Kit.Focus(go);
            Kit.Select(go);
            ScenarioContext.OnCleanup(Kit.Deselect);
            yield return Kit.Frames(10);
        }

        /// <summary>The texts of the information panel (its effects and details), as shown.</summary>
        private static List<string> InfoPanelTexts()
        {
            SimpleInfoScreen info = UnityEngine.Object.FindObjectOfType<SimpleInfoScreen>();
            return info != null ? Kit.Texts(info.gameObject) : new List<string>();
        }

        [Then("the geyser's details show the mass of one eruption")]
        public static IEnumerator GeyserShowsEruptionMass()
        {
            GeyserConfigurator.GeyserInstanceConfiguration config = ScenarioContext.Get("the geyser").GetComponent<Geyser>().configuration;
            string want = string.Format(GeyserCalculator.EruptionText, GameUtil.GetFormattedMass(config.GetEmitRate() * config.GetOnDuration()));
            List<string> texts = new List<string>();
            float end = Time.realtimeSinceStartup + 10f;
            while (!(texts = InfoPanelTexts()).Any(t => t.Contains(want)) && Time.realtimeSinceStartup < end) yield return null;
            Expect.That(texts.Any(t => t.Contains(want)), "the geyser's details do not show \"" + want + "\"; they show: " + List(texts, 30));
        }

        // ---------------------------------------------------------------- BuildingRanges

        [Then("the area the {building} acts on is shown around it")]
        public static void AreaShown(BuildingDef def)
        {
            GameObject go = TheBuilding(def);
            RangeVisualizer range = go.GetComponent<RangeVisualizer>();
            Expect.That(range != null, "the selected " + Names.Plain(def.Name) + " shows no area");
            int origin = Grid.PosToCell(go), shown = 0;
            Grid.CellToXY(origin, out int ox, out int oy);
            for (int y = range.RangeMin.y; y <= range.RangeMax.y; y++)
                for (int x = range.RangeMin.x; x <= range.RangeMax.x; x++)
                {
                    int cell = Grid.XYToCell(ox + x, oy + y);
                    if (Grid.IsValidCell(cell) && Lab.InAnyLab(cell) && (range.BlockingCb == null || !range.BlockingCb(cell))) shown++;
                }
            Expect.That(shown > 0, "the " + Names.Plain(def.Name) + "'s area covers no open cell of the lab");
            ScenarioContext.Note(shown + " cells shown");
        }

        // ---------------------------------------------------------------- PipPlantOverlay

        private static int CellAboveBlock() =>
            Grid.CellAbove(ScenarioContext.Values.TryGetValue("the block", out object c) ? (int)c : throw new Exception("no block: \"Given a block of <element> in the lab\" first"));

        /// <summary>The overlay's button in the overlay menu must be there; pressing it opens the overlay.</summary>
        [When("the player opens the Pip Planting Overlay")]
        public static IEnumerator OpensPipOverlay()
        {
            OverlayMenu menu = Expect.NotNull(OverlayMenu.Instance, "the overlay menu");
            bool hasButton = menu.overlayToggleInfos.OfType<OverlayMenu.OverlayToggleInfo>().Any(t => t.simView == PipPlantOverlay.ModeId);
            Expect.That(hasButton, "the overlay menu has no Pip Planting Overlay button");
            LookAtLab();
            OpenOverlay(PipPlantOverlay.ModeId);
            yield return Kit.Frames(5);
        }

        [Then("the overlay marks the cell above the block as plantable")]
        public static IEnumerator MarksPlantable()
        {
            int cell = CellAboveBlock();
            string canPlantName = PipPlantOverlay.LegendCanPlant;
            OverlayScreen screen = OverlayScreen.Instance;
            LegendEntry canPlant = screen.currentModeInfo.mode.GetCustomLegendData()?.FirstOrDefault(e => e.name == canPlantName);
            Expect.That(canPlant != null, "the overlay's legend has no \"" + canPlantName + "\" entry");
            Func<SimDebugView, int, Color> colour = Expect.NotNull(
                SimDebugView.Instance.getColourFuncs.TryGetValue(PipPlantOverlay.ModeId, out var f) ? f : null, "the overlay's cell colours");
            Func<Color> now = () => colour(SimDebugView.Instance, cell);
            Func<bool> marked = () =>
            {
                Color c = now();
                return c.a > 0f && Mathf.Abs(c.r - canPlant.colour.r) < 0.02f && Mathf.Abs(c.g - canPlant.colour.g) < 0.02f && Mathf.Abs(c.b - canPlant.colour.b) < 0.02f;
            };
            float end = Time.realtimeSinceStartup + 10f;
            while (!marked() && Time.realtimeSinceStartup < end) yield return null;
            Color seen = now();
            string legend = string.Join(", ", (screen.currentModeInfo.mode.GetCustomLegendData() ?? new List<LegendEntry>())
                .Where(e => Mathf.Abs(e.colour.r - seen.r) < 0.02f && Mathf.Abs(e.colour.g - seen.g) < 0.02f && Mathf.Abs(e.colour.b - seen.b) < 0.02f)
                .Select(e => e.name).ToArray());
            Expect.That(marked(), "the cell above the block is " + (seen.a <= 0f ? "not marked" : "marked \"" + (legend.Length > 0 ? legend : seen.ToString()) + "\"")
                + "; want \"" + canPlantName + "\"");
        }

        // ---------------------------------------------------------------- LogicLabels

        [When("the player opens the automation overlay over the lab")]
        public static IEnumerator OpensAutomationOverlay()
        {
            LookAtLab();
            OpenOverlay(OverlayModes.Logic.ID);
            yield return Kit.Frames(10);
        }

        [Then("the automation overlay writes the {building}'s threshold on it")]
        public static IEnumerator WritesThreshold(BuildingDef def)
        {
            GameObject go = TheBuilding(def);
            IThresholdSwitch sensor = Expect.NotNull(go.GetComponent<IThresholdSwitch>(), "a threshold on the " + Names.Plain(def.Name));
            string value = Plain(sensor.Format(sensor.Threshold, true));
            Vector3 at = go.transform.GetPosition();
            Func<List<LocText>> labels = () => OverlayScreen.Instance.powerLabelParent.GetComponentsInChildren<LocText>(false)
                .Where(l => l.isActiveAndEnabled && l.gameObject.name == "GravitasToolkitLogicLabel").ToList();
            Func<LocText> mine = () => labels().FirstOrDefault(l =>
            {
                Vector3 p = l.rectTransform.position;
                string text = Plain(l.text).Trim();
                return Mathf.Abs(p.x - at.x) < 1.5f && p.y > at.y - 0.5f && p.y < at.y + 2.5f
                    && (text.StartsWith(">") || text.StartsWith("<")) && text.Contains(value);
            });
            float end = Time.realtimeSinceStartup + 10f;
            while (mine() == null && Time.realtimeSinceStartup < end) yield return null;
            Expect.That(mine() != null, "no label over the " + Names.Plain(def.Name) + " reads \"" + value + "\"; the overlay's labels read: "
                + List(labels().Select(l => "\"" + Plain(l.text) + "\"")));
        }

        // ---------------------------------------------------------------- MaterialProperties

        /// <summary>Opens the menu and presses the building's button, as the player picks a building to place.</summary>
        [When("the player picks the {building} in the {word} build menu")]
        public static IEnumerator PicksInBuildMenu(BuildingDef def, string menu)
        {
            PlanScreen screen = Expect.NotNull(PlanScreen.Instance, "the build menu");
            ScenarioContext.OnCleanup(() =>
            {
                if (PlanScreen.Instance == null) return;
                PlanScreen.Instance.CloseRecipe(false);
                PlanScreen.Instance.CloseCategoryPanel(false);
                if (SelectTool.Instance != null) SelectTool.Instance.Activate();
            });
            screen.OpenCategoryByName(menu);
            yield return Kit.Frames(5);
            Expect.That(screen.activeCategoryBuildingToggles.TryGetValue(def, out PlanBuildingToggle toggle) && toggle != null,
                "the " + menu + " build menu does not show the " + Names.Plain(def.Name));
            screen.OnSelectBuilding(toggle.gameObject, def);
            yield return Kit.Frames(10);
        }

        /// <summary>The first object from <paramref name="t"/> up that is switched off, as a path; null when all are on.</summary>
        private static string InactiveAncestor(Transform t)
        {
            for (; t != null; t = t.parent)
                if (!t.gameObject.activeSelf) return OniProbe.Ui.Path(t);
            return null;
        }

        /// <summary>The material buttons shown for the building: tag and the tooltip the button carries.</summary>
        private static List<KeyValuePair<Tag, string>> MaterialButtons(MaterialSelectionPanel panel)
        {
            var list = new List<KeyValuePair<Tag, string>>();
            foreach (MaterialSelector selector in panel.materialSelectors)
            {
                if (selector == null || !selector.gameObject.activeInHierarchy) continue;
                foreach (KeyValuePair<Tag, KToggle> kv in selector.ElementToggles)
                {
                    if (kv.Value == null || !kv.Value.gameObject.activeSelf) continue;
                    ToolTip tip = kv.Value.GetComponent<ToolTip>();
                    list.Add(new KeyValuePair<Tag, string>(kv.Key,
                        tip == null ? "" : string.Join("\n", Enumerable.Range(0, tip.multiStringCount).Select(i => tip.GetMultiString(i)).ToArray())));
                }
            }
            return list;
        }

        /// <summary>
        /// Reads the tooltips of the material buttons in the picked building's card. The card fills its buttons only while
        /// it is on screen (MaterialSelectionPanel.RefreshSelectors returns early otherwise); when it shows none, the step
        /// notes which object is switched off and reads the text the game gives each button instead
        /// (MaterialSelector.ConfigureMaterialTooltips: GameUtil.GetMaterialTooltips for each discovered material).
        /// </summary>
        [Then("each material offered shows its thermal conductivity, heat capacity and melting point in its tooltip")]
        public static IEnumerator MaterialTooltips()
        {
            ProductInfoScreen info = Expect.NotNull(PlanScreen.Instance.ProductInfoScreen, "the building's card");
            MaterialSelectionPanel panel = Expect.NotNull(info.materialSelectionPanel, "the card's material choice");
            List<KeyValuePair<Tag, string>> buttons = MaterialButtons(panel);
            float end = Time.realtimeSinceStartup + 5f;
            bool refreshed = false;
            while (buttons.Count == 0 && Time.realtimeSinceStartup < end)
            {
                if (!refreshed && panel.gameObject.activeInHierarchy)
                {
                    panel.RefreshSelectors();
                    refreshed = true;
                }
                yield return null;
                buttons = MaterialButtons(panel);
            }
            if (buttons.Count == 0)
            {
                BuildingDef def = info.currentDef;
                Expect.That(def != null, "no building is picked in the build menu");
                // What the card holds, for the run's output: each selector, whether it is on, and its buttons.
                string selectors = string.Join("; ", panel.materialSelectors.Select((m, i) => m == null ? i + ": none"
                    : i + ": " + (m.gameObject.activeInHierarchy ? "on" : "off") + ", " + m.ElementToggles.Count + " button(s) ("
                      + m.ElementToggles.Count(kv => kv.Value != null && kv.Value.gameObject.activeSelf) + " shown), ingredient "
                      + (m.activeIngredient != null ? m.activeIngredient.tag.Name : "none")).ToArray());
                var valid = new List<Tag>();
                foreach (string category in def.MaterialCategory)
                    foreach (Tag tag in MaterialSelector.GetValidMaterials(category))
                        if (!valid.Contains(tag)) valid.Add(tag);
                List<Tag> discovered = valid.Where(t => DiscoveredResources.Instance.IsDiscovered(t)).ToList();
                ScenarioContext.Note("the card for " + def.PrefabID + " (materials " + string.Join(", ", def.MaterialCategory) + ", "
                    + valid.Count + " valid, " + discovered.Count + " discovered) shows no material buttons (switched off: "
                    + (InactiveAncestor(panel.transform) ?? "nothing") + "; selectors " + selectors + "); reading the tooltip text the game gives each button");
                foreach (Tag tag in discovered.Count > 0 ? discovered : valid)
                    buttons.Add(new KeyValuePair<Tag, string>(tag, GameUtil.GetMaterialTooltips(tag)));
            }
            string conductivity = LabelOf(STRINGS.UI.ELEMENTAL.THERMALCONDUCTIVITY.NAME);
            string heat = LabelOf(STRINGS.UI.ELEMENTAL.SHC.NAME);
            string melting = LabelOf(STRINGS.UI.ELEMENTAL.MELTINGPOINT.NAME);
            int checkedCount = 0;
            foreach (KeyValuePair<Tag, string> kv in buttons)
            {
                Element element = ElementLoader.GetElement(kv.Key);
                if (element == null) continue;
                string text = Plain(kv.Value);
                var missing = new List<string>();
                // The game's own "High Thermal Conductivity" line has no value: the property's line has one.
                if (!Regex.IsMatch(text, Regex.Escape(conductivity) + @"\s*[0-9]")) missing.Add(conductivity);
                if (!text.Contains(heat)) missing.Add(heat);
                if (element.IsSolid && element.highTempTransition != null && !text.Contains(melting)) missing.Add(melting);
                Expect.That(missing.Count == 0, Names.Plain(element.name) + "'s tooltip lacks " + string.Join(", ", missing.ToArray()) + "; it reads: " + text.Replace("\n", " / "));
                checkedCount++;
            }
            Expect.That(checkedCount > 0, "the build menu offers no material for it (" + buttons.Count + " button(s), none an element)");
            ScenarioContext.Note(checkedCount + " material tooltip(s) read");
        }

        // ---------------------------------------------------------------- GermOverlayFilter

        private static Klei.AI.Disease Germ(string name) =>
            Db.Get().Diseases.resources.FirstOrDefault(x => string.Equals(Names.Plain(x.Name), name, StringComparison.OrdinalIgnoreCase)
                || string.Equals(x.Id, name, StringComparison.OrdinalIgnoreCase)) ?? throw new StepFailed("no germ type called \"" + name + "\"");

        [Given("the air in the middle of the lab carries {int} {string} germs")]
        public static IEnumerator GermsInLab(int count, string germ)
        {
            ScenarioContext.SetupOnly("adding germs");
            int cell = Lab.Cell(Lab.W / 2, Lab.H / 2);
            SimMessages.ModifyDiseaseOnCell(cell, Db.Get().Diseases.GetIndex(Germ(germ).IdHash), count);
            ScenarioContext.Values["the germ cell"] = cell;
            yield return Wait.Until(() => Grid.DiseaseCount[cell] > 0, 10f, "the germs in the lab");
        }

        /// <summary>Opens the germ overlay and clicks the germ type's row in its legend (a pointer click on the row).</summary>
        [When("the player clicks {string} in the germ overlay's legend")]
        public static IEnumerator ClicksGermLegend(string germ)
        {
            Klei.AI.Disease d = Germ(germ);
            int idx = Db.Get().Diseases.GetIndex(d.IdHash);
            ScenarioContext.OnCleanup(() => { if (GermOverlayFilter.IsHidden(idx)) GermOverlayFilter.Toggle(idx); });
            LookAtLab();
            OpenOverlay(OverlayModes.Disease.ID);
            yield return Kit.Frames(10);
            OverlayLegend legend = Expect.NotNull(OverlayLegend.Instance, "the overlay legend");
            List<GameObject> rows = legend.activeUnitObjs ?? new List<GameObject>();
            GameObject row = rows.FirstOrDefault(u => u != null && u.GetComponentInChildren<LocText>() is LocText l && string.Equals(Names.Plain(l.text), Names.Plain(d.Name), StringComparison.OrdinalIgnoreCase));
            Expect.That(row != null, "the germ overlay's legend has no \"" + germ + "\" row; it lists "
                + List(rows.Where(u => u != null).Select(u => u.GetComponentInChildren<LocText>()).Where(l => l != null).Select(l => Names.Plain(l.text)), 20));
            var click = new PointerEventData(UnityEngine.EventSystems.EventSystem.current) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(row, click, ExecuteEvents.pointerClickHandler);
            yield return Kit.Frames(5);
        }

        [Then("the germ overlay draws no {string} germs in the lab")]
        public static void DrawsNoGerms(string germ)
        {
            int cell = (int)ScenarioContext.Values["the germ cell"];
            byte idx = Db.Get().Diseases.GetIndex(Germ(germ).IdHash);
            Expect.That(Grid.DiseaseIdx[cell] == idx && Grid.DiseaseCount[cell] > 0,
                "the " + germ + " germs left the lab's cell (it holds " + Grid.DiseaseCount[cell] + " germs of type " + Grid.DiseaseIdx[cell] + ")");
            Func<SimDebugView, int, Color> colour = SimDebugView.Instance.getColourFuncs[OverlayModes.Disease.ID];
            Color seen = colour(SimDebugView.Instance, cell);
            Expect.That(seen.a <= 0f, "the germ overlay still colours the cell with " + Grid.DiseaseCount[cell] + " " + germ + " germs (alpha " + seen.a.ToString("0.##") + ")");
        }

        // ---------------------------------------------------------------- UnifiedRates

        [Then("the {building}'s details give its rates per second and per cycle")]
        public static IEnumerator RatesBothWays(BuildingDef def)
        {
            string perSecond = STRINGS.UI.UNITSUFFIXES.PERSECOND, perCycle = STRINGS.UI.UNITSUFFIXES.PERCYCLE;
            var both = new Regex(Regex.Escape(perSecond) + @"\s*\([^)]*" + Regex.Escape(perCycle) + @"\)");
            List<string> texts = new List<string>();
            float end = Time.realtimeSinceStartup + 10f;
            while (!(texts = InfoPanelTexts()).Any(t => both.IsMatch(t)) && Time.realtimeSinceStartup < end) yield return null;
            Expect.That(texts.Any(t => both.IsMatch(t)), "no rate in the " + Names.Plain(def.Name) + "'s details is given per second and per cycle; its rates read: "
                + List(texts.Where(t => t.Contains(perSecond) || t.Contains(perCycle)), 20));
        }
    }
}
