namespace GravitasToolkit.Core
{
    /// <summary>Every string the options screen shows (STRINGS.GRAVITASTOOLKIT.OPTIONS_SCREEN). Feature and option texts
    /// themselves come from the [Option] attributes in Options.cs and from <see cref="FeatureInfoAttribute"/>, through
    /// <see cref="Translations"/>.</summary>
    internal static class OptionsText
    {
        public static LocString WindowTitle = "Gravitas Toolkit options";

        public static LocString SearchPlaceholder = "Search features and settings (or just start typing)";
        public static LocString SearchTooltip = "Finds features by name, description, chip or the names of their settings, in every tab.";
        public static LocString AllOn = "Turn all on";
        public static LocString AllOnTooltip = "Turns on every feature listed below.";
        public static LocString AllOff = "Turn all off";
        public static LocString AllOffTooltip = "Turns off every feature listed below.";
        public static LocString Reset = "Reset to defaults";
        public static LocString ResetTooltip = "Puts every setting back to its default value. Nothing is saved until Apply.";
        public static LocString Apply = "Apply";
        public static LocString ApplyTooltip = "Saves the settings and applies them to the game.";
        public static LocString Cancel = "Cancel";
        public static LocString CancelTooltip = "Closes this window without saving.";

        public static LocString TabAll = "All features";
        public static LocString TabAllTooltip = "Every stable feature. Beta and alpha features have their own tabs.";
        /// <summary>Above the Beta and Alpha tabs.</summary>
        public static LocString StageHeading = "NOT YET STABLE";
        public static LocString TabBeta = "Beta";
        public static LocString TabBetaTooltip = "Features that work but may still change. They start off.";
        public static LocString TabAlpha = "Alpha";
        public static LocString TabAlphaTooltip = "Experimental features: expect bugs and big changes. They start off.";
        /// <summary>The tab's count cell: {0} features on, {1} features in the tab.</summary>
        public static LocString TabCountFormat = "{0}/{1}";
        /// <summary>Tab tooltip after the full name, for category tabs.</summary>
        public static LocString TabCountTooltip = "The count is features on / features in the tab.";

        public static LocString CategoryDuplicants = "Duplicants";
        public static LocString CategoryBuildings = "Buildings";
        public static LocString CategoryReworks = "Building reworks";
        public static LocString CategoryAutomation = "Automation";
        public static LocString CategoryRooms = "Rooms";
        public static LocString CategoryRobots = "Robots";
        public static LocString CategoryStorage = "Storage & supply";
        public static LocString CategoryInformation = "Information & overlays";
        public static LocString CategoryInterface = "Interface & controls";
        public static LocString CategoryWorldGeneration = "World generation";
        public static LocString CategorySandbox = "Sandbox";
        public static LocString CategoryOther = "Other";

        public static string CategoryName(FeatureCategory category)
        {
            switch (category)
            {
                case FeatureCategory.Duplicants: return CategoryDuplicants;
                case FeatureCategory.Buildings: return CategoryBuildings;
                case FeatureCategory.Reworks: return CategoryReworks;
                case FeatureCategory.Automation: return CategoryAutomation;
                case FeatureCategory.Rooms: return CategoryRooms;
                case FeatureCategory.Robots: return CategoryRobots;
                case FeatureCategory.Storage: return CategoryStorage;
                case FeatureCategory.Information: return CategoryInformation;
                case FeatureCategory.Interface: return CategoryInterface;
                case FeatureCategory.WorldGeneration: return CategoryWorldGeneration;
                case FeatureCategory.Sandbox: return CategorySandbox;
                default: return CategoryOther;
            }
        }

        /// <summary>{0} the search text, {1} number of features found.</summary>
        public static LocString HeadingSearch = "Search results for \"{0}\": {1} features, from every tab";
        public static LocString EmptySearch = "No feature or setting matches the search.";

        public static LocString ShowOn = "On";
        public static LocString ShowOnTooltip = "Features that are on.";
        public static LocString ShowOff = "Off";
        public static LocString ShowOffTooltip = "Features that are off.";
        public static LocString Filter = "Filter";
        public static LocString FilterTooltip = "Show only the features with the labels you pick.";
        /// <summary>A filter button's label: {0} the name, {1} how many features carry it.</summary>
        public static LocString FilterCountFormat = "{0}  <size=12><color=#C9CAD3>{1}</color></size>";
        /// <summary>A label in use, shown beside the Filter button; clicking it removes it.</summary>
        public static LocString FilterInUseFormat = "{0}  ×";
        public static LocString FilterInUseTooltip = "Stop filtering by this label.";
        public static LocString FilterClear = "Clear";
        public static LocString FilterClearTooltip = "Show every feature again.";
        public static LocString FilterDlc = "DLC";
        public static LocString GroupState = "STATE";
        public static LocString GroupYours = "CHANGED BY YOU";
        public static LocString GroupLabels = "LABELS";
        /// <summary>{0} features shown, {1} features in the tab or the search.</summary>
        public static LocString ShownFormat = "{0} of {1} features";
        /// <summary>{0} the search text, {1} features shown, {2} features found.</summary>
        public static LocString HeadingSearchFiltered = "Search results for \"{0}\": {1} of {2} features, from every tab";
        public static LocString EmptyFiltered = "No feature here has every label picked.";

