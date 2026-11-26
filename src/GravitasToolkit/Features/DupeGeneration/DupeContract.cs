using System;
using System.Collections.Generic;

namespace GravitasToolkit.Features.Dupes
{
    // Contract between the Duplicant customiser's UI (stage B) and its model (stage A). Extend additively.
    //
    // How the UI gets in:
    //   - It registers once (any time after mod load): DupeCustomiser.Ui = new MyUi();
    //   - The feature then calls Ui.OnCharacterCard after every redraw of a Duplicant card (CharacterContainer.SetInfoText,
    //     OnCmpEnable) and Ui.OnCarePackageCard after every redraw of a care-package card, on the colony-start screen and
    //     the Printing Pod. There the UI adds or updates its controls: the gear in the card's name bar
    //     (card.characterNameTitle's parent, left of the game's pencil), the click-to-rename name, the "n pts" chip when
    //     DupeCustomiser.PointsChanged, and the ▾ care-package chooser. `editable` / `choosable` false = hide them.
    //   - Without a registered UI nothing is added: the cards are the game's.
    //
    // Typical editor flow:
    //   var s = DupeCustomiser.Open(card);            // null when editing is not allowed on this screen
    //   s.Changed += Redraw;                           // fires after every action, undo/redo, chooser revert
    //   tile pills: s.PreviewAddTrait(t).LeftChange (negative = takes), .Reason.ToString() when !Allowed
    //   chooser:   s.BeginChooser(); ...actions...; s.EndChooser(keep: true|false)   (Back reverts everything since Begin)
    //   OK: s.Commit(); Cancel / Esc: just drop the session (nothing reaches the card before Commit).
    // Every call is main-thread only. Nothing here changes game state except Commit, DupeCustomiser.Rename and
    // DupeCustomiser.ReplaceCarePackage.

    /// <summary>Implemented by the UI (stage B).</summary>
    public interface IDupeCustomiserUi
    {
        /// <summary>A Duplicant card was (re)drawn. <paramref name="editable"/>: the option allows editing on this screen (gear and rename shown).</summary>
        void OnCharacterCard(CharacterContainer card, bool editable);

        /// <summary>A care-package card was (re)drawn. <paramref name="choosable"/>: the "choose care packages" option is on.</summary>
        void OnCarePackageCard(CarePackageContainer card, bool choosable);
    }

    /// <summary>One editor session on one card. Edits stay in the session until <see cref="Commit"/>.</summary>
    public interface IDupeSession
    {
        // ---- identity and screen rules ----

        CharacterContainer Card { get; }
        DupeCatalog Catalog { get; }

        /// <summary>The state being edited (read-only for the UI: change it only through the actions below).</summary>
        DupeState State { get; }

        Personality Personality { get; }
        string Name { get; }
        bool Bionic { get; }

        /// <summary>Colony-start card (traits valid at start only; 1 positive + 1 negative rolls).</summary>
        bool Starter { get; }

        /// <summary>Section and whole rerolls exist exactly where the card's own Reroll does (colony start; pod with the pod-reroll option).</summary>
        bool CanReroll { get; }

        /// <summary>The "change points" option: the budget − / + and typing exist.</summary>
        bool PointsAdjustable { get; }

        // ---- points ----

        int Budget { get; }
        int RolledBudget { get; }
        int Left { get; }
        int Cap { get; }

        /// <summary>The Traits header chip: points charged for traits past the game's 4.</summary>
        int TraitSurcharge { get; }

        DupeBreakdown Breakdown { get; }

        // ---- attributes (index into Catalog.Attributes) ----

        /// <summary>The starting level the card shows (base + points above it).</summary>
        int Level(int attribute);

        int BaseLevel(int attribute);

        /// <summary>The traits' own effect on the attribute ("Excavation 4 +3": 4 = Level, +3 = TraitBonus).</summary>
        int TraitBonus(int attribute);

        // ---- choosers ----

        IReadOnlyList<DupeInterestInfo> InterestChoices();

        /// <summary>Positive or negative traits offered here and not yet chosen; group them by DupeTraitInfo.Group / SkillTier.</summary>
        IReadOnlyList<DupeTraitInfo> TraitChoices(bool positive);

        IReadOnlyList<DupeTraitInfo> StressChoices();
        IReadOnlyList<DupeTraitInfo> JoyChoices();

        /// <summary>Whole outfits the account owns (the card's cycler list), "no outfit" first.</summary>
        IReadOnlyList<DupeOutfitInfo> OutfitChoices();

