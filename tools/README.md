# Developer tools

Nothing here ships with the mod.

| Path | What |
|---|---|
| `tests/` | In-game tests that pilot the game like a player (namespace `OniTests`), run by the toolbox harness; `ModKit.cs` adds the mod's own helpers (`Kit.Feature`, `Kit.GravitasToolkitConfig`, `TestLab.SetOpt`) and is listed under `testKit` in the root `oniprobe.json` |
| `StringsTemplate/` | Regenerates the translators' template (`dotnet build tools/StringsTemplate/StringsTemplate.csproj -c Release`) |
| `previews.py` | Shrinks the option preview pictures written by `tests/PreviewShots.cs` for shipping |
| `oscapture.ps1` | OS-level capture of the game window (what Unity cannot screenshot, such as the loading overlay) |
| `workshop/` | The Workshop page (`description.bbcode`), thumbnail (`preview.png`) and item id; uploaded with the toolbox's `<toolbox>/plugin/skills/oni-publishing/scripts/publish.ps1` |

The test harness itself (probe mod, driver script, test kit, instances, memory guard, HTTP API, known traps) is in the
toolbox: `<toolbox>/harness/README.md`. Its view of this mod is the root `oniprobe.json`. How this repository tests:
[documentation/testing.md](../documentation/testing.md).