        public static LocString ChipRestart = "Restart needed";
        public static LocString ChipRestartTooltip = "Some changes to this feature take effect only after the game is restarted.";
        public static LocString ChipAddsBuildings = "Adds buildings";
        public static LocString ChipAddsBuildingsTooltip = "Adds a building to the build menu.";
        public static LocString ChipBalance = "Changes balance";
        public static LocString ChipBalanceTooltip = "Makes the game easier or harder than the base game, not only more convenient.";
        public static LocString ChipColony = "Saved with colony";
        public static LocString ChipColonyTooltip = "Keeps some of its data in the colony's save file.";
        public static LocString ChipContent = "Adds content";
        public static LocString ChipContentTooltip = "Adds something new to the game rather than fixing or explaining it.";
        /// <summary>{0} DLC names joined with " + ".</summary>
        public static LocString ChipDlcFormat = "{0} only";
        public static LocString ChipDlcTooltip = "Does nothing in a colony without this content.";
        public static LocString ChipBeta = "Beta";
        public static LocString ChipBetaTooltip = "Works and was tested, but may still change in balance, looks or behaviour.";
        public static LocString ChipAlpha = "Alpha";
        public static LocString ChipAlphaTooltip = "Experimental: may have bugs and change a lot.";
        public static LocString DlcNotEnabled = "This content is not installed or is turned off.";
        public static LocString DlcNotInColony = "This colony does not use this content.";
        /// <summary>The DLC chip's tooltip where the content is missing: {0} = its usual tooltip, {1} = why.</summary>
        public static LocString ChipDlcMissingFormat = "{0} {1}";
        /// <summary>In the help pane: {0} = the DLC chip text, {1} = why it cannot be used here.</summary>
        public static LocString DlcNoteFormat = "{0}. {1}";
        /// <summary>After an option's default in its row: {0} = the DLC chip text.</summary>
        public static LocString RowDlcFormat = "  -  {0}";
        public static LocString ChipChanged = "Settings changed";
        public static LocString ChipChangedTooltip = "A setting of this feature differs from its default value.";
        public static LocString ChipSwitchedOn = "Turned on by you";
        public static LocString ChipSwitchedOnTooltip = "Off by default; you turned it on.";
        public static LocString ChipSwitchedOff = "Turned off by you";
        public static LocString ChipSwitchedOffTooltip = "On by default; you turned it off.";
        public static LocString ResetSettings = "Reset to defaults";
        public static LocString ResetSettingsTooltip = "Puts everything on this card back to its default: the switch and every setting. Nothing is saved until Apply.";
        public static LocString DlcJoin = " + ";
        public static LocString DlcSpacedOut = "Spaced Out";
        public static LocString DlcFrostyPlanet = "Frosty Planet Pack";
        public static LocString DlcBionicBooster = "Bionic Booster Pack";
        public static LocString DlcPrehistoricPlanet = "Prehistoric Planet Pack";
        public static LocString DlcAquaticPlanet = "Aquatic Planet Pack";

        public static LocString NoMasterTooltip = "Turned on and off by its settings: click the card to see them.";
        /// <summary>Summary of a building's card holding several changes: how many, how many are on.</summary>
        public static LocString ChangesFormat = "{0} changes, {1} on.";
        public static LocString ChangesTooltip = "Turns every change below on or off.";
        public static LocString NoSettings = "No further settings.";
        public static LocString NeedsRestartMark = "  <color=#FFEE6E>(restart)</color>";
        public static LocString UnsupportedValue = "Edit this one in the config file.";

        /// <summary>{0} formatted default value with its unit.</summary>
        public static LocString DefaultFormat = "Default: {0}";
        /// <summary>After the name of a setting that was changed.</summary>
        public static LocString ChangedDefaultFormat = "default {0}";
        public static LocString UndoTooltip = "Back to the default";
        /// <summary>{0} minimum, {1} maximum, both formatted.</summary>
        public static LocString RangeFormat = "Range {0} to {1}.";
        public static LocString LogScaleNote = " The slider is logarithmic; type an exact value in the box.";
        public static LocString ValueOn = "On";
        public static LocString ValueOff = "Off";
        public static LocString ValueEmpty = "empty";

