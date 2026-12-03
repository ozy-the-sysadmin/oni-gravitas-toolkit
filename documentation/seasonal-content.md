# Seasonal content (design)

Status: Christmas pilot built and tested in game, all behind one option, "Holiday decorations" (`HolidayDecorations`):
the season check (`Features/Seasonal/Seasons.cs`), the Holiday Tree (`HolidayDecorations.cs`) and the bed and light
skins and snowman artworks (`SeasonalSkins.cs`, a helper whose patches the feature installs).

Around real-world holidays the colony gets themed content: building skins, decor, artworks and a few decor buildings.
Each piece belongs to a season and can only be placed or chosen while that season is on. Off season nothing new can
be placed, but whatever was built or skinned in season stays exactly as it was.

## Seasons

A season is a date window on the player's clock, checked when a picker or the build menu opens (no per-frame work).

| Season | Window | Notes |
|---|---|---|
| Christmas / winter | 1 Dec - 6 Jan | Pilot |
| Lunar New Year | New Year's day -7 to +15 | Date from `ChineseLunisolarCalendar` |
| Easter / spring | Easter Sunday -14 to +7 | Date from the Gregorian Easter computation |
| Halloween | 15 Oct - 7 Nov | |

Every season has an option "<Season>: all year" (off by default). On, that season's content is available every day.
Adding a season means: one window function, one "all year" option, its content list, its strings.

## Content types

| Type | How it enters the game | Off season |
|---|---|---|
| Building skin | `BuildingFacadeResource` added to `Db.Permits.BuildingFacades` for a vanilla building | Not offered in the skin panel, build menu or Copy Blueprint; placed skins stay |
| Decor as a skin | Same, on a vanilla decor building (ceiling light, flower pot, pedestal...) | Same |
| Artwork | `ArtableInfo` for a canvas or sculpture: an artist may pick it in season | Artists do not pick it; finished artworks stay |
| Decor building | New `BuildingDef` in the Furniture/Decor menu | Hidden from the build menu, not placeable; built ones stay and work |

Skins and artworks are permits: availability is the permit's `IsUnlocked()`, answered false off season. This check
runs before the All skins feature's answer, so All skins does not unlock a seasonal item off season (the per-season
"all year" option does). Our own Blueprints and Batch styles features must also not place a seasonal skin off season.

## Art

All art is Gemini edits of the game's own art (see the `oni-art` skill):

- **Skins** may change the building's shape, as Klei's own do; only where the Duplicant uses it stays put. Each skin
  is its own kanim with every anim name of the vanilla building (the game swaps the anim file and plays the same
  names), placed in anim units against the vanilla render; a static building needs one image per state.
- **Artworks** come in every quality the vanilla canvas or sculpture has (great, okay, ugly), one static image each,
  sized like the vanilla stage; all qualities of one artwork in one generation.
