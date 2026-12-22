# Gravitas Toolkit documentation

Current information about the mod in this repository. Start with `CLAUDE.md`.

| File | Contents |
|---|---|
| [CLAUDE.md](CLAUDE.md) | How to create and edit features: layout, feature pattern, build, test, git, project rules, done checklist |
| [standard.md](standard.md) | How code, build, tests and UI should be; how to review them |
| [features.md](features.md) | Every feature: option id, what it does, default, restart, saved data, tests, test status |
| [extra-duplicants.md](extra-duplicants.md) | Extra Duplicants: hair art pipeline (Gemini sheets, PSD fitting, kanims), the two hair layers and their rules, personalities, save safety |
| [options-and-saves.md](options-and-saves.md) | Option life cycle, off = base game, keeping saved data while off, options file and its migration, options screen |
| [testing.md](testing.md) | The in-game harness in background mode, writing a test, test list, lessons learnt |
| [moono.md](moono.md) | Moono as a test bench: options used, differences from the original player, version in use, known issues |
| [ui-guidelines.md](ui-guidelines.md) | UI rules and patterns from the New colony and Duplicant windows |
| [translations.md](translations.md) | String table: how texts are organised and keyed, adding a text, making and testing a translation, the template |
| [new-colony.md](new-colony.md) | Design of the New colony window (`ClusterSetup`) |
| [space.md](space.md) | The sun, eclipses and solar flares: placement and light rules, run-time events, saves (`SpaceSun`, `SkyEvents`) |
| [duplicant-customiser.md](duplicant-customiser.md) | Design of the Duplicant customiser and Printing Pod options (`DupeGeneration`) |
| [blueprints.md](blueprints.md) | Design of Blueprints (capture, library, file format, placement) |
| [germ-difficulty.md](germ-difficulty.md) | The Germs world setting: levels, how a level is applied, saves (`GermDifficulty`) |
| [germs-absorbed.md](germs-absorbed.md) | Germs Absorbed and the Sickness diagnostic as built: intake, thresholds, clearance, UI, saves, tests (`GermsAbsorbed`) |
| [illness-stages.md](illness-stages.md) | Illness stages 2-4, death and after-effects of Germs Absorbed: ladder, stages per illness, symptoms, UI, saves, tests |
| [internal-contamination.md](internal-contamination.md) | Internal Contamination (radiation germs, Spaced Out): threshold, rads, treatment, Irradiated Marrow, UI, saves, tests |
| [dupe-life.md](dupe-life.md) | Dupe Life: ties, days, Fulfilment, Life tab, Colony life, planned events, shared bed, Game Table; options, saves, the standalone mod's saves (`DupeLife`) |
| [building-reworks.md](building-reworks.md) | The nine reworked buildings: base game, rework, numbers and measurements (`BuildingReworks*`) |
| [bionic-reactions.md](bionic-reactions.md) | Bionic stress and joy reactions (`BionicStressReactions`) |
| [steam-deck.md](steam-deck.md) | Design of the Steam Deck compact interface and controls page (`SteamDeck`) |
| [seasonal-content.md](seasonal-content.md) | Design of seasonal content: date windows, skins, artworks, decor buildings, Christmas pilot |
| [performance-monitor.md](performance-monitor.md) | Frame rate meter and Performance window (`PerfMonitor`) |
| [release-checklist.md](release-checklist.md) | What is left before publishing |

Elsewhere: `tools/README.md` (harness reference). The general ONI modding notes kept outside this repository hold game
internals and pitfalls; code comments do not cite them but state the fact itself.
