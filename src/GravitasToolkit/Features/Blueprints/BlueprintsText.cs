namespace GravitasToolkit.Features.Blueprints
{
    /// <summary>
    /// Player-facing text of the Blueprints feature (STRINGS.GRAVITASTOOLKIT.BLUEPRINTS.DATA).
    /// Plain wording; the game's own strings are used where they exist
    /// (layer names: STRINGS.UI.TOOLS.FILTERLAYERS).
    /// </summary>
    internal static class BlueprintsText
    {
        // ---- Parts and materials ----
        public static LocString UnknownMaterial = "Unknown material";
        public static LocString UnavailableBuilding = "Unavailable building";
        public static LocString UnknownBuilding = "Unknown building";
        public static LocString NewBlueprint = "New blueprint";
        public static LocString SuggestedNameFormat = "{0} setup";
        public static LocString EditRoomName = "Blueprint edit room";
        public static LocString AndMore = " and {0} more";

        // ---- Availability ("Can't build here yet") ----
        public static LocString NeedsResearchFormat = "Needs research: {0}";
        public static LocString NeedsDlcFormat = "Needs {0}";
        public static LocString DlcNotActive = "Content not active in this colony";
        public static LocString NeedsModFormat = "From a mod that is not installed: {0}";
        public static LocString NotBuildable = "No longer buildable in this version";
        /// <summary>{0}: the building's name.</summary>
        public static LocString NotBuildableFormat = "No longer buildable in this version: {0}";

        // ---- Library refusals (LibraryError) ----
        public static LocString ErrorEmptyName = "Enter a name.";
        public static LocString ErrorTooLong = "That name is too long (64 characters at most).";
        public static LocString ErrorIllegalCharacter = "A name cannot contain \\ / : * ? \" < > | or control characters.";
        public static LocString ErrorEndsWithDotOrSpace = "A name cannot end with a dot or a space.";
        public static LocString ErrorReservedName = "That name is reserved by the system. Choose another.";
        public static LocString ErrorNameClash = "Something with that name is already here.";
        public static LocString ErrorNotFound = "It is no longer there. The list was refreshed.";
        public static LocString ErrorIntoItself = "A folder cannot be moved into itself.";
        public static LocString ErrorTooDeep = "Folders can be nested 8 deep at most.";
        public static LocString ErrorPathTooLong = "The full path would be too long for the system.";
        public static LocString ErrorIo = "The file could not be written or read. See the game log.";
        public static LocString ErrorInvalidFile = "This is not a blueprint file, or it is damaged.";
        public static LocString ErrorTooLarge = "This blueprint is too large.";
        public static LocString ErrorNewerVersion = "Made with a newer version of Blueprints.";
        public static LocString ErrorNotText = "This is not blueprint text. Blueprint text starts with ONIBP1:";
        public static LocString ErrorTextDamaged = "Part of the text is missing or damaged. Copy all of it again.";
        public static LocString ErrorUndoExpired = "This can no longer be undone.";
        public static LocString ErrorNotInLibrary = "Only places inside the blueprint library can be used.";

        // ---- Settings lines (part card) ----
        public static LocString SettingFilter = "Filter: {0}";
        public static LocString SettingAccepts = "Accepts: {0}";
        public static LocString SettingAcceptsNothing = "Accepts nothing";
        public static LocString SettingAbove = "Activates above {0}";
        public static LocString SettingBelow = "Activates below {0}";
        public static LocString SettingRange = "Activate at {0}, deactivate at {1}";
        public static LocString SettingCapacity = "Capacity limit: {0}";
        public static LocString SettingTimer = "Green {0} s, red {1} s";
        public static LocString SettingCycle = "Starts at {0}% of the cycle, lasts {1}%";
        public static LocString SettingCounter = "Counts to {0}";
        public static LocString SettingDelay = "Delay: {0} s";
        public static LocString SettingSwitchOn = "Switched on";
        public static LocString SettingSwitchOff = "Switched off";
        public static LocString SettingDoorAuto = "Door: automatic";
        public static LocString SettingDoorOpen = "Door: open";
        public static LocString SettingDoorLocked = "Door: locked";
        public static LocString SettingSweepOnly = "Sweep only";
        public static LocString SettingFlow = "Flow: {0} g/s";
        public static LocString SettingLimit = "Limit: {0}";
        public static LocString SettingCountsBoth = "Counts critters and eggs";
        public static LocString SettingCountsEggs = "Counts eggs";
        public static LocString SettingCountsCritters = "Counts critters";
        public static LocString SettingAutomationOnly = "Automation only";
        public static LocString SettingName = "Named \"{0}\"";
        public static LocString SettingRecipes = "{0} queued recipes";
        public static LocString SettingContinuous = "Continuous";
        public static LocString SettingDirectionLeft = "Passage: left only";
        public static LocString SettingDirectionRight = "Passage: right only";
        public static LocString SettingBit = "Bit {0}";
    }
}
