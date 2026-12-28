# Options and saves

How an option turns a feature on and off, what "off" leaves behind, and how the options file moved at the rename.
Code: `Core/Feature.cs`, `Core/FeatureRegistry.cs`, `Core/PrefabComponents.cs`, `Core/ConfigMigration.cs`,
`Core/Options.cs`, `Core/OptionsScreen/`.

## The rule

- Every feature sits behind its own option.
- An option that was never used leaves no effect and adds nothing to a colony.
- Turning an option off stops offering new things. It does not remove what the player already built or set. Inert data
  may stay in saves and is used again when the option comes back on.
- Where an option changes a base-game building type itself (added ports, extra robot storage, room types), off removes
  that change from existing buildings too, without destroying anything (pipes stay, items drop beside the robot).

owner (rule as recorded, 2026-11-22): an off option offers nothing new and has no effect on a colony that never used
it; what a colony already has from it stays, inert or working as built, and comes back when the option is on again.

## Life of a feature

| Moment | What happens (code) |
|---|---|
| Mod load | `GravitasToolkitMod.OnLoad`: `ConfigMigration.Run`, PLib options registered, options screen hooks, `Ticker`, `PrefabComponents.Install`, then `FeatureRegistry.InstallAll`. |
| Install, option on | `Installed = true`, `InstallPatches()` applies every patch through `Prefix/Postfix/Finalizer/Transpiler`. |
| Install, option off and `RestartToEnable` | Only `KeepWhileOff()` runs. Nothing else is patched; `Active` stays false until a restart. |
| Install, option off, live toggle | Patches are applied anyway; each patch body returns early unless `Active`. |
| Missing patch target or failing patch | Feature marked `Broken`, one warning, the rest of the mod runs. |
| All mods loaded | `ResolveConflicts`: a feature whose `ConflictingMods` contains an enabled mod's `staticID` stands down. |
| Options applied (Apply in the options screen) | `Options.OnOptionsChanged` -> `FeatureRegistry.ApplyOptions` -> `SetWanted` + `OnOptionsChanged()` per feature. `OnActiveChanged()` runs when `Active` flips. |
| Leaving a colony | `ForgetOnSceneLoad` callbacks clear static lists (objects are destroyed without `OnCleanUp`). |

`Active = Wanted && Installed && !Broken && ConflictWith == null`.

`RestartToEnable` is true when the feature's on/off option (the bool property named like `Id`) has PLib's
`[RestartRequired]`. 18 features do: see the Restart column of [features.md](features.md). The options screen shows a
"Restart needed" chip for them and lists them in its status line.

Log lines at load: `feature '<id>': on`, `off`, `off, not patched until a restart`, or `broken`.

## Saved components that survive "off"

A feature that keeps per-object or per-colony data uses a `KMonoBehaviour` with
`[SerializationConfig(MemberSerialization.OptIn)]` and `[Serialize]` fields. `PrefabComponents` decides where it lives:

| Call | Use |
|---|---|
| `PrefabComponents.AddOrKeep<T>(prefab, on)` | In a prefab hook (`RegisterBuilding` postfix, `CreatePrefab` postfix). On: added. Off: declared optional. |
| `PrefabComponents.KeepIfSaved<T>(prefab)` | Declare optional only. |
| `PrefabComponents.KeepOnSaveGame<T>()` | Colony-wide data on the `SaveGame` object. Call once in `InstallPatches` (or `KeepWhileOff`); add the component yourself while on. |
| `PrefabComponents.Attach(prefabIds, add)` | From `OnActiveChanged` when turned on in game: adds to prefabs and every live object. |

How it works: the game's `SaveLoadRoot.DeclareOptionalComponent` list makes the loader create a component only on objects
whose save holds data for it. The game finds the type with `Type.GetType(name)`, which cannot see mod types, so
`PrefabComponents.Install` replaces that one call with a lookup of our kept types (transpiler on
`SaveLoadRoot.LoadInternal`). If the transpiler cannot apply, a warning is logged and off-feature data is dropped on
load, as without the mod.

Result:
- A colony that never used the feature gets nothing.
- A colony that did keeps the data, inert, on exactly the objects that had it, and saves it again.
- A save loaded without the mod: the game skips unknown component blocks and unknown building ids with a warning, no error.

