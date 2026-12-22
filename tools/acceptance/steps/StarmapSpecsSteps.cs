// Expanded starmap (ExpandedStarmap and its settings, Spaced Out): steps for ExpandedStarmap.feature. Most scenarios run on
// AcceptanceStarmap.sav, a colony made with New colony's Space sheet (a sun, wormholes, discoveries placed): the base save's
// starting asteroid stands on the centre hex the sun needs, and the light of each asteroid is written at generation.
// The rocket steps share SystemSpecsSteps' "sss.rocket" and "sss.fog" values, so "Given a rocket in space" and the steps
// here speak of the same rocket and put the same fog back.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GravitasToolkit.Core;
using GravitasToolkit.Features.NewColony.Ui;
using GravitasToolkit.Features.Space;
using OniTests.Acceptance;
using TUNING;
using UnityEngine;
using UnityEngine.EventSystems;

namespace OniTests
{
    public static class StarmapSpecsSteps
    {
        private const string RocketKey = "sss.rocket";
        private const string FogKey = "sss.fog";
        private const string EclipseKey = "starmap: eclipse start";
        private const string FlareKey = "starmap: flare start";
        private const string PairKey = "starmap: wormhole pair";
        private const string PanelKey = "starmap: solar panel";
        private const string RecordKey = "starmap: derelict";
        private const string ItemsKey = "starmap: derelict items";
        private const string SchematicKey = "starmap: schematic";
        private const string LightLine = "GravitasToolkitLight";

        // ---------------------------------------------------------------- Shared

        private static T Value<T>(string key, string missing) =>
            ScenarioContext.Values.TryGetValue(key, out object v) && v is T t ? t : throw new Exception(missing);

        private static Clustercraft Rocket() => Value<Clustercraft>(RocketKey, "no rocket: a \"Given ... rocket ... in space\" step first");

        private static string Hex(AxialI h) => "hex " + h.r + "," + h.q;

        private static SpaceColonyData Sky() =>
            SpaceColonyData.Instance ?? throw new Exception("this colony was not made with New colony's Space sheet (no sun): load AcceptanceStarmap.sav");

        private static WorldContainer HomeWorld() => ClusterManager.Instance.GetStartWorld();

        /// <summary>Puts the starmap's fog back as it is now when the scenario ends (once per scenario, shared with SystemSpecsSteps).</summary>
        private static void KeepFog()
        {
            if (ScenarioContext.Values.ContainsKey(FogKey)) return;
            var before = new Dictionary<AxialI, float>(ClusterGrid.Instance.GetFOWManager().m_revealPointsByCell);
            ScenarioContext.Values[FogKey] = before;
            ScenarioContext.OnCleanup(() =>
            {
                ClusterFogOfWarManager.Instance now = ClusterGrid.Instance?.GetFOWManager();
                if (now == null) return;
                now.m_revealPointsByCell.Clear();
                foreach (KeyValuePair<AxialI, float> kv in before) now.m_revealPointsByCell[kv.Key] = kv.Value;
            });
        }

        private static List<string> NoticeTitles() => NotificationScreen.Instance == null ? new List<string>()
            : NotificationScreen.Instance.entriesByMessage.Where(kv => kv.Value != null && kv.Value.notifications.Count > 0).Select(kv => Names.Plain(kv.Key)).ToList();

        /// <summary>Waits up to <paramref name="seconds"/> of game time for a notice titled <paramref name="title"/>.</summary>
        private static IEnumerator NoticeShown(string title, float seconds)
        {
            string want = Names.Plain(title);
            yield return Wait.GameTime(seconds, () => NoticeTitles().Contains(want),
                () => "no notice \"" + want + "\"; the notices: " + string.Join(" | ", NoticeTitles().ToArray()));
        }

        /// <summary>A setting as the options screen sets it; put back after.</summary>
        private static void SetSetting(string property, object value)
        {
            System.Reflection.PropertyInfo setting = typeof(Options).GetProperty(property);
            object before = setting.GetValue(Options.Instance);
            ScenarioContext.OnCleanup(() =>
            {
                setting.SetValue(Options.Instance, before);
                FeatureRegistry.ApplyOptions();
            });
            setting.SetValue(Options.Instance, value);
            FeatureRegistry.ApplyOptions();
        }

        /// <summary>Every notice posted from now on: some expire, or give way to another, before a step can look.</summary>
        private static void RecordNotices()
        {
            List<string> posted = new List<string>();
            Action<Notification> added = n => { if (n != null) posted.Add(Names.Plain(n.titleText)); };
            // The publicized game assembly shows the event and its backing field under one name: through its EventInfo.
            System.Reflection.EventInfo addedEvent = typeof(NotificationManager).GetEvent("notificationAdded");
            NotificationManager manager = NotificationManager.Instance;
            addedEvent.AddEventHandler(manager, added);
            ScenarioContext.OnCleanup(() => { if (manager != null) addedEvent.RemoveEventHandler(manager, added); });
            ScenarioContext.Values[PostedKey] = posted;
        }

        private static void CloseEventWindows()
        {
            foreach (EventInfoScreen screen in UnityEngine.Object.FindObjectsOfType<EventInfoScreen>())
                if (screen != null && screen.isActiveAndEnabled) screen.Deactivate();
        }

        /// <summary>Polls a condition on unscaled time (the game may be paused): UI that refreshes itself.</summary>
        private static IEnumerator UiUntil(Func<bool> cond, float realSeconds)
        {
            float end = Time.realtimeSinceStartup + realSeconds;
            while (!cond() && Time.realtimeSinceStartup < end) yield return null;
        }

