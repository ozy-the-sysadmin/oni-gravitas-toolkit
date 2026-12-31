using System;
using System.Collections.Generic;
using System.Linq;
using Klei.AI;
using OniKit.Ui;
using STRINGS;
using TUNING;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>How a Duplicant stands in one vital.</summary>
    internal sealed class PcVitalValue
    {
        public string Text;

        /// <summary>For the narrow list on the left.</summary>
        public string Short;

        /// <summary>0: fine, 1: to watch, 2: bad.</summary>
        public int Tone;

        /// <summary>Higher is worse.</summary>
        public float Rank;

        public string Tooltip;
    }

    /// <summary>
    /// One column of the game's Vitals screen: its value for a Duplicant (null for one who has no such vital), what the
    /// value comes from, and the line when nobody is in trouble. The limits are the game's, except the first warning of
    /// stress and of hunger, which it has none for.
    /// </summary>
    internal sealed class PcVital
    {
        private const float StressToWatch = 40f;

        /// <summary>In place of a cause: the next one starts a line.</summary>
        public const string NewLine = "\n";

        public string Id;
        public Func<string> Name;
        public Func<Sprite> Icon;
        public Func<MinionIdentity, PcVitalValue> Value;
        public Func<MinionIdentity, List<KeyValuePair<string, string>>> Why;

        /// <summary>What an all-fine line says, from the worst value.</summary>
        public Func<PcVitalValue, string> Fine;

        private static readonly Dictionary<string, string> cures = new Dictionary<string, string>();

        /// <summary>In the order of the game's screen.</summary>
        public static readonly PcVital[] All =
        {
            new PcVital
            {
                Id = "Stress", Name = () => UI.VITALSSCREEN_STRESS, Icon = () => Assets.GetSprite("mod_stress"),
                Value = Stress, Why = who => Modifiers(Db.Get().Amounts.Stress.Lookup(who).deltaAttribute),
                Fine = worst => string.Format(PcScreensText.Highest, worst.Text)
            },
            new PcVital
            {
                Id = "Morale", Name = () => Db.Get().Attributes.QualityOfLife.Name, Icon = () => Assets.GetSprite("mod_morale"),
                Value = Morale, Why = who => Modifiers(Db.Get().Attributes.QualityOfLife.Lookup(who)),
                Fine = worst => PcScreensText.EveryoneFine
            },
            new PcVital
            {
                Id = "Fullness", Name = () => UI.VITALSSCREEN_CALORIES, Icon = () => Assets.GetSprite("mod_calories"),
                Value = Fullness, Why = Meals,
                Fine = worst => string.Format(PcScreensText.Lowest, worst.Text)
            },
            new PcVital
            {
                Id = "Health", Name = () => UI.VITALSSCREEN_HEALTH, Icon = () => Assets.GetSprite("mod_health"),
                Value = Hurt, Why = Healing,
                Fine = worst => PcScreensText.EveryoneFine
            },
            new PcVital
            {
                Id = "Diseases", Name = () => PcScreensText.Diseases, Icon = () => Assets.GetSprite("mod_germresistance"),
                Value = Sick, Why = Causes,
                Fine = worst => PcScreensText.None
            },
            new PcVital
            {
                Id = "PowerBanks", Name = () => PcScreensText.PowerBanks,
                Icon = () => Assets.TryGetPrefab("Electrobank") is GameObject bank ? Def.GetUISprite(bank).first : null,
                Value = Banks, Why = Power,
                Fine = worst => PcScreensText.EveryoneFine
            }
        };

        private static PcVitalValue Stress(MinionIdentity who)
        {
            AmountInstance stress = Db.Get().Amounts.Stress.Lookup(who);
            return stress == null ? null : new PcVitalValue
            {
                Text = stress.GetValueString(),
                Tone = stress.value >= STRESS.ACTING_OUT_RESET ? 2 : stress.value >= StressToWatch ? 1 : 0,
                Rank = stress.value,
                Tooltip = stress.GetTooltip()
            };
        }

        private static PcVitalValue Morale(MinionIdentity who)
        {
            AttributeInstance morale = Db.Get().Attributes.QualityOfLife.Lookup(who);
            AttributeInstance need = Db.Get().Attributes.QualityOfLifeExpectation.Lookup(who);
            if (morale == null || need == null)
            {
                return null;
            }
            float has = morale.GetTotalValue();
            float wants = need.GetTotalValue();
            return new PcVitalValue
            {
                Text = Of(has, wants),
                Tone = has < wants ? 1 : 0,
                Rank = wants - has,
                Tooltip = morale.GetAttributeValueTooltip()
            };
        }

        private static PcVitalValue Fullness(MinionIdentity who)
        {
            AmountInstance calories = Db.Get().Amounts.Calories.Lookup(who);
            if (calories == null)
            {
                return null;
            }
            float share = calories.value / calories.GetMax();
            float starving = DUPLICANTSTATS.STANDARD.BaseStats.STARVING_THRESHOLD;
            return new PcVitalValue
            {
                Text = calories.GetValueString(),
                Tone = share < starving ? 2 : share < 2f * starving ? 1 : 0,
                Rank = -calories.value,
                Tooltip = calories.GetTooltip()
            };
        }

        private static PcVitalValue Hurt(MinionIdentity who)
        {
            AmountInstance points = Db.Get().Amounts.HitPoints.Lookup(who);
            Health health = who.GetComponent<Health>();
            if (points == null || health == null)
            {
                return null;
            }
            bool bad = health.State == Health.HealthState.Critical || health.State == Health.HealthState.Incapacitated;
            return new PcVitalValue
            {
                Text = Of(points.value, points.GetMax()),
                Tone = bad ? 2 : health.State == Health.HealthState.Scuffed || health.State == Health.HealthState.Injured ? 1 : 0,
                Rank = points.GetMax() - points.value,
                Tooltip = points.GetTooltip()
            };
        }

        private static PcVitalValue Banks(MinionIdentity who)
        {
            BionicBatteryMonitor.Instance battery = who.GetSMI<BionicBatteryMonitor.Instance>();
            return battery == null ? null : new PcVitalValue
            {
                Text = string.Format(PcScreensText.BanksLeft, battery.ChargedElectrobankCount),
                Tone = !battery.IsOnline || BionicBatteryMonitor.ChargeIsBelowNotificationThreshold(battery) ? 2 : BionicBatteryMonitor.IsCriticallyLow(battery) ? 1 : 0,
                Rank = -battery.CurrentCharge,
                Tooltip = Db.Get().Amounts.BionicInternalBattery.Lookup(who).GetTooltip()
            };
        }

        private static string Of(float value, float of) => string.Format(PcScreensText.ValueOf, GameUtil.GetFormattedInt(value), GameUtil.GetFormattedInt(of));

        // ---- Diseases ----

        private struct Illness
        {
            public string Name;
            public float Seconds;
            public bool Severe;
            public string Source;
            public string Cure;
            public string Tooltip;

            public string Text => string.Format(PcScreensText.CureTime, Name, GameUtil.GetFormattedCycles(Seconds));
        }

        private static List<Illness> Illnesses(MinionIdentity who)
        {
            List<Illness> list = new List<Illness>();
            foreach (SicknessInstance sickness in who.GetComponent<MinionModifiers>().sicknesses.ModifierList)
            {
                list.Add(new Illness
                {
                    Name = UiText.Plain(sickness.modifier.Name),
                    Seconds = sickness.GetInfectedTimeRemaining(),
                    Severe = sickness.modifier.severity >= Sickness.Severity.Major,
                    Source = sickness.ExposureInfo.sourceInfo,
                    Cure = CureOf(sickness.modifier.Id),
                    Tooltip = sickness.GetStatusItem().GetTooltip(sickness.ExposureInfo)
                });
            }
            RadiationMonitor.Instance radiation = DlcManager.FeatureRadiationEnabled() ? who.GetSMI<RadiationMonitor.Instance>() : null;
            if (radiation != null && radiation.sm.isSick.Get(radiation))
            {
                Effects effects = who.GetComponent<Effects>();
                string[] minor = { RadiationMonitor.minorSicknessEffect, RadiationMonitor.bionic_minorSicknessEffect };
                string[] worse =
                {
                    RadiationMonitor.majorSicknessEffect, RadiationMonitor.bionic_majorSicknessEffect,
                    RadiationMonitor.extremeSicknessEffect, RadiationMonitor.bionic_extremeSicknessEffect
                };
                string effect = minor.Concat(worse).FirstOrDefault(effects.HasEffect);
                list.Add(new Illness
                {
                    Name = UiText.Plain(effect != null ? Db.Get().effects.Get(effect).Name : (string)DUPLICANTS.MODIFIERS.RADIATIONEXPOSUREDEADLY.NAME),
                    Seconds = radiation.SicknessSecondsRemaining(),
                    Severe = !minor.Contains(effect),
                    Tooltip = radiation.GetEffectStatusTooltip()
                });
            }
            return list;
        }

        private static PcVitalValue Sick(MinionIdentity who)
        {
            List<Illness> all = Illnesses(who);
            if (all.Count == 0)
            {
                return new PcVitalValue { Text = PcScreensText.None };
            }
            string count = string.Format(PcScreensText.SeveralDiseases, all.Count);
            return new PcVitalValue
            {
                Text = all.Count > 1 ? count : all[0].Text,
                Short = all.Count > 1 ? count : all[0].Name,
                Tone = all.Any(one => one.Severe) ? 2 : 1,
                Rank = (all.Any(one => one.Severe) ? 1e6f : 0f) + all.Max(one => one.Seconds) + 1f,
                Tooltip = string.Join("\n\n", all.Select(one => one.Name + "\n" + one.Tooltip))
            };
        }

        private static List<KeyValuePair<string, string>> Causes(MinionIdentity who)
        {
            List<KeyValuePair<string, string>> why = new List<KeyValuePair<string, string>>();
            List<Illness> all = Illnesses(who);
            foreach (Illness one in all)
            {
                if (all.Count > 1)
                {
                    if (why.Count > 0)
                    {
                        Add(why, NewLine, string.Empty);
                    }
                    Add(why, one.Name, GameUtil.GetFormattedCycles(one.Seconds));
                }
                if (!string.IsNullOrEmpty(one.Source))
                {
                    Add(why, UiText.Plain(one.Source), string.Empty);
                }
                if (one.Cure.Length > 0)
                {
                    Add(why, PcScreensText.Cure, one.Cure);
                }
            }
            return why;
        }

        /// <summary>The medicines that cure a disease, by name.</summary>
        private static string CureOf(string sickness)
        {
            if (!cures.TryGetValue(sickness, out string names))
            {
                names = string.Join(", ", Assets.GetPrefabsWithComponent<MedicinalPill>().Where(pill => pill.GetComponent<MedicinalPill>().info.curedSicknesses.Contains(sickness))
                    .Select(pill => UiText.Plain(pill.GetProperName())));
                cures[sickness] = names;
            }
            return names;
        }

        // ---- What a value comes from ----

        private static void Add(List<KeyValuePair<string, string>> why, string what, string amount) => why.Add(new KeyValuePair<string, string>(what, amount));

        /// <summary>An attribute's parts by name, the largest first; those of the same name count together.</summary>
        internal static List<KeyValuePair<string, string>> Modifiers(AttributeInstance of)
        {
            List<KeyValuePair<string, string>> why = new List<KeyValuePair<string, string>>();
            List<AttributeModifier> parts = new List<AttributeModifier>();
            for (int i = 0; i < of.Modifiers.Count; i++)
            {
                parts.Add(of.Modifiers[i]);
            }
            foreach (IGrouping<string, AttributeModifier> same in parts.Where(part => part.Value != 0f).GroupBy(part => UiText.Plain(part.GetDescription()) + part.IsMultiplier)
                .OrderByDescending(same => Mathf.Abs(same.Sum(of.GetModifierContribution))))
            {
                AttributeModifier first = same.First();
                float sum = same.Sum(part => part.Value);
                AttributeModifier whole = same.Count() == 1 ? first : new AttributeModifier(first.AttributeId, sum, first.GetDescription(), first.IsMultiplier) { OverrideTimeSlice = first.OverrideTimeSlice };
                if (sum != 0f)
                {
                    Add(why, UiText.Plain(first.GetDescription()), UiText.Plain(whole.GetFormattedString()));
                }
            }
            return why;
        }

        private static List<KeyValuePair<string, string>> Healing(MinionIdentity who)
        {
            AmountInstance points = Db.Get().Amounts.HitPoints.Lookup(who);
            return points.value < points.GetMax() ? Modifiers(points.deltaAttribute) : new List<KeyValuePair<string, string>>();
        }

        private static List<KeyValuePair<string, string>> Meals(MinionIdentity who)
        {
            List<KeyValuePair<string, string>> why = new List<KeyValuePair<string, string>>();
            RationMonitor.Instance rations = who.GetSMI<RationMonitor.Instance>();
            if (rations != null)
            {
                Add(why, PcScreensText.EatenToday, GameUtil.GetFormattedCalories(rations.GetRationsAteToday()));
            }
            float burned = -Db.Get().Amounts.Calories.Lookup(who).deltaAttribute.GetTotalDisplayValue();
            if (burned > 0f)
            {
                Add(why, PcScreensText.Uses, GameUtil.GetFormattedCalories(burned, GameUtil.TimeSlice.PerCycle));
            }
            return why;
        }

        private static List<KeyValuePair<string, string>> Power(MinionIdentity who)
        {
            List<KeyValuePair<string, string>> why = new List<KeyValuePair<string, string>>();
            BionicBatteryMonitor.Instance battery = who.GetSMI<BionicBatteryMonitor.Instance>();
            Add(why, PcScreensText.Charge, GameUtil.GetFormattedJoules(battery.CurrentCharge));
            if (battery.Wattage > 0f)
            {
                Add(why, PcScreensText.Uses, GameUtil.GetFormattedWattage(battery.Wattage));
                Add(why, PcScreensText.LastsFor, GameUtil.GetFormattedCycles(battery.CurrentCharge / battery.Wattage));
            }
            return why;
        }
    }
}
