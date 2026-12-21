using System;
using UnityEngine;
using T = GravitasToolkit.Core.OptionsText;

namespace GravitasToolkit.Core
{
    /// <summary>The labels the options window filters by. Saved as a number in <see cref="Options.OptionsFilterLabels"/>:
    /// add new ones at the end.</summary>
    [Flags]
    public enum OptionsLabel
    {
        None = 0,
        On = 1 << 0,
        Off = 1 << 1,
        SwitchedOn = 1 << 2,
        SwitchedOff = 1 << 3,
        Changed = 1 << 4,
        Restart = 1 << 5,
        AddsBuildings = 1 << 6,
        ChangesBalance = 1 << 7,
        SavedWithColony = 1 << 8,
        AddsContent = 1 << 9,
        Dlc = 1 << 10,
        /// <summary>The feature's stage. Shown as a chip only: the Beta and Alpha tabs list them, not the filter.</summary>
        Beta = 1 << 11,
        Alpha = 1 << 12,
    }

    /// <summary>Names, colours and groups of the labels, and which a feature carries.</summary>
    internal static class OptionsLabels
    {
        public static readonly Color SwitchedOnColour = new Color32(63, 127, 90, 255);
        public static readonly Color SwitchedOffColour = new Color32(91, 95, 112, 255);
        public static readonly Color StateColour = new Color32(62, 67, 87, 255);
        public static readonly Color RestartColour = new Color32(138, 109, 29, 255);
        public static readonly Color BuildingColour = new Color32(63, 106, 154, 255);
        public static readonly Color ColonyColour = new Color32(47, 107, 75, 255);
        public static readonly Color DlcColour = new Color32(92, 74, 140, 255);
        public static readonly Color BetaColour = new Color32(184, 92, 36, 255);
        public static readonly Color AlphaColour = new Color32(168, 50, 58, 255);

        /// <summary>The filter panel's groups, in order: the feature's state, what the player did, what it is.</summary>
        public static readonly OptionsLabel[][] Groups =
        {
            new[] { OptionsLabel.On, OptionsLabel.Off },
            new[] { OptionsLabel.SwitchedOn, OptionsLabel.SwitchedOff, OptionsLabel.Changed },
            new[] { OptionsLabel.Restart, OptionsLabel.AddsBuildings, OptionsLabel.ChangesBalance, OptionsLabel.SavedWithColony, OptionsLabel.AddsContent, OptionsLabel.Dlc },
        };

        public static readonly OptionsLabel[] All =
        {
            OptionsLabel.On, OptionsLabel.Off, OptionsLabel.SwitchedOn, OptionsLabel.SwitchedOff, OptionsLabel.Changed,
            OptionsLabel.Restart, OptionsLabel.AddsBuildings, OptionsLabel.ChangesBalance, OptionsLabel.SavedWithColony,
            OptionsLabel.AddsContent, OptionsLabel.Dlc,
        };

        /// <summary>The stage tab's icon tint: lighter than the chip, to read on the tab and on the selected tab.</summary>
        public static Color IconColour(FeatureStage stage)
        {
            return stage == FeatureStage.Alpha ? new Color32(255, 128, 128, 255) : new Color32(255, 176, 96, 255);
        }

        /// <summary>The chip of a stage, or None for a stable feature.</summary>
        public static OptionsLabel ForStage(FeatureStage stage)
        {
            return stage == FeatureStage.Beta ? OptionsLabel.Beta : stage == FeatureStage.Alpha ? OptionsLabel.Alpha : OptionsLabel.None;
        }

        public static string GroupName(int group)
        {
            switch (group)
            {
                case 0: return T.GroupState;
                case 1: return T.GroupYours;
                default: return T.GroupLabels;
            }
        }