        /// <summary>
        /// A rocket built on the starting asteroid's surface with Instant Build, as SystemSpecsSteps' "a rocket in space" builds
        /// one, but with the modules given (engine first, nosecone last), and launched toward a hex two rings out; without fuel
        /// it stops one hex out. <paramref name="beforeLaunch"/> runs once the modules stand on the pad. Removed after.
        /// </summary>
        private static IEnumerator LaunchRocket(string[] modules, Func<Clustercraft, IEnumerator> beforeLaunch = null)
        {
            if (!DlcManager.FeatureClusterSpaceEnabled()) throw new StepFailed("a rocket in space needs Spaced Out's starmap; this colony has none");
            WorldContainer home = HomeWorld();
            if (ClusterManager.Instance.activeWorldId != home.id) ClusterManager.Instance.SetActiveWorld(home.id);
            int surface = ClusterManager.Instance.GetRandomSurfaceCell(home.id, 9);
            if (surface < 0) throw new Exception("no 9-cell stretch of surface under open sky on " + home.GetProperName() + " for a Launch Pad");
            var made = new List<GameObject>();
            ScenarioContext.OnCleanup(() =>
            {
                for (int i = made.Count - 1; i >= 0; i--)
                    if (made[i] != null) Util.KDestroyGameObject(made[i]);
            });
            var log = new System.Text.StringBuilder();
            GameObject pad = TestLab.Build(LaunchPadConfig.ID, Grid.OffsetCell(surface, -4, 0), log, "the Launch Pad");
            if (pad == null) throw new Exception("could not place the Launch Pad: " + log.ToString().Trim());
            made.Add(pad);
            yield return Kit.Frames(5);
            bool instant = DebugHandler.InstantBuildMode;
            DebugHandler.InstantBuildMode = true;
            try
            {
                BuildingDef engineDef = Assets.GetBuildingDef(modules[0]);
                GameObject top = pad.GetComponent<LaunchPad>().AddBaseModule(engineDef, engineDef.DefaultElements());
                if (top == null) throw new Exception("the Launch Pad took no " + Names.Plain(engineDef.Name));
                made.Add(top);
                yield return Kit.Frames(5);
                for (int m = 1; m < modules.Length; m++)
                {
                    BuildingDef def = Assets.GetBuildingDef(modules[m]);
                    top = top.GetComponent<ReorderableBuilding>().AddModule(def, def.DefaultElements());
                    if (top == null) throw new Exception("the rocket took no " + Names.Plain(def.Name));
                    made.Add(top);
                    if (modules[m] == SolarPanelModuleConfig.ID) ScenarioContext.Values[PanelKey] = top.GetComponent<ModuleSolarPanel>();
                    yield return Kit.Frames(5);
                }
            }
            finally
            {
                DebugHandler.InstantBuildMode = instant;
            }
            yield return Kit.Frames(20);
            Clustercraft craft = pad.GetComponent<LaunchPad>().LandedRocket?.CraftInterface.GetComponent<Clustercraft>();
            if (craft == null) throw new Exception("the Launch Pad holds no rocket after placing its modules");
            made.Insert(0, craft.gameObject);
            if (beforeLaunch != null) yield return beforeLaunch(craft);
            List<AxialI> ring2 = AxialUtil.GetRing(craft.Location, 2).Where(h => ClusterGrid.Instance.IsValidCell(h) && ClusterGrid.Instance.GetEntitiesOnCell(h).Count == 0).ToList();
            if (ring2.Count == 0) throw new Exception("no empty hex two rings from " + home.GetProperName());
            KeepFog();
            ClusterGrid.Instance.GetFOWManager().RevealLocation(ring2[0], 0, 0);
            ClusterDestinationSelector selector = craft.ModuleInterface.GetClusterDestinationSelector();
            selector.SetDestination(ring2[0]);
            yield return Kit.Frames(5);
            DebugHandler.InstantBuildMode = true;
            try
            {
                craft.Launch(false);
            }
            finally
            {
                DebugHandler.InstantBuildMode = instant;
            }
            yield return Wait.GameTime(120f, () => craft.Status == Clustercraft.CraftStatus.InFlight,
                () => "the new rocket is " + craft.Status + ", not in flight (at " + Hex(craft.Location) + ")");
            ScenarioContext.Values[RocketKey] = craft;
            ScenarioContext.Note("the rocket: " + craft.Name + " at " + Hex(craft.Location));
        }

        /// <summary>The rocket at <paramref name="hex"/> as the end of a one-way flight there; put back after.</summary>
        private static void StopRocketAt(Clustercraft craft, AxialI hex)
        {
            RocketClusterDestinationSelector selector = craft.GetComponent<RocketClusterDestinationSelector>();
            AxialI start = craft.Location, destination = selector.GetDestination();
            bool repeat = selector.Repeat;
            ScenarioContext.OnCleanup(() =>
            {
                if (craft == null) return;
                craft.Location = start;
                selector.SetDestination(destination);
                selector.Repeat = repeat;
            });
            selector.Repeat = false;
            selector.SetDestination(hex);
            craft.Location = hex;
        }

        // ---------------------------------------------------------------- New colony's Space sheet (ExpandedStarmap)

