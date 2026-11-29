# UI guidelines

The rules for any window, panel or control our mods add (the shared kit, the process with its HTML mock-up first,
tooltips, colours, fonts, the patterns of the big windows) are shared by our mods:
`<toolbox>/plugin/skills/oni-modding/reference/ui-guidelines.md`. They come from the owner's reviews of this mod's New
colony and Duplicant customiser windows; change them there, in the toolbox.

Particular to Gravitas Toolkit:

- Mock-ups live in `_previews/<feature>/` (local only, git-ignored: they may hold art extracted from the game).
- The windows built on the kit: New colony (`Features/NewColony/Ui`, `NcKit`), Duplicant customiser
  (`Features/DupeGeneration/Ui`, `DupeKit`), Blueprints (`Features/Blueprints/Ui`, `BpUi`), the performance window,
  the options screen (`Core/OptionsScreen`). Layout assertions: `DupeLayoutTest.cs`, `NcLayoutTest.cs`; screenshots of
  every window: `UiKitShots.cs`.
