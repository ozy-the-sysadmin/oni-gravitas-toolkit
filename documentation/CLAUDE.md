# Working on Gravitas Toolkit

Instructions for a Claude session (or a human) working in this repository. Read this first; follow the links for detail.
How the code, build, tests and UI should be, and how to review them: [standard.md](standard.md), which points to the
shared conventions in the toolbox. The ONI Modding Toolbox (https://github.com/ozy-the-sysadmin/oni-modding-toolbox)
holds what our mods share: the build against the game and the kit (core helpers, UI kit, PLib), the test harness and
its MCP server, and the Claude Code plugin with the skills `oni-modding`, `oni-testing` and `oni-publishing` (enabled
for this repository in `.claude/settings.json`). This mod uses the version named by `OniToolboxVersion` in
`Directory.Build.props` (and in `.mcp.json`); **`<toolbox>`** below is that version's read-only folder,
`%LOCALAPPDATA%\oni-modding-toolbox\v<version>` (`~/.local/share/oni-modding-toolbox/v<version>` on Linux); the
test tool `oniprobe` is pinned at the same version in `.config/dotnet-tools.json` (`dotnet tool restore` once after a
clone). Fetching it, upgrading, trying a toolbox change: the `oni-modding`
skill, `reference/toolbox-versions.md`.

## What this is

Gravitas Toolkit is one Oxygen Not Included mod (U60, base game and DLCs) made of many independent features, each behind
its own option. With every option off the game plays as without the mod. Not released yet.
staticID `GravitasToolkit`, assembly and namespace `GravitasToolkit`, log prefix `[GravitasToolkit]`.

| Path | What |
|---|---|
| `src/GravitasToolkit/GravitasToolkitMod.cs` | Entry point (`UserMod2`): options, hooks, `FeatureRegistry.InstallAll` |
| `src/GravitasToolkit/Core/` | `Feature` base class, `FeatureRegistry`, `Options`, `FeatureInfo`, `ConfigMigration`, `Translations`, `OptionsScreen/` |
| `<toolbox>/kit/` | Compiled into the mod: `OniGame.props` (build against the game), `OniKit/` (`Log`, `Patching`, `Ticker`, `PrefabComponents`, `SaveBracket`, `KeyInput`, ...), `OniKit/Ui/` (UI kit shared by the windows drawn in code), PLib; `GlobalUsings.cs` brings both namespaces in. Change it in the toolbox, never in place here |
| `src/GravitasToolkit/Features/` | One file, or one folder, per feature |
| `src/GravitasToolkit/previews/` | Help-pane screenshots, `<FeatureId>.png` |
| `tools/` | Tests, translation template, preview and Workshop files ([testing.md](testing.md), `tools/README.md`); the harness is `<toolbox>/harness/`, configured by the root `oniprobe.json` |
| `documentation/` | This folder ([README.md](README.md) is the index) |
| `_previews/`, `_testshots/`, `_testbackup/` | Local only, git-ignored (mock-ups may contain extracted game art) |

## Adding or changing a feature

1. **Class.** `src/GravitasToolkit/Features/<Id>.cs` (big features: a folder). Copy the shape of a small feature such as
   `AutoEject.cs` or `BottlerAutoDrop.cs`:
   - `internal sealed class <Id> : Feature`, with `[FeatureInfo(FeatureCategory.<Cat>, "<icon>", Tags = ..., Dlc = ..., Summary = "...")]`.
     Icon: `sprite:<name>` or `building:<prefab id>`, `|`-separated fallbacks. Tags: `AddsBuildings`, `ChangesBalance`,
     `SavedWithColony`, `AddsContent`. A setting that needs a DLC its feature does not: `[OptionDlc(...)]`.
     A feature not settled yet carries `Stage = FeatureStage.Beta` or `Alpha` (its stage's tab, off for new players);
     which features are beta or alpha is the owner's call. Code defaults stay what they will be once stable.
   - `Id` (stable; equals the on/off option's property name), `IsWanted(Options o) => o.<Id>`.
   - `InstallPatches()`: only through `Prefix/Postfix/Finalizer/Transpiler(target, nameof(Method), "Type.Method")`. A
     missing target marks the feature broken; the rest of the mod runs.
   - Every patch body: return early unless `Active`; wrap in `try/catch` with `Log.WarnOnce(key, e)`. Never
     `Debug.LogError` (the game treats it as a crash). State-machine actions especially: one exception stops them all.
   - `OnActiveChanged()` applies or undoes the effect on objects that already exist (live toggle). `OnOptionsChanged()`
     for value settings. `ForgetOnSceneLoad(...)` clears static lists of live objects when a colony is left.
2. **Option.** In `Core/Options.cs`, a block under a `// [<Id>]` marker:
   `[Option("Title", "Description.", <category>)] [JsonProperty] public bool <Id> { get; set; } = true;`
   - Sub-options are named `<Id><Something>` (or carry `[FeatureOption("<Id>")]`); `[Limit(min, max)]` for numbers.
   - `[RestartRequired]` on the on/off option if turning it on needs a restart (new buildings, changed defs, ports, room
     types, extra storages). Off at load, such a feature installs nothing but `KeepWhileOff()`.
   - The description says what it does, when it needs a restart, and what turning it off does to existing things.
3. **Registry.** Add `new <Id>(),` to the list in `Core/FeatureRegistry.cs`, normally at the end. Order matters where two
   features touch the same prefab or method (see the comments there).
4. **Text.** Player-facing strings are `static LocString` fields (never `const` or `readonly`) grouped at the top of the
   class, or in a `<Feature>Text.cs` for big features; a new class with texts gets a line in `Core/StringTables.cs`.
   A feature also gets one sentence on what the base game does there, in `Core/OptionsScreen/BaseGameText.cs`, and
   `[GameValue(x)]` on each setting the base game has a value for.
   One sentence per text, `{0}` placeholders instead of concatenation; read the field when the text is shown, never copy
   it into a static or an object built at load. Regenerate the template
   (`dotnet build tools/StringsTemplate/StringsTemplate.csproj -c Release`). Plain wording, short.
   Details: [translations.md](translations.md).
5. **Other mods.** If a Workshop mod does the same job, list its `staticID` in `ConflictingMods`; the feature then stands
   down while that mod is enabled. Never depend on another mod. When the feature re-implements a Workshop mod's idea,
   credit it: `IdeaBy = "<author>"`, `IdeaMod = "<mod title>"` in `[FeatureInfo]` (author and title as on the Workshop;
   Peter Han for his mods), and add the row to the Credits table in the root `README.md`.
6. **Saved data.** Per-object or per-colony data: a `KMonoBehaviour` with `[SerializationConfig(MemberSerialization.OptIn)]`
   and `[Serialize]` fields, placed with `PrefabComponents.AddOrKeep<T>` / `KeepOnSaveGame<T>()` and `Attach` when turned
   on in game, so an off option adds nothing to a colony that never used it and keeps what one that did has. Settings
   that belong to the player, not the colony, go in `Options` (`[JsonProperty]`, no `[Option]`). Details:
   [options-and-saves.md](options-and-saves.md). A save must still load with the mod removed.
7. **DLCs.** Guard DLC content (`FeatureDlc` flag, `DlcManager` checks); never reference content that may be absent.
8. **Quality.** No per-frame allocations or scans of all objects; cache reflection; use the game's events. Verify every
   game member against the decompiled game, not memory.
9. **Test and document.** Check it in game (below): pilot the changed feature with a small script that plays it like a
   player, run once; no test suites are kept or re-run ([testing.md](testing.md)). A row in [features.md](features.md);
   a design file for a big feature.
10. **Change note.** Anything a player would notice adds `changes/<option>.<topic>.<kind>.md` (kind `new`, `changed`,
   `fixed`, `removed`, `default`) in the same commit: one plain line for players, which the options window's What's new
   tab shows on that option's card. An option removed or a default changed always has one
   ([changes/README.md](../changes/README.md)).

## Build, install, test

```powershell
dotnet build src/GravitasToolkit/GravitasToolkit.csproj -c Release          # expect 0 warnings, 0 errors
```

- Game assemblies: `-p:GameManaged=<game install>\OxygenNotIncluded_Data\Managed` or a `GameManaged` environment
  variable; default: a reference copy in `_refs\managed-764025` (local, git-ignored) if present, else the default
  Steam library (`Directory.Build.props`).
- `-p:Deploy=true` also copies the mod into `<OniUserDir>\mods\Dev\GravitasToolkit` (default: the game's Documents folder,
  `%USERPROFILE%\Documents\Klei\OxygenNotIncluded`). That is the owner's real profile: do not deploy there unless asked.
  The test harness deploys into its own run home instead.
- Test in the background only, with the `oniprobe` MCP tools (`start`, `test`, `screenshot`, `stop`) or, from any shell
  at the repository root (background is the default):

```sh
dotnet oniprobe start -i a
dotnet oniprobe test tools/tests/<Name>.cs -i a
dotnet oniprobe log -i a
dotnet oniprobe stop -i a
```

  Rules, switches and how to write a test: [testing.md](testing.md). What Moono is: [moono.md](moono.md).

## Git and GitHub

- Repository `oni-gravitas-toolkit` on GitHub (remote `origin`), branch `main`. Git may not be on PATH in PowerShell;
  call `git.exe` by its full path then.
- Others may push to `main` at any time, so never assume your clone is current: fetch and merge before you push.
- Before pushing: `git fetch origin`, then `git merge origin/main` (rebuild and re-test if anything came in), then push.
  Never force-push, never rewrite published history.
- The history was reset to a single commit on 2026-11-26 (owner's decision). A clone made before that cannot merge:
  `git fetch origin`, save your unpushed changes as patches, `git reset --hard origin/main`, re-apply them.
- Stage explicit paths only (`git add <file> ...`), never `git add -A` or `git add .`: stray local files sit in the tree.
- One topic per commit. Message: a short summary line, a body saying what and why. End it with the attribution lines
  your harness gives you.
- Push only when the owner or your brief says so.

## Versions and releases

- Nobody types a version: the build takes it from git tags (`0.3.0` at tag `v0.3.0`, `0.3.1-dev.7+<hash>` after it)
  and writes it into the DLL and the shipped `mod_info.yaml`; the log's first line names it.
- Every push to main carries the change notes of what it changes for players (step 10 above).
- Every Workshop upload is a release, made only with the toolbox's `oni-publishing` script: it picks the version,
  writes [CHANGELOG.md](../CHANGELOG.md), tags `v<version>`, uploads and pushes. Never move or delete a release tag.
- What is new on main since the last release: `dotnet run --project <toolbox>/plugin/skills/oni-publishing/publisher -- whats-new`.

## Project rules

- **Reuse.** Take ideas from other mods; write our own code. Never copy art or code without an explicit permissive
  licence, and even then rewrite it idiomatically and efficiently. Art comes from the game itself, at run time.
- **Balance.** Think like the game's designers; defaults close to vanilla. Exceptions: the New colony tool imposes no
  balance limits, only technical ones, and the window says what may fail; the Duplicant customiser stays near vanilla by
  default, with "change points" as the deliberate way beyond (up to 40 points, attribute cap 20).
- **Options.** Every feature behind its own option. An option never used leaves no effect and adds nothing to a colony.
  Off stops offering new things but does not remove what the player built or set; inert data may stay in saves and
  comes back when re-enabled. Where an option changes a base-game building type itself (ports, robot storage, room
  types), off removes that change from existing buildings too, without destroying anything.
- **UI.** HTML mock-up first, approved before building; minimal, values first, very little text. All rules:
  [ui-guidelines.md](ui-guidelines.md). Before showing UI work, review it as a new player and as a veteran and fix what
  you find.
- **Testing.** Pilot only the changed feature; never keep or re-run whole test suites. The one exception: the acceptance
  specs in `tools/acceptance/`, run by hand after a game update ([testing.md](testing.md)). Batch checks, few launches;
  background under Moono in an instance's isolated run home only; never touch the player's real profile, saves or other
  mods. The owner's own game running is no reason to wait or ask: start beside it (`--allow-others`, MCP `allowOthers`),
  and leave their game alone. Several instances may run side by side (one per agent or task) within the harness's
  memory guard, the only limit; stop what you start. Looks and real-mouse behaviour must be confirmed on the
  original player.
- **Other mods.** Never depend on another mod, and do not discuss other Workshop mods' numeric ids with the owner.
  Listing a mod's `staticID` in `ConflictingMods` is fine even when that id is numeric (a Workshop mod without its
  own staticID uses its numeric id).
- **Performance tooling.** The performance monitor is a feature of this mod, maintained here like any other
  ([performance-monitor.md](performance-monitor.md)). It only measures and displays: it must never change what the
  game or other mods do.
- **Nothing personal** in the repository: no owner name, no local absolute paths (use repo-relative paths,
  `%USERPROFILE%`, "the game's install folder"). The build is deterministic and maps source paths away. The one
  exception is the project's public GitHub name and address, which `LICENSE` and `README.md` must carry.
- **License.** MIT with an attribution condition (`LICENSE`): works using substantial parts of our code must credit
  "Gravitas Toolkit by ozy-the-sysadmin" and the GitHub address where their users can see it.

## Where things are documented

- This folder: [README.md](README.md) lists every file.
- `<toolbox>/harness/README.md`: the harness in full (commands, HTTP API, instances, test files, traps).
- The general ONI modding knowledge (game internals, pitfalls, recipes) is the toolbox's `oni-modding` skill
  (`<toolbox>/plugin/skills/oni-modding/reference/`). A code comment states the fact itself (the constraint, in one
  sentence), or points to a file in this repository.
- Feature-level detail lives in each feature's class comment.

## Before you say done

- [ ] Builds with 0 warnings, 0 errors.
- [ ] [standard.md](standard.md) followed: nothing written twice, no reflection where direct access works, no comment
      that restates code or records history, nothing per frame that allocates.
- [ ] New feature: option, registry line, `[FeatureInfo]`, text, conflicts, saved data via `PrefabComponents`.
- [ ] Option off at load leaves no trace: checked by loading a colony in game with the option off (when you touched
      patches, prefabs or saved data).
- [ ] A save made with the feature on loads, and plays, with it off and without the mod: checked in game.
- [ ] Tested in game under Moono in the background; owner-profile difference 0; no game process left; temp files removed.
- [ ] Screenshots you mention were looked at; UI checked at 100 % and 135 % and 1280x800.
- [ ] What needs the original player is listed for the owner.
- [ ] [features.md](features.md) and the design file updated (status, tests, defaults).
- [ ] A player-visible change has its note in `changes/`.
- [ ] No owner name or local path in anything you wrote.
- [ ] Committed with explicit paths; fetched and merged before any push.
