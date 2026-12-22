using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using HarmonyLib;
using Klei.AI;
using UnityEngine;

namespace GravitasToolkit.Features.BuildingReworks
{
    /// <summary>
    /// A powered Incubator keeps an egg that has no lullaby warm, so it hatches faster. A lullaby sung in an Incubator lasts
    /// longer while the egg stays inside. A hatched critter waiting inside costs no power and makes no heat.
    /// </summary>
    [FeatureInfo(FeatureCategory.Reworks, "building:EggIncubator", Building = "EggIncubator", Tags = FeatureTags.ChangesBalance, Stage = FeatureStage.Alpha)]
    internal sealed class IncubatorRework : BuildingRework
    {
        internal const string SongId = "EggSong";
        internal const string WarmthId = "GravitasToolkitIncubatorWarmth";

        internal static float SongSeconds => Options.Instance.BuildingReworksIncubatorSongCycles * 600f;

        /// <summary>The base game's lullaby: the most an egg keeps when it leaves the Incubator.</summary>
        private const float SongSecondsOutside = 600f;

        /// <summary>Added to the incubation rate, as a share of it.</summary>
        internal static float WarmthBonus => Options.Instance.BuildingReworksIncubatorPowerSpeed - 1f;

        private static IncubatorRework instance;

        public IncubatorRework()
        {
            instance = this;
        }

        internal static bool On => instance.Active;

        public override string Id => "BuildingReworksIncubator";

        public override string PrefabId => EggIncubatorConfig.ID;

        public override bool IsWanted(Options options) => options.BuildingReworksIncubator;

        protected override void InstallPatches()
        {
            base.InstallPatches();
            Postfix(AccessTools.Method(typeof(EggIncubatorWorkable), nameof(EggIncubatorWorkable.OnCompleteWork)),
                nameof(OnCompleteWork_Postfix), "EggIncubatorWorkable.OnCompleteWork");
            Prefix(AccessTools.Method(typeof(EggIncubator), nameof(EggIncubator.UnsubscribeFromOccupant)),
                nameof(UnsubscribeFromOccupant_Prefix), "EggIncubator.UnsubscribeFromOccupant");
            Postfix(AccessTools.Method(typeof(EggIncubator), nameof(EggIncubator.StoreBaby)),
                nameof(StoreBaby_Postfix), "EggIncubator.StoreBaby");
            Prefix(AccessTools.Method(typeof(SingleEntityReceptacle), nameof(SingleEntityReceptacle.UpdateActive)),
                nameof(UpdateActive_Prefix), "SingleEntityReceptacle.UpdateActive");
        }

        public override void Configure(BuildingDef def)
        {
            def.BuildingComplete.AddOrGet<IncubatorWarmth>();
        }

        internal static Effects EggEffects(EggIncubator incubator)
        {
            GameObject occupant = incubator.Occupant;
            return occupant != null && occupant.HasTag(GameTags.Egg) ? occupant.GetComponent<Effects>() : null;
        }

