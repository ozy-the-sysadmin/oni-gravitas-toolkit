# Change notes waiting for the next release

Every change a player would notice adds one file here, in the same commit: `<option>.<topic>.<kind>.md`, holding one
line for players (more lines if it brings more than one thing). Plain wording, as on the Workshop page.

```
changes/RotateBuildings.more-buildings.new.md       Rotate and flip more buildings while placing them.
changes/PcHud+SteamDeck.menu.changed.md             The menu opens on the last page used.
changes/Darkness.default.default.md                 Darkness: now off by default.
changes/DraggableUI.gone.removed.md                 Movable windows: every window moves by its title now.
changes/whats-new.new.md                            The options window lists what each update changed.
```

- **option**: the property in `Core/Options.cs` the change is about, its feature's on/off option or one setting;
  several joined by `+`, the main one first. The options window's What's new tab lists the line on that feature's card
  and a click on it leads there. Leave the part out only when the change belongs to no option.
- **kind**: `new`, `changed`, `fixed`, `removed` (an option is gone: `Title it had: what does the job now`) or `default`
  (a changed default: listed under Changed, and shown only to players whose value differs, since nobody's value changes).

`CHANGELOG.md` keeps the options in a comment at the end of the line, which the Workshop note leaves out. Building
`tools/StringsTemplate` checks that each one exists.

One file per change, so agents working in parallel never conflict here. Internal changes (tests, docs, refactors) add
none. The release (the toolbox's `oni-publishing` script) gathers the notes into `CHANGELOG.md` and the Workshop change
note, deletes them, and picks the version: a minor step when a note is `new`, a patch step otherwise.
