# Change notes waiting for the next release

Every change a player would notice adds one file here, in the same commit: `<topic>.<kind>.md`, kind `new`, `changed`
or `fixed`, holding one line for players (more lines if it brings more than one thing). Plain wording, as on the
Workshop page.

```
changes/rotate-buildings.new.md     Rotate and flip more buildings while placing them.
changes/gym-tooltip.fixed.md        The Gym's exercise tooltip no longer shows the wrong shift.
```

One file per change, so agents working in parallel never conflict here. Internal changes (tests, docs, refactors) add
none. The release (the toolbox's `oni-publishing` script) gathers the notes into `CHANGELOG.md` and the Workshop change
note, deletes them, and picks the version: a minor step when a note is `new`, a patch step otherwise.
