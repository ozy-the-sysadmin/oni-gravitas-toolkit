using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using GravitasToolkit.Core;
using Klei.AI;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Each Duplicant absorbs the germs it takes in, per germ type, and falls sick when the amount passes a threshold:
    /// a visible, dose-driven amount in place of the game's hidden contraction roll (which pools exposure chances over
    /// the colony and picks a Duplicant at random). Design as built: documentation/germs-absorbed.md.
    ///
    /// | | Default | Hardy | Virulent |
    /// |---|---|---|---|
    /// | Threshold Slimelung / Food Poisoning / Zombie Spores | 120,000 / 36,000 / 47,000 | x2/3 | x1/2 |
    /// | Floor: germs of a meal, drink or tube ride not absorbed (x the germ's exposure threshold) | x1 | x0.5 | x0.25 |
    /// | Floor of a breath, as a concentration (Slimelung) | 5,000/kg | 2,500/kg | 1,250/kg |
    /// | Germs on the body taken in a second (eaten or contact illnesses) | 0 | 0.01 % | 0.03 % |
    ///
    /// A breath counts as a standard breath (the base 0.1 kg/s) at the gas's concentration, so breathing more air (Yucky
    /// Lungs in Polluted Oxygen, Mouth Breather) does not absorb more. Intake is multiplied by the ratio of the game's contraction chances at the Duplicant's Germ Resistance (Total
    /// Immunity absorbs nothing); clearance is 5 % a cycle, x3 asleep, x5 doctored, none while sick with the germ's
    /// illness and not doctored; a cure resets it. Past the threshold the Duplicant falls sick at the next wake-up, as
    /// in the base game. The first stage of every illness is the game's own. The level is the colony's Germs setting
    /// (<see cref="GermDifficulty.Level"/>, Default when that feature is off).
    ///
    /// Untreated, an illness grows through named stages (<see cref="IllnessStageTable"/>, the course in
    /// AbsorbedGermsStages; death and after-effects can be turned off): none on Default, up to stage 2 on Hardy, up to stage 4 and death on Virulent (Food Poisoning
    /// stops at 3 and never kills). Stages bring attribute penalties and symptoms, never refused work; doctoring stops the
    /// symptoms and brings the germs down; a cure after stage 2 leaves an after-effect for 10 or 20 cycles. At stage 3-4
    /// untreated the game's recovery is held (a non-skipping prefix records it, a postfix on the cure speed reads it).
    ///
    /// Radiation germs (Spaced Out) make no illness; at Hardy and Virulent they are absorbed too, and past a threshold the
    /// Duplicant has Internal Contamination: the absorbed germs add rads, so the game's radiation sickness does the harm
    /// (<see cref="Contaminant"/>, documentation/internal-contamination.md).
    ///
    /// Patches: the game's exposure monitor keeps working for every germ it does not track (Allergies, Smelled Flowers,
    /// germs without a sickness); for tracked ones a postfix on its trait gate keeps it from reaching Contact or Exposed,
    /// postfixes on its breath and injection callbacks do the intake, and a non-skipping prefix on its wake-up check
    /// marks a Duplicant past the threshold as contracted, so the game infects with its own "Contracted by" text. UI: rows
    /// in the Condition panel, the immune system panel's lines, a status line, the germ overlay's hover line (a targeted
    /// transpiler that is skipped alone if the game changes that code) and the <see cref="SicknessDiagnostic"/> (its value
    /// set after the game's own row updates).
    ///
    /// Off: the game's roll resumes at the next exposure, rows, lines and the diagnostic go; absorbed amounts stay in the
    /// save, unused (<see cref="AbsorbedGerms"/>, kept where saved). Saves load without the mod (the component is skipped,
    /// the monitor states are the game's).
    /// </summary>
    [FeatureInfo(FeatureCategory.Duplicants, "sprite:crew_state_sick|sprite:overlay_disease",
        Tags = FeatureTags.ChangesBalance | FeatureTags.SavedWithColony | FeatureTags.AddsContent,
        Summary = "Duplicants fall sick from the germs they absorb, shown in their vitals, instead of from a hidden random roll.", Stage = FeatureStage.Alpha)]
    internal sealed class GermsAbsorbed : Feature
    {
        private static GermsAbsorbed instance;

        /// <summary>Set while our own code asks the game's trait gate, so the postfix leaves its answer alone.</summary>
        private static bool askingTraitGate;

        private static readonly List<Tag> componentPrefabs = new List<Tag>();

        private bool hoverLineBroken;
        private bool zombieWalkBroken;

        public GermsAbsorbed()
        {
            instance = this;
        }

        public override string Id => "GermsAbsorbed";

        public override bool IsWanted(Options options) => options.GermsAbsorbed;

        internal static bool On => instance != null && instance.Active;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(BaseMinionConfig), nameof(BaseMinionConfig.BaseMinion)), nameof(AddComponent_Postfix), "BaseMinionConfig.BaseMinion");
            Postfix(AccessTools.Method(typeof(StoredMinionConfig), nameof(StoredMinionConfig.CreatePrefab)), nameof(AddComponent_Postfix), "StoredMinionConfig.CreatePrefab");
            Postfix(AccessTools.Method(typeof(Db), nameof(Db.Initialize)), nameof(Db_Initialize_Postfix), "Db.Initialize");
            Type progress = typeof(SicknessInstance.StatesInstance);
            Prefix(AccessTools.Method(progress, nameof(SicknessInstance.StatesInstance.UpdateProgress)), nameof(UpdateProgress_Prefix), "SicknessInstance.StatesInstance.UpdateProgress");
            Postfix(AccessTools.Method(progress, nameof(SicknessInstance.StatesInstance.UpdateProgress)), nameof(UpdateProgress_Postfix), "SicknessInstance.StatesInstance.UpdateProgress");
            Postfix(AccessTools.PropertyGetter(typeof(SicknessInstance), nameof(SicknessInstance.TotalCureSpeedMultiplier)), nameof(TotalCureSpeedMultiplier_Postfix), "SicknessInstance.TotalCureSpeedMultiplier");
            Postfix(AccessTools.Method(typeof(StaminaMonitor.Instance), nameof(StaminaMonitor.Instance.ShouldExitSleep)), nameof(ShouldExitSleep_Postfix), "StaminaMonitor.Instance.ShouldExitSleep");
            Type monitor = typeof(GermExposureMonitor.Instance);
            Postfix(AccessTools.Method(monitor, nameof(GermExposureMonitor.Instance.IsExposureValidForTraits)), nameof(IsExposureValidForTraits_Postfix), "GermExposureMonitor.Instance.IsExposureValidForTraits");
            Postfix(AccessTools.Method(monitor, nameof(GermExposureMonitor.Instance.InjectDisease)), nameof(InjectDisease_Postfix), "GermExposureMonitor.Instance.InjectDisease");
            Postfix(AccessTools.Method(monitor, nameof(GermExposureMonitor.Instance.OnAirConsumed)), nameof(OnAirConsumed_Postfix), "GermExposureMonitor.Instance.OnAirConsumed");
            Prefix(AccessTools.Method(monitor, nameof(GermExposureMonitor.Instance.OnSleepFinished)), nameof(OnSleepFinished_Prefix), "GermExposureMonitor.Instance.OnSleepFinished");
            Postfix(AccessTools.Method(typeof(MinionVitalsPanel), nameof(MinionVitalsPanel.Refresh)), nameof(VitalsRefresh_Postfix), "MinionVitalsPanel.Refresh");
            Postfix(AccessTools.Method(typeof(AdditionalDetailsPanel), nameof(AdditionalDetailsPanel.RefreshImuneSystemPanel)), nameof(RefreshImuneSystemPanel_Postfix), "AdditionalDetailsPanel.RefreshImuneSystemPanel");
            Postfix(AccessTools.Method(typeof(ColonyDiagnosticUtility), nameof(ColonyDiagnosticUtility.AddWorld)), nameof(AddWorld_Postfix), "ColonyDiagnosticUtility.AddWorld");
            Prefix(AccessTools.Method(typeof(ColonyDiagnosticScreen), nameof(ColonyDiagnosticScreen.SpawnTrackerLines)), nameof(SpawnTrackerLines_Prefix), "ColonyDiagnosticScreen.SpawnTrackerLines");
            Postfix(AccessTools.Method(typeof(ColonyDiagnosticScreen.DiagnosticRow), nameof(ColonyDiagnosticScreen.DiagnosticRow.Update)), nameof(DiagnosticRowUpdate_Postfix), "ColonyDiagnosticScreen.DiagnosticRow.Update");
            Postfix(AccessTools.Method(typeof(AllDiagnosticsScreen), nameof(AllDiagnosticsScreen.RefreshRows)), nameof(RefreshRows_Postfix), "AllDiagnosticsScreen.RefreshRows");
            TranspilerPart(AccessTools.Method(typeof(SelectToolHoverTextCard), nameof(SelectToolHoverTextCard.UpdateHoverElements)),
                nameof(UpdateHoverElements_Transpiler), "SelectToolHoverTextCard.UpdateHoverElements", ref hoverLineBroken);
            PatchPart(AccessTools.Method(typeof(KAnimGroupFile), nameof(KAnimGroupFile.LoadAll)), null, nameof(LoadAll_Postfix), "KAnimGroupFile.LoadAll", ref zombieWalkBroken);
            PatchPart(AccessTools.Method(typeof(SymbolOverrideController), nameof(SymbolOverrideController.ApplyOverrides)), null, nameof(ApplyOverrides_Postfix),
                "SymbolOverrideController.ApplyOverrides", ref zombieWalkBroken);
            PatchPart(AccessTools.Method(typeof(Navigator), nameof(Navigator.Stop)), nameof(Stop_Prefix), nameof(Stop_Postfix), "Navigator.Stop", ref zombieWalkBroken);
            ForgetOnSceneLoad(AbsorbedGermsUi.Forget);
            ForgetOnSceneLoad(ZombieWalk.Forget);
        }

        protected override void OnActiveChanged()
        {
            bool on = Active;
            if (on)
            {
                PrefabComponents.Attach(componentPrefabs, AddComponent);
            }
            if (Game.Instance == null)
            {
                return;
            }
            if (!on)
            {
                foreach (MinionIdentity minion in Components.LiveMinionIdentities.Items)
                {
                    AbsorbedGerms germs = minion != null ? minion.GetComponent<AbsorbedGerms>() : null;
                    germs?.Stop();
                }
            }
            SicknessDiagnostic.SetInColony(on);
        }

        public override void OnOptionsChanged()
        {
            if (!Active || Game.Instance == null)
            {
                return;
            }
            AbsorbedGermsUi.Forget();
            foreach (MinionIdentity minion in Components.LiveMinionIdentities.Items)
            {
                AbsorbedGerms germs = minion != null ? minion.GetComponent<AbsorbedGerms>() : null;
                germs?.ForgetTexts();
            }
        }

        /// <summary>The game's trait gate for an exposure entry, as the game itself answers it (our postfix stands aside).</summary>
        internal static bool ValidForTraits(GermExposureMonitor.Instance monitor, ExposureType exposure)
        {
            askingTraitGate = true;
            try
            {
                return monitor.IsExposureValidForTraits(exposure);
            }
            finally
            {
                askingTraitGate = false;
            }
        }

        // ---- The component ----------------------------------------------------------------------------

        private static void AddComponent(GameObject go)
        {
            go.AddOrGet<AbsorbedGerms>();
        }

        private static void AddComponent_Postfix(GameObject __result)
        {
            try
            {
                KPrefabID id = __result != null ? __result.GetComponent<KPrefabID>() : null;
                if (id == null)
                {
                    return;
                }
                if (!componentPrefabs.Contains(id.PrefabTag))
                {
                    componentPrefabs.Add(id.PrefabTag);
                }
                PrefabComponents.AddOrKeep<AbsorbedGerms>(__result, instance.Active);
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermsAbsorbed.Prefab", e);
            }
        }

        // ---- The zombie walk (ZombieWalk) -------------------------------------------------------------

        /// <summary>Built whether the option is on or not (inert data), so it can be turned on in game.</summary>
        private static void LoadAll_Postfix() => ZombieWalk.OnAnimsLoaded();

        private static void ApplyOverrides_Postfix(SymbolOverrideController __instance) => ZombieWalk.AfterOverrides(__instance);

        private static void Stop_Prefix(Navigator __instance, bool play_idle, out bool __state) => ZombieWalk.BeforeStop(__instance, play_idle, out __state);

        private static void Stop_Postfix(Navigator __instance, bool __state) => ZombieWalk.AfterStop(__instance, __state);

        // ---- Illness stages ---------------------------------------------------------------------------

        /// <summary>Stage and after-effects join the game's effects whether the option is on or not (a saved after-effect keeps running out).</summary>
        private static void Db_Initialize_Postfix()
        {
            try
            {
                IllnessStageTable.Build();
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermsAbsorbed.Db", e);
            }
        }

        /// <summary>Set while the game advances the recovery of an illness held at stage 3-4 untreated.</summary>
        private static bool holdingRecovery;

        /// <summary>Records whether this tick's recovery is held; never skips the game's method.</summary>
        private static void UpdateProgress_Prefix(SicknessInstance.StatesInstance __instance)
        {
            holdingRecovery = false;
            if (!On)
            {
                return;
            }
            try
            {
                AbsorbedGerms germs = __instance.master.gameObject.GetComponent<AbsorbedGerms>();
                holdingRecovery = germs != null && germs.HoldsRecovery(__instance.master.Sickness);
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermsAbsorbed.Hold", e);
            }
        }

        private static void UpdateProgress_Postfix()
        {
            holdingRecovery = false;
        }

        /// <summary>No recovery while held: only treatment saves a Duplicant at stage 3 or 4.</summary>
        private static void TotalCureSpeedMultiplier_Postfix(ref float __result)
        {
            if (holdingRecovery)
            {
                __result = 0f;
            }
        }

        /// <summary>A Duplicant in a spore trance stays asleep until the trance ends, as the game keeps a narcoleptic one asleep.</summary>
        private static void ShouldExitSleep_Postfix(StaminaMonitor.Instance __instance, ref bool __result)
        {
            if (!__result || !On)
            {
                return;
            }
            try
            {
                AbsorbedGerms germs = __instance.GetComponent<AbsorbedGerms>();
                if (germs != null && germs.InTrance)
                {
                    __result = false;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermsAbsorbed.Trance", e);
            }
        }

        // ---- The game's exposure monitor --------------------------------------------------------------

        /// <summary>A tracked germ never reaches the game's Contact or Exposed states, so its pooled roll never sees it.</summary>
        private static void IsExposureValidForTraits_Postfix(ExposureType exposure_type, ref bool __result)
        {
            if (!__result || askingTraitGate || !On)
            {
                return;
            }
            try
            {
                if (AbsorbedGermRules.IsTracked(exposure_type))
                {
                    __result = false;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermsAbsorbed.TraitGate", e);
            }
        }

        /// <summary>Meals, drinks and tube rides; breaths come through <see cref="OnAirConsumed_Postfix"/>, which knows the air's mass.</summary>
        private static void InjectDisease_Postfix(GermExposureMonitor.Instance __instance, Disease disease, int count, Tag source, Sickness.InfectionVector vector)
        {
            if (!On || disease == null || vector == Sickness.InfectionVector.Inhalation)
            {
                return;
            }
            try
            {
                AbsorbedGerm germ = AbsorbedGermRules.ForIndex(Db.Get().Diseases.GetIndex(disease.id));
                AbsorbedGerms germs = germ != null ? __instance.GetComponent<AbsorbedGerms>() : null;
                germs?.OnInjected(germ, count, source, vector);
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermsAbsorbed.Intake", e);
            }
        }

        private static void OnAirConsumed_Postfix(GermExposureMonitor.Instance __instance, SimHashes elementConsumed, float massConsumed, byte disseaseIDX, int disseaseCount)
        {
            if (!On || disseaseIDX == byte.MaxValue)
            {
                return;
            }
            try
            {
                AbsorbedGerm germ = AbsorbedGermRules.ForIndex(disseaseIDX);
                AbsorbedGerms germs = germ != null ? __instance.GetComponent<AbsorbedGerms>() : null;
                germs?.OnBreath(germ, massConsumed, disseaseCount, ElementLoader.FindElementByHash(elementConsumed).tag);
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermsAbsorbed.Breath", e);
            }
        }

        private static void OnSleepFinished_Prefix(GermExposureMonitor.Instance __instance)
        {
            if (!On)
            {
                return;
            }
            try
            {
                __instance.GetComponent<AbsorbedGerms>()?.ContractOnWaking();
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermsAbsorbed.Waking", e);
            }
        }

        // ---- Details screen ---------------------------------------------------------------------------

        private static void VitalsRefresh_Postfix(MinionVitalsPanel __instance, GameObject selectedEntity)
        {
            try
            {
                // Rows are made the first time the panel refreshes with the feature on: nothing is added while it is off.
                AbsorbedVitalsRows rows = __instance.GetComponent<AbsorbedVitalsRows>();
                if (rows == null && On)
                {
                    rows = __instance.gameObject.AddComponent<AbsorbedVitalsRows>();
                    rows.Build(__instance);
                }
                if (rows != null)
                {
                    rows.Refresh(selectedEntity);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermsAbsorbed.Vitals", e);
            }
        }

        private static void RefreshImuneSystemPanel_Postfix(CollapsibleDetailContentPanel targetPanel, GameObject targetEntity)
        {
            try
            {
                AbsorbedGermsUi.RefreshImmunePanel(targetPanel, targetEntity);
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermsAbsorbed.Immune", e);
            }
        }

        /// <summary>
        /// After the cell's germ line ("Slimelung: 5,000 germs"), only where the game drew it: a call to
        /// <see cref="AbsorbedGermsUi.DrawInhaled"/> with the hovered cell (the local the germ line reads).
        /// </summary>
        private static IEnumerable<CodeInstruction> UpdateHoverElements_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            FieldInfo memoizer = AccessTools.Field(typeof(SelectToolHoverTextCard), nameof(SelectToolHoverTextCard.cellDiseaseTextMemoizer));
            FieldInfo diseaseIdx = AccessTools.Field(typeof(Grid), nameof(Grid.DiseaseIdx));
            MethodInfo drawText = AccessTools.Method(typeof(HoverTextDrawer), nameof(HoverTextDrawer.DrawText), new[] { typeof(string), typeof(TextStyleSetting) });
            MethodInfo drawInhaled = AccessTools.Method(typeof(AbsorbedGermsUi), nameof(AbsorbedGermsUi.DrawInhaled));
            List<CodeInstruction> code = new List<CodeInstruction>(instructions);
            int start = code.FindIndex(c => c.LoadsField(memoizer) || c.LoadsField(memoizer, byAddress: true));
            int cellAt = start < 0 ? -1 : code.FindIndex(start, c => c.LoadsField(diseaseIdx) || c.LoadsField(diseaseIdx, byAddress: true));
            int drawAt = start < 0 ? -1 : code.FindIndex(start, c => c.Calls(drawText));
            if (cellAt < 0 || drawAt < 0 || drawAt < cellAt || !code[cellAt + 1].IsLdloc())
            {
                throw new InvalidOperationException("the cell germ line was not found");
            }
            code.InsertRange(drawAt + 1, new[]
            {
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(code[cellAt + 1].opcode, code[cellAt + 1].operand),
                new CodeInstruction(OpCodes.Call, drawInhaled),
            });
            return code;
        }

        // ---- Diagnostics --------------------------------------------------------------------------------

        private static void AddWorld_Postfix(ColonyDiagnosticUtility __instance, int worldID)
        {
            if (!On)
            {
                return;
            }
            try
            {
                SicknessDiagnostic.AddTo(__instance, worldID);
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermsAbsorbed.Diagnostic", e);
            }
        }

        /// <summary>Before the game spawns its rows: ours joins them, and the game's sort by name places it.</summary>
        private static void SpawnTrackerLines_Prefix(ColonyDiagnosticScreen __instance, int world)
        {
            if (!On)
            {
                return;
            }
            try
            {
                __instance.AddDiagnostic<SicknessDiagnostic>(world, __instance.contentContainer, __instance.diagnosticRows);
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermsAbsorbed.DiagnosticRow", e);
            }
        }

        private static void DiagnosticRowUpdate_Postfix(ColonyDiagnosticScreen.DiagnosticRow __instance)
        {
            if (!(__instance.diagnostic is SicknessDiagnostic sickness))
            {
                return;
            }
            try
            {
                __instance.valueLabel.SetText(sickness.ValueText);
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermsAbsorbed.DiagnosticValue", e);
            }
        }

        /// <summary>See All: the row's value, which the game reads through the same builder method.</summary>
        private static void RefreshRows_Postfix(AllDiagnosticsScreen __instance)
        {
            if (!On || !__instance.diagnosticRows.TryGetValue(SicknessDiagnostic.DiagnosticId, out GameObject row))
            {
                return;
            }
            try
            {
                ColonyDiagnosticUtility utility = ColonyDiagnosticUtility.Instance;
                if (utility != null && utility.GetDiagnostic(SicknessDiagnostic.DiagnosticId, ClusterManager.Instance.activeWorldId) is SicknessDiagnostic sickness)
                {
                    row.GetComponent<HierarchyReferences>().GetReference<LocText>("AvailableLabel").SetText(sickness.ValueText);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermsAbsorbed.SeeAllValue", e);
            }
        }
    }
}
