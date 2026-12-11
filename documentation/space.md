# Space: the sun, eclipses and solar flares

Spaced Out only. Two features, both off-effect free for a colony made without a star:

| Feature | Option | Code |
|---|---|---|
| The sun | `SpaceSun` | `Features/Space/SpaceSun.cs`, `SunEntity.cs`, `SpaceRules.cs`, `SpaceArt.cs`; New colony: `Ui/NcSpace.cs` and hooks in `Features/NewColony/` |
| Eclipses and solar flares | `SkyEvents` | `Features/Space/SkyEvents.cs`, schedules in `SpaceColonyData.cs` |

Texts: `SpaceText.cs` (string table key `SPACE`). Art: `src/GravitasToolkit/space/sun_<class>[_116|_32].png`, edits of
the game's own sun, shipped next to the DLL and loaded by `SpaceArt`.

## What the player sees

- **New colony, Space sheet** (toolbar star button after Content): four star tiles (None, Red dwarf ×0.75 light,
  Yellow ×1, Blue-white ×1.25); Eclipses and Solar flares (Off / Calm / Normal / Wild); Events start (After first launch,
  At once, At cycle n). OK is one undo step. None (the default) is the game's own colony.
- With a star: the sun on the centre hex of the New colony starmap (nothing can be placed there); asteroids re-placed by
  climate; the asteroid card shows lux, rads and the distance from the sun, and a Solar flares row (None / Mild / Strong,
  rolled from the distance unless chosen); the light chooser has one step slider each for light and radiation, and
  picking a step moves (and pins) the asteroid to the nearest hex at that distance.
- Warnings, never errors: a required world missing (band with "Add <name>"), a world placed against its climate (a frozen
  world near the sun, a hot one far away).
- In game: the sun on hex (0,0) of the starmap, revealed from the start; rockets path around it and cannot target it;
  every planetoid label carries a second line with its lux and rads (warm colour during a flare, "Eclipse" during one),
  and names stay visible zoomed out. The planetoid's panel (World traits) adds Eclipses (every n cycles), Next (in x
  cycles / Now / After the first launch) and Solar flares rows; light and radiation rows show the current values during
  an event. A notice stays up while an eclipse or a flare runs on a world with Duplicants.

## Rules

- **Distance share** `u` of a hex: the share of the map's area inside its distance from the sun, from 2 hexes (u = 0) to
  the rim (u = 1): `u = (d² − 2²) / (R² − 2²)`, `R` = radius − 1, `d` the hex distance (`SpaceRules.AreaShare`).
- **Light and radiation**: geometric from 120,000 down to 10,000 lux and from 500 down to 62 rads over `u`, times the
  star class, snapped (log scale) to the game's FIXEDTRAITS steps; radiation capped at 500. Written into each world at
  generation as its sunlight and cosmic radiation fixed traits, so the colony keeps them without the mod. The asteroid's
  own light setting is ignored while a star is on.
- **Placement** (`SpaceRules.Place`, run on every refresh of the setup): one random spot per equal-area distance band
  (the first and last bands a quarter wide; best of 16 candidates inside the band, far from those taken), sorted by
  distance; pinned asteroids take the spot of their own distance; the others, hottest first (`SpaceRules.HeatTable`, by
  world name), take the nearest spots. No exception for the start. Then points of interest over the free hexes by best
  candidate; the Temporal Tear where u ≥ 0.75.
- **Required worlds** with a star: Water, Superconductive (Niobium), Marshy and Tundra asteroids. A new random set keeps
  them; removing one gives the warning.
- **Radius**: at least 8 with 10 or more asteroids; turning a star on raises it and says so.

## Sky events

- Schedules follow from the colony's seed and each asteroid's hex (`SpaceColonyData`), so they are known in advance and
  shown in the panel. Nothing changes the worlds' stored values: `TimeOfDay.UpdateSunlightIntensity` is postfixed to
  multiply each world's current light and radiation by a factor (eclipse: light 0; flare: both × 1.5 or × 2 scaled by
  the level), and the sky tint of the world in view follows its light factor.
- Eclipses: every 36 / 24 / 15 cycles (Calm / Normal / Wild) ± 20 % per asteroid, lasting 0.12 / 0.2 / 0.3 cycle from
  30 % of the day. Light only; radiation stays.
- Flares: about every 40 (Mild) or 25 (Strong) cycles × 1.5 / 1 / 0.6, ± 15 %, a quarter cycle at a time of day drawn per
  flare. Nothing breaks.
- Start: after the first rocket leaves the ground (checked every 4 s), at once, or at a chosen cycle.

## Saves

- `SpaceColonyData` (a `KMonoBehaviour` on the SaveGame object, `PrefabComponents.KeepOnSaveGame`), added only when a
  colony is generated with a star: star, seed, settings, the cycle events started, asteroid hexes and flare levels.
- The sun entity is never saved: made on load, removed when the option goes off.
- Without the mod the colony loads and plays; the worlds keep their light and radiation; the centre hex is empty.

## Option off

