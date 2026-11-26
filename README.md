# Gravitas Toolkit

A quality-of-life mod for Oxygen Not Included (U60, base game and Spaced Out). One mod, many small features, each
behind its own option; with every option off the game plays as it does without the mod.

Work in progress: not released. Mod id (staticID) `GravitasToolkit`.

## Layout

- `src/GravitasToolkit/` — the mod. `Core/` holds the feature base class, registry, options and options screen;
  `Features/` holds one file or folder per feature; `ThirdParty/PLib/` is PLib (Peter Han, MIT), compiled in.
- `tools/` — the in-game test harness (`probe.ps1`, `ToolkitProbe`, `tests/`). See `tools/README.md`.
- `documentation/` — current documentation of the mod; start with `documentation/README.md`.

## Build

    dotnet build src/GravitasToolkit/GravitasToolkit.csproj -c Release

Needs the .NET 10 SDK (`global.json` names 10.0.404 or a later feature band). The mod itself targets .NET Framework
4.8, as the game does. The game's managed assemblies are needed to compile; point `GameManaged` at them
(`-p:GameManaged=<game>\OxygenNotIncluded_Data\Managed` or a `GameManaged` environment variable). Without it the build
uses a reference copy in `_refs\managed-764025` (local, git-ignored) when there is one, else the default Steam
install's `OxygenNotIncluded_Data\Managed` (see `Directory.Build.props`).
`-p:Deploy=true` also copies the mod into `Documents\Klei\OxygenNotIncluded\mods\Dev\GravitasToolkit`.