        IReadOnlyList<DupeTraitInfo> BoosterChoices();
        IReadOnlyList<DupeTraitInfo> BugChoices();

        bool IsLocked(DupeTraitInfo trait);
        DupeTraitInfo Booster { get; }
        DupeTraitInfo Bug { get; }

        // ---- previews: the true change of every action, cheap enough for every tile ----

        DupePreview PreviewAddTrait(DupeTraitInfo trait);

        /// <summary>The chosen row's pill and ✕: what removing gives back now.</summary>
        DupePreview PreviewRemoveTrait(DupeTraitInfo trait);

        DupePreview PreviewAddInterest(DupeInterestInfo interest);
        DupePreview PreviewRemoveInterest(DupeInterestInfo interest);

        /// <summary>The level an attribute would have after adding <paramref name="interest"/> ("Ranching · Husbandry +1").</summary>
        int LevelAfterAdding(DupeInterestInfo interest, int attribute);

        /// <summary>The level an attribute would have after removing <paramref name="interest"/> (the ✕ hover names those that rise).</summary>
        int LevelAfterRemoving(DupeInterestInfo interest, int attribute);

        /// <summary>"+ Add trait": refused only at 8 traits.</summary>
        DupeReason AddTraitReason { get; }

        /// <summary>"+ Add interest": refused at 6, or when not even the cheapest option is affordable.</summary>
        DupeReason AddInterestReason { get; }

        /// <summary>The "+ Add interest" pill when every option costs the same (LeftChange), else false.</summary>
        bool CommonInterestChange(out int leftChange);

        DupePreview PreviewStep(int attribute, int delta);
        DupeReason PreviewBudgetStep(int delta);

        // ---- actions: each is one undo step; false = refused or nothing changed ----

        bool AddTrait(DupeTraitInfo trait);
        bool RemoveTrait(DupeTraitInfo trait);
        bool AddInterest(DupeInterestInfo interest);
        bool RemoveInterest(DupeInterestInfo interest);
        bool Step(int attribute, int delta);

        /// <summary>Typing a level: clamped to base … what the cap and points left allow.</summary>
        bool SetLevel(int attribute, int value);

        bool StepBudget(int delta);

        /// <summary>Typing the budget: clamped to what is spent … 40.</summary>
        bool SetBudget(int value);

        bool SetStress(DupeTraitInfo reaction);
        bool SetJoy(DupeTraitInfo response);
        bool SetOutfit(string outfitId);
        bool SetBooster(DupeTraitInfo booster);
        bool SetBug(DupeTraitInfo bug);

        /// <summary>Empty (after trimming) is refused.</summary>
        bool Rename(string name);

        /// <summary>Back to the roll of the current Duplicant (one undo step). <see cref="IsRolled"/> = nothing to reset.</summary>
        bool Reset();

        bool IsRolled { get; }

        bool RerollDuplicant();
        bool RerollInterests();
        bool RerollTraits();
        bool RerollStress();
        bool RerollJoy();
        bool RerollOutfit();
        bool RerollBooster();
        bool RerollBug();

        // ---- history ----

        bool CanUndo { get; }
        bool CanRedo { get; }

        /// <summary>Short label of the step Undo / Redo would revert ("add Mole Hands"), or null.</summary>
        string UndoLabel { get; }

        string RedoLabel { get; }

        bool Undo();
        bool Redo();

        // ---- chooser visit (traits / interests): OK keeps, Back reverts everything since Begin ----

        bool InChooser { get; }
        void BeginChooser();
        void EndChooser(bool keep);

        // ---- the window ----

        /// <summary>OK: writes the Duplicant to the card (and the card's stats), redraws it.</summary>
        void Commit();

        /// <summary>After any change of State.</summary>
        event System.Action Changed;
    }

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

    /// <summary>The customiser's entry points.</summary>
    public static class DupeCustomiser
    {
        /// <summary>The registered UI, or null: then no control is added to the cards. Defaults to the built-in interface (Ui\DupeCardUi).</summary>
        public static IDupeCustomiserUi Ui { get; set; } = new Ui.DupeCardUi();

        /// <summary>The option allows editing this card (feature on; colony start, or the pod when set so).</summary>
        public static bool CanEdit(CharacterContainer card) => DupeGeneration.EditingAllowed(card);

        /// <summary>A new session on the card's Duplicant, or null when editing is not allowed there.</summary>
        public static IDupeSession Open(CharacterContainer card)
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
        public static bool CanChooseCarePackage(CarePackageContainer card) => DupeGeneration.CarePackagesAllowed(card);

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
