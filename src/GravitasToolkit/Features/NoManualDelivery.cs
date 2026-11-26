using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Gives buildings that Duplicants supply by hand (generators, refineries and other fabricators,
    /// farm plots, critter and fish feeders...) an "Allow Duplicant Deliveries" checkbox. Unticked, only
    /// Auto-Sweepers deliver to the building.
    ///
    /// The game already has this switch: the Automatable component, used by the Conveyor Loader and
    /// Receptacle. Every delivery, whatever creates it, is a FetchChore, and the game honours
    /// Automatable in both places that matter: the FetchChore constructor adds the
    /// "allowed by automation" precondition for the destination's Automatable, and the list of
    /// deliveries offered to Duplicants (GlobalChoreProvider.UpdateFetches) leaves automation-only
    /// destinations out before it picks the best delivery of each kind. That second point is what a
    /// home-made precondition gets wrong: a delivery a Duplicant may not do can still be chosen as
    /// "the best" and hide a permitted one. So the feature adds the game's own component to more
    /// buildings instead of inventing a new switch. It brings its side screen, copy-settings support
    /// and saved state with it, and a save simply ignores it if the mod is removed.
    ///
    /// Adjustments to the component on the buildings this feature adds it to:
    ///  - it starts as "deliveries allowed" (the game's default is automation only), so nothing
    ///    changes until the player unticks the box;
    ///  - it only governs deliveries. In the game it also stops Duplicants from taking items out of
    ///    the building's storage (Storage.automatable), which would strand fabricator output;
    ///  - planting stays with Duplicants: the seed a farm plot asks for is a delivery too, but sowing is
    ///    farming, not supplying, and sweepers cannot reach most plots;
    ///  - the side screen, which the game titles "Automatable Storage" with a tooltip about storage
    ///    materials, gets wording about deliveries, and an unticked building shows a status line.
    ///
    /// Buildings left out: rocket modules (their deliveries happen on the launch pad and in space, where
    /// no sweeper reaches), and buildings whose only hand delivery is not a supply (the Outhouse's dirt is
    /// part of using it; see <see cref="ExcludedPrefabs"/>).
    ///
    /// The component must be on the building prefab, so turning the option on takes effect after a restart.
    /// Turning it off takes effect at once: every unticked building is ticked again for as long as it is off
    /// (the choice is remembered in memory and put back if it is turned on again before the colony is saved and
    /// reloaded), and the side screen is hidden. All the game's checks read Automatable.GetAutomationOnly, so a
    /// ticked box is exactly the game without the component.
    /// </summary>
    [FeatureInfo(FeatureCategory.Storage, "building:SolidTransferArm", Tags = FeatureTags.SavedWithColony)]
    internal sealed class NoManualDelivery : Feature
    {
        // Player-visible text: translatable (Core/StringTables.cs, documentation/translations.md).
        private static LocString SideScreenTitle = "Deliveries";
        private static LocString CheckboxText = "Allow Duplicant Deliveries";
        private static LocString CheckboxTooltip = "Duplicants bring this building the materials it uses.\n\nUntick to have only Auto-Sweepers deliver here. Duplicants still operate it, empty it and plant in it.";
        private static LocString StatusName = "Automation-Only Deliveries";
        private static LocString StatusTooltip = "Duplicants do not bring materials to this building; only Auto-Sweepers in range deliver here.\n\nTick Allow Duplicant Deliveries in its side screen to change this.";

        /// <summary>Buildings with a hand delivery that is not a supply the player would automate.</summary>
        private static readonly HashSet<string> ExcludedPrefabs = new HashSet<string>
        {
            "Outhouse",
        };

        private static NoManualDelivery instance;

        private static StatusItem automationOnlyStatus;

        /// <summary>Building prefabs this feature added Automatable to.</summary>
        private readonly HashSet<Tag> prefabs = new HashSet<Tag>();

        public NoManualDelivery()
        {
            instance = this;
        }

        public override string Id => "NoManualDelivery";

        public override string[] ConflictingMods => new[] { "Sanchozz.ONIMods.NoManualDelivery" };

        public override bool IsWanted(Options options) => options.NoManualDelivery;

        internal static StatusItem AutomationOnlyStatus
        {
            get
            {
                if (automationOnlyStatus == null)
                {
                    automationOnlyStatus = new StatusItem("GravitasToolkit_AutomationOnlyDeliveries", StatusName, StatusTooltip, "",
                        StatusItem.IconType.Info, NotificationType.Neutral, false, OverlayModes.None.ID);
                }
                return automationOnlyStatus;
            }
        }

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(BuildingConfigManager), nameof(BuildingConfigManager.RegisterBuilding)),
                nameof(RegisterBuilding_Postfix), "BuildingConfigManager.RegisterBuilding");
            Postfix(AccessTools.Method(typeof(Automatable), nameof(Automatable.OnPrefabInit)),
                nameof(Automatable_OnPrefabInit_Postfix), "Automatable.OnPrefabInit");
            Postfix(AccessTools.Method(typeof(Automatable), nameof(Automatable.SetAutomationOnly)),
                nameof(Automatable_SetAutomationOnly_Postfix), "Automatable.SetAutomationOnly");
            Postfix(AccessTools.Method(typeof(Storage), nameof(Storage.OnSpawn)),
                nameof(Storage_OnSpawn_Postfix), "Storage.OnSpawn");
            Postfix(AccessTools.Method(typeof(SingleEntityReceptacle), nameof(SingleEntityReceptacle.CreateFetchChore)),
                nameof(CreateFetchChore_Postfix), "SingleEntityReceptacle.CreateFetchChore");
            Postfix(AccessTools.Method(typeof(AutomatableSideScreen), nameof(AutomatableSideScreen.SetTarget)),
                nameof(SideScreen_SetTarget_Postfix), "AutomatableSideScreen.SetTarget");
            Postfix(AccessTools.Method(typeof(AutomatableSideScreen), nameof(AutomatableSideScreen.OnSpawn)),
                nameof(SideScreen_OnSpawn_Postfix), "AutomatableSideScreen.OnSpawn");
            Postfix(AccessTools.Method(typeof(SideScreenContent), nameof(SideScreenContent.GetTitle)),
                nameof(SideScreen_GetTitle_Postfix), "SideScreenContent.GetTitle");
            Postfix(AccessTools.Method(typeof(AutomatableSideScreen), nameof(AutomatableSideScreen.IsValidForTarget)),
                nameof(SideScreen_IsValidForTarget_Postfix), "AutomatableSideScreen.IsValidForTarget");
        }

        protected override void OnActiveChanged()
        {
            if (prefabs.Count == 0)
            {
                return;
            }
            bool on = Active;
            foreach (DeliveryStatus status in UnityEngine.Object.FindObjectsByType<DeliveryStatus>(FindObjectsSortMode.None))
            {
                try
                {
                    if (status != null)
                    {
                        status.ApplyActive(on);
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("NoManualDelivery.OnActiveChanged", e);
                }
            }
        }

        /// <summary>While the option is off, buildings that only have the checkbox because of it show no Deliveries side screen.</summary>
        private static void SideScreen_IsValidForTarget_Postfix(GameObject target, ref bool __result)
        {
            try
            {
                if (__result && !instance.Active && target != null && target.GetComponent<DeliveryStatus>() != null)
                {
                    __result = false;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("NoManualDelivery.IsValidForTarget", e);
            }
        }

        // Runs once per building type while the game builds its prefabs.
        private static void RegisterBuilding_Postfix(BuildingConfigManager __instance, IBuildingConfig config)
        {
            try
            {
                if (!instance.Active || config == null || !__instance.configTable.TryGetValue(config, out BuildingDef def)
                    || def == null || def.BuildingComplete == null || ExcludedPrefabs.Contains(def.PrefabID))
                {
                    return;
                }
                GameObject prefab = def.BuildingComplete;
                if (prefab.GetComponent<Automatable>() != null || prefab.GetComponent<Storage>() == null || !IsSuppliedByHand(prefab)
                    || prefab.GetComponent<RocketModuleCluster>() != null || prefab.GetComponent<RocketModule>() != null)
                {
                    return;
                }
                prefab.AddComponent<Automatable>();
                prefab.AddComponent<DeliveryStatus>();
                instance.prefabs.Add(def.PrefabID);
            }
            catch (Exception e)
            {
                Log.WarnOnce("NoManualDelivery.RegisterBuilding", e);
            }
        }

        private static bool IsSuppliedByHand(GameObject prefab)
        {
            return prefab.GetComponent<ManualDeliveryKG>() != null
                || prefab.GetComponent<ComplexFabricator>() != null
                || prefab.GetComponent<PlantablePlot>() != null
                || prefab.GetComponent<CreatureFeeder>() != null
                || prefab.GetComponent<FishFeeder>() != null;
        }

        private bool IsOurs(Component component)
        {
            if (prefabs.Count == 0 || component == null)
            {
                return false;
            }
            KPrefabID prefab = component.GetComponent<KPrefabID>();
            return prefab != null && prefabs.Contains(prefab.PrefabTag);
        }

        // Runs when a building is created, before its saved state is read, so a saved choice still wins.
        private static void Automatable_OnPrefabInit_Postfix(Automatable __instance)
        {
            try
            {
                if (instance.IsOurs(__instance))
                {
                    __instance.SetAutomationOnly(false);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("NoManualDelivery.Automatable", e);
            }
        }

        private static void Automatable_SetAutomationOnly_Postfix(Automatable __instance)
        {
            try
            {
                DeliveryStatus status = __instance.GetComponent<DeliveryStatus>();
                if (status != null)
                {
                    status.Refresh();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("NoManualDelivery.SetAutomationOnly", e);
            }
        }

        private static void Storage_OnSpawn_Postfix(Storage __instance)
        {
            try
            {
                // Deliveries find the Automatable themselves; this reference is only used to block taking items out.
                if (__instance.automatable != null && instance.IsOurs(__instance))
                {
                    __instance.automatable = null;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("NoManualDelivery.Storage", e);
            }
        }

        /// <summary>The seed or egg a receptacle asks for is planted by a Duplicant whatever the checkbox says.</summary>
        private static void CreateFetchChore_Postfix(SingleEntityReceptacle __instance)
        {
            try
            {
                FetchChore chore = __instance.fetchChore;
                if (chore == null || chore.automatable == null || !instance.IsOurs(__instance))
                {
                    return;
                }
                chore.automatable = null;
                string id = ChorePreconditions.instance.IsAllowedByAutomation.id;
                chore.GetPreconditions().RemoveAll(p => p.condition.id == id);
            }
            catch (Exception e)
            {
                Log.WarnOnce("NoManualDelivery.CreateFetchChore", e);
            }
        }

        // One side screen instance serves every target: set the wording for ours, put the game's back for the others.
        private static void SideScreen_SetTarget_Postfix(AutomatableSideScreen __instance)
        {
            ApplyWording(__instance);
        }

        // The first SetTarget can come before the screen's OnSpawn, which sets the game's tooltip.
        private static void SideScreen_OnSpawn_Postfix(AutomatableSideScreen __instance)
        {
            ApplyWording(__instance);
        }

        private static void ApplyWording(AutomatableSideScreen __instance)
        {
            try
            {
                bool ours = __instance.targetAutomatable != null && instance.IsOurs(__instance.targetAutomatable);
                Transform row = __instance.allowManualToggle != null ? __instance.allowManualToggle.transform.parent : null;
                ToolTip tooltip = row != null ? row.GetComponent<ToolTip>() : null;
                if (tooltip != null)
                {
                    tooltip.SetSimpleTooltip(ours ? CheckboxTooltip : (string)STRINGS.UI.UISIDESCREENS.AUTOMATABLE_SIDE_SCREEN.ALLOWMANUALBUTTONTOOLTIP);
                }
                LocText label = row != null ? row.GetComponentInChildren<LocText>(true) : null;
                if (label != null)
                {
                    label.SetText(ours ? CheckboxText : (string)STRINGS.UI.UISIDESCREENS.AUTOMATABLE_SIDE_SCREEN.ALLOWMANUALBUTTON);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("NoManualDelivery.SideScreen", e);
            }
        }

        private static void SideScreen_GetTitle_Postfix(SideScreenContent __instance, ref string __result)
        {
            if (!(__instance is AutomatableSideScreen screen))
            {
                return;
            }
            try
            {
                // AutomatableSideScreen keeps its target only as targetAutomatable (its own target field is never set).
                if (screen.targetAutomatable != null && instance.IsOurs(screen.targetAutomatable))
                {
                    __result = SideScreenTitle;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("NoManualDelivery.SideScreenTitle", e);
            }
        }

        /// <summary>Shows a status line on the building while only Auto-Sweepers may deliver to it.</summary>
        [SkipSaveFileSerialization]
        public sealed class DeliveryStatus : KMonoBehaviour
        {
            private static readonly Action<object, object> OnCopySettingsDelegate = (component, data) => ((DeliveryStatus)component).Refresh();

#pragma warning disable CS0649 // Filled in by the game when the component spawns.
            [MyCmpGet]
            private Automatable automatable;

            [MyCmpGet]
            private KSelectable selectable;
#pragma warning restore CS0649

            private Guid handle = Guid.Empty;

            /// <summary>Unticked by the player, ticked again while the option is off. Not saved.</summary>
            private bool held;

            protected override void OnSpawn()
            {
                base.OnSpawn();
                // Automatable copies the setting in its own handler, subscribed before this one.
                Subscribe((int)GameHashes.CopySettings, OnCopySettingsDelegate, this);
                if (instance != null && !instance.Active)
                {
                    ApplyActive(false);
                }
                Refresh();
            }

            /// <summary>Off: deliveries allowed (the game's state without the component); on: the player's choice back.</summary>
            internal void ApplyActive(bool on)
            {
                if (automatable == null)
                {
                    return;
                }
                if (!on && automatable.GetAutomationOnly())
                {
                    held = true;
                    automatable.SetAutomationOnly(false);
                }
                else if (on && held)
                {
                    held = false;
                    automatable.SetAutomationOnly(true);
                }
                Refresh();
            }

            internal void Refresh()
            {
                if (selectable == null || automatable == null || !isSpawned)
                {
                    return;
                }
                handle = selectable.ToggleStatusItem(AutomationOnlyStatus, handle, automatable.GetAutomationOnly());
            }
        }
    }
}
