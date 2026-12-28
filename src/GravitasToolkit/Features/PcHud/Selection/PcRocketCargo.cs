using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OniKit.Ui;
using STRINGS;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// What a rocket carries and does in space, on the card and on the starmap's panel: what it gathers and drills, what it
    /// drops, the critter in its bay, its end. With them the places that lead elsewhere: the Temporal Tear, the teleporter
    /// and the sensor that knows where its rocket is.
    /// </summary>
    internal static class PcRocketCargo
    {
        private const int SearchFrom = 9;

        /// <summary>The module whose Duplicants are listed.</summary>
        private static GameObject choosingFor;

        /// <summary>The critters there are none of here are listed.</summary>
        private static bool absentOpen;

        private static PcTheme T => PcTheme.Current;

        public static void Reset()
        {
            choosingFor = null;
            absentOpen = false;
        }

        public static bool Draw(PcPage page, SideScreenContent screen, GameObject target, System.Action redraw)
        {
            switch (screen)
            {
                case CargoModuleSideScreen cargo: DrawGathering(page, cargo, redraw); return true;
                case HarvestModuleSideScreen harvest: DrawDrill(page, harvest); return true;
                case ModuleFlightUtilitySideScreen utility: DrawDeployables(page, utility, redraw); return true;
                case SpecialCargoBayClusterSideScreen critter: return DrawCritter(page, critter, target, redraw);
                case SelfDestructButtonSideScreen end: DrawSelfDestruct(page, end, redraw); return true;
                case TemporalTearSideScreen tear: DrawTear(page, tear); return true;
                case WarpPortalSideScreen _: DrawTeleporter(page, target.GetComponent<WarpPortal>(), (WarpPortalSideScreen)screen, redraw); return true;
                case ClusterLocationFilterSideScreen _: DrawLocations(page, target.GetComponent<LogicClusterLocationSensor>(), redraw); return true;
                default: return false;
            }
        }

        public static int Shape(SideScreenContent screen, GameObject target)
        {
            switch (screen)
            {
                case CargoModuleSideScreen cargo: return cargo.targetCraft == null ? 0 : cargo.GetCollectionModules(cargo.targetCraft).Length;
                case ModuleFlightUtilitySideScreen utility: return ShapeOf(utility);
                case SpecialCargoBayClusterSideScreen critter: return ShapeOf(critter, target);
                case SelfDestructButtonSideScreen end: return end.acknowledgeWarnings ? 1 : 2;
                case TemporalTearSideScreen _: return Tear.IsOpen() ? 1 : 2;
                case WarpPortalSideScreen _:
                    WarpPortal portal = target.GetComponent<WarpPortal>();
                    return portal.ReadyToWarp ? 1 : portal.IsConsumed ? 2 : portal.IsWorking ? 3 : Awaited(portal) ? 4 : 5;
                case ClusterLocationFilterSideScreen _: return ShapeOf(target.GetComponent<LogicClusterLocationSensor>());
                default: return 0;
            }
        }

        // ---- Gathering and drilling ----

        private static void DrawGathering(PcPage page, CargoModuleSideScreen screen, System.Action redraw)
        {
            page.Section(UiText.Plain(UI.UISIDESCREENS.CARGOMODULESIDESCREEN.TITLE));
            foreach (IHexCellCollector one in screen.GetCollectionModules(screen.targetCraft))
            {
                IHexCellCollector bay = one;
                Clustercraft craft = screen.targetCraft;
                page.Thing(bay.GetUISprite(), null, UiText.Plain(bay.GetProperName()), () => craft == null ? string.Empty : bay.GetMassStored() >= bay.GetCapacity() ? PcRocketText.StorageFull
                    : bay.CheckIsCollecting() ? PcRocketText.Gathering : (string)PcRocketText.NotGathering, () => craft == null ? string.Empty : bay.GetCapacityBarText());
            }
        }

        private static void DrawDrill(PcPage page, HarvestModuleSideScreen screen)
        {
            ResourceHarvestModule.StatesInstance drill = screen.GetResourceHarvestModule(screen.targetCraft);
            Storage diamonds = drill.GetComponent<Storage>();
            string diamond = UiText.Plain(ElementLoader.FindElementByHash(SimHashes.Diamond).name);
            page.Section(UiText.Plain(UI.UISIDESCREENS.HARVESTMODULESIDESCREEN.TITLE));
            page.Thing(Def.GetUISprite(drill.gameObject).first, null, UiText.Plain(drill.gameObject.GetProperName()),
                () => diamonds != null && drill.sm.canHarvest.Get(drill) ? PcRocketText.Drilling : PcRocketText.NotDrilling,
                () => diamonds == null ? string.Empty : diamond + " " + GameUtil.GetFormattedMass(diamonds.MassStored()));
        }

        // ---- What it drops ----

        private static IEnumerable<IEmptyableCargo> Cargoes(Clustercraft craft)
        {
            return craft == null ? Enumerable.Empty<IEmptyableCargo>()
                : craft.ModuleInterface.ClusterModules.Select(module => module.Get() != null ? module.Get().GetSMI<IEmptyableCargo>() : null).Where(cargo => cargo != null);
        }

        private static MinionIdentity Chosen(IEmptyableCargo cargo)
        {
            MinionIdentity who = cargo.ChooseDuplicant ? cargo.ChosenDuplicant : null;
            return who != null && !who.HasTag(GameTags.Dead) ? who : null;
        }

        private static List<MinionIdentity> Aboard(Clustercraft craft)
        {
            return craft.TryGetComponent(out WorldContainer inside) ? Components.LiveMinionIdentities.GetWorldItems(inside.id) : new List<MinionIdentity>();
        }

        private static ClusterGridEntity TargetOf(IEmptyableCargo cargo) => cargo.CanTargetClusterGridEntities ? cargo.master.GetComponent<EntityClusterDestinationSelector>().GetClusterEntityTarget() : null;

        private static int ShapeOf(ModuleFlightUtilitySideScreen screen)
        {
            int n = 0;
            foreach (IEmptyableCargo cargo in Cargoes(screen.targetCraft))
            {
                ClusterGridEntity target = TargetOf(cargo);
                n = (n * 31 + cargo.master.gameObject.GetInstanceID()) * 31 + (cargo.CanEmptyCargo() ? 1 : 0) + (cargo.ModuleDeployed ? 2 : 0) + (cargo.ChooseDuplicant ? 4 : 0);
                n = (n * 31 + (Chosen(cargo)?.GetInstanceID() ?? 0)) * 31 + (target != null ? target.GetInstanceID() : 0);
            }
            foreach (MinionIdentity who in choosingFor != null ? Aboard(screen.targetCraft) : new List<MinionIdentity>())
            {
                n = n * 31 + who.GetInstanceID();
            }
            return n;
        }

        private static void DrawDeployables(PcPage page, ModuleFlightUtilitySideScreen screen, System.Action redraw)
        {
            Clustercraft craft = screen.targetCraft;
            string caption = UiText.Plain(UI.UISIDESCREENS.MODULEFLIGHTUTILITYSIDESCREEN.TITLE);
            foreach (IEmptyableCargo one in Cargoes(craft))
            {
                IEmptyableCargo cargo = one;
                GameObject module = cargo.master.gameObject;
                page.Section(caption);
                caption = null;
                page.Thing(Def.GetUISprite(module).first, null, UiText.Plain(module.GetProperName()), cargo.ModuleDeployed ? () => PcRocketText.Deployed : (Func<string>)null, null);
                if (cargo.CanTargetClusterGridEntities)
                {
                    DrawTarget(page, cargo, redraw);
                }
                if (cargo.ChooseDuplicant && craft.TryGetComponent(out WorldContainer _))
                {
                    DrawPassenger(page, craft, cargo, redraw);
                }
                if (cargo.CanAutoDeploy)
                {
                    page.Switch(PcRocketText.DeployOnArrival, () => module != null && cargo.AutoDeploy, on => cargo.AutoDeploy = on, UI.UISIDESCREENS.MODULEFLIGHTUTILITYSIDESCREEN.REPEAT_BUTTON_TOOLTIP);
                }
                page.Space(4f);
                page.Button(UiText.Plain(cargo.GetButtonText), cargo.GetButtonToolip, cargo.CanEmptyCargo(), () =>
                {
                    cargo.EmptyCargo();
                    redraw();
                }, true);
            }
        }

        private static void DrawTarget(PcPage page, IEmptyableCargo cargo, System.Action redraw)
        {
            EntityClusterDestinationSelector selector = cargo.master.GetComponent<EntityClusterDestinationSelector>();
            ClusterGridEntity target = selector.GetClusterEntityTarget();
            string name = target != null ? PcStarmapData.NameOf(target) : (string)PcStarmapText.NoDestination;
            page.Row(PcRocketText.Target, () => name);
            page.Space(4f);
            if (target == null)
            {
                page.Button(PcStarmapText.ChooseDestination, UI.UISIDESCREENS.MODULEFLIGHTUTILITYSIDESCREEN.SELECT_TARGET_BUTTON_TOOLTIP, true, () => ClusterMapScreen.Instance.ShowInSelectDestinationMode(selector));
                return;
            }
            page.Button(PcRocketText.ClearTarget, UI.UISIDESCREENS.MODULEFLIGHTUTILITYSIDESCREEN.CLEAR_TARGET_BUTTON_TOOLTIP, true, () =>
            {
                selector.SetDestination(AxialI.INVALID);
                redraw();
            });
        }

        private static void DrawPassenger(PcPage page, Clustercraft craft, IEmptyableCargo cargo, System.Action redraw)
        {
            GameObject module = cargo.master.gameObject;
            MinionIdentity chosen = Chosen(cargo);
            bool open = choosingFor == module && !cargo.ModuleDeployed;
            string name = chosen != null ? chosen.GetProperName() : (string)PcRocketText.NobodyChosen;
            PcSettingsRockets.Opener(page, PcRocketText.Duplicant, () => name, open, () =>
            {
                choosingFor = open ? null : module;
                redraw();
            }, !cargo.ModuleDeployed);
            if (!open)
            {
                return;
            }
            List<MinionIdentity> aboard = Aboard(craft);
            if (aboard.Count == 0)
            {
                page.Paragraph(PcStarmapText.NoDuplicants, T.T2);
            }
            foreach (MinionIdentity one in aboard)
            {
                MinionIdentity who = one;
                bool taken = Cargoes(craft).Any(other => other != cargo && Chosen(other) == who);
                bool pilot = who.TryGetComponent(out MinionResume skills) && skills.HasPerk(Db.Get().SkillPerks.CanUseRocketControlStation);
                string note = "<size=14.5>" + (taken ? PcRocketText.InOtherModule : pilot ? (string)PcRocketText.Pilot : string.Empty) + "</size>";
                page.Thing(PcPlaces.Face(who), null, who.GetProperName(), null, () => note, null, () => T.T2, taken ? (System.Action)null : () =>
                {
                    cargo.ChosenDuplicant = who;
                    choosingFor = null;
                    redraw();
                }, choice: who == chosen, dim: taken);
            }
        }

        // ---- A critter to carry ----

        private static bool Ready(SpecialCargoBayClusterSideScreen screen, GameObject target)
        {
            return screen.targetReceptacle != null && screen.targetReceptacle.gameObject == target && screen.depositObjectMap != null;
        }

        /// <summary>The critters of the game's grid, in its order.</summary>
        private static IEnumerable<ReceptacleToggle> Critters(SpecialCargoBayClusterSideScreen screen) => screen.entityToggles.Where(toggle => toggle.gameObject.activeSelf);

        private static int ShapeOf(SpecialCargoBayClusterSideScreen screen, GameObject target)
        {
            if (!Ready(screen, target))
            {
                return 0;
            }
            SingleEntityReceptacle bay = screen.targetReceptacle;
            int n = (bay.Occupant != null ? bay.Occupant.GetInstanceID() : 0) + (bay.GetActiveRequest != null ? 1 : 2);
            if (bay.Occupant == null && bay.GetActiveRequest == null)
            {
                foreach (ReceptacleToggle toggle in Critters(screen))
                {
                    n = n * 31 + screen.depositObjectMap[toggle].tag.GetHash() + (screen.depositObjectMap[toggle].lastAmount > 0f ? 1 : 0);
                }
            }
            return n * 31 + PcSettingsRockets.ButtonText(screen.requestSelectedEntityBtn).GetHashCode();
        }

        private static bool DrawCritter(PcPage page, SpecialCargoBayClusterSideScreen screen, GameObject target, System.Action redraw)
        {
            if (!Ready(screen, target))
            {
                return false;
            }
            SingleEntityReceptacle bay = screen.targetReceptacle;
            page.Section(PcRocketText.Critter);
            if (bay.Occupant != null || bay.GetActiveRequest != null)
            {
                Tag kind = bay.Occupant != null ? bay.Occupant.PrefabID() : bay.GetActiveRequest.tagsFirst;
                string state = bay.Occupant != null ? PcRocketText.Inside : PcRocketText.WaitingDelivery;
                page.Thing(screen.GetEntityIcon(kind), null, UiText.Plain(screen.GetEntityName(kind)), () => state, null, tip: screen.GetEntityTooltip(kind), picture: 38f);
                page.Space(4f);
                page.Button(PcSettingsRockets.ButtonText(screen.requestSelectedEntityBtn), null, screen.requestSelectedEntityBtn.isInteractable, () =>
                {
                    PcSettingsRockets.Press(screen.requestSelectedEntityBtn);
                    redraw();
                });
                return true;
            }
            List<ReceptacleToggle> critters = Critters(screen).ToList();
            string search = critters.Count >= SearchFrom ? PcSettings.DrawSearch(page, PcRocketText.FindCritter, 0f, redraw) : string.Empty;
            critters = critters.Where(toggle => Matches(UiText.Plain(screen.GetEntityName(screen.depositObjectMap[toggle].tag)), search)).ToList();
            if (critters.Count == 0)
            {
                page.Paragraph(PcRocketText.NoCritterFound, T.T2);
            }
            foreach (ReceptacleToggle here in critters.Where(toggle => screen.depositObjectMap[toggle].lastAmount > 0f))
            {
                DrawCritter(page, screen, here, redraw);
            }
            // One that is not here can be asked for too: it is brought when there is one.
            List<ReceptacleToggle> absent = critters.Where(toggle => screen.depositObjectMap[toggle].lastAmount <= 0f).ToList();
            if (absent.Count > 0 && search.Length == 0)
            {
                string count = absent.Count.ToString(CultureInfo.CurrentCulture);
                PcSettingsRockets.Opener(page, PcRocketText.CrittersNotHere, () => count, absentOpen, () =>
                {
                    absentOpen = !absentOpen;
                    redraw();
                });
            }
            foreach (ReceptacleToggle one in absent.Where(one => absentOpen || search.Length > 0))
            {
                DrawCritter(page, screen, one, redraw);
            }
            return true;
        }

        private static void DrawCritter(PcPage page, SpecialCargoBayClusterSideScreen screen, ReceptacleToggle toggle, System.Action redraw)
        {
            ReceptacleSideScreen.SelectableEntity critter = screen.depositObjectMap[toggle];
            page.Thing(screen.GetEntityIcon(critter.tag), null, UiText.Plain(screen.GetEntityName(critter.tag)), null, () => Mathf.Max(0f, critter.lastAmount).ToString("0", CultureInfo.CurrentCulture),
                null, () => critter.lastAmount > 0f ? T.T0 : T.T3, () =>
                {
                    screen.ToggleClicked(toggle);
                    PcSettingsRockets.Press(screen.requestSelectedEntityBtn);
                    redraw();
                }, tip: screen.GetEntityTooltip(critter.tag));
        }

        private static bool Matches(string name, string search) => search.Length == 0 || name.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0;

        // ---- Its end ----

        private static void DrawSelfDestruct(PcPage page, SelfDestructButtonSideScreen screen, System.Action redraw)
        {
            page.Section(null);
            PcButton button = PcSettingsRockets.Destructive(page, PcSettingsRockets.ButtonText(screen.button), screen.acknowledgeWarnings, () =>
            {
                PcSettingsRockets.Press(screen.button);
                redraw();
            });
            PcMirror.Tip(button.gameObject, screen.button.GetComponentInChildren<ToolTip>(true));
        }

        private static TemporalTear Tear => ClusterManager.Instance.GetComponent<ClusterPOIManager>().GetTemporalTear();

        private static void DrawTear(PcPage page, TemporalTearSideScreen screen)
        {
            bool open = Tear.IsOpen();
            page.Section(UiText.Plain(UI.UISIDESCREENS.TEMPORALTEARSIDESCREEN.TITLE));
            page.Button(open ? UI.UISIDESCREENS.TEMPORALTEARSIDESCREEN.BUTTON_OPEN : UI.UISIDESCREENS.TEMPORALTEARSIDESCREEN.BUTTON_CLOSED, null, open,
                () => PcSettingsRockets.Press(screen.GetComponent<HierarchyReferences>().GetReference<KButton>("button")), true);
        }

        // ---- The teleporter ----

        private static bool Awaited(WarpPortal portal) => portal.GetComponent<Assignable>().IsAssigned();

        private static void DrawTeleporter(PcPage page, WarpPortal portal, WarpPortalSideScreen screen, System.Action redraw)
        {
            bool ready = portal.ReadyToWarp, sending = !ready && !portal.IsConsumed && portal.IsWorking;
            string state = ready ? PcRocketText.PassengerReady : portal.IsConsumed ? PcRocketText.Recharging : sending ? PcRocketText.Sending : Awaited(portal) ? PcRocketText.WaitingPassenger : PcRocketText.NobodyChosen;
            page.Section(UiText.Plain(UI.UISIDESCREENS.WARPPORTALSIDESCREEN.TITLE), () => state);
            if (portal.IsConsumed && !ready)
            {
                page.Row(PcRocketText.Recharged, () => portal != null ? GameUtil.GetFormattedPercent(portal.rechargeProgress / WarpPortal.RECHARGE_TIME * 100f) : string.Empty);
                return;
            }
            if (ready)
            {
                page.Button(UiText.Plain(UI.UISIDESCREENS.WARPPORTALSIDESCREEN.BUTTON), null, true, () =>
                {
                    screen.OnButtonClick();
                    redraw();
                }, true);
            }
            if (ready || sending)
            {
                page.Button(UiText.Plain(UI.UISIDESCREENS.WARPPORTALSIDESCREEN.CANCELBUTTON), null, true, () =>
                {
                    screen.OnCancelClick();
                    redraw();
                });
            }
        }

        // ---- The location sensor ----

        private static IEnumerable<ClusterGridEntity> Places()
        {
            return ClusterManager.Instance.WorldContainers.Where(world => !world.IsModuleInterior).Select(world => world.GetComponent<ClusterGridEntity>())
                .Where(place => place != null && ClusterGrid.Instance.GetCellRevealLevel(place.Location) == ClusterRevealLevel.Visible);
        }

        private static int ShapeOf(LogicClusterLocationSensor sensor)
        {
            int n = sensor.ActiveInSpace ? 1 : 0;
            foreach (ClusterGridEntity place in Places())
            {
                n = (n * 31 + place.GetProperName().GetHashCode()) * 31 + (sensor.CheckLocationSelected(place.Location) ? 1 : 0);
            }
            return n;
        }

        private static void DrawLocations(PcPage page, LogicClusterLocationSensor sensor, System.Action redraw)
        {
            page.Section(PcRocketText.GreenSignalAt);
            List<ClusterGridEntity> places = Places().ToList();
            string search = places.Count >= SearchFrom ? PcSettings.DrawSearch(page, PcRocketText.FindPlace, 0f, redraw) : string.Empty;
            string space = UiText.Plain(UI.UISIDESCREENS.CLUSTERLOCATIONFILTERSIDESCREEN.EMPTY_SPACE_ROW);
            places.RemoveAll(place => !Matches(PcStarmapData.NameOf(place), search));
            bool inSpace = Matches(space, search);
            if (inSpace)
            {
                page.Thing(Def.GetUISprite("hex_soft").first, T.T2, space, null, null, click: () =>
                {
                    sensor.SetSpaceEnabled(!sensor.ActiveInSpace);
                    redraw();
                }, choice: sensor.ActiveInSpace, several: true);
            }
            else if (places.Count == 0)
            {
                page.Paragraph(PcRocketText.NoPlaceFound, T.T2);
            }
            foreach (ClusterGridEntity one in places)
            {
                AxialI at = one.Location;
                bool on = sensor.CheckLocationSelected(at);
                page.Thing(PcStarmapData.PictureOf(one), null, PcStarmapData.NameOf(one), null, null, click: () =>
                {
                    sensor.SetLocationEnabled(at, !on);
                    redraw();
                }, choice: on, several: true);
            }
        }
    }
}
