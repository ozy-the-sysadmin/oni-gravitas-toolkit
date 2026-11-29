# The standard

How the code, build, tests and UI of this mod should be, and how to review them, is the shared standard of our mods:
`<toolbox>/plugin/skills/oni-modding/reference/conventions.md` (lenses, code, build, tests, UI, measuring, reviewing,
adding a feature, project rules, the done list). Change it there, in the toolbox, so every mod follows one text.

Particular to Gravitas Toolkit:

- The build: `dotnet build src/GravitasToolkit/GravitasToolkit.csproj -c Release`, 0 warnings, 0 errors. Rules that do
  not fit a game mod are off in `src/GravitasToolkit/.editorconfig`, each with its reason; the kit has its own.
- Windows drawn in code use the kit's `OniKit.Ui`; a window's own files (`NcKit`, `DupeKit`, `BpUi`) hold only what that
  window alone draws.
- The feature framework (`Core/`: `Feature`, `FeatureRegistry`, `Options`, the options screen, translations) is this
  mod's own until a second mod needs it, then it moves into the kit.
- Tests: [testing.md](testing.md). UI rules: [ui-guidelines.md](ui-guidelines.md).
