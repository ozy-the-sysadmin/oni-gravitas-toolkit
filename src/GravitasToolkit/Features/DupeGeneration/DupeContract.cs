using System;
using System.Collections.Generic;

namespace GravitasToolkit.Features.DupeGeneration
{
    public sealed class DupeOutfitInfo
    {
        /// <summary>Template id written to overrideOutfitID; null = "no outfit".</summary>
        public readonly string Id;

        public readonly string Name;

        /// <summary>The outfit (none for the "no outfit" entry), for drawing its items.</summary>
        public readonly Option<ClothingOutfitTarget> Outfit;

        internal DupeOutfitInfo(string id, string name, Option<ClothingOutfitTarget> outfit)
        {
            Id = id;
            Name = name;
            Outfit = outfit;
        }
    }

    public sealed class DupeCarePackage
    {
        public readonly CarePackageInfo Info;
        public readonly string Name;

        /// <summary>The game's quantity line ("x 2000 kg", "x 4,000 kcal", "x 3").</summary>
        public readonly string Quantity;

        /// <summary>Food, Seeds, Critters, Eggs, Medicine, Equipment, Items, Boosters or Materials (the chooser's order).</summary>
        public readonly string Group;

        internal DupeCarePackage(CarePackageInfo info, string name, string quantity, string group)
        {
            Info = info;
            Name = name;
            Quantity = quantity;
            Group = group;
        }
    }

    /// <summary>The customiser's entry points. Main thread only; only Rename and ReplaceCarePackage change the game.</summary>
    public static class DupeCustomiser
    {
        /// <summary>The option allows editing this card (feature on; colony start, or the pod when set so).</summary>
        public static bool CanEdit(CharacterContainer card) => DupeGenerationFeature.EditingAllowed(card);

        /// <summary>A new session on the card's Duplicant, or null when editing is not allowed there.</summary>
        public static DupeSession Open(CharacterContainer card)
        {
            return CanEdit(card) ? DupeSession.ForCard(card) : null;
        }

        /// <summary>The card's Duplicant differs from its roll (outfit aside: the game's own cycler changes it).</summary>
        public static bool IsEdited(MinionStartingStats stats)
        {
            if (stats == null || !DupeGame.TryGetOrigin(stats, out DupeGame.Origin origin) || origin.Committed == null)
            {
                return false;
            }
            DupeState edited = origin.Committed.Clone();
            edited.Outfit = origin.Roll.Outfit;
            return !edited.SameAs(origin.Roll);
        }

        /// <summary>For the card's "n pts" chip: true when the player changed the points (budget and the rolled value out).</summary>
        public static bool PointsChanged(MinionStartingStats stats, out int budget, out int rolled)
        {
            budget = rolled = 0;
            if (stats == null || !DupeGame.TryGetOrigin(stats, out DupeGame.Origin origin) || origin.Committed == null)
            {
                return false;
            }
            budget = origin.Committed.Budget;
            rolled = origin.Committed.RolledBudget;
            return budget != rolled;
        }

        /// <summary>Renames the card's Duplicant (the click-to-rename name on the selection cards). Empty is refused.</summary>
        public static bool Rename(CharacterContainer card, string name) => DupeSession.RenameOnCard(card, name);

        /// <summary>The "choose care packages" option allows the chooser on this card.</summary>
        public static bool CanChooseCarePackage(CarePackageContainer card) => DupeGenerationFeature.CarePackagesAllowed(card);

        /// <summary>Every package the pod could offer right now (the game's eligibility), grouped and sorted for the chooser.</summary>
        public static List<DupeCarePackage> EligibleCarePackages() => DupeCarePackages.Eligible();

        /// <summary>Puts the package on the card (its selection is cleared when it was selected).</summary>
        public static bool ReplaceCarePackage(CarePackageContainer card, DupeCarePackage package)
        {
            return CanChooseCarePackage(card) && package != null && DupeCarePackages.Replace(card, package.Info);
        }

        /// <summary>The card's current package, to mark it in the chooser.</summary>
        public static CarePackageInfo CurrentCarePackage(CarePackageContainer card) => card != null ? card.info : null;
    }
}
