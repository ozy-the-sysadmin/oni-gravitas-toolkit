using System;
using System.Collections.Generic;
using HarmonyLib;
using Klei.AI;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// A Duplicant running a Manual Generator raises its output a little with its Athletics.
    ///
    /// Every Generator owns a GeneratorOutput attribute and its WattageRating is
    /// def.GeneratorWattageRating * (1 + GeneratorOutput / 100). Everything that reports or uses a generator's
    /// output reads WattageRating: ManualGenerator.EnergySim200ms (the joules it makes), the Wattage status item,
    /// the power overlay label, the circuit totals (CircuitManager) and the energy panel. So the feature adds one
    /// non-readonly AttributeModifier to that attribute while a Duplicant works the generator and removes it when
    /// the work stops: the generated power and every display follow, and the def is never touched.
    ///
    /// The worker is reached through the ManualGenerator's own work callbacks. A Remote Worker robot is a
    /// RemoteWorker whose GetAttributes() returns its operator's attributes, so it is excluded explicitly; only a
    /// worker with a MinionIdentity (any Duplicant, bionic ones included) gets the bonus.
    /// </summary>
    [FeatureInfo(FeatureCategory.Reworks, "building:ManualGenerator", Building = "ManualGenerator", Tags = FeatureTags.ChangesBalance, IdeaBy = "Sanchozz", IdeaMod = "Athletic Manual Generator")]
    internal sealed class AthleticGenerator : Feature
    {
        private static LocString ModifierName = "Athletics bonus";
        private static LocString StatusName = "Athletics bonus: {Bonus}";
        private static LocString StatusTooltip = "{Duplicant}'s Athletics of {Athletics} raises this generator's output by {Bonus}: {Wattage} instead of {Base}.\n\nEach point of Athletics adds {PerPoint}, up to {Cap}.";

        // Balance: the Manual Generator's power is "free" but costs a Duplicant's time and calories. A starting
        // Duplicant has about 0-5 Athletics, a trained one 10-20, an Athletics-focused one with skills, traits and
        // boosters up to ~30. By default, 1.25 % a point up to a cap at 20 rewards training without letting a very fit Duplicant replace
        // a fuelled generator: at the default cap the best runner makes 500 W, an eighth of a second generator.
        private static AthleticGenerator instance;
        private static float percentPerPoint;
        private static float capPercent;
        private static StatusItem statusItem;

        /// <summary>One per Manual Generator that has been worked, kept until the building is removed.</summary>
        private readonly Dictionary<ManualGenerator, Bonus> bonuses = new Dictionary<ManualGenerator, Bonus>();

        public AthleticGenerator()
        {
            instance = this;
        }

        public override string Id => "AthleticGenerator";

        public override string[] ConflictingMods => new[] { "Sanchozz.ONIMods.AthleticsGenerator" };

        public override bool IsWanted(Options options) => options.AthleticGenerator;

        public override void OnOptionsChanged()
        {
            ReadOptions();
            // A run in progress picks up the new values on its next work tick.
        }

        protected override void InstallPatches()
        {
            ReadOptions();
            ForgetOnSceneLoad(bonuses.Clear);
            Postfix(AccessTools.Method(typeof(ManualGenerator), nameof(ManualGenerator.OnStartWork)),
                nameof(OnStartWork_Postfix), "ManualGenerator.OnStartWork");
            Postfix(AccessTools.Method(typeof(ManualGenerator), nameof(ManualGenerator.OnWorkTick)),
                nameof(OnWorkTick_Postfix), "ManualGenerator.OnWorkTick");
            Postfix(AccessTools.Method(typeof(ManualGenerator), nameof(ManualGenerator.OnStopWork)),
                nameof(OnStopWork_Postfix), "ManualGenerator.OnStopWork");
            Prefix(AccessTools.Method(typeof(ManualGenerator), nameof(ManualGenerator.OnCleanUp)),
                nameof(OnCleanUp_Prefix), "ManualGenerator.OnCleanUp");
        }

        protected override void OnActiveChanged()
        {
            if (Active)
            {
                // Generators being run now get their bonus on their next work tick.
                return;
            }
            foreach (Bonus bonus in bonuses.Values)
            {
                bonus.Remove();
            }
        }

        private static void ReadOptions()
        {
            percentPerPoint = Options.Instance.AthleticGeneratorPerPoint;
            capPercent = Options.Instance.AthleticGeneratorCap;
        }

        private static void OnStartWork_Postfix(ManualGenerator __instance, WorkerBase worker)
        {
            try
            {
                if (instance.Active)
                {
                    instance.Refresh(__instance, worker);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("AthleticGenerator.OnStartWork", e);
            }
        }

        // Runs every frame for every Manual Generator being worked: a dictionary lookup and a few float reads.
        private static void OnWorkTick_Postfix(ManualGenerator __instance, WorkerBase worker)
        {
            try
            {
                if (instance.Active)
                {
                    instance.Refresh(__instance, worker);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("AthleticGenerator.OnWorkTick", e);
            }
        }

        private static void OnStopWork_Postfix(ManualGenerator __instance)
        {
            try
            {
                if (instance.bonuses.TryGetValue(__instance, out Bonus bonus))
                {
                    bonus.Remove();
                    bonus.Forget();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("AthleticGenerator.OnStopWork", e);
            }
        }

        private static void OnCleanUp_Prefix(ManualGenerator __instance)
        {
            try
            {
                if (instance.bonuses.TryGetValue(__instance, out Bonus bonus))
                {
                    bonus.Remove();
                    instance.bonuses.Remove(__instance);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("AthleticGenerator.OnCleanUp", e);
            }
        }

        private void Refresh(ManualGenerator generator, WorkerBase worker)
        {
            if (generator == null || worker == null)
            {
                return;
            }
            if (!bonuses.TryGetValue(generator, out Bonus bonus))
            {
                bonus = Bonus.Create(generator);
                if (bonus == null)
                {
                    return;
                }
                bonuses[generator] = bonus;
            }
            bonus.Update(worker);
        }

        private static float PercentFor(float athletics)
        {
            return Mathf.Clamp(athletics * percentPerPoint, 0f, capPercent);
        }

        private static StatusItem GetStatusItem()
        {
            if (statusItem == null)
            {
                statusItem = new StatusItem("GravitasToolkit_AthleticGeneratorBonus", StatusName, StatusTooltip, "",
                    StatusItem.IconType.Info, NotificationType.Good, false, OverlayModes.Power.ID, 129022, false);
                statusItem.resolveStringCallback = (str, data) => ((Bonus)data).Format(str);
                statusItem.resolveTooltipCallback = (str, data) => ((Bonus)data).Format(str);
            }
            return statusItem;
        }

        /// <summary>The modifier and status line of one generator, and the Duplicant currently running it.</summary>
        private sealed class Bonus
        {
            private readonly Generator generator;
            private readonly KSelectable selectable;
            private readonly AttributeInstance output;
            private readonly AttributeModifier modifier;
            private WorkerBase worker;
            private AttributeInstance athletics;
            private Guid statusHandle;
            private bool applied;

            private Bonus(Generator generator, KSelectable selectable, AttributeInstance output)
            {
                this.generator = generator;
                this.selectable = selectable;
                this.output = output;
                modifier = new AttributeModifier(Db.Get().Attributes.GeneratorOutput.Id, 0f, ModifierName,
                    is_multiplier: false, uiOnly: false, is_readonly: false);
            }

            internal static Bonus Create(ManualGenerator manual)
            {
                Generator generator = manual.GetComponent<Generator>();
                KSelectable selectable = manual.GetComponent<KSelectable>();
                AttributeInstance output = manual.gameObject.GetAttributes()?.Get(Db.Get().Attributes.GeneratorOutput);
                if (generator == null || selectable == null || output == null)
                {
                    return null;
                }
                return new Bonus(generator, selectable, output);
            }

            internal void Update(WorkerBase newWorker)
            {
                if (newWorker != worker)
                {
                    worker = newWorker;
                    athletics = IsDuplicant(newWorker)
                        ? newWorker.GetAttributes()?.Get(Db.Get().Attributes.Athletics)
                        : null;
                }
                // Athletics can rise mid-run (level up, effects), so it is read on every tick.
                float percent = athletics == null ? 0f : PercentFor(athletics.GetTotalValue());
                if (percent <= 0f)
                {
                    Remove();
                    return;
                }
                if (modifier.Value != percent)
                {
                    modifier.SetValue(percent);
                }
                if (!applied)
                {
                    output.Add(modifier);
                    applied = true;
                    statusHandle = selectable.AddStatusItem(GetStatusItem(), this);
                }
            }

            internal void Remove()
            {
                if (applied)
                {
                    output.Remove(modifier);
                    applied = false;
                }
                if (statusHandle != Guid.Empty)
                {
                    statusHandle = selectable != null ? selectable.RemoveStatusItem(statusHandle) : Guid.Empty;
                }
            }

            /// <summary>Drops the worker reference once the run ends.</summary>
            internal void Forget()
            {
                worker = null;
                athletics = null;
            }

            private static bool IsDuplicant(WorkerBase worker)
            {
                // RemoteWorker.GetAttributes() hands out its operator's attributes: exclude the robot first.
                return worker != null && !(worker is RemoteWorker) && worker.GetComponent<MinionIdentity>() != null;
            }

            // Status text only, built when the panel is shown.
            internal string Format(string str)
            {
                float percent = modifier.Value;
                string duplicant = worker != null ? worker.GetProperName() : "";
                float athleticsValue = athletics != null ? athletics.GetTotalValue() : 0f;
                return str
                    .Replace("{Bonus}", FormatBonus(percent))
                    .Replace("{Duplicant}", duplicant)
                    .Replace("{Athletics}", GameUtil.GetFormattedSimple(athleticsValue))
                    .Replace("{Wattage}", GameUtil.GetFormattedWattage(generator != null ? generator.WattageRating : 0f))
                    .Replace("{Base}", GameUtil.GetFormattedWattage(generator != null ? generator.BaseWattageRating : 0f))
                    .Replace("{PerPoint}", FormatBonus(percentPerPoint))
                    .Replace("{Cap}", FormatBonus(capPercent));
            }

            // GameUtil.GetFormattedPercent rounds to whole percents above 1, which would show 1.25% as 1%.
            private static string FormatBonus(float percent)
            {
                return "+" + percent.ToString("0.##") + STRINGS.UI.UNITSUFFIXES.PERCENT;
            }
        }
    }
}