        public static LocString HelpIdleTitle = "Gravitas Toolkit";
        public static LocString HelpIdleText = "Point at a feature or a setting to read about it here. Click a feature to show its settings.\n\n"
            + "<b>Restart needed</b>: some changes apply after the game restarts.\n"
            + "<b>Saved with colony</b>: it keeps data in your save.\n"
            + "<b>Changes balance</b>: it makes the game easier or harder than the base game.\n"
            + "<b>Adds content</b>: it adds something new to the game.\n"
            + "Greyed: it needs content this game or colony does not have.\n\nClick a label to list the features that carry it.";
        /// <summary>The help pane while the Beta or Alpha tab is open and nothing is pointed at.</summary>
        public static LocString HelpBetaText = "These features work and were tested in game, but may still change in balance, looks or behaviour.\n\n"
            + "They start off for new players. What you set stays as you set it when they become stable.";
        public static LocString HelpAlphaText = "These features are new or experimental: expect bugs, and changes that may reach the colonies using them.\n\n"
            + "They start off for new players. What you set stays as you set it when they become stable.";
        /// <summary>First line of the note under a beta or alpha feature's help.</summary>
        public static LocString HelpBetaNote = "<b>Beta</b>: it may still change in balance, looks or behaviour.";
        public static LocString HelpAlphaNote = "<b>Alpha</b>: experimental, it may have bugs and change a lot.";
        public static LocString HelpNeedsRestart = "Changing it needs a restart.";
        /// <summary>Heading of the base-game note behind a card's "i" button.</summary>
        public static LocString BaseGameHeading = "In the base game";
        /// <summary>A setting's line in the base-game note: {0} its label, {1} the base game's value.</summary>
        public static LocString BaseGameValueFormat = "{0}: {1}";
        /// <summary>After a setting's default in its help: {0} the base game's value.</summary>
        public static LocString BaseGameFormat = "Base game: {0}.";
        /// <summary>{0} = a Workshop author, {1} = their mod's title.</summary>
        public static LocString HelpIdeaFrom = "From an idea by {0} ({1}).";

        public static LocString TabNews = "What's new";
        public static LocString TabNewsTooltip = "What updates added, changed, fixed and removed.";
        public static LocString NewsSince = "Since your last visit";
        public static LocString NewsSinceTooltip = "What changed since you last closed this window with this tab read.";
        public static LocString NewsAll = "All versions";
        public static LocString NewsAllTooltip = "Every release, newest first.";
        public static LocString NewsBack = "‹ Back";
        public static LocString NewsBackTooltip = "Back to every feature.";
        /// <summary>{0} the version last seen, {1} the version now.</summary>
        public static LocString NewsRangeFormat = "v{0} → v{1}";
        public static LocString NewsVersionFormat = "You have v{0}";
        /// <summary>{0} a feature.</summary>
        public static LocString NewsOnlyFormat = "{0}, every version";
        public static LocString NewsNewFeatures = "New features";
        public static LocString NewsRemoved = "Removed";
        public static LocString NewsUsed = "What you use";
        public static LocString NewsMod = "The mod itself";
        public static LocString NewsOff = "What you have off";
        public static LocString NewsKindNew = "New";
        public static LocString NewsKindChanged = "Changed";
        public static LocString NewsKindFixed = "Fixed";
        public static LocString NewsKindRemoved = "Removed";
        /// <summary>After a changed default the player does not follow: {0} their own value.</summary>
        public static LocString NewsYoursFormat = "Yours: {0}.";
        public static LocString NewsRemovedTitle = "Removed option";
        public static LocString NewsHadOn = "You had it on.";
        public static LocString NewsMoreFormat = "Show {0} more";
        public static LocString NewsEarlier = "Earlier versions";
        public static LocString NewsSettings = "Settings";
        public static LocString NewsSettingsTooltip = "Goes to this feature's settings.";
        public static LocString NewsMarkNewTooltip = "New since your last visit.";
        public static LocString NewsMarkChangedTooltip = "Something new or changed since your last visit: see What's new.";
        /// <summary>On a folded card: {0} how many.</summary>
        public static LocString NewsCountNew = "{0} new";
        public static LocString NewsCountChanged = "{0} changed";
        public static LocString NewsCountFixed = "{0} fixed";
        public static LocString NewsCountRemoved = "{0} removed";
        /// <summary>Above a feature's last notes in its help.</summary>
        public static LocString NewsHistory = "HISTORY";
        /// <summary>{0} a version, {1} the kind of the change.</summary>
        public static LocString NewsHistoryFormat = "v{0} · {1}";
        /// <summary>Opens a feature's whole history: {0} how many notes.</summary>
        public static LocString NewsHistoryAllFormat = "All {0}";
        public static LocString HelpNewsText = "Click a line to go to its option.\n\nThe marks go when you close this window.";
        public static LocString HelpNewsIdleText = "After an update, what changed is listed here.\n\nClick a line to go to its option.";
        /// <summary>On the Options button of the Mods screen: {0} features with news, {1} the version last seen.</summary>
        public static LocString ModsButtonFormat = "{0} new since v{1}";

        public static LocString StatusNone = "No unsaved changes.";
        /// <summary>{0} number of changed settings.</summary>
        public static LocString StatusChangesFormat = "{0} unsaved changes.";
        public static LocString StatusOneChange = "1 unsaved change.";
        public static LocString StatusNoRestart = " They apply at once.";
        /// <summary>{0} feature names.</summary>
        public static LocString StatusRestartFormat = " <color=#FFEE6E>Restart needed for: {0}.</color>";
        public static LocString NameJoin = ", ";

        public static LocString RestartInGameWarning = "\n\nRestarting now leaves this colony without saving it. Choose the second button, save the colony, then restart the game.";
    }
}
