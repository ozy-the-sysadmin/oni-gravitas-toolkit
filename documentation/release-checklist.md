# Release checklist

Not released. Planned release: after the game's U60 update leaves testing. `mod_info.yaml`: version `0.0.1`,
`minimumSupportedBuild: 763325`; `mod.yaml`: staticID `GravitasToolkit`.

## To do before publishing

- [x] **String table.** Done (2026-11-26, [translations.md](translations.md)): texts are `LocString` fields keyed
      `STRINGS.GRAVITASTOOLKIT...`, option and feature texts by key from their attributes, `translations/<code>.po`
      loads for the game's language, the template `translations/gravitastoolkit_template.pot` ships and is regenerated
      by `tools/StringsTemplate`; checked with a pseudo-locale (`TranslationTest.cs`). The performance monitor followed
      the same day (`PERF_MONITOR`, `PERF_MONITOR.PARTS`; its report and log lines stay English). Left:
  - Look of a real translation on the original player (fonts of CJK and Cyrillic in the mod's windows).
- [x] **Licence.** MIT with an attribution condition (2026-11-29: works using substantial parts of the code credit
      "Gravitas Toolkit by ozy-the-sysadmin" and the GitHub address where their users can see it). `LICENSE` at the
      repository root, shipped beside the DLL with `src/GravitasToolkit/THIRD-PARTY-NOTICES` for PLib.
- [x] **Credits** (2026-11-29). Features built on another modder's idea carry `IdeaBy`/`IdeaMod` in `[FeatureInfo]`,
      shown in the options help pane; the table is in the root `README.md` and in the Workshop description.
- [ ] **Workshop page.** The toolbox's `oni-publishing` script (`<toolbox>/plugin/skills/oni-publishing/scripts/publish.ps1`, run from the repository root) builds the committed tree, stages it with the build's deploy step
      and uploads it with SteamCMD (downloaded into `tools/.steamcmd` on first use; the owner types the Steam password
      and Steam Guard code). The first upload creates the item **Private** and writes `tools/workshop/item-id.txt`
      (commit it); later uploads keep the visibility, title and description unless `-Visibility` or
      `-UpdateDescription` is given. Page text: `tools/workshop/description.bbcode` (Steam markup, at most 8000
      characters; regenerate its feature and credit lists when features change). Thumbnail: `tools/workshop/preview.png`
      (512x512, a placeholder cut from the options screen). Release day: `-Visibility Public`. The GitHub repository is
      private until it is recreated (see "No trace of the old name"); the license and the page link to it.
- [x] **Workshop page name.** Checked 2026-11-26 (web search and a Workshop listing of 2026-11-16): no mod named
      "Gravitas Toolkit" or a close variant. Check once more on the day of publishing; the title is in `mod.yaml` and in
      `OptionsText.cs`.
- [x] **Option preview screenshots** (2026-11-26). The options screen's help pane shows
      `src/GravitasToolkit/previews/<FeatureId>.png` (480x270). 52 of 70 features have one: the 12 taken earlier and 40
      taken under Moono with `tests/PreviewShots.cs` (256-colour PNGs from `tools/previews.py`, 1.8 MB together; the folder
      is 2.9 MB). Our own screenshots only (never extracted game art from `_previews/`). No picture for the 18 features
      listed in [testing.md](testing.md#preview-pictures) (behaviour only, LoadingScreen's native window, HairstyleContent).
      Left: a look at them in the options screen on the original player; retake after UI changes.
- [ ] **Original-player pass.** One foreground block on the original player covering what Moono cannot confirm:
      New colony and Duplicant windows, Blueprints windows, options screen, loading screen overlay, tooltips and hover,
      real mouse and keyboard; UI scale 100 % and 135 %, and 1280x800. List of items per feature: the "Needs the original
      player" notes in [testing.md](testing.md) and the design files. Also:
  - [ ] The Exercise block's tooltip after toggling the gym option or the Gym.
  - [ ] A Duplicant on a Gym wheel shows "Exercising".
  - [ ] The Compost and robot Config side screens look as before.
  - [ ] The loading-screen overlay shows and hides when switching windows.
- [ ] **Open test items.** Run under Moono on 2026-11-26 (`tests/OpenItems.cs`), all passing after two fixes:
  - [x] GeothermalStoryTrait off with Ceres replaced: the New colony window warns "No Geothermal Heat Pump" (victory
        lost); the colony generates and runs without a heat pump or the mod's trait. With the option on: no warning.
  - [x] AchievementTracker at 1280x800: the window fits; the pinned list (top centre) runs under the left end of the
        Overlays bar when a line is long. Click-through, so nothing is blocked; the look is for the owner to judge.
  - [x] A base-game colony generated, saved and loaded again from within the colony (1280x800): no feature broken, no
        asteroid name holder, log clean.
  - [x] Printing Pod choice counts: 6/0, 0/4, 5/1, 2/2, 1/0, 6/4 and 0/0 give the documented cards, all on screen; the
        6th card can be chosen and is printed.
  - [x] PipPlantNotice with several real Pips: one grouped notice ("(4)"), tooltip grouped by plant and asteroid, each
        click visits another new plant, then the notice is gone. Notices expire after 60 s unpaused as designed.
  - [x] RenameAsteroids with a rocket: the asteroid renamed from the starmap; the rocket keeps the game's rename and
        limit; the rocket's location and its interior's parent read the new name.
  - [x] Remote work into a landed rocket's interior: the dock is listed on a controller of the asteroid and the Remote
        Worker harvests in the interior. Fixed: the list showed a databank cost for it although it is free.
  - [x] A booster delivered to a Flydo: Duplicants carry it; installed in 12 s; the Flydo does not fetch its own.
  - [ ] HairstyleContent with a real content mod (needs another mod).
  - Also fixed on the way: the Blueprints viewer showed technology (and building) names with the game's link markup,
    e.g. `Needs research: <link="FARMINGTECH">Basic Farming</link>` (its texts are plain).
- [x] **Performance monitor.** Decided 2026-11-25: it ships in this mod ([performance-monitor.md](performance-monitor.md)).
      2026-11-26: on by default as a frame rate meter in the game's colony meters (the badge is gone); checked under
      Moono at 1920x1080 and 1280x800, 100 % and 135 %. Left for the original-player pass: the meter's look next to the
      calories, its tooltip and a real click; the Colony tab's measuring pass.
- [x] **No trace of the old name.** History reset to one commit on 2026-11-26 at the owner's request; the tree and the
      DLL contain neither the pre-rename name nor personal data. The hosting service may keep old commits reachable by
      hash for a while: before making the repository public, recreate it (delete, create, push) to be certain.
      `tools/tests/obj/` holds build caches named after the old assembly (git-ignored, local only).
- [x] **Build check** (2026-11-26). `dotnet build src/GravitasToolkit/GravitasToolkit.csproj -c Release` with
      0 warnings, 0 errors; the DLL contains no local path (deterministic build, `PathMap`; check with a search for
      `Users\` in the DLL). Repeat on the build that is published.
- [x] **Version** `0.0.1` in `mod_info.yaml`. Check `minimumSupportedBuild` against the build released.

## Done

- Rename to Gravitas Toolkit (ids, namespace, folders, harness, log prefix) and options migration (2026-11-25).
- Own options screen (no longer PLib's dialog).
- All options off = base game, checked in game (`AllOff.cs`).
