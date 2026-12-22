using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Lets Duplicants keep a building stocked while it is switched off by automation (or has no power).
    /// The typical cases: a Coal Generator behind a Smart Battery, which in the base game is not refuelled
    /// while the battery keeps it off; and an Electric Grill switched off by a timer, which stops having
    /// its ingredients brought. The building still does not run, and nobody operates it, until it is on.
    ///
    /// Operational flags come in two kinds. An automation signal, missing power, a missing wire or pipe
    /// are "requirement" flags: they make a building non-operational but leave it "functional". Broken,
    /// entombed, flooded or disabled by the player are "functional" flags. The feature lets deliveries
    /// continue through the first kind only. What stops deliveries in the base game:
    ///  1. ManualDeliveryKG, the component that requests a generator's fuel and most other hand-fed
    ///     supplies, cancels its request whenever the building is not operational (its
    ///     operationalRequirement). The feature lowers the requirement from operational to functional.
    ///  2. A generator pauses its deliveries while the batteries on its circuit are full enough, and
    ///     only re-evaluates that while it is operational. Switched off, it keeps whatever pause state
    ///     it had. The feature lifts the pause for as long as the generator is not operational; once
    ///     it runs again, the game's own rule applies as before.
    ///  3. The Payload Opener pauses its delivery request while it has no power ("no_power"). The
    ///     feature skips that pause.
    ///  4. A ComplexFabricator (every cooker, refinery, kiln, forge, apothecary...) requests the
    ///     ingredients of its queued recipes with its own fetch lists. When it stops being operational
    ///     it cancels them (OnOperationalChanged), and it only refreshes its queue, which is what
    ///     creates new requests, while operational (RefreshAndStartNextOrder). The feature keeps the
    ///     requests on a functional building and refreshes its queue while it is off. Starting an order
    ///     and creating the work errand are guarded by the game's own IsOperational checks, which are
    ///     left alone. Since the game only listens for "operational" changes, the feature also listens
    ///     for "functional" changes, to cancel requests when a switched-off fabricator is then broken,
    ///     entombed or disabled. This part has its own setting.
    /// </summary>
    [FeatureInfo(FeatureCategory.Storage, "sprite:icon_errand_supply", IdeaBy = "Sanchozz", IdeaMod = "No Manual Delivery")]
    internal sealed class RefuelWhenDisabled : Feature
    {
        private const string UnpauseReason = "GravitasToolkit: refuel while switched off";

        // The Payload Opener's reason string (RailGunPayloadOpener.States, unoperational.Enter); no other caller uses it.
        private const string PayloadOpenerNoPowerReason = "no_power";

        private static RefuelWhenDisabled instance;

        private static readonly Action<object, object> OnFabricatorFunctionalChanged = (context, data) =>
        {
            try
            {
                if (FabricatorsOn)
                {
                    FabricatorFunctionalChanged((ComplexFabricator)context);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RefuelWhenDisabled.FunctionalChanged", e);
            }
        };

        /// <summary>Delivery requests whose requirement this feature lowered, so it can be put back.</summary>
        private readonly HashSet<ManualDeliveryKG> lowered = new HashSet<ManualDeliveryKG>();

        /// <summary>What <see cref="ApplyToFabricators"/> last brought the fabricators to.</summary>
        private bool fabricatorsApplied;

        public RefuelWhenDisabled()
        {
            instance = this;
        }

        public override string Id => "RefuelWhenDisabled";

        public override bool IsWanted(Options options) => options.RefuelWhenDisabled;

        private static bool FabricatorsOn => instance.Active && Options.Instance.RefuelWhenDisabledFabricators;

        public override void OnOptionsChanged() => ApplyToFabricators();

        protected override void InstallPatches()
        {
            fabricatorsApplied = FabricatorsOn;
            Postfix(AccessTools.Method(typeof(ManualDeliveryKG), nameof(ManualDeliveryKG.OnSpawn)),
                nameof(ManualDeliveryKG_OnSpawn_Postfix), "ManualDeliveryKG.OnSpawn");
            Postfix(AccessTools.Method(typeof(EnergyGenerator), nameof(EnergyGenerator.EnergySim200ms)),
                nameof(EnergySim200ms_Postfix), "EnergyGenerator.EnergySim200ms");
            Prefix(AccessTools.Method(typeof(ManualDeliveryKG), nameof(ManualDeliveryKG.Pause)),
                nameof(ManualDeliveryKG_Pause_Prefix), "ManualDeliveryKG.Pause");
            Postfix(AccessTools.Method(typeof(ComplexFabricator), nameof(ComplexFabricator.OnPrefabInit)),
                nameof(ComplexFabricator_OnPrefabInit_Postfix), "ComplexFabricator.OnPrefabInit");
            Prefix(AccessTools.Method(typeof(ComplexFabricator), nameof(ComplexFabricator.OnOperationalChanged)),
                nameof(ComplexFabricator_OnOperationalChanged_Prefix), "ComplexFabricator.OnOperationalChanged");
            Postfix(AccessTools.Method(typeof(ComplexFabricator), nameof(ComplexFabricator.RefreshAndStartNextOrder)),
                nameof(ComplexFabricator_RefreshAndStartNextOrder_Postfix), "ComplexFabricator.RefreshAndStartNextOrder");
        }

        protected override void OnActiveChanged()
        {
            if (Active)
            {
                // Requests that already exist in the loaded colony.
                foreach (ManualDeliveryKG delivery in UnityEngine.Object.FindObjectsByType<ManualDeliveryKG>(UnityEngine.FindObjectsSortMode.None))
                {
                    Lower(delivery);
                }
            }
            else
            {
                foreach (ManualDeliveryKG delivery in lowered)
                {
                    if (delivery != null && delivery.operationalRequirement == Operational.State.Functional)
                    {
                        delivery.operationalRequirement = Operational.State.Operational;
                    }
                }
                lowered.Clear();
                // Generators: their own 200 ms update re-pauses them once they run again; until then the
                // restored requirement cancels the request on the next ManualDeliveryKG.Sim1000ms.
            }
            foreach (RailGunPayloadOpener opener in UnityEngine.Object.FindObjectsByType<RailGunPayloadOpener>(UnityEngine.FindObjectsSortMode.None))
            {
                if (opener == null || opener.PowerOperationalChanged())
                {
                    continue;
                }
                foreach (ManualDeliveryKG delivery in opener.GetComponents<ManualDeliveryKG>())
                {
                    // Pause is a no-op when the state already matches.
                    delivery.Pause(!Active, PayloadOpenerNoPowerReason);
                }
            }
            ApplyToFabricators();
        }

        /// <summary>Withdraws the requests of switched-off fabricators, or has them made again, when that was turned off or on.</summary>
        private void ApplyToFabricators()
        {
            bool on = FabricatorsOn;
            if (on == fabricatorsApplied)
            {
                return;
            }
            fabricatorsApplied = on;
            foreach (ComplexFabricator fabricator in Components.ComplexFabricators.Items)
            {
                if (fabricator == null || fabricator.operational == null || fabricator.operational.IsOperational)
                {
                    continue;
                }
                if (!on)
                {
                    // What the game did when the building switched off.
                    fabricator.CancelAllOpenOrders();
                }
                else if (fabricator.operational.IsFunctional)
                {
                    // Picked up by the next Sim1000ms.
                    fabricator.queueDirty = true;
                }
            }
        }

        private void Lower(ManualDeliveryKG delivery)
        {
            if (delivery != null && delivery.operationalRequirement == Operational.State.Operational)
            {
                delivery.operationalRequirement = Operational.State.Functional;
                if (lowered.Count > 4096)
                {
                    // Entries of buildings that no longer exist.
                    lowered.RemoveWhere(entry => entry == null);
                }
                lowered.Add(delivery);
            }
        }

        private static void ManualDeliveryKG_OnSpawn_Postfix(ManualDeliveryKG __instance)
        {
            try
            {
                if (instance.Active)
                {
                    instance.Lower(__instance);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RefuelWhenDisabled.ManualDeliveryKG", e);
            }
        }

        // Runs five times a second for every generator: keep it to a few field reads.
        private static void EnergySim200ms_Postfix(EnergyGenerator __instance)
        {
            try
            {
                if (!instance.Active)
                {
                    return;
                }
                ManualDeliveryKG delivery = __instance.delivery;
                if (delivery != null && delivery.IsPaused && !__instance.operational.IsOperational)
                {
                    delivery.Pause(false, UnpauseReason);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RefuelWhenDisabled.EnergyGenerator", e);
            }
        }

        // Generators call Pause five times a second: test the cheap conditions first.
        private static bool ManualDeliveryKG_Pause_Prefix(ManualDeliveryKG __instance, bool pause, string reason)
        {
            try
            {
                if (pause && instance.Active && reason == PayloadOpenerNoPowerReason
                    && __instance.GetComponent<RailGunPayloadOpener>() != null)
                {
                    return false;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RefuelWhenDisabled.Pause", e);
            }
            return true;
        }

        // Runs for every fabricator (and its subclasses, which call the base) as it is created.
        private static void ComplexFabricator_OnPrefabInit_Postfix(ComplexFabricator __instance)
        {
            try
            {
                __instance.Subscribe((int)GameHashes.FunctionalChanged, OnFabricatorFunctionalChanged, __instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("RefuelWhenDisabled.ComplexFabricator.OnPrefabInit", e);
            }
        }

        private static void FabricatorFunctionalChanged(ComplexFabricator fabricator)
        {
            Operational operational = fabricator.operational;
            if (operational == null || operational.IsOperational)
            {
                return;
            }
            if (!operational.IsFunctional)
            {
                // Broken, entombed or disabled while already switched off: the game's
                // OnOperationalChanged does not fire again, so cancel here as it would have.
                fabricator.CancelAllOpenOrders();
            }
            else
            {
                // Functional again but still switched off: request the ingredients again.
                fabricator.queueDirty = true;
            }
        }

        private static bool ComplexFabricator_OnOperationalChanged_Prefix(ComplexFabricator __instance, object data)
        {
            try
            {
                if (!FabricatorsOn || !(data is Boxed<bool> boxed) || boxed.value)
                {
                    return true;
                }
                Operational operational = __instance.operational;
                if (operational == null || !operational.IsFunctional)
                {
                    return true;
                }
                // Switched off but functional: keep the ingredient requests, but still withdraw the
                // work errand as the game does (UpdateChore requires IsOperational).
                __instance.queueDirty = true;
                __instance.UpdateChore();
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("RefuelWhenDisabled.ComplexFabricator.OnOperationalChanged", e);
                return true;
            }
        }

        // Called from the fabricator's Sim1000ms, from fetch completion and after an order completes.
        // The original does nothing while the building is not operational; refreshing the queue there
        // creates and trims requests and keeps MaterialNeeds in step, but never starts an order.
        private static void ComplexFabricator_RefreshAndStartNextOrder_Postfix(ComplexFabricator __instance)
        {
            try
            {
                if (!__instance.queueDirty || !FabricatorsOn)
                {
                    return;
                }
                Operational operational = __instance.operational;
                if (operational != null && !operational.IsOperational && operational.IsFunctional)
                {
                    __instance.RefreshQueue();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RefuelWhenDisabled.ComplexFabricator.Refresh", e);
            }
        }
    }
}
