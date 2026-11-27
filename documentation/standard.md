# The standard

How the code, build, tests and UI of this mod should be. Adapted from a personal standard for Go apps ("go-app"); the
spirit is kept, the Go and web specifics are translated to a C# game mod or dropped. When the code and this file
disagree, this file wins or this file changes. Reviews are made against it.

## Lenses

Unranked; most rules below apply one of them. Where two pull apart, use judgment.

- **Idiomatic.** Idiomatic C# for .NET Framework 4.8 and idiomatic ONI: use the game's own mechanisms the way the
  game's code does (components, state machines, `Subscribe` events, tags, chores, `LocString`, the game's widgets and
  prefabs). New code looks like a sibling of the rest: a reader should not be able to tell who wrote it.
- **Clear.** Optimise for the reader, human or model, starting cold. Names say what a thing is or does. Guard clauses,
  early returns, happy path un-indented. One unit does one thing, describable in a sentence. No hidden control flow.
  Clarity beats brevity and unmeasured speed.
- **Simple.** The smallest design that solves the real problem. No option, abstraction or interface "in case". Delete
  dead code, unused parameters and unused texts. A little repetition beats a clever abstraction.
- **Robust.** Fail closed: a patch whose target is missing marks its feature broken and the rest of the mod runs; an
  unexpected exception is caught at the patch boundary, logged once, and the game's own behaviour continues. Bound what
  grows: static lists of live objects are cleared on scene load, caches have a limit.
- **Configured once.** Every setting has one source (`Options`), a range checked at load (`[Limit]`), and a description
  saying its effect.
- **Private.** Never log, save or show personal data: user names, paths, platform ids.
- **Proportionate.** A rule earns its weight only where the problem can really occur. Over-applying a rule is itself a
  breach of "simple".

## What applies here

| Part | Needed when | Rules |
|---|---|---|
| Code | Always | [Code](#code) |
| One build | Always | [Build](#build) |
| Tests | A feature changes the game | [Tests](#tests), [testing.md](testing.md) |
| UI | A feature shows anything | [UI](#ui), [ui-guidelines.md](ui-guidelines.md) |
| Measuring | Code runs every frame or every sim tick, or a change claims a speed-up | [Measure](#measure-dont-guess) |
| Network API | Other programs call the mod | Never: the mod has none. The harness's HTTP API is a test tool only. |

## Code

- **Reuse before building**, in this order: the .NET base library, the game's own API, PLib (embedded), then a helper in
  `Core/`, written once and used everywhere. A concern written twice in the mod is a defect unless the reason is written
  down. Never hand-roll what the game already does (its tooltips, widgets, tools, notifications, chores).
- **Direct access over reflection.** The build publicizes the game's assemblies (Krafs.Publicizer): call private game
  members directly. Reflection only where direct access is impossible (other mods' types, members that differ between
  game builds), cached once, and its miss handled.
- **Errors handled once.** Catch at the patch or callback boundary with `Log.WarnOnce(key, e)`; never log and rethrow;
  never `Debug.LogError`.
- **Explicit.** State lives in the feature that owns it; no static constructor with side effects; no work at class load.
- **Every frame is precious.** No allocation, LINQ, string building or scan of all objects per frame or per sim tick.
  Use the game's events; update text only when its value changes.
- **Comments: default none.** One comment says one thing: what (a `///` summary for a type or member whose name cannot
  say it all: units, ownership, side effects, when it may fail), how (inside a method, above the block), or why (a
  constraint not visible in the code, e.g. a game quirk). Never restate the code or the name. **No history**: not what
  changed, not which bug it fixed, not which session or test found it; git holds that. No commented-out code. A `TODO`
  says the event that ends it ("remove when the game ships its own"). Comments cite only documents a reader of this
  repository can open.
- **Dependencies current.** Every change starts from current dependencies: NuGet packages, the .NET SDK used by
  `tools/`, PLib. Update them in their own commit, fixing what the update breaks in that commit. The game's assemblies
  follow the game build the mod targets.

## Build

- One command builds the mod: `dotnet build src/GravitasToolkit/GravitasToolkit.csproj -c Release`, the same on any
  machine with the game installed and the .NET SDK that `global.json` names (10). Deterministic, no local path in the
  output.
- 0 warnings, 0 errors, with the SDK's recommended analyzers on (`AnalysisLevel` `latest-recommended`). A warning is
  fixed, not suppressed; a suppression carries its reason. Rules that do not fit a game mod are off in
  `src/GravitasToolkit/.editorconfig`, each with its reason; the embedded PLib is not analysed.
- Generated files are committed (the translation template); build output is not.

## Tests

Same rule as the go-app standard: verify against the running program, never with unit tests on helpers.

- The running program is the game under Moono, driven by the harness (`tools/`). A test drives the game through what a
  player can do and asserts what the player or the game can observe. It survives a refactor of the feature's internals.
- A test exists where behaviour is central or easy to break (a feature's effect, saved data, option off, layout). No
  test that restates the implementation.
- Deterministic: fixed seeds and saves, no reliance on timing beyond what the harness waits for.
- A failure says what it got and what it wanted: `"slots: got 5, want 6"`, never `"wrong"`.

## UI

[ui-guidelines.md](ui-guidelines.md) holds the owner's rules; these are the general ones under them.

- **Reuse before you draw.** The game's own prefabs, widgets, fonts, sprites, tooltips and colours first (clone the
  game's element so it follows UI scale and theme); then the mod's shared kit (`Core/Ui/`, listed in
  [ui-guidelines.md](ui-guidelines.md)). A window's own files (`NcKit`, `DupeKit`, `BpUi`) hold only what that window
  alone draws. A second hand-drawn copy of a widget the kit already has is a defect.
- **Colours from one place.** No colour literal scattered in feature code: `UiPalette` (the game's own colours where it
  has them), or a named entry of the feature's palette for what only that feature draws.
- Each window does its one task clearly for someone who uses it often. One bold thing per view, usually the primary
  action or the number the player came for.
- None of the generated-UI tells: all-caps labels over every heading, numbered markers on things that are not steps,
  identical cards, an arrow on every button, animation that answers no action.
- Every view designs its states: empty, loading, error, success. An empty state says what to do next; an error says what
  broke and how to recover.
- Words: the game's own vocabulary; name things by what the player does; a button says what happens.
- Nothing moves on its own; one click target does one thing.
- A UI change is done when its screenshots were looked at (see the done list in [CLAUDE.md](CLAUDE.md)).

## Measure, don't guess

- Every number in a performance claim comes from a measurement: the performance monitor, the harness's timings, or
  a Moono profile. A cause not seen in a measurement is a hypothesis and is called one.
- A fix is proven by the same measurement before and after, at similar load. A gain that could not be measured is not
  claimed.

## Reviewing

1. Say in two lines what the reviewed part is and does.
2. Which parts of this standard apply, each with one line on why.
3. Each part against its section, then usage: dependencies behind their latest, anything hand-rolled that the game,
   .NET or a kit already does, any concern written twice, obsolete game APIs still called.
4. Report by part, most important first: what is fine (one line), the gaps (each with `file:line`, the rule, the
   change; a claim that something is unused carries its proof, the search over the whole repository), what does not
   apply. Then fix, a part at a time.
