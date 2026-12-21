# Gravitas Toolkit

A quality-of-life mod for Oxygen Not Included (U60, base game and Spaced Out). One mod, many small features, each
behind its own option; with every option off the game plays as it does without the mod.

Work in progress: not released. Mod id (staticID) `GravitasToolkit`.

## Layout

- `src/GravitasToolkit/` — the mod. `Core/` holds the feature base class, registry, options and options screen;
  `Features/` holds one file or folder per feature.
- The ONI Modding Toolbox (https://github.com/ozy-the-sysadmin/oni-modding-toolbox, version in `Directory.Build.props`):
  the build against the game and the shared kit compiled into the mod (core helpers, UI kit, PLib by Peter Han, MIT),
  the test harness and its MCP server, the Claude Code skills. Each machine keeps a copy of that version in
  `%LOCALAPPDATA%\oni-modding-toolbox\v<version>` (`~/.local/share/...` on Linux) and the `oniprobe` tool
  (`dotnet tool restore`); `documentation/CLAUDE.md` says how to get them.
- `tools/` — in-game tests, translation template, preview and Workshop files. See `tools/README.md`.
- `documentation/` — current documentation of the mod; start with `documentation/README.md`.

## Build

    dotnet build src/GravitasToolkit/GravitasToolkit.csproj -c Release

Needs the .NET 10 SDK (`global.json` names 10.0.404 or a later feature band). The mod itself targets .NET Framework
4.8, as the game does. The game's managed assemblies are needed to compile; point `GameManaged` at them
(`-p:GameManaged=<game>\OxygenNotIncluded_Data\Managed` or a `GameManaged` environment variable). Without it the build
uses a reference copy in `_refs\managed-764025` (local, git-ignored) when there is one, else the default Steam
install's `OxygenNotIncluded_Data\Managed` (see `Directory.Build.props`).
`-p:Deploy=true` also copies the mod into `Documents\Klei\OxygenNotIncluded\mods\Dev\GravitasToolkit`.

## Credits

Many features re-implement, with our own code, an idea first made by another modder on the Steam Workshop. The options
screen names the mod under each of those features' help. Thank you to all of them:

| Feature | Workshop mod | Author |
|---|---|---|
| Achievement tracker | Achievements Tracker | SamLogan |
| All skins | Unlock All Blueprints (GitHub) | nuzkito |
| Apply blueprints in bulk | Batch Modify Styles | TetsuRemo |
| Athletic Manual Generator | Athletic Manual Generator | Sanchozz |
| Auto-complete Vacillator and Teleporter | Auto-Eject | Peter Han |
| Auto-drop from Canister and Bottle Fillers | Auto Drop Gas Bottler Filler and Liquid Filler | Luigeras |
| Automatic Dispenser: Protect Drops | No More Dispenser Loops | Thunderoux |
| Automatic suit delivery | Auto Suit Delivery | llunak |
| Automation-only deliveries | No Manual Delivery | Sanchozz |
| Autosave waits for drags | Autosave Drag Fix | Zonkeeh |
| New colony: biome remixes | Biome Remix Pack | Sgt_Imalas |
| Buildable natural backwall | Natural Backwall | Bossie5000 |
| Buildable Neural Vacillator | Buildable Neural Vacillator | Sanchozz |
| Buildable Wood Pile | Wood Pile Reconstructible | DarkRoku12 |
| Critter inventory | Critter Inventory | Peter Han |
| Critters fall through open doors | Critters fall through open doors | Sgt_Imalas |
| Darkness | Darkness Not Excluded | Nevir |
| Deconstructable Mini-Pod | Deconstructable Mini-Pod | Xengulai |
| Deodorizers on walls and ceilings | Better Air Filters | Jarodamus Prime |
| Discord status | Discord Rich Presence | Pholith |
| Dig falling sand again | Falling Sand | Peter Han |
| Drywall hides pipes | Drywall Hides Pipes | Skyrunner |
| Drywall hides pipes | Drywall Not Hide Sticker And PlugSlug | Rafael Pierangeli |
| Duplicant editing | DGSM - Duplicants Generation Settings Manager | Ony |
| Entombed Duplicants step back | AI Improvements | Peter Han |
| Filterable auto-compost | Filterable Auto-Compost | Sanchozz |
| Food freshness | Waste Not, Want Not | Peter Han |
| Free items stuck in Neutronium | Bury Me Not! | Sgt_Imalas |
| Fuller supply trips | Efficient Supply | Peter Han |
| New colony: Geothermal Heat Pump story trait | Geothermal Story Trait | Sgt_Imalas |
| Geyser figures | Automatic Geyser Calculation | mesi |
| Grouped debris card | Better Info Cards | Aze |
| Hairstyle and Duplicant mods without Dupery | Dupery Fixed | Sgt_Imalas |
| Hide alerts (the Long Commutes part) | No 'Long Commutes' | Cairath |
| Higher sensor thresholds | No Sensor Limits | Peter Han |
| Incubator lullaby signal | Smart Egg Incubator | 菜刀轮椅杀人魔 |
| Instant door control | Customize Buildings (more capacity, less dupes) | Truinto |
| Instant switch toggle | Instant Switch Toggle | StuffyDoll |
| Instant tools in sandbox | Instant Sandbox | evan |
| Keep loads through short stops | No Drop | Ony |
| Material properties when choosing a material | Material Selection Properties | mesi |
| More room types | Rooms Expanded | pether.pg |
| More space POI information | Space POI Additional Info | That Arousing Platypus Elder God |
| Mute alerts by building type | Suppress Notifications | Aze |
| New colony | Cluster Generation Manager | Sgt_Imalas |
| Pip planting notice | Pip Planting Notification | Sgt_Imalas |
| Pip planting overlay | Pip Plant Overlay | Peter Han |
| Piped Soda Fountain | Piped Soda Fountain | cybran704 |
| Piped Super Computer | Piped Super Computer | Matze149 |
| Plan without materials | Plan Buildings Without Materials | Cairath |
| Printing Pod: refund on Reject All | Raincheck | Skyrunner |
| Queue for wash stations | Queue for Sinks | Peter Han |
| Rates per second and per cycle | Unified Rate Formatting | Sgt_Imalas |
| Real-time clock | Real Time Clock | nidaren |
| Rename asteroids | Rename Asteroids | asquared31415 |
| Replace power bridges | ReplaceWireBridges | yalpgg |
| Research queue | Research Queue | Peter Han |
| Rocket notices | Rocket Idle Notifier | Antisfera |
| Rotate buildings | Rotate Buildings | Xengulai |
| Sandbox can be locked again | Remove Sandbox Lock Mode | 蓝翡翠 |
| Sandbox tool additions | Sandbox Tools | Peter Han |
| Settings in the automation overlay | Better Automation Overlay | Aze |
| Show building ranges | Show Building Ranges | Peter Han |
| Skill queue | Skill Queue | Sgt_Imalas |
| Steel Ladder | Steel Ladder | Cairath |
| Supply buildings that are switched off | No Manual Delivery | Sanchozz |
| Sweep by type | Sweep By Type | Peter Han |
| Sweepy's Dock outputs | Sweepy Dock Output Ports | Yeetmaster |
| Wrangle and carry | Wrangle & Carry | Sanchozz |
| Zoom out further | Bigger Camera Zoom Out | Cairath |

The other features are our own ideas. PLib (Peter Han, MIT) is compiled in; its notice is in
`src/GravitasToolkit/THIRD-PARTY-NOTICES`.

## License

MIT with one added condition: a mod or other work that uses substantial parts of this code must credit
"Gravitas Toolkit by ozy-the-sysadmin, https://github.com/ozy-the-sysadmin/oni-gravitas-toolkit" where its users can
see it. The full text is in `LICENSE`.