        private static void OnCompleteWork_Postfix(EggIncubatorWorkable __instance)
        {
            try
            {
                if (!instance.Active)
                {
                    return;
                }
                EggIncubator incubator = __instance.GetComponent<EggIncubator>();
                Effects effects = incubator != null ? EggEffects(incubator) : null;
                EffectInstance song = effects != null ? effects.Get(SongId) : null;
                if (song != null)
                {
                    song.timeRemaining = SongSeconds;
                    effects.Remove(WarmthId);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("IncubatorRework.OnCompleteWork", e);
            }
        }

        // Runs whenever the occupant leaves, whatever takes it out, while the Incubator still names it.
        private static void UnsubscribeFromOccupant_Prefix(EggIncubator __instance)
        {
            try
            {
                if (!instance.Active)
                {
                    return;
                }
                Effects effects = EggEffects(__instance);
                if (effects == null)
                {
                    return;
                }
                effects.Remove(WarmthId);
                EffectInstance song = effects.Get(SongId);
                if (song != null)
                {
                    song.timeRemaining = Mathf.Min(song.timeRemaining, SongSecondsOutside);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("IncubatorRework.UnsubscribeFromOccupant", e);
            }
        }

        private static void StoreBaby_Postfix(EggIncubator __instance)
        {
            try
            {
                if (instance.Active)
                {
                    __instance.UpdateActive();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("IncubatorRework.StoreBaby", e);
            }
        }

        // A prefix, so that the machine never switches on for an instant with a critter inside.
        private static bool UpdateActive_Prefix(SingleEntityReceptacle __instance)
        {
            if (!(__instance is EggIncubator) || !instance.Active)
            {
                return true;
            }
            try
            {
                GameObject occupant = __instance.Occupant;
                if (occupant == null || occupant.HasTag(GameTags.Egg) || __instance.operational == null)
                {
                    return true;
                }
                __instance.operational.SetActive(false);
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("IncubatorRework.UpdateActive", e);
                return true;
            }
        }
    }

    /// <summary>Keeps the egg inside one Incubator warm while it has power and no lullaby. Nothing to save.</summary>
    [SkipSaveFileSerialization]
    public sealed class IncubatorWarmth : KMonoBehaviour, ISim1000ms, IGameObjectEffectDescriptor
    {
#pragma warning disable CS0649 // Filled in by the game when the component spawns.
        [MyCmpGet]
        private EggIncubator incubator;

        [MyCmpGet]
        private Operational operational;
#pragma warning restore CS0649

        private Effect warmth;
        private AttributeModifier faster;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            warmth = new Effect(IncubatorRework.WarmthId, ReworkText.IncubatorWarm, ReworkText.IncubatorWarmTooltip, 0f,
                show_in_ui: true, trigger_floating_text: false, is_bad: false);
            faster = new AttributeModifier(Db.Get().Amounts.Incubation.deltaAttribute.Id, IncubatorRework.WarmthBonus, ReworkText.IncubatorWarm,
                is_multiplier: true, is_readonly: false);
            warmth.Add(faster);
        }

        public void Sim1000ms(float dt)
        {
            try
            {
                Effects effects = IncubatorRework.EggEffects(incubator);
                if (effects == null)
                {
                    return;
                }
                float bonus = IncubatorRework.WarmthBonus;
                if (faster.Value != bonus)
                {
                    // An egg already warm follows: its attribute reads this modifier.
                    faster.SetValue(bonus);
                }
                bool warm = IncubatorRework.On && bonus > 0f && operational.IsOperational && !effects.HasEffect(IncubatorRework.SongId);
                if (warm == effects.HasEffect(IncubatorRework.WarmthId))
                {
                    return;
                }
                if (warm)
                {
                    effects.Add(warmth, should_save: false);
                }
                else
                {
                    effects.Remove(IncubatorRework.WarmthId);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("IncubatorRework.Warmth", e);
            }
        }

        public List<Descriptor> GetDescriptors(GameObject go)
        {
            List<Descriptor> list = new List<Descriptor>();
            CollectDescriptors(go, list);
            return list;
        }

        public void CollectDescriptors(GameObject go, List<Descriptor> descriptors)
        {
            if (!IncubatorRework.On)
            {
                return;
            }
            float bonus = IncubatorRework.WarmthBonus;
            if (bonus > 0f)
            {
                descriptors.Add(new Descriptor(string.Format(ReworkText.IncubatorWarmLine, GameUtil.GetFormattedPercent(bonus * 100f)),
                    ReworkText.IncubatorWarmLineTooltip));
            }
            string cycles = GameUtil.GetFormattedCycles(IncubatorRework.SongSeconds);
            descriptors.Add(new Descriptor(string.Format(ReworkText.IncubatorSongLine, cycles), string.Format(ReworkText.IncubatorSongLineTooltip, cycles)));
        }
    }
}