Features using it: SkillQueue, AutoSuitDelivery, BottlerAutoDrop, WasteNot (freshness slider), RenameAsteroids, GermSensorFilter,
GermsAbsorbed, RemoteWork (controllers' home dock) (prefab components); ResearchQueue, CritterInventory,
AchievementTracker, FilterableCompost, GymSchedule, PcHud (critter and plant pins, added at the first pin) (colony-wide).

Hidden buildings: BuildableBackwall and BuildableVacillator always register their building defs, hidden (no build menu,
no research, no codex) when the option is off, so built ones and orders still load and work.

Not kept on purpose (the change is to a base-game building type): ports of PipedSodaFountain, PipedSuperComputer,
SweepyDockPorts, SuitTrashOutput, IncubatorSignal (pipes stay, carry nothing); RobotBoosters and RoverRecharge storages
(items drop beside the robot); BottleTransport (bottles in Conveyor Loaders drop beside them); NoManualDelivery
(unticked boxes forgotten: keeping them would block deliveries); MoreRooms room types.

## Testing "off"

- Option off at load leaves no trace: checked in game, by loading a colony with the option off in the run home's
  `config.json` (see [testing.md](testing.md)), when patches, prefabs or saved data changed.
- A save made with a feature on loads, and plays, with it off and without the mod (`start --without-mod`): checked in game.
- Checked in game: Vacillator, Vacillator site and backwall order built with the options on and saved; the
  colony is then loaded after a restart with them off, and the Vacillator is used and deconstructed, the backwall built.
- Trap: turning a live feature on in a session puts its component on the prefabs until the restart. Check "kept only
  where saved" after a restart, never with an in-session load.
- Trap: an object spawned and saved in the same frame is not in the save (it joins the save lists in `OnSpawn`).

## The options file

- PLib options, `[ConfigFile(IndentOutput: true, SharedConfigLocation: true)]`: stored in
  `Documents/Klei/OxygenNotIncluded/mods/config/GravitasToolkit/config.json`, outside the mod folder, so a Workshop
  update does not wipe it.
- Every `[JsonProperty]` member is written (`OptionsFileConverter`), with `"FileFormat": 3`: a player keeps the values
  they have when a later version changes a default; only an option the file does not have yet takes its default. At load
  (`KeepAtLoad`) a missing file is created with this version's defaults, and a file without `FileFormat` (0.26 and 0.27
  wrote only values that differed from the defaults) is read with the defaults of that time for what it leaves out
  (`FeatureStages.CodedDefaults`: the initializers, before stages) and written again in full. Some are edited by using
  the game, not as options:
  `MutedBuildings`, `LoadSeconds`, `BlueprintsWindow`, `PerfMonitorWindowPlace`, `VsyncSettingOn`,
  `OptionsFilterLabels` (the options screen's list filter), `WhatsNewSeen`, `WhatsNewAdded`, `WhatsNewRemoved` (below).
- `VsyncSettingOn` (the Vertical Sync toggle in the game's Graphics options) is a graphics preference, which the game
  keeps in its player prefs; it is kept here instead so that removing the mod leaves the game's own files as they were.
  It stays null until the toggle is used.
- A change to the options that would lose a player's choice raises `FileFormat` and gets a step in
  `OptionsFileConverter.Upgrade`, which edits the old file's JSON before it is read; the retired option is known only
  there. Moving a feature to another tab needs none: the file knows options by property name, never by category.
  Format 3: 0.29.0's switch over the building reworks is gone; where it was off, each building's own switch is off.
- Unknown keys in an old file are ignored; PLib rewrites the file without them.
- An option missing from a file of format 2 or later is new to that player (`WhatsNewAdded`), an unknown key is an option
  an update removed (`WhatsNewRemoved`, true when it was on). Both are kept in the file until the What's new tab is seen,
  since the next write completes the file. `WhatsNewSeen` is the last release whose news was seen: this one for a new
  file, the one before for a file older than the key. A version older than the one seen has no news.
- A file that is not JSON gives the defaults and has no news. The next write replaces it: a setting applied, or a value a
  feature remembers by itself.
- Stages (`[FeatureInfo(Stage = FeatureStage.Beta / Alpha)]`, `Core/FeatureStages.cs`): the `Options` constructor
  turns a beta or alpha feature's switch off (its on/off option; an enum switch to its first value; a feature without
  one has each of its bool settings off). Only defaults change, so a stage reaches new players only; a feature that
  becomes stable stays off for those who have it off. The load log names each feature's stage and lists every setting
  that differs from its default, for bug reports.
- Migration (`Core/ConfigMigration.cs`): PLib names the folder after the assembly, so the rename moved it. At load,
  before the options are registered: if the new `config.json` does not exist, a folder under `mods/config/` whose
  lower-case name has the FNV-1a-64 hash `0x47BDAEEEE8F581DA` (the pre-rename folder) is searched for `config.json`,
  which is copied (never moved or deleted). Log line: `options copied from the install made before the rename`. The hash
  keeps the old name out of the DLL. Not migrated: performance recordings, the sandbox destroy-filter choice.
- Colonies saved by the pre-rename build lose the mod's saved data and buildings (old type and building ids), as when
  the mod is removed. Tested at the rename: three "Could not find prefab" warnings, no error.

## The options screen

`Core/OptionsScreen/` replaces PLib's dialog: opened from the Mods screen's Options button (`OptionsScreenHooks`; no
row in the pause menu); PLib's own dialog opens if the screen cannot be built.

- One card per feature, from `FeatureRegistry`. An option belongs to the feature whose `Id` is the longest prefix of
  its property name, or the one named by `[FeatureOption("Id")]`.
- Card category, icon, chips (Adds buildings, Changes balance, Saved with colony, Adds content, DLC), title and summary
  come from `[FeatureInfo]` on the feature class. "Restart needed" comes from `[RestartRequired]`. "Adds content" is
  left out beside "Adds buildings".
- Tabs per category and "All features" list stable features, except Building reworks, which lists every stage; under "Not yet stable", a Beta and an Alpha tab list
  those stages' features from every category, each with its stage's chip (not a filter label) and a note on top of its
  help. With nothing pointed at, the help pane says what the open stage tab means. Search over names, descriptions,
  setting names and chip names (so "changes balance" lists the features with that chip; "adds content" also finds those
  that add buildings), in every tab and stage.
- DLC (`FeatureDlc`, several flags = all of them; `[OptionDlc]` for one setting on top of its feature's): a card whose
  content cannot be used is greyed whole, a setting alone has its row greyed and "<DLC> only" after its default. In a
  colony that means the colony's content (`Game.IsDlcActiveForCurrentSave`); at the main menu, what the game has
  loaded (`DlcManager.IsContentSubscribed`: installed and not turned off with the main menu's content toggle). Greyed
  options stay editable: the options serve every colony.
- One card per building in Building reworks: features with the same `[FeatureInfo(Building = "<prefab id>")]` share it,
  titled with the building's name in the game's language. With one feature it is an ordinary card. With several, each
  feature is a row with its own switch, stage and settings under it, and the card's box turns them all on or off. To
  change a building further, write another `Feature` naming the same building: nothing else moves, and no setting of a
  player changes. Title its option "<Building>: <change>".
- Rows: name left, control in one column right. `[OptionSection("Title")]` starts a section at that option (cards with
  six settings or more). `[OptionUnder(nameof(Switch))]` puts a setting under the switch it depends on, declared above it, and
  greys it with that one. Rows follow the order of Options.cs.
- A setting that differs from its default has a coloured edge, the default after its name and a button that puts it back.
- Labels on a card: Turned on by you (off by default, turned on), Turned off by you (the reverse), Settings changed (a
  setting differs from its default; a switch does not count), then the feature's tags. Reset to defaults beside the
  card's box puts back everything on the card, switches too (an alpha feature goes off); a closed card shows it while
  something differs.
- The Filter button opens a panel of every label (state, changed by you, tags) with its count over the tab or the search;
  the list shows the features carrying every label picked, and a label clicked on a card is added. The list is computed
  when the filter, tab or search changes, so a card edited meanwhile stays put. The choice is the player's
  `OptionsFilterLabels`, written at once, apart from Apply and Cancel.
- What's new, the first tab (`OptionsScreen.News.cs`, `OptionsNews`, `ReleaseNotes`): the lines of `CHANGELOG.md`, which
  is embedded in the DLL, on the card of the option each names. New features come first as their own cards, then options
  removed, what the player uses, the mod itself, and folded what they have off. "All versions" lists every release. A
  click on a line opens its option. The number on the tab counts cards. Until the window closes after the tab was
  opened, "New" and "Changed" mark cards and settings in the other tabs, and a dot their tabs; a dot on the mod's Options
  button in the Mods screen (`ModsScreenDot`) says there is news. A feature's last notes are under its help, or in the
  opened card where the window has no help pane. Notes are English in every language.
- On the Steam Deck interface the window is an `IDeckWindow`: the D-pad walks its controls, L1 / R1 change tab and go to
  the list's first control, B ends a search or a feature's history, B held closes the window.
- Texts: an option's description is one sentence (the card's summary), then `\n• ` bullets the opened card shows; say
  what it adds, not what stays as in the base game, nor what turning it off does.
- Base-game note: a card whose feature has a sentence in `BaseGameText.cs` (one `LocString` field per feature id) or a
  setting with `[GameValue(...)]` gets a small "i" after its title; pointing at it shows "In the base game", the
  sentence and each setting's base-game value, and a click shows the same in the help pane (a tap on the Deck). A
  setting's help adds "Base game: <value>", and its slider a thin mark at that value.
- Every string of the screen is in `OptionsText.cs`; feature texts come from the `[Option]` attributes.
- Previews in the help pane: `src/GravitasToolkit/previews/<FeatureId>.png` (our own screenshots only).
- `UiShots opt:open` (and `opt:expand:<Id>`) leaves the screen open for screenshots.
