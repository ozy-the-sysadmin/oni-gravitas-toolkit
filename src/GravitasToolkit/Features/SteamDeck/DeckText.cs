namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>Player-facing texts of the Steam Deck controls (STRINGS.GRAVITASTOOLKIT.STEAM_DECK).</summary>
    internal static class DeckText
    {
        public static LocString HOLD_BUILD = "Build";
        public static LocString HOLD_TOOLS = "Tools";
        public static LocString HOLD_OVERLAYS = "Overlays";

        /// <summary>The word the game's overlay names end with ("Power Overlay"), dropped on the Overlays button.</summary>
        public static LocString OVERLAY_WORD = "Overlay";
        /// <summary>The Overlays button when the tool in hand brought an overlay of the same name ({0}, e.g. Harvest).</summary>
        public static LocString OVERLAY_OF = "{0} overlay";

        /// <summary>The column's last row: {0} more pinned resources than it shows.</summary>
        public static LocString PINS_MORE = "+{0} more ›";
        public static LocString BATTERY_LEVEL = "Battery {0}";
        public static LocString BATTERY_CHARGING = "Charging";
        public static LocString BATTERY_PLUGGED = "Plugged in, not charging";
        public static LocString BATTERY_FULL = "Full, plugged in";
        public static LocString BATTERY_ON_BATTERY = "On battery";
        public static LocString BATTERY_DRAW = "{0} W";
        public static LocString BATTERY_LEFT = "About {0} left";
        public static LocString BATTERY_TO_FULL = "Full in about {0}";
        public static LocString HOURS_MINUTES = "{0} h {1:00} min";
        public static LocString MINUTES = "{0} min";
        public static LocString SHOW_LESS = "Show less";
        public static LocString SEE_ALL = "See all ›";
        /// <summary>The word over the cycle number beside the top bar's clock.</summary>
        public static LocString CYCLE = "Cycle";
        /// <summary>Short units after a number: cycles left, counted items, tonnes, kilograms, pounds.</summary>
        public static LocString CYCLES_SHORT = "c";
        public static LocString UNITS_SHORT = "u";
        public static LocString TONNES_SHORT = "t";
        public static LocString KG_SHORT = "kg";
        public static LocString POUNDS_SHORT = "lb";

        /// <summary>The column's first alert row while Red Alert is on for the asteroid in view, the Screens wheel's Red Alert slot.</summary>
        public static LocString RED_ALERT = "Red Alert";
        public static LocString ON = "On";
        public static LocString OFF = "Off";

        /// <summary>Colony panel: the header's second line ({0} Duplicants on the asteroid), its warning, the preview pill.</summary>
        public static LocString DUPLICANTS = "{0} Duplicants";
        public static LocString ONE_DUPLICANT = "1 Duplicant";
        public static LocString CAMERA_ON = "camera on {0}";
        public static LocString PREVIEW = "PREVIEW";
        public static LocString GO = "GO";
        /// <summary>Colony panel sections, "See all" rows ({0}, how many) and sub-page titles.</summary>
        public static LocString DIAGNOSTICS = "Diagnostics";
        public static LocString PINNED = "Pinned";
        public static LocString SEE_ALL_COUNT = "See all ({0}) ›";
        public static LocString ALL_RESOURCES = "All resources";
        /// <summary>A pin held on one other asteroid only ({0}); a pin's lines beyond four ({0} more asteroids).</summary>
        public static LocString ONLY_ON = "only on {0}";
        public static LocString MORE_WORLDS = "{0} more";
        /// <summary>A diagnostic's display setting, as the game's diagnostics screen names it.</summary>
        public static LocString ALWAYS_VISIBLE = "Always Visible";
        public static LocString ALERT_ONLY = "Visible On Alert Only";
        public static LocString NEVER_VISIBLE = "Never Visible";
        /// <summary>The Diagnostics page: its sections, the muted ones' row ({0}, how many), the header's count ({0}).</summary>
        public static LocString NEEDS_ATTENTION = "Needs attention";
        public static LocString FINE = "Fine";
        public static LocString HIDDEN_COUNT = "Never visible ({0})";
        public static LocString ATTENTION_COUNT = "{0} need attention";
        public static LocString ATTENTION_ONE = "1 needs attention";
        public static LocString ALL_FINE = "All fine";
        /// <summary>The header's line after Y changed a display setting: {0} the diagnostic, {1} its new setting.</summary>
        public static LocString SETTING_CHANGED = "{0}: {1}";
        /// <summary>The places row when all ten camera bookmarks are used.</summary>
        public static LocString PLACES = "Places";
        public static LocString PLACES_GO = "Go";
        public static LocString PLACES_STORE = "Store this view";
        public static LocString PLACES_REMOVE = "Remove";
        public static LocString PLACES_NO_PICTURE = "Y here takes its picture";

        public static LocString OPEN = "Open";
        public static LocString BUILD = "Build";
        public static LocString CLOSE = "Close";
        public static LocString BACK = "Back";
        public static LocString RECENT = "Recent";

        public static LocString NEEDS_RESEARCH = "Research needed";
        public static LocString NO_MATERIALS = "Not enough materials";

        public static LocString PRIORITY = "Priority {0}";

        /// <summary>Main menu: under New Game when there is no colony to resume.</summary>
        public static LocString MENU_NEW_COLONY = "Start a new colony";
        /// <summary>Main menu: the game's resume line ({0}, colony and cycle) and the colony's Duplicants.</summary>
        public static LocString MENU_DUPLICANTS = "{0}, {1} Duplicants";
        public static LocString MENU_ONE_DUPLICANT = "{0}, 1 Duplicant";
        /// <summary>Main menu tiles: short names of the game's Colony Summaries, Supply Closet and Translations.</summary>
        public static LocString MENU_SUMMARIES = "SUMMARIES";
        public static LocString MENU_CLOSET = "CLOSET";
        public static LocString MENU_LANGUAGE = "LANGUAGE";
        /// <summary>Main menu: the Language tile's icon (the game has none for languages).</summary>
        public static LocString MENU_LANGUAGE_ICON = "A文";

        /// <summary>The pause menu's row opening the controls page, the page's title and its heading.</summary>
        public static LocString CONTROLS_ROW = "Deck controls";
        public static LocString CONTROLS_TITLE = "DECK CONTROLS";
        public static LocString CONTROLS_HEADING = "Steam Deck";
        public static LocString CONTROLS_DONE = "Done";
        /// <summary>The controls page's tabs, one per situation.</summary>
        public static LocString TAB_WORLD = "In the world";
        public static LocString TAB_PLACING = "Placing";
        public static LocString TAB_AREA = "Area tool";
        public static LocString TAB_SELECTED = "Something selected";
        public static LocString TAB_FOCUS = "Settings focus";
        public static LocString TAB_COPY = "Copy Settings";
        public static LocString TAB_WHEEL = "Wheel open";
        public static LocString TAB_PANELS = "Panels and lists";
        public static LocString TAB_SCREEN = "Screen open";
        /// <summary>The back buttons' inset under the drawing of the Deck.</summary>
        public static LocString CONTROLS_BACK = "BACK";
        public static LocString CONTROLS_BACK_CAPTION = "the back buttons, seen through the Deck";
        /// <summary>The page's footnote: {0} is CONTROLS_CHANGES, drawn pink.</summary>
        public static LocString CONTROLS_NOTE = "Pink: {0}. Grey: Steam's own.";
        public static LocString CONTROLS_CHANGES = "changes here";
        public static LocString CONTROLS_NOTE_WORLD = "Hold B: back to the world, overlay kept · Haptics (option): a tick per slot, double pulse on an invalid spot, firm pulse at an end.";
        public static LocString CONTROLS_NOTE_SELECTED = "Rename (in More, or a tap on the title's name): keyboard Enter keeps · closing the keyboard cancels.";
        public static LocString CONTROLS_NOTE_WHEEL = "Rings name their slots · centre: what the hub names · trackpad click = A, the slot aimed at · touch outside the rim: close";
        /// <summary>The sub-blocks drawn in the Deck's screen on the Placing and Panels tabs, and their rows.</summary>
        public static LocString BLOCK_TABLE = "TABLE OPEN";
        public static LocString BLOCK_TABLE_CLOSE = "Close the table, the line stays";
        public static LocString BLOCK_TABLE_ROW = "Row: the ghost takes it";
        public static LocString BLOCK_TABLE_INGREDIENT = "Ingredient (two materials)";
        public static LocString BLOCK_TABLE_PLACE = "Place, the table stays";
        public static LocString BLOCK_TABLE_MOVE = "Move the ghost";
        public static LocString BLOCK_JUMP = "ALERT JUMP";
        public static LocString BLOCK_JUMP_NEXT = "Next, previous place";
        public static LocString BLOCK_JUMP_SETTINGS = "The cause's settings (as Settings focus), B back";
        public static LocString BLOCK_JUMP_ACTIONS = "The cause's Actions";
        public static LocString BLOCK_JUMP_ENDS = "Ends it, cursor on the cause";
        public static LocString BLOCK_JUMP_BACK = "Back to the list";
        public static LocString BLOCK_JUMP_ZOOM = "Zoom, the jump stays";
        public static LocString BLOCK_JUMP_OVERLAYS = "Overlays, camera: the jump stays";
        public static LocString BLOCK_JUMP_END_FIRST = "end it first";

        /// <summary>One-time tips, shown at the cursor the first time the long way is taken.</summary>
        public static LocString NUDGE_HOLD_B = "Hold B: back to the world";
        public static LocString NUDGE_TAP_R4 = "Tap R4 to swap back";

        /// <summary>Hold X, steered to the tool the centre already gives ({0}, the tool's name).</summary>
        public static LocString NUDGE_X_CENTRE = "Hold X, A in the centre: {0}";

        /// <summary>Wheels: the All slot, the All rings' crumbs ({0} › {1}), the hub's centre lines.</summary>
        public static LocString ALL = "All";
        public static LocString ALL_OVERLAYS = "All overlays";
        public static LocString ALL_TOOLS = "All tools";
        public static LocString SANDBOX_MODE = "Sandbox mode";
        public static LocString DEBUG_MODE = "Debug mode";
        public static LocString SWITCH_ON = "On";
        public static LocString SWITCH_OFF = "Off";
        public static LocString CRUMB = "{0} › {1}";
        /// <summary>The overlays wheel's centre when {0} is on (it turns it off), and an aimed overlay that is on.</summary>
        public static LocString OVERLAY_OFF = "{0} off";
        public static LocString OVERLAY_IS_ON = "On: pick to turn off";
        public static LocString TOP_PRIORITY = "Top Priority";
        /// <summary>Favourites used of the most ({0} of {1}), with a star when the aimed slot is one.</summary>
        public static LocString FAVOURITES_COUNT = "{0} favourites";
        public static LocString FAVOURITE_COUNT = "★ {0} favourites";
        /// <summary>The screens wheel's hub, its slot for the pause menu.</summary>
        public static LocString SCREENS = "Screens";
        public static LocString SCREEN_OPTIONS = "Options";
        /// <summary>The Build wheel: its first ring's centre, a category's last slot ({0} more buildings), Search's lines.</summary>
        public static LocString PICK_CATEGORY = "Pick a category";
        public static LocString MORE = "More";
        public static LocString MORE_COUNT = "{0} more";
        public static LocString LAST_EIGHT = "Last 8";
        public static LocString NO_MATCH = "No match";
        public static LocString RESULT_OF = "{0} of {1}";
        /// <summary>A building's state ({0}: not enough materials...) then the Y glyph and Search.</summary>

        /// <summary>Placing: an area tool's box ({0} wide by {1} high) and the temperatures under a ghost ({0} to {1}).</summary>
        public static LocString BOX_SIZE = "{0} × {1}";
        public static LocString TEMPERATURE_RANGE = "{0}–{1}";

        /// <summary>The Actions wheel: its crumb, slot names and hub lines.</summary>
        public static LocString ACTIONS = "Actions";
        public static LocString SETTINGS = "Settings";
        /// <summary>Under Settings, before the D-pad glyph: the D-pad goes there too.</summary>
        public static LocString DPAD_ALSO = "also";
        public static LocString PRIORITY_SLOT = "Priority";
        /// <summary>The Next slot: its label, the hub's line ({0}, the building's type) and {0} of the type on asteroid {1}.</summary>
        public static LocString NEXT = "Next";
        public static LocString NEXT_OF = "Next {0}";
        public static LocString COUNT_ON = "{0} on {1}";
        public static LocString RENAME = "Rename";
        public static LocString RANDOM_NAME = "Random name";
        public static LocString STEAM_KEYBOARD = "Steam keyboard";
        public static LocString NO_KEYBOARD = "no keyboard";
        public static LocString CODEX = "Codex";
        /// <summary>The hub on Codex ({0}: what the entry is about).</summary>
        public static LocString CODEX_ENTRY = "Codex: {0} entry";
        public static LocString PIN = "Pin";
        public static LocString PINNED_TICK = "Pinned ✓";
        /// <summary>The hub on Pin ({0}: the resource), before and after it is pinned.</summary>
        public static LocString PIN_ON = "Pin {0} on the column";
        public static LocString PINNED_UNPIN = "{0} pinned: A unpins";
        /// <summary>A cell's ring: its element's mass ({0}) and temperature ({1}).</summary>
        public static LocString MASS_TEMPERATURE = "{0} · {1}";

        /// <summary>The All resources page's search row: its name, and its line before and after typing.</summary>
        public static LocString SEARCH = "Search";
        public static LocString SEARCH_TYPE = "Type a name";
        public static LocString SEARCH_CLEAR = "Y: show all";

        /// <summary>The material card's header: the building's power use, a generator's output, a wire's rating ({0}: watts).</summary>
        public static LocString USES_POWER = "uses {0}";
        public static LocString MAKES_POWER = "+{0} max";
        public static LocString WIRE_MAX = "max {0}";
        public static LocString OVERHEAT = "Overheat Temperature";
        public static LocString MELTING = "Melting Point";
        public static LocString HEAT_CAPACITY = "Specific Heat Capacity";
        public static LocString CONDUCTIVITY = "Thermal Conductivity";
        /// <summary>Degrees between the overheat temperature and the hottest cell under the ghost ({0}: whole degrees).</summary>
        public static LocString TO_SPARE = "{0}° to spare";
        public static LocString TOO_HOT = "{0}° too hot";
        /// <summary>The effective conductivity worked out: {0} the material's own, {1} the building's factor.</summary>
        public static LocString FACTOR = "= {0} × {1}";
        /// <summary>A material's rank among the {1} it could be made of; {0} is an ordinal ("2nd").</summary>
        public static LocString RANK_HIGHEST = "highest of {0}";
        public static LocString RANK_HIGH = "{0} highest of {1}";
        public static LocString RANK_LOWEST = "lowest of {0}";
        public static LocString RANK_LOW = "{0} lowest of {1}";
        public static LocString ORDINAL_ST = "{0}st";
        public static LocString ORDINAL_ND = "{0}nd";
        public static LocString ORDINAL_RD = "{0}rd";
        public static LocString ORDINAL_TH = "{0}th";
        /// <summary>A second ingredient's amount ({0}).</summary>
        public static LocString TIMES = "× {0}";
        /// <summary>With no material in stock: the amount the building takes ({0}).</summary>
        public static LocString NEEDS = "needs {0}";
        /// <summary>Two material categories a building may take either of.</summary>
        public static LocString OR = "{0} or {1}";
        /// <summary>A line's cost: {0} cells × {1} each = {2} of {3} in stock.</summary>
        public static LocString COST = "{0} × {1} = {2} <size=13><color=#{4}>of</color></size> {3} <size=13><color=#{4}>left</color></size>";
    }
}