- **Decor buildings** get their own kanim. Every frame of an animation (the tree's light blinking) is drawn in one
  generation, on one sheet, so the frames match; an animated HTML preview is approved before it goes in.

## Saves and options

- One feature, `HolidayDecorations`, `[RestartRequired]` (new buildings). Off at load it installs only what keeps a
  save's content (`KeepWhileOff`): the decor building defs, Festive Spirit, and the skin and artwork permits.
  - Skins and artworks: the permits are added to the game's blueprint list (`Db.Initialize` prefix) whatever the
    option, so placed skins and artworks keep their look with it off; only `IsUnlocked` changes (false off or off
    season, checked after All skins), and the Supply Closet hides them then.
    Saved data: only the game's own `BuildingFacade.currentFacade` / artable stage id. Without the mod a skinned
    building shows its default look (the id stays, the skin comes back with the mod); an artwork's unknown stage is
    reset by the game to an unsculpted block (`Artable.OnDeserialized`, a warning, no error). Tested.
  - Decor buildings (`AddsBuildings`, `SavedWithColony`). Off at load: still registered through
    `KeepWhileOff()` so existing ones load, but never offered. A save must still load without the mod (to verify: the
    game skipping unknown prefabs).
- Balance: decor values in line with the vanilla building they resemble (a decor building near a Great sculpture).

## Christmas pilot

One item per content type, to prove the whole chain before making the full set:

| # | Type | Vanilla base | Idea |
|---|---|---|---|
| 1 | Building skin | Comfy Bed (`LuxuryBed`) | Gingerbread house, open at the front, red mattress inside |
| 2 | Decor as a skin | Ceiling Light (`CeilingLight`) | Bulb as a striped Christmas bauble (red and gold; glowing when lit) |
| 3 | Artwork | Ice Sculpture (`IceSculpture`) | Snowman: okay (arms, small hat) and ugly (squat pile) |
| 4 | Decor building | new, 2x3 | Holiday tree: a lit meeting spot where Duplicants chat in downtime |

Approved art (2026-12-02, chosen in the in-game mock-up): bed = Gemini variant B shifted 60 anim units right of the
bed's origin so the sleeper's head is inside the doorway (the art overhangs the 4-tile footprint by about a third of a tile
on the right, and is about 2.8 tiles tall); light = variant D; snowman okay = S3, ugly = S7. A skin may have any shape
as long as the surface the Duplicant lies on stays where the sleep animation puts it (the sleeper is drawn in front of
the bed, at the bed's origin).

The holiday tree (owner, 2026-12-02):

- A gathering point like the Printing Pod's when there is no Recreation room: the game's `SocialGatheringPoint`, up to
  four Duplicants chatting during downtime, two on each side (the game's `anim_generic_convo_kanim`). Works in any
  room; not a Recreation building.
- A conversation there gives `Festive Spirit`, as strong as the Water Cooler's `Socialized` (values to be read from
  the game's data), only when Duplicants actually talked.
- A light source like the Floor Lamp: 1000 lux, a 4-tile circle, `LIGHT_YELLOW`; 10 W. The light is steady (it counts
  for lit workspaces); only the bulbs twinkle, in three groups plus the star. Unpowered: bulbs dark, no light, nobody
  gathers; it stays as decoration.
- Placeable only in the season unless the `all year` option is on; built trees stay.
- Kanim `gt_holidaytree` (committed) is written by `tools/SeasonalArt/holiday_tree.py` from the local cut: symbols
  `tree` (the dim drawing), `bulbs_a/b/c`, `star`; anims `off`, `on` (198 frames, a 6.6 s loop: groups fade on 2.2,
  3.3 and 6.6 s rhythms, the star breathes), `place`, `ui`. The light's centre is the tree's right cell.
- Art: one of the game's own trees, never an Earth tree. Chosen: design C, a snow-capped Arbor Tree with string
  lights, baubles and a star. Approved 2026-12-03: it stands in the game's Flower Pot at the Flower Pot's own size
  (1.17 tiles wide), the tree enlarged so the whole is about 2.7 tiles wide and 4.4 tall. Gemini's drawn pots (rounded
  bottoms) were rejected; the shipped art is the owner's hand edit of the tree set in the Flower Pot. Twinkle: 24
  string-light bulbs in three groups plus the star; the baubles and the caps' paint marks do not light up.

The skins and artworks are written by `tools/SeasonalArt/skins.py` from the approved Gemini sheets (local art job):
`gt_xmas_bed` (one static `bed` symbol in every Comfy Bed anim), `gt_xmas_light` (`lit` in `on` and `ui`, `unlit` in
`off` and `place`), `gt_xmas_snowman` / `gt_xmas_snowpile` (one static symbol; anim `snowman` / `snowpile`, `ui`,
`place`). A Duplicant sleeps inside the gingerbread house's doorway, on its mattress (checked in game).

Later for Christmas: Mess Table (holiday cloth), Lamp (candy cane), Pneumatic Door (wreath), Water Cooler, Canvas
(holiday card), Sculpture (gingerbread house), a gift pile and a garland decor building.