        [When("the player clicks the Space button in the New colony window")]
        public static IEnumerator ClicksSpaceButton()
        {
            NcWindow w = Expect.NotNull(NcWindow.Current, "the New colony window");
            Expect.That(w.SpaceButton != null && w.SpaceButton.gameObject.activeInHierarchy, "the New colony window has no Space button in its toolbar");
            ExecuteEvents.Execute(w.SpaceButton.gameObject, new PointerEventData(UnityEngine.EventSystems.EventSystem.current) { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
            yield return Kit.Frames(10);
        }

        [Then("the New colony window's Space sheet is open")]
        public static IEnumerator SpaceSheetOpen()
        {
            NcWindow w = Expect.NotNull(NcWindow.Current, "the New colony window");
            yield return UiUntil(() => w.SpaceSheet != null && w.SpaceSheet.IsOpen, 5f);
            Expect.That(w.SpaceSheet != null && w.SpaceSheet.IsOpen, "the Space button opened no Space sheet");
        }

        // ---------------------------------------------------------------- The sun (SpaceSun)

        [Given("the whole starmap is revealed")]
        public static IEnumerator WholeStarmapRevealed()
        {
            ScenarioContext.SetupOnly("revealing the starmap");
            KeepFog();
            // Revealing a hex may discover the asteroid on it, which no cleanup takes back.
            ScenarioContext.ReloadAfter("the whole starmap was revealed");
            ClusterGrid.Instance.GetFOWManager().RevealLocation(AxialI.ZERO, ClusterGrid.Instance.numRings, 0);
            yield return Kit.Frames(10);
        }

        [When("the player opens the starmap")]
        public static IEnumerator OpensStarmap()
        {
            ScenarioContext.OnCleanup(() =>
            {
                if (ManagementMenu.Instance != null) ManagementMenu.Instance.CloseClusterMap();
            });
            ManagementMenu.Instance.OpenClusterMap();
            yield return Kit.Frames(20);
        }

        [Then("the starmap shows the sun on its centre hex")]
        public static IEnumerator StarmapShowsSun()
        {
            Func<ClusterGridEntity> shown = () => ClusterMapScreen.Instance == null ? null
                : ClusterMapScreen.Instance.m_gridEntityVis.Keys.FirstOrDefault(e => e is SunEntity && e.Location == AxialI.ZERO);
            yield return UiUntil(() => shown() != null, 5f);
            Expect.That(shown() != null, "the starmap shows nothing of the sun on its centre hex; there: "
                + string.Join(", ", ClusterGrid.Instance.GetEntitiesOnCell(AxialI.ZERO).Select(e => e.Name).ToArray()));
        }

        [Then("the sun stands on the starmap's centre hex")]
        public static IEnumerator SunStands()
        {
            Func<bool> there = () => ClusterGrid.Instance.cellContents.TryGetValue(AxialI.ZERO, out List<ClusterGridEntity> on) && on.Any(e => e is SunEntity);
            yield return Wait.GameTime(5f, there, () => "no sun on the starmap's centre hex; there: "
                + string.Join(", ", ClusterGrid.Instance.GetEntitiesOnCell(AxialI.ZERO).Select(e => e.Name).ToArray()));
            Expect.That(ClusterGrid.Instance.IsCellVisible(AxialI.ZERO), "the sun's hex is hidden in the fog");
        }

        private static List<WorldContainer> Planetoids() => ClusterManager.Instance.WorldContainers
            .Where(w => w != null && !w.IsModuleInterior && w.GetComponent<AsteroidGridEntity>() != null).ToList();

        private static Transform LabelLine(WorldContainer world)
        {
            ClusterNameDisplayScreen screen = ClusterNameDisplayScreen.Instance;
            ClusterNameDisplayScreen.Entry entry = screen == null ? null : screen.GetEntry(world.GetComponent<AsteroidGridEntity>());
            if (entry?.display_go == null) return null;
            return entry.display_go.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == LightLine);
        }

        private static string ExpectedLux(WorldContainer world)
        {
            SkyEvents.Factors(world.id, out float light, out float rads);
            return light <= 0f ? (string)SpaceText.EclipseLabel : string.Format(SpaceText.LuxShortFormat, SpaceArt.Short(world.sunlight * light));
        }

        /// <summary>Each planetoid whose label the starmap shows has the second line, and its light reads as the world's own.</summary>
        [Then("every planetoid's label on the starmap shows its light and radiation")]
        public static IEnumerator LabelsShowLight()
        {
            List<WorldContainer> worlds = Planetoids().Where(w => ClusterGrid.Instance.IsCellVisible(w.GetComponent<AsteroidGridEntity>().Location)).ToList();
            Expect.That(worlds.Count >= 2, "the starmap shows " + worlds.Count + " planetoid(s); two are needed to compare");
            Func<List<string>> wrong = () => worlds.Where(w =>
            {
                Transform line = LabelLine(w);
                LocText lux = line == null || !line.gameObject.activeInHierarchy ? null : line.Find("Lux")?.GetComponent<LocText>();
                LocText rads = line == null ? null : line.Find("Rads")?.GetComponent<LocText>();
                return lux == null || rads == null || string.IsNullOrEmpty(rads.text) || lux.text != ExpectedLux(w);
            }).Select(w =>
            {
                Transform line = LabelLine(w);
                LocText lux = line?.Find("Lux")?.GetComponent<LocText>();
                return Names.Plain(w.GetProperName()) + (line == null ? " (no light line)" : !line.gameObject.activeInHierarchy ? " (light line hidden)"
                    : " (shows \"" + (lux == null ? "" : lux.text) + "\", its light is " + ExpectedLux(w) + ")");
            }).ToList();
            yield return UiUntil(() => wrong().Count == 0, 10f);
            List<string> bad = wrong();
            Expect.That(bad.Count == 0, "planetoid labels without their light: " + string.Join(", ", bad.ToArray()));
        }

        [Then("planetoids nearer the sun have more light")]
        public static void NearerBrighter()
        {
            List<WorldContainer> worlds = Planetoids().OrderBy(w => AxialUtil.GetDistance(AxialI.ZERO, w.GetComponent<AsteroidGridEntity>().Location)).ToList();
            for (int i = 1; i < worlds.Count; i++)
            {
                int dNear = AxialUtil.GetDistance(AxialI.ZERO, worlds[i - 1].GetComponent<AsteroidGridEntity>().Location);
                int dFar = AxialUtil.GetDistance(AxialI.ZERO, worlds[i].GetComponent<AsteroidGridEntity>().Location);
                Expect.That(dNear == dFar || worlds[i - 1].sunlight >= worlds[i].sunlight,
                    Names.Plain(worlds[i - 1].GetProperName()) + " (" + dNear + " hexes from the sun) has " + worlds[i - 1].sunlight + " lux, "
                    + Names.Plain(worlds[i].GetProperName()) + " (" + dFar + " hexes) " + worlds[i].sunlight + " lux");
            }
        }

        // ---------------------------------------------------------------- Eclipses (SkyEvents)

        /// <summary>The colony's sky schedule put back after the scenario; returns the asteroid's place in it.</summary>
        private static int KeepSkySchedule(SpaceColonyData data, WorldContainer world)
        {
            int entry = data.Entry(world.id);
            Expect.That(entry >= 0, world.GetProperName() + " has no place in the colony's Space settings");
            int seed = data.seed, from = data.hazardsFrom, eclipses = data.eclipses, flares = data.flares, level = data.flareLevel[entry];
            ScenarioContext.OnCleanup(() =>
            {
                data.seed = seed;
                data.hazardsFrom = from;
                data.eclipses = eclipses;
                data.flares = flares;
                data.flareLevel[entry] = level;
                SkyEvents.Refresh();
            });
            // A notice cannot be taken back once shown.
            ScenarioContext.ReloadAfter("an eclipse or a flare was scheduled");
            return entry;
        }

        /// <summary>
        /// The colony's asteroid gets an eclipse at the next 30 % of a day at least 20 s ahead: the schedule counts from
        /// the cycle sky events started and the colony's seed, so both are set (and put back after) to place one there.
        /// </summary>
        [Given("an eclipse of the colony's asteroid is due within a cycle")]
        public static void EclipseDue()
        {
            ScenarioContext.SetupOnly("scheduling an eclipse");
            SpaceColonyData data = Sky();
            Expect.That(data.HasStar, "this colony has no sun");
            WorldContainer home = HomeWorld();
            int entry = KeepSkySchedule(data, home);
            int seed = data.seed;
            if (data.eclipses <= 0) data.eclipses = 2;
            float now = GameClock.Instance.GetTimeInCycles();
            int n = Mathf.Max(1, Mathf.CeilToInt(now + 20f / 600f - 0.3f));
            float start = n + 0.3f;
            for (int s = 0; s < 100000; s++)
            {
                data.seed = seed + s;
                int hf = n - data.EclipsePhase(entry);
                if (hf < 0) continue;
                data.hazardsFrom = hf;
                if (Mathf.Abs(data.EclipseStartAtOrAfter(entry, now) - start) < 0.001f)
                {
                    ScenarioContext.Values[EclipseKey] = start;
                    ScenarioContext.Note("eclipse of " + home.GetProperName() + " at cycle " + start.ToString("0.00") + " (now " + now.ToString("0.00") + ")");
                    return;
                }
            }
            throw new Exception("no seed gives " + home.GetProperName() + " an eclipse at cycle " + start);
        }

        [When("the time of the eclipse comes")]
        public static IEnumerator EclipseComes() =>
            ClockPasses(Value<float>(EclipseKey, "no eclipse: \"Given an eclipse of the colony's asteroid is due within a cycle\" first"), "eclipse");

        /// <summary>Waits until 15 s after an event's start.</summary>
        private static IEnumerator ClockPasses(float start, string what)
        {
            float seconds = (start - GameClock.Instance.GetTimeInCycles()) * 600f + 15f;
            yield return Wait.GameTime(seconds + 30f, () => GameClock.Instance.GetTimeInCycles() >= start + 15f / 600f,
                () => "the game clock is at cycle " + GameClock.Instance.GetTimeInCycles().ToString("0.000") + ", the " + what + " starts at " + start.ToString("0.000"));
        }

        [Then("the colony's asteroid gets no sunlight")]
        public static IEnumerator NoSunlight()
        {
            WorldContainer home = HomeWorld();
            yield return Wait.GameTime(8f, () => home.currentSunlightIntensity <= 0f,
                () => home.GetProperName() + " gets " + home.currentSunlightIntensity.ToString("0") + " lux of sunlight");
        }

        [Then("a notice says an eclipse began on the colony's asteroid")]
        public static IEnumerator EclipseNotice() => NoticeShown(string.Format(SpaceText.EclipseNotificationFormat, HomeWorld().GetProperName()), 8f);

        [Given("the eclipse and flare notices are turned off")]
        public static void SkyNoticesOff() => SetSetting(nameof(Options.SkyEventsNotices), false);

        [When("the player turns the Eclipses setting off")]
        public static void EclipsesOff() => SetSetting(nameof(Options.SkyEventsEclipses), false);

        [When("the player turns the Solar flares setting off")]
        public static void FlaresOff() => SetSetting(nameof(Options.SkyEventsFlares), false);

        [Then("the colony's asteroid gets sunlight again")]
        public static IEnumerator SunlightAgain()
        {
            WorldContainer home = HomeWorld();
            yield return Wait.GameTime(8f, () => home.currentSunlightIntensity > 0f, () => home.GetProperName() + " gets no sunlight");
        }

        [Then("no notice says an eclipse began on the colony's asteroid")]
        public static IEnumerator NoEclipseNotice()
        {
            string title = Names.Plain(string.Format(SpaceText.EclipseNotificationFormat, HomeWorld().GetProperName()));
            yield return Kit.Frames(5);
            Expect.That(!NoticeTitles().Contains(title), "a notice says \"" + title + "\"");
        }

        /// <summary>The colony's asteroid set to strong flares, with the seed and start whose next flare is the soonest, at least 20 s ahead.</summary>
        [Given("a solar flare on the colony's asteroid is due within a cycle")]
        public static void FlareDue()
        {
            ScenarioContext.SetupOnly("scheduling a solar flare");
            SpaceColonyData data = Sky();
            Expect.That(data.HasStar, "this colony has no sun");
            WorldContainer home = HomeWorld();
            int entry = KeepSkySchedule(data, home);
            if (data.flares <= 0) data.flares = 2;
            data.flareLevel[entry] = SpaceRules.FlareStrong;
            float now = GameClock.Instance.GetTimeInCycles(), soonest = float.MaxValue;
            int seed = data.seed, best = seed;
            data.hazardsFrom = Mathf.Max(0, Mathf.FloorToInt(now) - 1);
            for (int s = 0; s < 5000; s++)
            {
                data.seed = seed + s;
                float start = data.FlareStartAtOrAfter(entry, now);
                if (start < now + 20f / 600f || start >= soonest) continue;
                soonest = start;
                best = data.seed;
            }
            Expect.That(soonest < now + 1.2f, "no seed gives " + home.GetProperName() + " a flare within a cycle");
            data.seed = best;
            ScenarioContext.Values[FlareKey] = soonest;
            ScenarioContext.Note("flare on " + home.GetProperName() + " at cycle " + soonest.ToString("0.00") + " (now " + now.ToString("0.00") + ")");
        }

        [When("the time of the solar flare comes")]
        public static IEnumerator FlareComes() =>
            ClockPasses(Value<float>(FlareKey, "no flare: \"Given a solar flare on the colony's asteroid is due within a cycle\" first"), "flare");

        [Then("the colony's asteroid gets more radiation than its own")]
        public static IEnumerator FlareRadiation()
        {
            WorldContainer home = HomeWorld();
            yield return Wait.GameTime(8f, () => home.currentCosmicIntensity > home.cosmicRadiation * 1.1f, () => RadiationState(home));
        }

        [Then("the colony's asteroid gets only its own radiation")]
        public static IEnumerator OwnRadiation()
        {
            WorldContainer home = HomeWorld();
            yield return Wait.GameTime(8f, () => Mathf.Approximately(home.currentCosmicIntensity, home.cosmicRadiation), () => RadiationState(home));
        }

        private static string RadiationState(WorldContainer world) =>
            world.GetProperName() + " gets " + world.currentCosmicIntensity.ToString("0") + " rads; its own are " + world.cosmicRadiation;

        // ---------------------------------------------------------------- Comets (SpaceComet)

        /// <summary>The comet schedule set so the next one arrives after this many seconds of game time; the save is loaded again after.</summary>
        [Given("the next comet is due in {int} seconds")]
        public static void CometDue(int seconds)
        {
            ScenarioContext.SetupOnly("scheduling a comet");
            SpaceColonyData sky = Sky();
            Expect.That(!SpaceComet.Present, "a comet is on the starmap already");
            // A comet that came, its notices and the schedule after it: loading the save again puts all of it back.
            ScenarioContext.ReloadAfter("a comet was scheduled");
            if (!sky.HazardsStarted) sky.hazardsFrom = 0;
            SpaceCometData data = SaveGame.Instance.gameObject.AddOrGet<SpaceCometData>();
            data.nextArrival = GameClock.Instance.GetTimeInCycles() + seconds / 600f;
            data.hasPending = false;
        }

        [Then("a notice says a comet is coming")]
        public static IEnumerator CometComing() => NoticeShown(SpaceFieldsText.CometForecast, 10f);

        [Then("a notice says a comet arrived")]
        public static IEnumerator CometArrivedNotice() => NoticeShown(SpaceFieldsText.CometArrived, 10f);

        [Then("a comet is on a free hex of the outer starmap")]
        public static IEnumerator CometOnOuterHex()
        {
            Func<CometGridEntity> comet = () => ClusterGrid.Instance.cellContents.Values.SelectMany(l => l).OfType<CometGridEntity>().FirstOrDefault();
            yield return Wait.GameTime(10f, () => comet() != null, "no comet on the starmap");
            CometGridEntity c = comet();
            int rings = ClusterGrid.Instance.numRings;
            float share = SpaceRules.AreaShare(GravitasToolkit.Features.NewColony.ColonyStarmap.ToHex(c.Location), rings);
            List<ClusterGridEntity> others = ClusterGrid.Instance.GetEntitiesOnCell(c.Location).Where(e => e != c).ToList();
            Expect.That(share >= 0.6f, "the comet is at " + Hex(c.Location) + ", in the inner part of the starmap (" + share.ToString("0.00") + " of its area out)");
            Expect.That(others.Count == 0, "the comet shares " + Hex(c.Location) + " with " + string.Join(", ", others.Select(e => e.Name).ToArray()));
            Expect.That(ClusterGrid.Instance.IsCellVisible(c.Location), "the comet's hex " + Hex(c.Location) + " is still hidden");
        }

        [Given("the time between comets is set to {string}")]
        public static void CometIntervalSet(string choice) => SetSetting(nameof(Options.SpaceCometInterval), Enum.Parse(typeof(CometInterval), choice));

        [Given("how long a comet stays is set to {string}")]
        public static void CometStaySet(string choice) => SetSetting(nameof(Options.SpaceCometStay), Enum.Parse(typeof(CometStay), choice));

        [Then("the comet after this one comes {int} to {int} cycles later")]
        public static void NextCometIn(int least, int most)
        {
            Expect.That(SpaceComet.Present, "no comet is on the starmap");
            CometCycles("the next comet comes", SaveGame.Instance.GetComponent<SpaceCometData>().nextArrival, least, most);
        }

        [Then("the comet leaves {int} to {int} cycles after it came")]
        public static void CometLeavesIn(int least, int most)
        {
            Expect.That(SpaceComet.Present, "no comet is on the starmap");
            CometCycles("the comet leaves", SaveGame.Instance.GetComponent<SpaceCometData>().departure, least, most);
        }

        /// <summary>The comet came under a minute ago, so the cycles left may be up to 0.1 under the least.</summary>
        private static void CometCycles(string what, float cycle, int least, int most)
        {
            float ahead = cycle - GameClock.Instance.GetTimeInCycles();
            Expect.That(ahead >= least - 0.1f && ahead <= most, what + " in " + ahead.ToString("0.0") + " cycles");
        }

        // ---------------------------------------------------------------- Wormholes

        /// <summary>The end of a one-way flight to the colony's first wormhole: the destination set as the starmap sets it, then the rocket at it.</summary>
        [Given("the rocket has just reached a wormhole it was sent to")]
        public static IEnumerator RocketAtWormhole()
        {
            ScenarioContext.SetupOnly("moving a rocket");
            Clustercraft craft = Rocket();
            WormholeData data = WormholeData.Instance;
            Expect.That(data != null && data.Count > 0, "this colony has no wormholes");
            bool known = data.known[0];
            ScenarioContext.OnCleanup(() =>
            {
                if (WormholeData.Instance == null || WormholeData.Instance.Count == 0) return;
                WormholeData.Instance.known[0] = known;
                Wormholes.Refresh();
            });
            // Coming out reveals the white hole's surroundings, which may discover an asteroid.
            ScenarioContext.ReloadAfter("a rocket went through a wormhole");
            KeepFog();
            ClusterGrid.Instance.GetFOWManager().RevealLocation(data.Entry(0), 0, 0);
            ScenarioContext.Values[PairKey] = 0;
            RecordNotices();
            StopRocketAt(craft, data.Entry(0));
            ScenarioContext.Note("the wormhole at " + Hex(data.Entry(0)) + ", its white hole at " + Hex(data.Exit(0)));
            yield return Kit.Frames(3);
        }

        [Then("the rocket is at the wormhole's white hole")]
        public static IEnumerator RocketAtWhiteHole()
        {
            Clustercraft craft = Rocket();
            int pair = Value<int>(PairKey, "no wormhole: \"Given the rocket has just reached a wormhole it was sent to\" first");
            AxialI exit = WormholeData.Instance.Exit(pair);
            yield return Wait.GameTime(5f, () => craft.Location == exit,
                () => craft.Name + " is at " + Hex(craft.Location) + ", the white hole at " + Hex(exit));
        }

        [Then("a notice says the rocket came out of a white hole")]
        public static IEnumerator CameOutNotice()
        {
            string want = Names.Plain(string.Format(WormholeText.CameOutFormat, Rocket().Name));
            List<string> posted = Value<List<string>>(PostedKey, "no wormhole: \"Given the rocket has just reached a wormhole it was sent to\" first");
            yield return Wait.GameTime(5f, () => posted.Contains(want) || NoticeTitles().Contains(want),
                () => "no notice \"" + want + "\" was posted; posted: " + string.Join(" | ", posted.ToArray()));
        }

        private const string PostedKey = "starmap: notices posted";

        // ---------------------------------------------------------------- Rocket solar panels (RocketSolarDistance)

        [Given("a rocket with a Solar Panel Module in space")]
        public static IEnumerator RocketWithSolarPanel()
        {
            ScenarioContext.SetupOnly("building a rocket");
            return LaunchRocket(new[] { "CO2Engine", SolarPanelModuleConfig.ID, RoboPilotModuleConfig.ID, "NoseconeBasic" });
        }

        /// <summary>The rocket stopped on the free hex nearest the sun (one or two hexes out); put back after.</summary>
        [Given("the rocket is stopped beside the sun")]
        public static IEnumerator RocketBesideSun()
        {
            ScenarioContext.SetupOnly("moving a rocket");
            Clustercraft craft = Rocket();
            Expect.That(Sky().HasStar, "this colony has no sun");
            AxialI hex = AxialUtil.GetAllPointsWithinRadius(AxialI.ZERO, 2)
                .Where(h => h != AxialI.ZERO && ClusterGrid.Instance.IsValidCell(h) && ClusterGrid.Instance.GetEntitiesOnCell(h).Count == 0)
                .OrderBy(h => AxialUtil.GetDistance(AxialI.ZERO, h)).DefaultIfEmpty(AxialI.INVALID).First();
            if (hex == AxialI.INVALID) throw new Exception("no free hex within two of the sun");
            yield return StopRocketRevealed(craft, hex);
        }

        [Given("the rocket is stopped at the edge of the starmap")]
        public static IEnumerator RocketAtEdge()
        {
            ScenarioContext.SetupOnly("moving a rocket");
            Clustercraft craft = Rocket();
            Expect.That(Sky().HasStar, "this colony has no sun");
            List<AxialI> rim = AxialUtil.GetRing(AxialI.ZERO, ClusterGrid.Instance.numRings - 1)
                .Where(h => ClusterGrid.Instance.IsValidCell(h) && ClusterGrid.Instance.GetEntitiesOnCell(h).Count == 0).ToList();
            if (rim.Count == 0) throw new Exception("no free hex on the starmap's last ring");
            yield return StopRocketRevealed(craft, rim[0]);
        }

        private static IEnumerator StopRocketRevealed(Clustercraft craft, AxialI hex)
        {
            KeepFog();
            ClusterGrid.Instance.GetFOWManager().RevealLocation(hex, 0, 0);
            StopRocketAt(craft, hex);
            ScenarioContext.Note("the rocket stopped at " + Hex(hex));
            yield return Kit.Frames(3);
        }

        [Given("the least rocket solar power is set to {int} %")]
        public static void LeastSolarSet(int percent) => SetSetting(nameof(Options.RocketSolarDistanceLeast), percent);

        [Then("the rocket's Solar Panel Module makes about {int} W within {int} seconds")]
        public static IEnumerator PanelMakesAbout(int watts, int seconds)
        {
            ModuleSolarPanel panel = Value<ModuleSolarPanel>(PanelKey, "no Solar Panel Module: \"Given a rocket with a Solar Panel Module in space\" first");
            yield return Wait.GameTime(seconds, () => Mathf.Abs(panel.CurrentWattage - watts) < 1f,
                () => "the Solar Panel Module makes " + panel.CurrentWattage.ToString("0.0") + " W at " + Hex(Rocket().Location));
        }

        [Then("the rocket's Solar Panel Module makes more than {int} W within {int} seconds")]
        public static IEnumerator PanelMakesMore(int watts, int seconds)
        {
            ModuleSolarPanel panel = Value<ModuleSolarPanel>(PanelKey, "no Solar Panel Module: \"Given a rocket with a Solar Panel Module in space\" first");
            yield return Wait.GameTime(seconds, () => panel.CurrentWattage > watts + 0.5f,
                () => "the Solar Panel Module makes " + panel.CurrentWattage.ToString("0.0") + " W at " + Hex(Rocket().Location));
        }

        // ---------------------------------------------------------------- Rocket notices (RocketNotices)

        /// <summary>Its cargo bay can collect nothing in an empty hex. Every notice posted from here on is recorded.</summary>
        [Given("a rocket with a cargo bay in space")]
        public static IEnumerator RocketWithCargoBay()
        {
            ScenarioContext.SetupOnly("building a rocket");
            yield return LaunchRocket(new[] { "CO2Engine", SolidCargoBaySmallConfig.ID, RoboPilotModuleConfig.ID, "NoseconeBasic" });
            RecordNotices();
        }

        [Given("the notice for an arriving rocket is turned off")]
        public static void ArrivalNoticeOff() => SetSetting(nameof(Options.RocketNoticesArrival), false);

        [Given("the notice for a rocket with nothing left to collect is turned off")]
        public static void IdleNoticeOff() => SetSetting(nameof(Options.RocketNoticesIdle), false);

        [Then("a notice was posted that the rocket arrived")]
        public static IEnumerator ArrivalPosted() => RocketNoticePosted(" arrived at ");

        [Then("a notice was posted that the rocket is idle")]
        public static IEnumerator IdlePosted() => RocketNoticePosted(" is idle at ");

        [Then("no notice was posted that the rocket arrived")]
        public static void NoArrivalPosted() => NoRocketNoticePosted(" arrived at ");

        [Then("no notice was posted that the rocket is idle")]
        public static void NoIdlePosted() => NoRocketNoticePosted(" is idle at ");

        private static List<string> RocketNoticesPosted(string words)
        {
            string name = Names.Plain(Rocket().Name);
            return Value<List<string>>(PostedKey, "no recorded notices: \"Given a rocket with a cargo bay in space\" first")
                .Where(n => n.StartsWith(name) && n.Contains(words)).ToList();
        }

        private static IEnumerator RocketNoticePosted(string words)
        {
            yield return Wait.GameTime(10f, () => RocketNoticesPosted(words).Count > 0,
                () => "no notice \"" + Rocket().Name + words + "...\" was posted; posted: " + string.Join(" | ", Value<List<string>>(PostedKey, "").ToArray()));
        }

        private static void NoRocketNoticePosted(string words)
        {
            List<string> posted = RocketNoticesPosted(words);
            Expect.That(posted.Count == 0, "a notice was posted: " + string.Join(" | ", posted.ToArray()));
        }

        // ---------------------------------------------------------------- Discoveries (SpaceDiscoveries, SpaceSchematics)

        private static SpaceDiscoveriesData Discoveries() =>
            SpaceDiscoveriesData.Instance ?? throw new Exception("this colony has no space discoveries");

        /// <summary>A derelict whose hex is still hidden; its state and the fog are put back after.</summary>
        [Given("a derelict on a hidden hex of the starmap")]
        public static void HiddenDerelict()
        {
            ScenarioContext.SetupOnly("picking a derelict");
            DiscoveryRecord record = Discoveries().Records.FirstOrDefault(r => r.Kind == DiscoveryKind.Derelict && r.State == DiscoveryState.Hidden
                && ClusterGrid.Instance.GetCellRevealLevel(r.Hex) != ClusterRevealLevel.Visible);
            if (record == null) throw new Exception("every derelict of this colony is found already");
            KeepFog();
            ScenarioContext.OnCleanup(() =>
            {
                record.State = DiscoveryState.Hidden;
                SpaceDiscoveries.Refresh();
            });
            ScenarioContext.Values[RecordKey] = record;
            ScenarioContext.Note("the derelict at " + Hex(record.Hex));
        }

        [When("a telescope reveals the derelict's hex")]
        public static IEnumerator TelescopeReveals()
        {
            DiscoveryRecord record = Value<DiscoveryRecord>(RecordKey, "no derelict: a \"Given ... derelict ...\" step first");
            ClusterGrid.Instance.GetFOWManager().EarnRevealPointsForLocation(record.Hex, ROCKETRY.CLUSTER_FOW.POINTS_TO_REVEAL);
            yield return Kit.Frames(3);
            Expect.That(ClusterGrid.Instance.GetCellRevealLevel(record.Hex) == ClusterRevealLevel.Visible, "the derelict's hex " + Hex(record.Hex) + " stayed hidden");
        }

        [Then("the starmap shows an unknown signal at the derelict's hex")]
        public static IEnumerator UnknownSignal()
        {
            DiscoveryRecord record = Value<DiscoveryRecord>(RecordKey, "no derelict: a \"Given ... derelict ...\" step first");
            string want = Names.Plain(SpaceDiscoveriesText.SignalName);
            Func<string> shown = () => string.Join(", ", ClusterGrid.Instance.GetEntitiesOnCell(record.Hex).Select(e => Names.Plain(e.Name)).ToArray());
            yield return Wait.GameTime(10f, () => ClusterGrid.Instance.GetEntitiesOnCell(record.Hex).Any(e => e is SpaceMarker && Names.Plain(e.Name) == want),
                () => "the derelict's hex " + Hex(record.Hex) + " shows " + (shown().Length == 0 ? "nothing" : shown()));
        }

        [Then("a notice says an unknown signal was found")]
        public static IEnumerator SignalNotice() => NoticeShown(SpaceDiscoveriesText.SignalNotice, 5f);

        /// <summary>
        /// "The Duplicant" moved into a new rocket's Solo Spacefarer Nosecone as its door ferries Duplicants, then the rocket
        /// launched. The save is loaded again after: a rocket interior and its crew leave more than any cleanup takes back.
        /// </summary>
        [Given("the Duplicant is aboard a rocket in space")]
        public static IEnumerator DuplicantAboard()
        {
            ScenarioContext.SetupOnly("building a crewed rocket");
            GameObject dupe = ScenarioContext.Get("the Duplicant");
            ScenarioContext.ReloadAfter("a crewed rocket was launched");
            return LaunchRocket(new[] { "CO2Engine", HabitatModuleSmallConfig.ID }, craft => Board(craft, dupe));
        }

        private static IEnumerator Board(Clustercraft craft, GameObject dupe)
        {
            yield return Wait.Until(() => craft.ModuleInterface.GetInteriorWorld() != null, 10f, "the rocket's cabin");
            ClustercraftExteriorDoor door = craft.ModuleInterface.ClusterModules.Select(m => m.Get()).Where(m => m != null)
                .Select(m => m.GetComponent<ClustercraftExteriorDoor>()).FirstOrDefault(d => d != null);
            Expect.That(door != null, "the rocket has no door");
            door.FerryMinion(dupe);
            yield return Kit.Frames(10);
            int cabin = craft.ModuleInterface.GetInteriorWorld().id;
            Expect.That(dupe.GetMyWorldId() == cabin, dupe.GetProperName() + " is not in the rocket's cabin");
        }

        /// <summary>Makes the record's task done for this crew: the stay counted as made, the skills learned.</summary>
        private static void MeetTask(DiscoveryRecord record, GameObject dupe)
        {
            MinionResume resume = dupe.GetComponent<MinionResume>();
            if (record.ReqKind == RequirementKind.Park) record.ParkedSeconds = record.ReqAmount * DiscoveryEvents.SecondsPerCycle + 1f;
            if (record.ReqKind == RequirementKind.Skill && !resume.HasMasteredSkill(record.ReqSkill)) resume.MasterSkill(record.ReqSkill);
            if (!string.IsNullOrEmpty(record.AlsoSkill) && !resume.HasMasteredSkill(record.AlsoSkill)) resume.MasterSkill(record.AlsoSkill);
        }

        private static bool TaskCanBeMet(DiscoveryRecord record) =>
            record.Kind == DiscoveryKind.Derelict && record.State != DiscoveryState.Claimed
            && (record.ReqKind == RequirementKind.Park || record.ReqKind == RequirementKind.Skill);

        private static void StopAtDerelict(DiscoveryRecord record)
        {
            GameObject dupe = ScenarioContext.Get("the Duplicant");
            MeetTask(record, dupe);
            ScenarioContext.Values[RecordKey] = record;
            ScenarioContext.Values[ItemsKey] = record.Items.Select(i => new RewardItem { Tag = i.Tag, Amount = i.Amount }).ToList();
            KeepFog();
            StopRocketAt(Rocket(), record.Hex);
            ScenarioContext.Note("the derelict at " + Hex(record.Hex) + ", task " + record.ReqKind + ", reward " + DiscoveryRewards.Describe(record.Items));
        }

        [Given("the rocket is stopped at a derelict whose task is done")]
        public static IEnumerator AtDerelict()
        {
            ScenarioContext.SetupOnly("moving a rocket");
            DiscoveryRecord record = Discoveries().Records.Where(TaskCanBeMet).OrderBy(r => r.Items.Count == 0 ? 1 : 0).FirstOrDefault();
            if (record == null) throw new Exception("this colony has no derelict left whose task is a stay or a skill");
            StopAtDerelict(record);
            yield return Kit.Frames(3);
        }

        [Given("the rocket is stopped at a derelict holding a schematic, its task done")]
        public static IEnumerator AtSchematicDerelict()
        {
            ScenarioContext.SetupOnly("moving a rocket");
            SpaceSchematics.Refresh();
            SpaceSchematicsData held = SpaceSchematicsData.Instance ?? throw new Exception("this colony has no schematics dealt out");
            DiscoveryRecord record = Discoveries().Records.Where(TaskCanBeMet).FirstOrDefault(r =>
            {
                string id = held.SchematicOf(r.Id);
                return id != null && !SpaceSchematicsData.IsUnlocked(id) && SchematicPool.Get(id) != null && !SchematicPool.Get(id).RocketPart;
            });
            if (record == null) throw new Exception("this colony has no derelict holding a building's schematic whose task is a stay or a skill");
            BuildingDef def = Expect.NotNull(Assets.GetBuildingDef(held.SchematicOf(record.Id)), "the schematic's building");
            ScenarioContext.Values[SchematicKey] = def;
            StopAtDerelict(record);
            ScenarioContext.Note("it holds the schematic of " + Names.Plain(def.Name));
            yield return Kit.Frames(3);
        }

        /// <summary>The derelict's notice clicked as the notification list does, then the event's "Open the hatch" button.</summary>
        [When("the player opens the derelict's event and opens the hatch")]
        public static IEnumerator OpensHatch()
        {
            DiscoveryRecord record = Value<DiscoveryRecord>(RecordKey, "no derelict: a \"Given ... derelict ...\" step first");
            ScenarioContext.OnCleanup(CloseEventWindows);
            string title = Names.Plain(DiscoveryEvents.Title(record));
            Func<Notification> notice = () => NotificationScreen.Instance == null ? null
                : NotificationScreen.Instance.entriesByMessage.Where(kv => Names.Plain(kv.Key) == title && kv.Value != null)
                    .SelectMany(kv => kv.Value.notifications).FirstOrDefault(n => n != null && n.customClickCallback != null);
            yield return Wait.GameTime(10f, () => notice() != null,
                () => "no notice \"" + title + "\" for the crew at the derelict; the notices: " + string.Join(" | ", NoticeTitles().ToArray()));
            Notification n = notice();
            n.customClickCallback(n.customClickData);
            yield return Kit.Frames(10);
            string optionName = "Option: " + (string)SpaceDiscoveriesText.OpenHatch;
            EventInfoScreen screen = UnityEngine.Object.FindObjectsOfType<EventInfoScreen>().FirstOrDefault(s => s != null && s.isActiveAndEnabled);
            Expect.That(screen != null, "clicking the notice opened no event window");
            KButton open = screen.GetComponentsInChildren<KButton>(true).FirstOrDefault(b => b.gameObject.name == optionName);
            Expect.That(open != null, "the event window has no \"" + (string)SpaceDiscoveriesText.OpenHatch + "\" button; its buttons: "
                + string.Join(", ", screen.GetComponentsInChildren<KButton>(true).Select(b => b.gameObject.name).ToArray()));
            Expect.That(open.isInteractable, "\"" + (string)SpaceDiscoveriesText.OpenHatch + "\" cannot be pressed: "
                + DiscoveryEvents.Need(record));
            open.SignalClick(KKeyCode.Mouse0);
            yield return Kit.Frames(10);
        }

        [Then("the derelict's reward waits in its hex for a cargo bay")]
        public static void RewardInHex()
        {
            DiscoveryRecord record = Value<DiscoveryRecord>(RecordKey, "no derelict: a \"Given ... derelict ...\" step first");
            List<RewardItem> items = Value<List<RewardItem>>(ItemsKey, "no derelict reward noted");
            StarmapHexCellInventory.AllInventories.TryGetValue(record.Hex, out StarmapHexCellInventory inventory);
            Func<string> has = () => inventory == null || inventory.Items.Count == 0 ? "nothing"
                : string.Join(", ", inventory.Items.Select(i => i.Mass.ToString("0.#") + " " + i.ID.ProperName()).ToArray());
            Expect.That(inventory != null && inventory.Items.Count > 0, "the derelict's hex " + Hex(record.Hex) + " holds nothing");
            foreach (RewardItem item in items)
            {
                float mass = inventory.Items.Where(i => i.ID == new Tag(item.Tag)).Sum(i => i.Mass);
                Expect.That(mass >= item.Amount - 0.01f, "the hex holds " + has() + ", not " + DiscoveryRewards.Describe(item));
            }
        }

        [Then("the derelict is marked explored on the starmap")]
        public static void MarkedExplored()
        {
            DiscoveryRecord record = Value<DiscoveryRecord>(RecordKey, "no derelict: a \"Given ... derelict ...\" step first");
            string want = Names.Plain(string.Format(SpaceDiscoveriesText.ExploredFormat, SpaceDiscoveries.DerelictName(record.Look)));
            List<string> there = ClusterGrid.Instance.GetEntitiesOnCell(record.Hex).Select(e => Names.Plain(e.Name)).ToList();
            Expect.That(there.Contains(want), "the derelict's hex " + Hex(record.Hex) + " shows " + (there.Count == 0 ? "nothing" : string.Join(", ", there.ToArray())));
        }

        /// <summary>The build menu's state of the schematic's building, which it refreshes a few buildings per frame.</summary>
        [Then("the schematic's building can be chosen in the build menu without research")]
        public static IEnumerator SchematicInMenu()
        {
            BuildingDef def = Value<BuildingDef>(SchematicKey, "no schematic: \"Given the rocket is stopped at a derelict holding a schematic, its task done\" first");
            Func<string> state = () => PlanScreen.Instance == null ? "no build menu"
                : PlanScreen.Instance._buildableStatesByID.TryGetValue(def.PrefabID, out PlanScreen.RequirementsState s) ? s.ToString() : "not in the build menu";
            Func<bool> ok = () => state() != PlanScreen.RequirementsState.Tech.ToString() && state() != "no build menu" && state() != "not in the build menu";
            yield return UiUntil(ok, 15f);
            Expect.That(ok(), Names.Plain(def.Name) + " in the build menu: " + state() + " (Tech: needs research)");
        }
    }
}
