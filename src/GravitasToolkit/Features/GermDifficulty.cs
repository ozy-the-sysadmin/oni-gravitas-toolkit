using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using Klei.AI;
using Klei.CustomSettings;
using ProcGenGame;
using TUNING;
using UnityEngine;
using T = GravitasToolkit.Features.GermDifficultyText;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// A "Germs" world setting, Default / Hardy / Virulent, chosen with the colony's other game settings (the game's own
    /// settings screen, after Disease, and the New colony window) and saved with them. Default is the base game. Design:
    /// documentation/germ-difficulty.md. What each level changes (values in <see cref="GermRules"/>):
    ///
    /// | Part | Default | Hardy | Virulent |
    /// |---|---|---|---|
    /// | Slimelung half-life in Oxygen (cells, items) / in liquids / on a body in Oxygen | 1,200 / 1,200 / 3,000 s | 3,000 / 2,000 / 6,000 | 6,000 / 3,000 / 12,000 |
    /// | Food Poisoning growth on food (Edible rule) | doubles in 12,000 s | 6,000 | 3,000 |
    /// | Untreated (not doctored) pathogen sickness, recovery speed Minor / Major | x1 | x1/2, x3/4 | x1/3, x2/3 |
    /// | Food Poisoning length, stamina per cycle | 1,020 s, -30 | 1,200 s, -40 | 1,500 s, -50 |
    /// | A sick body grows its sickness's germ (digestion sicknesses), per kg of body | none | 100 | 400 |
    /// | Share of the germs a plant drank that reaches its harvest | 0 | 0.1 % | 1 % |
    /// | Wading puts the liquid's germs on the Duplicant (1 kg/s feet, 5 kg/s soaked) | no | no | yes |
    /// | Germs biomes are generated with | x1 | x2 | x3 |
    ///
    /// Kill methods (chlorine, bleach stone, heat, cold, radiation, sanitisers) and germ strengths are unchanged; Iron Gut
    /// stays immune; the first stage of every illness keeps the game's symptoms. Stacks with the game's Disease setting.
    ///
    /// The setting is a real <c>ListSettingConfig</c>, not coordinated (the game's coordinate stays valid; our New colony
    /// code carries it). A colony at Default saves nothing (the key is taken out of the save body and out of metrics);
    /// another level is one entry in the game's settings dictionary, which the game without the mod keeps inert (one
    /// warning), as does this mod with the option off; the level returns when the option is back on.
    ///
    /// The native sim receives the growth rules before a loaded colony's settings are read, and the database outlives a
    /// colony, so on every load (Default included) a <c>Game.Load</c> postfix restores the game's rules, applies the
    /// level, sends the disease table again and re-reads the rules cached on each germ container. A new colony gets its
    /// level before the game sends its first table; leaving a colony restores the game's rules.
    ///
    /// Patches: postfixes only, none on the core germ methods. <see cref="Level"/> is the colony's level while the
    /// feature is active (Default otherwise), for other features to read.
    /// </summary>
    [FeatureInfo(FeatureCategory.WorldGeneration, "sprite:overlay_disease|building:LogicDiseaseSensor",
        Tags = FeatureTags.ChangesBalance | FeatureTags.SavedWithColony | FeatureTags.AddsContent,
        Summary = "A Germs setting for new colonies: Hardy and Virulent make germs live longer and spread further, and untreated sickness last longer.")]
    internal sealed class GermDifficulty : Feature
    {
        /// <summary>The setting's id in the game's custom settings (and in saves).</summary>
        internal const string SettingId = "GravitasToolkitGerms";

        private static readonly string[] LevelIds = { "Default", "Hardy", "Virulent" };
        private static readonly HashedString WetFeet = "WetFeet";
        private static readonly HashedString SoakingWet = "SoakingWet";
        private const float WetFeetKgPerSecond = 1f;
        private const float SoakedKgPerSecond = 5f;

        private static GermDifficulty instance;

        /// <summary>Multiplier on biome germs for the world being generated; read on the world generation thread.</summary>
        private static volatile float worldgenMultiplier = 1f;

        /// <summary>The Default entry taken out of the settings for the save being written.</summary>
        private static bool strippedFromSave;

        public GermDifficulty()
        {
            instance = this;
        }

        public override string Id => "GermDifficulty";

        public override bool IsWanted(Options options) => options.GermDifficulty;

        /// <summary>The colony's Germs level while this feature is active; Default otherwise and outside a colony.</summary>
        internal static GermLevel Level { get; private set; }

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(Db), nameof(Db.Initialize)), nameof(Db_Initialize_Postfix), "Db.Initialize");
            Postfix(AccessTools.Method(typeof(CustomGameSettings), nameof(CustomGameSettings.OnPrefabInit)), nameof(CustomGameSettings_OnPrefabInit_Postfix), "CustomGameSettings.OnPrefabInit");
            Postfix(AccessTools.Method(typeof(CustomGameSettings), nameof(CustomGameSettings.GetSettingsForMetrics)), nameof(GetSettingsForMetrics_Postfix), "CustomGameSettings.GetSettingsForMetrics");
            Postfix(AccessTools.Method(typeof(Game), nameof(Game.Load)), nameof(Game_Load_Postfix), "Game.Load");
            Prefix(AccessTools.Method(typeof(SaveLoader), nameof(SaveLoader.LoadFromWorldGen)), nameof(LoadFromWorldGen_Prefix), "SaveLoader.LoadFromWorldGen");
            Postfix(AccessTools.PropertyGetter(typeof(SicknessInstance), nameof(SicknessInstance.TotalCureSpeedMultiplier)), nameof(TotalCureSpeedMultiplier_Postfix), "SicknessInstance.TotalCureSpeedMultiplier");
            Postfix(AccessTools.Method(typeof(SteppedInMonitor), nameof(SteppedInMonitor.GetWetFeet), new[] { typeof(SteppedInMonitor.Instance) }), nameof(GetWetFeet_Postfix), "SteppedInMonitor.GetWetFeet");
            Postfix(AccessTools.Method(typeof(SteppedInMonitor), nameof(SteppedInMonitor.GetSoaked), new[] { typeof(SteppedInMonitor.Instance) }), nameof(GetSoaked_Postfix), "SteppedInMonitor.GetSoaked");
            Postfix(AccessTools.Method(typeof(Crop), nameof(Crop.SpawnAndGetSomeFruit)), nameof(SpawnAndGetSomeFruit_Postfix), "Crop.SpawnAndGetSomeFruit");
            Prefix(AccessTools.Method(typeof(OfflineWorldGen), nameof(OfflineWorldGen.DoWorldGenInitialize)), nameof(DoWorldGenInitialize_Prefix), "OfflineWorldGen.DoWorldGenInitialize");
            Postfix(AccessTools.Method(typeof(TerrainCell), nameof(TerrainCell.GetElementOverride)), nameof(GetElementOverride_Postfix), "TerrainCell.GetElementOverride");
            BracketSave(StripDefaultFromSave, PutBackAfterSave);
            ForgetOnSceneLoad(() =>
            {
                Level = GermLevel.Default;
                GermRules.Restore();
            });
        }

        protected override void OnActiveChanged()
        {
            if (Game.Instance != null && SaveLoader.Instance != null)
            {
                ApplyToColony();
            }
        }

        /// <summary>The colony's chosen level, from the game's settings (Default when the setting is not registered).</summary>
        internal static GermLevel ChosenLevel()
        {
            CustomGameSettings settings = CustomGameSettings.Instance;
            if (settings == null || !settings.QualitySettings.ContainsKey(SettingId))
            {
                return GermLevel.Default;
            }
            int i = Array.IndexOf(LevelIds, settings.GetCurrentQualitySetting(SettingId)?.id);
            return i < 0 ? GermLevel.Default : (GermLevel)i;
        }

        /// <summary>Applies the level (or the game's rules while inactive) to the running colony and tells the native sim.</summary>
        private void ApplyToColony()
        {
            Level = Active ? ChosenLevel() : GermLevel.Default;
            GermRules.Apply(Level);
            SimMessages.CreateDiseaseTable(Db.Get().Diseases);
            ReevaluateContainers();
            Log.Info("germ level " + Level);
        }

        /// <summary>
        /// Germ containers (items, buildings, Duplicants) cache their tag-rule growth rate and overpopulation count when
        /// their germ type changes; containers loaded before the level was applied re-read them here, once per load.
        /// </summary>
        private static void ReevaluateContainers()
        {
            DiseaseContainers containers = GameComps.DiseaseContainers;
            if (containers == null)
            {
                return;
            }
            for (int i = 0; i < containers.headers.Count; i++)
            {
                DiseaseHeader header = containers.headers[i];
                if (header.diseaseIdx == byte.MaxValue || header.primaryElement == null)
                {
                    continue;
                }
                DiseaseContainer payload = containers.payloads[i];
                containers.EvaluateGrowthConstants(header, ref payload);
                containers.payloads[i] = payload;
            }
        }

        // ---- The setting ------------------------------------------------------------------------

        private static ListSettingConfig CreateConfig()
        {
            return new ListSettingConfig(SettingId, T.Name, T.Tooltip, new List<SettingLevel>
            {
                new SettingLevel(LevelIds[0], T.LevelDefault, T.LevelDefaultTooltip),
                new SettingLevel(LevelIds[1], T.LevelHardy, T.LevelHardyTooltip),
                new SettingLevel(LevelIds[2], T.LevelVirulent, T.LevelVirulentTooltip),
            }, LevelIds[0], LevelIds[0], coordinate_range: -1L, debug_only: false, triggers_custom_game: true);
        }

        /// <summary>Registers the setting after Disease: the game's screen lists settings in dictionary order.</summary>
        private static void CustomGameSettings_OnPrefabInit_Postfix(CustomGameSettings __instance)
        {
            if (!instance.Active)
            {
                return;
            }
            try
            {
                if (__instance.QualitySettings.ContainsKey(SettingId))
                {
                    return;
                }
                ListSettingConfig config = CreateConfig();
                __instance.AddQualitySettingConfig(config);
                Dictionary<string, SettingConfig> ordered = new Dictionary<string, SettingConfig>();
                foreach (KeyValuePair<string, SettingConfig> entry in __instance.QualitySettings)
                {
                    if (entry.Key == SettingId)
                    {
                        continue;
                    }
                    ordered.Add(entry.Key, entry.Value);
                    if (entry.Key == CustomGameSettingConfigs.ImmuneSystem.id)
                    {
                        ordered.Add(SettingId, config);
                    }
                }
                if (!ordered.ContainsKey(SettingId))
                {
                    ordered.Add(SettingId, config);
                }
                __instance.QualitySettings = ordered;
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermDifficulty.Register", e);
            }
        }

        private static void GetSettingsForMetrics_Postfix(List<CustomGameSettings.MetricSettingsData> __result)
        {
            __result?.RemoveAll(m => m.Name == SettingId);
        }

        private static void StripDefaultFromSave()
        {
            Dictionary<string, string> levels = CustomGameSettings.Instance?.CurrentQualityLevelsBySetting;
            if (levels != null && levels.TryGetValue(SettingId, out string level) && level == LevelIds[0])
            {
                levels.Remove(SettingId);
                strippedFromSave = true;
            }
        }

        private static void PutBackAfterSave()
        {
            if (!strippedFromSave)
            {
                return;
            }
            strippedFromSave = false;
            Dictionary<string, string> levels = CustomGameSettings.Instance?.CurrentQualityLevelsBySetting;
            if (levels != null && !levels.ContainsKey(SettingId))
            {
                levels[SettingId] = LevelIds[0];
            }
        }

        // ---- Database and native sim -------------------------------------------------------------

        /// <summary>Gives every sickness caught by eating whose germ has an exposure entry a body that grows that germ.</summary>
        private static void Db_Initialize_Postfix()
        {
            try
            {
                Db db = Db.Get();
                foreach (Sickness sickness in db.Sicknesses.resources)
                {
                    if (sickness.infectionVectors == null || !sickness.infectionVectors.Contains(Sickness.InfectionVector.Digestion))
                    {
                        continue;
                    }
                    ExposureType exposure = Array.Find(GERM_EXPOSURE.TYPES, t => t.sickness_id == sickness.Id && db.Diseases.TryGet(t.germ_id) != null);
                    if (exposure != null)
                    {
                        sickness.AddSicknessComponent(new SickBodyGrowth(exposure.germ_id));
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermDifficulty.Db", e);
            }
        }

        private static void Game_Load_Postfix()
        {
            try
            {
                instance.ApplyToColony();
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermDifficulty.Load", e);
            }
        }

        /// <summary>A new colony: its settings are known; the game sends the disease table right after.</summary>
        private static void LoadFromWorldGen_Prefix()
        {
            try
            {
                Level = instance.Active ? ChosenLevel() : GermLevel.Default;
                GermRules.Apply(Level);
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermDifficulty.NewColony", e);
            }
        }

        // ---- Live parts ---------------------------------------------------------------------------

        private static void TotalCureSpeedMultiplier_Postfix(SicknessInstance __instance, ref float __result)
        {
            if (Level == GermLevel.Default)
            {
                return;
            }
            try
            {
                Sickness sickness = __instance.modifier;
                if (sickness == null || sickness.sicknessType != Sickness.SicknessType.Pathogen || __instance.IsDoctored)
                {
                    return;
                }
                __result *= sickness.severity <= Sickness.Severity.Minor
                    ? GermRules.UntreatedMinorCure[(int)Level]
                    : GermRules.UntreatedMajorCure[(int)Level];
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermDifficulty.Cure", e);
            }
        }

        private static void GetWetFeet_Postfix(SteppedInMonitor.Instance smi)
        {
            Wade(smi, WetFeetKgPerSecond);
        }

        private static void GetSoaked_Postfix(SteppedInMonitor.Instance smi)
        {
            Wade(smi, SoakedKgPerSecond);
        }

        /// <summary>
        /// Called once a second while the Duplicant stands in liquid. Boots and suits block the wet effects, and so this;
        /// either effect counts, as the game gives no Wet Feet while Soaking Wet lasts.
        /// </summary>
        private static void Wade(SteppedInMonitor.Instance smi, float kg)
        {
            if (!GermRules.WadingPicksUpGerms[(int)Level])
            {
                return;
            }
            try
            {
                if (smi.effects == null || !smi.effects.HasEffect(WetFeet) && !smi.effects.HasEffect(SoakingWet))
                {
                    return;
                }
                int cell = Grid.PosToCell(smi);
                if (!Grid.IsValidCell(cell) || Grid.DiseaseIdx[cell] == byte.MaxValue || Grid.Mass[cell] <= 0f)
                {
                    return;
                }
                int add = (int)(Grid.DiseaseCount[cell] / Grid.Mass[cell] * kg);
                PrimaryElement body = smi.GetComponent<PrimaryElement>();
                if (add > 0 && body != null)
                {
                    body.AddDisease(Grid.DiseaseIdx[cell], add, "GermDifficulty.Wading");
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermDifficulty.Wading", e);
            }
        }

        /// <summary>
        /// A harvest carries a share of the germs its plant drank over one growth: germs per kg of the irrigation liquid
        /// in the planter now, times the kg drunk (rate x fertiliser use x growth time). Germ type: the liquid's.
        /// </summary>
        private static void SpawnAndGetSomeFruit_Postfix(Crop __instance, GameObject __result)
        {
            float share = GermRules.IrrigationShare[(int)Level];
            if (share <= 0f || __result == null)
            {
                return;
            }
            try
            {
                IrrigationMonitor.Instance irrigation = __instance.gameObject.GetSMI<IrrigationMonitor.Instance>();
                Storage storage = irrigation?.sm.resourceStorage.Get<Storage>(irrigation);
                PrimaryElement produce = __result.GetComponent<PrimaryElement>();
                if (storage == null || produce == null || irrigation.def.consumedElements == null)
                {
                    return;
                }
                float use = __instance.GetAttributes().Get(Db.Get().PlantAttributes.FertilizerUsageMod).GetTotalValue();
                foreach (PlantElementAbsorber.ConsumeInfo consumed in irrigation.def.consumedElements)
                {
                    foreach (GameObject item in storage.items)
                    {
                        PrimaryElement liquid = item != null ? item.GetComponent<PrimaryElement>() : null;
                        if (liquid == null || !liquid.Element.IsLiquid || !item.HasTag(consumed.tag)
                            || liquid.DiseaseIdx == byte.MaxValue || liquid.Mass <= 0f)
                        {
                            continue;
                        }
                        float drunkKg = consumed.massConsumptionRate * use * __instance.cropVal.cropDuration;
                        int germs = (int)(share * liquid.DiseaseCount / liquid.Mass * drunkKg);
                        if (germs > 0)
                        {
                            produce.AddDisease(liquid.DiseaseIdx, germs, "GermDifficulty.Irrigation");
                        }
                        return;
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermDifficulty.Irrigation", e);
            }
        }

        // ---- World generation ----------------------------------------------------------------------

        private static void DoWorldGenInitialize_Prefix()
        {
            try
            {
                worldgenMultiplier = instance.Active ? GermRules.WorldgenGerms[(int)ChosenLevel()] : 1f;
            }
            catch (Exception e)
            {
                worldgenMultiplier = 1f;
                Log.WarnOnce("GermDifficulty.Worldgen", e);
            }
        }

        /// <summary>Biome bands with a germ amount (world generation thread); template cells are not touched.</summary>
        private static void GetElementOverride_Postfix(ref TerrainCell.ElementOverride __result)
        {
            float multiplier = worldgenMultiplier;
            if (multiplier == 1f || !__result.overrideDiseaseAmount)
            {
                return;
            }
            __result.diseaseAmount = (int)(__result.diseaseAmount * multiplier);
            __result.dc.elementCount = __result.diseaseAmount;
        }
    }
}