- `SpaceSun` off: no Space sheet, no sun, plain labels, rockets may fly through the centre; worlds keep their light.
  On again: all of it comes back (live, no restart).
- `SkyEvents` off: every factor back to 1 within 4 s, notices removed. Turning `SpaceSun` off also stops the events.

## Art to request

The three sun pictures are the only new art. A starmap glow or corona around the sun, and a flare state of the sun
picture, would be Gemini edits of the same sun (none asked for yet; no rings around the sun, ever).

## Known gaps

- Rocket interiors keep the game's light (no events inside rockets).
- The sky darkening during an eclipse was not looked at on a surface in game yet.

# Space: discoveries, space traits and the cryo pod

Spaced Out only, colonies made with a star.

| Feature | Option | Code |
|---|---|---|
| Discoveries | `SpaceDiscoveries`, `SpaceDiscoveriesAmount`, `SpaceDiscoveriesCryoPod` | `Features/Space/SpaceDiscoveries.cs`, `SpaceDiscoveriesData.cs`, `SpaceMarker.cs`, `DiscoveryPlacement.cs`, `DiscoveryEvents.cs`, `DiscoveryRewards.cs`, `SpaceCrew.cs`, `SpaceCryoPod.cs` |
| Space traits and colony bonuses | `SpaceTraits` | `Features/Space/SpaceTraits.cs`, `SpaceTraitPatches.cs`, `SpaceBonuses.cs` |

Texts: `SpaceDiscoveriesText.cs` (`SPACE.DISCOVERIES`), `SpaceTraitsText.cs` (`SPACE.TRAITS`), `SpaceCryoPod.cs`
(`SPACE.CRYO_POD`).

## What the player sees

- A discovery hex shows nothing until it is fully revealed; then "Unknown signal" (a question mark) and a notice.
- A rocket in the hex identifies it (derelict ship or cryo pod art, name, a notice).
- A crewed rocket stopped there raises an event notice, again when its requirement becomes met; the starmap details
  panel has "Open event". The event says what it needs, how far along it is, and greys the option with the reason;
  "Let me think about it" leaves, nothing is ever lost.
- Requirements: bring 500 kg Steel in the cargo bays (used up), park 2 cycles, or a Duplicant aboard with a skill
  (Improved Construction II; Medicine Compounding for a cryo pod).
- Derelict rewards: a stash by tier (steel, metals, plastic, fullerene or niobium, data banks) left in the hex for the
  cargo bays, plus one of: a flight log (reveals the two farthest hidden discoveries), a space trait for a chosen crew
  member, a colony bonus, or a Vacillator recharge item.
- Cryo pod: wakes Orrin or Vesna (own looks, Ancient Knowledge, +5 every attribute, a space trait, 3 skill points),
  who joins the crew and the colony.

## Rules

- Placement once per colony, seeded: empty hexes not next to an asteroid, at least 2 from the centre; count by amount
  (4 / 7 / 10 on a 12-ring map, scaled by area); thirds by distance from the start are tiers 1-3; cryo pods (1, 2 on
  Many) on tier 2 or more; Vacillator recharges (1, 2 on Many) on the highest tiers.
