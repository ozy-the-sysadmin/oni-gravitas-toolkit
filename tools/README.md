# Developer tools

Nothing here ships with the mod.

| Path | What |
|---|---|
| `tests/` | Helpers for in-game checks run by the toolbox harness (namespace `OniTests`); scripts that pilot a changed feature are written per change and not kept; `ModKit.cs` adds the mod's own helpers (`Kit.Feature`, `Kit.GravitasToolkitConfig`, `TestLab.SetOpt`) and is listed under `testKit` in the root `oniprobe.json` |
| `StringsTemplate/` | Regenerates the translators' template (`dotnet build tools/StringsTemplate/StringsTemplate.csproj -c Release`) |
| `SeasonalArt/`, `HairKanim/` | Write the seasonal and hair kanims from approved art (`SeasonalArt/kanim.py` is the kanim writer) |
| `SpaceArt/space_markers.py` | Writes the starmap markers' kanim from the approved cut-outs |
| `previews.py` | Shrinks the option preview pictures written by `tests/PreviewShots.cs` for shipping |
| `oscapture.ps1` | OS-level capture of the game window (what Unity cannot screenshot, such as the loading overlay) |
| `workshop/` | The Workshop page (`description.bbcode`), thumbnail (`preview.png`) and item id; uploaded with the toolbox's `<toolbox>/plugin/skills/oni-publishing/scripts/publish.ps1` |

The test harness itself (probe mod, driver script, test kit, instances, memory guard, HTTP API, known traps) is in the
toolbox: `<toolbox>/harness/README.md`. Its view of this mod is the root `oniprobe.json`. How this repository tests:
[documentation/testing.md](../documentation/testing.md).