        public static string Name(OptionsLabel label)
        {
            switch (label)
            {
                case OptionsLabel.On: return T.ShowOn;
                case OptionsLabel.Off: return T.ShowOff;
                case OptionsLabel.SwitchedOn: return T.ChipSwitchedOn;
                case OptionsLabel.SwitchedOff: return T.ChipSwitchedOff;
                case OptionsLabel.Changed: return T.ChipChanged;
                case OptionsLabel.Restart: return T.ChipRestart;
                case OptionsLabel.AddsBuildings: return T.ChipAddsBuildings;
                case OptionsLabel.ChangesBalance: return T.ChipBalance;
                case OptionsLabel.SavedWithColony: return T.ChipColony;
                case OptionsLabel.AddsContent: return T.ChipContent;
                case OptionsLabel.Beta: return T.ChipBeta;
                case OptionsLabel.Alpha: return T.ChipAlpha;
                default: return T.FilterDlc;
            }
        }

        public static string Tooltip(OptionsLabel label)
        {
            switch (label)
            {
                case OptionsLabel.On: return T.ShowOnTooltip;
                case OptionsLabel.Off: return T.ShowOffTooltip;
                case OptionsLabel.SwitchedOn: return T.ChipSwitchedOnTooltip;
                case OptionsLabel.SwitchedOff: return T.ChipSwitchedOffTooltip;
                case OptionsLabel.Changed: return T.ChipChangedTooltip;
                case OptionsLabel.Restart: return T.ChipRestartTooltip;
                case OptionsLabel.AddsBuildings: return T.ChipAddsBuildingsTooltip;
                case OptionsLabel.ChangesBalance: return T.ChipBalanceTooltip;
                case OptionsLabel.SavedWithColony: return T.ChipColonyTooltip;
                case OptionsLabel.AddsContent: return T.ChipContentTooltip;
                case OptionsLabel.Beta: return T.ChipBetaTooltip;
                case OptionsLabel.Alpha: return T.ChipAlphaTooltip;
                default: return T.ChipDlcTooltip;
            }
        }

        public static Color Colour(OptionsLabel label)
        {
            switch (label)
            {
                case OptionsLabel.SwitchedOn: return SwitchedOnColour;
                case OptionsLabel.SwitchedOff: return SwitchedOffColour;
                case OptionsLabel.Changed: return UiPalette.BlueActive;
                case OptionsLabel.Restart: return RestartColour;
                case OptionsLabel.AddsBuildings:
                case OptionsLabel.AddsContent: return BuildingColour;
                case OptionsLabel.ChangesBalance: return UiPalette.Pink;
                case OptionsLabel.SavedWithColony: return ColonyColour;
                case OptionsLabel.Dlc: return DlcColour;
                case OptionsLabel.Beta: return BetaColour;
                case OptionsLabel.Alpha: return AlphaColour;
                default: return StateColour;
            }
        }

        /// <summary>The labels a feature carries with the settings as they are. A feature that adds buildings adds
        /// content too, as its search text says.</summary>
        public static OptionsLabel Of(FeatureEntry entry, Options options)
        {
            OptionsLabel labels = entry.IsWanted(options) ? OptionsLabel.On : OptionsLabel.Off;
            if (entry.IsSwitchedOn(options))
            {
                labels |= OptionsLabel.SwitchedOn;
            }
            if (entry.IsSwitchedOff(options))
            {
                labels |= OptionsLabel.SwitchedOff;
            }
            if (entry.IsChanged(options))
            {
                labels |= OptionsLabel.Changed;
            }
            if (entry.RestartRequired)
            {
                labels |= OptionsLabel.Restart;
            }
            FeatureTags tags = entry.Tags;
            if ((tags & FeatureTags.AddsBuildings) != 0)
            {
                labels |= OptionsLabel.AddsBuildings | OptionsLabel.AddsContent;
            }
            if ((tags & FeatureTags.AddsContent) != 0)
            {
                labels |= OptionsLabel.AddsContent;
            }
            if ((tags & FeatureTags.ChangesBalance) != 0)
            {
                labels |= OptionsLabel.ChangesBalance;
            }
            if ((tags & FeatureTags.SavedWithColony) != 0)
            {
                labels |= OptionsLabel.SavedWithColony;
            }
            if (entry.Dlc != FeatureDlc.None)
            {
                labels |= OptionsLabel.Dlc;
            }
            return labels;
        }
    }
}