- Checked every second: reveal, identification, parked time, crew aboard.
- Space traits: Star pilot +5 Piloting (Space navigation); Steady hands +20 % space harvesting; Void lungs -40 % oxygen
  inside rockets (not with Deeper Diver's Lungs); Lead-lined +25 % radiation resistance; Sun-hardened never sunburnt;
  Navigator +50 % telescope speed and the rocket's sight radius 3. Never in the Printing Pod or Vacillator pools.
- Colony bonuses: Star charts -10 % fuel per hex; Harvest techniques +10 % space harvesting; Survey data +1 telescope
  radius; Field resonance +10 % space POI recharge.

## Saves

- `SpaceDiscoveriesData` on the SaveGame object (`PrefabComponents.KeepOnSaveGame`), added the first time discoveries
  run in a colony with a star: the records (as JSON) and the bonuses. Markers are never saved.
- Woken Duplicants use mod personalities (`Core/ModPersonalitySaves.cs`): saved under a base-game stand-in, so without
  the mod they load and play under their name.
- Without the mod: loads and plays; stashes stay in the hexes; space traits do nothing.

## Option off

- `SpaceDiscoveries` off: markers and notices go, nothing new is placed; records stay and come back when on again.
  `SpaceDiscoveriesCryoPod` off hides cryo pods only.
- `SpaceTraits` off: traits and bonuses stay recorded but do nothing (live, no restart).

## Art to request

Derelict and cryo pod markers reuse the game's space POI stations; the events reuse the game's event pictures. Own
art (a derelict Gravitas ship in three states of wear, a drifting cryo pod) would be Gemini edits of
`gravitas_space_poi_kanim` stations.

## Known gaps

- The discovery log window (WP3) is not built: it needs a mock-up first.
- The amount is a mod option, not a Space-sheet setting.
- Cargo bays collect the stash only for the materials their filter allows (game behaviour).

# Space: wormholes, Probe the Tear and the colony ark

Spaced Out only, colonies made with a star.

| Feature | Option | Code |
|---|---|---|
| Wormholes | `Wormholes`; pairs on the New colony Space sheet | `Features/Space/Wormholes.cs`, `WormholeData.cs`, `WormholeMarker.cs`, `WormholeTeleport.cs`; `NewColony/Ui/NcSpace.cs` (row), `ColonySetup.cs`, `ColonyCode.cs` (`wh`) |
| Probe the Tear | `ProbeTheTear` | `Features/Space/ProbeTheTear.cs` (with `ProbeTheTearData`, `ProbeTheTearText`) |
| Colony ark | `SpaceArk` (needs `SpaceDiscoveries`) | `Features/Space/SpaceArk.cs`; hooks in `SpaceDiscoveries.cs`, `DiscoveryEvents.cs`, `SpaceMarker.cs` |

Texts: `WormholeText.cs` (`SPACE.WORMHOLES`), `SPACE.PROBE_THE_TEAR`, `SPACE.ARK`.

## What the player sees

- Space sheet: a "Wormholes" row (None / 1 / 2, default 1), only with a star; kept in colony codes.
- A wormhole shows as a silhouette when its hex is peeked, like a game POI, and in full once seen. Its panel says where
  it leads only after a rocket has gone through ("Leads to its white hole, 11 hexes from home"); until then
  "unknown" and how far home can be from the far side. Then a "Show white hole" button (and "Show wormhole" on the
  white hole) moves the starmap there.
- A rocket sent to a wormhole flies in like to any hex and comes out at once at the white hole; a notice "... came out
  of a white hole" selects it. A one-way trip stops there; a round trip flies home from there. Fuel is used only for
  the hexes flown.
- The white hole cannot be chosen as a destination ("Nothing can enter a white hole"); rockets path around both
  mouths. A rocket left at a white hole without fuel is stranded the game's normal way.
- Probe the Tear: once the Temporal Tear is open, a rocket stopped on it raises a notice; the event offers "Send it in
  (5 cycles)" or "Let me think about it" (the notice comes back). While held the rocket cannot move, shows "Lost in
  time: n cycles" and a notice that offers "Recall now" (nothing gained, may try again). After 5 cycles: 200 kg
  Fullerene and 50 Data Banks left in the hex for the cargo bays; each crew member (up to 3) gets a space trait they
  lack, else 20 Data Banks; a rare artifact (tier 4-5) appears in the cabin. Uncrewed: a missing colony bonus instead,
  else 50 Data Banks. Once per colony. The Tear's own "Enter" stays available.
- Colony ark: a discovery like a derelict, on the outer third of the map. Its event lists the seeds and eggs inside and
  needs a solid cargo bay aboard and the rocket parked 1 cycle; "Load the racks" leaves them in the hex for the cargo
  bays (their filter must allow seeds or eggs).

## Rules

- Wormholes: placed once per colony, seeded, on empty hexes not next to an asteroid, not on discoveries, at least the
  sun's inner distance from the centre. A wormhole is 3+ hexes from the start and 2+ from any other mouth; its white
  hole is at least half the radius from it, farther from the start than it, at most radius - 1 from the start, and 2+
  hexes from the rarest places (tier-3 discoveries, the Temporal Tear, radioactive and gilded fields).
- Every Clustercraft in flight that reaches a wormhole hex goes through (checked on location change and every second).
- Probe numbers (the balance pass the design asked for): 5 cycles away, crew must have food and oxygen for that time;
  rewards about one tier-3 derelict's worth, given once.
- Ark: up to 4 plant species (3 seeds each) and 2 critter species (2 eggs each), only species with no live plant,
  critter, seed or egg in the cluster at placement, only species of the colony's DLCs. If none are missing it holds
  50 Data Banks. Eggs in a cargo bay do not incubate and lose viability (about 10 cycles).

## Saves

- `WormholeData` and `ProbeTheTearData` on the SaveGame object (`PrefabComponents.KeepOnSaveGame`), added only in a
  colony that uses them; markers and the probe clock are never saved. The ark is a record in `SpaceDiscoveriesData`.
- Without the mod: loads and plays; a rocket at a white hole is an ordinary rocket in empty space; a held rocket is free.

## Option off

- `Wormholes` off: markers go, rockets no longer go through or path around; the pairs stay saved and return when on.
- `ProbeTheTear` off: a held rocket is released without reward; the offer is no longer made.
- `SpaceArk` off: the ark is hidden; its record stays.

## Art to request

Placeholders from the game: wormhole and white hole are the Temporal Tear's animation tinted blue / white; the ark
uses the space POI field art; the popups reuse `warpworldreveal_kanim` and `cryofriend_kanim` (the frosted vault shares the cryo pod picture). Own art (Gemini
edits): a wormhole swirl and a white-hole burst from `temporal_tear_kanim`, a Gravitas seed vault from
`gravitas_space_poi_kanim`.

## Known gaps

- The white hole's clearance from vaults (WP5) is not applied: vaults are not built.
- Cargo bays collect only when the hex's contents change while they are there, so set the filter before unloading
  the ark (game behaviour for every hex stash).
