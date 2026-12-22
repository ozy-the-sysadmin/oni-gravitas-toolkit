using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using HarmonyLib;
using STRINGS;
using UnityEngine;

namespace GravitasToolkit.Features.BuildingReworks
{
    /// <summary>
    /// A pass lasts as long as the cleaning takes, at the base game's speed, and uses chlorine in proportion. What is
    /// left of the pass once the carried items are clean goes to the Duplicant's own germs, if the option says so. Who stops is unchanged.
    /// </summary>
    [FeatureInfo(FeatureCategory.Reworks, "building:OreScrubber", Building = "OreScrubber", Tags = FeatureTags.ChangesBalance, Stage = FeatureStage.Alpha)]
    internal sealed class OreScrubberRework : BuildingRework
    {
        private const float MinPassSeconds = 2f;

        /// <summary>The Duplicant's own germs a pass removes: one Wash Basin's worth, or none.</summary>
        private static int BodyRemovalCount => Options.Instance.BuildingReworksOreScrubberBody ? WashBasinConfig.DISEASE_REMOVAL_COUNT : 0;

        private static OreScrubberRework instance;

        public OreScrubberRework()
        {
            instance = this;
        }

        public override string Id => "BuildingReworksOreScrubber";

        public override string PrefabId => OreScrubberConfig.ID;

        public override bool IsWanted(Options options) => options.BuildingReworksOreScrubber;

        protected override void InstallPatches()
        {
            base.InstallPatches();
            Postfix(AccessTools.Method(typeof(OreScrubber.Work), nameof(OreScrubber.Work.OnStartWork)),
                nameof(OnStartWork_Postfix), "OreScrubber.Work.OnStartWork");
            Prefix(AccessTools.Method(typeof(OreScrubber.Work), nameof(OreScrubber.Work.OnWorkTick)),
                nameof(OnWorkTick_Prefix), "OreScrubber.Work.OnWorkTick");
            Postfix(AccessTools.Method(typeof(OreScrubber), nameof(OreScrubber.RequirementDescriptors)),
                nameof(RequirementDescriptors_Postfix), "OreScrubber.RequirementDescriptors");
            Postfix(AccessTools.Method(typeof(OreScrubber), nameof(OreScrubber.EffectDescriptors)),
                nameof(EffectDescriptors_Postfix), "OreScrubber.EffectDescriptors");
        }

        public override void Configure(BuildingDef def)
        {
            GameObject prefab = def.BuildingComplete;
            prefab.AddOrGet<ScrubberPass>().fullTime = prefab.GetComponent<OreScrubber.Work>().workTime;
        }

        private static void OnStartWork_Postfix(OreScrubber.Work __instance, WorkerBase worker)
        {
            try
            {
                ScrubberPass pass = __instance.GetComponent<ScrubberPass>();
                if (pass == null)
                {
                    return;
                }
                if (!instance.Active)
                {
                    // The last pass may have left its own, shorter time.
                    if (__instance.workTime != pass.fullTime)
                    {
                        __instance.SetWorkTime(pass.fullTime);
                    }
                    return;
                }
                pass.elapsed = 0f;
                pass.removed = 0;
                pass.fromBody = 0;
                pass.owed = 0f;
                int most = __instance.GetComponent<OreScrubber>().diseaseRemovalCount;
                long germs = Mathf.Min(worker.GetComponent<PrimaryElement>().DiseaseCount, BodyRemovalCount);
                foreach (GameObject item in worker.GetComponent<Storage>().items)
                {
                    germs += GermsOn(item);
                }
                // The progress bar follows the work time.
                __instance.SetWorkTime(Mathf.Clamp(Math.Min(germs, most) * pass.fullTime / most, MinPassSeconds, pass.fullTime));
            }
            catch (Exception e)
            {
                Log.WarnOnce("OreScrubberRework.OnStartWork", e);
            }
        }

        private static bool OnWorkTick_Prefix(OreScrubber.Work __instance, WorkerBase worker, float dt, ref bool __result)
        {
            if (!instance.Active)
            {
                return true;
            }
            try
            {
                ScrubberPass pass = __instance.GetComponent<ScrubberPass>();
                if (pass == null)
                {
                    return true;
                }
                __result = Scrub(__instance, pass, worker, dt);
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("OreScrubberRework.OnWorkTick", e);
                return true;
            }
        }

        /// <summary>One tick of a pass; true when it is over.</summary>
        private static bool Scrub(OreScrubber.Work work, ScrubberPass pass, WorkerBase worker, float dt)
        {
            OreScrubber scrubber = work.GetComponent<OreScrubber>();
            int most = scrubber.diseaseRemovalCount;
            pass.elapsed += dt;
            pass.owed += dt * most / pass.fullTime;
            int budget = Mathf.Min((int)pass.owed, most - pass.removed);
            pass.owed -= (int)pass.owed;

            int before = pass.removed;
            bool clean = true;
            foreach (GameObject item in worker.GetComponent<Storage>().items)
            {
                int germs = GermsOn(item);
                int taken = Mathf.Min(germs, budget);
                if (taken > 0)
                {
                    item.GetComponent<PrimaryElement>().ModifyDiseaseCount(-taken, "OreScrubber.OnWorkTick");
                    budget -= taken;
                    pass.removed += taken;
                }
                clean &= taken == germs;
            }
            PrimaryElement body = worker.GetComponent<PrimaryElement>();
            // Never below 0: the option may be turned off in the middle of a pass.
            int onBody = Mathf.Clamp(BodyRemovalCount - pass.fromBody, 0, body.DiseaseCount);
            int washed = Mathf.Min(onBody, budget);
            if (washed > 0)
            {
                body.ModifyDiseaseCount(-washed, "OreScrubber.OnWorkTick");
                pass.removed += washed;
                pass.fromBody += washed;
            }
            clean &= washed == onBody;
            scrubber.maxPossiblyRemoved += pass.removed - before;

            work.GetComponent<Storage>().ConsumeIgnoringDisease(scrubber.consumedElement.CreateTag(), scrubber.massConsumedPerUse * dt / pass.fullTime);

            bool over = clean || pass.removed >= most;
            if (!over)
            {
                // Germs grow while carried: the time worked out at the start may fall just short.
                work.WorkTimeRemaining = Mathf.Max(work.WorkTimeRemaining, 0f);
            }
            return over && pass.elapsed >= MinPassSeconds;
        }

        /// <summary>The germs on a carried item that the scrubber cleans; like the base game, it skips food.</summary>
        private static int GermsOn(GameObject item)
        {
            return item == null || item.HasTag(GameTags.Edible) ? 0 : item.GetComponent<PrimaryElement>().DiseaseCount;
        }

        private static void RequirementDescriptors_Postfix(OreScrubber __instance, List<Descriptor> __result)
        {
            try
            {
                if (!instance.Active)
                {
                    return;
                }
                string gas = ElementLoader.FindElementByHash(__instance.consumedElement).name;
                string mass = GameUtil.GetFormattedMass(__instance.massConsumedPerUse);
                __result.Clear();
                __result.Add(new Descriptor(string.Format(ReworkText.ScrubberGas, gas, mass), string.Format(ReworkText.ScrubberGasTooltip, gas, mass),
                    Descriptor.DescriptorType.Requirement));
            }
            catch (Exception e)
            {
                Log.WarnOnce("OreScrubberRework.RequirementDescriptors", e);
            }
        }

        private static void EffectDescriptors_Postfix(List<Descriptor> __result)
        {
            try
            {
                if (!instance.Active || BodyRemovalCount == 0)
                {
                    return;
                }
                string germs = GameUtil.GetFormattedDiseaseAmount(BodyRemovalCount);
                __result.Add(new Descriptor(string.Format(ReworkText.ScrubberBody, germs), string.Format(ReworkText.ScrubberBodyTooltip, germs)));
            }
            catch (Exception e)
            {
                Log.WarnOnce("OreScrubberRework.EffectDescriptors", e);
            }
        }
    }

    /// <summary>The pass under way at one Ore Scrubber.</summary>
    [SkipSaveFileSerialization]
    public sealed class ScrubberPass : KMonoBehaviour
    {
        /// <summary>The base game's pass, in seconds, for the most germs.</summary>
        public float fullTime;

        internal float elapsed;
        internal int removed;
        internal int fromBody;

        /// <summary>Germs due for removal so far and not yet taken: the fraction a tick leaves over.</summary>
        internal float owed;
    }
}
