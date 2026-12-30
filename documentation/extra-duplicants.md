# Extra Duplicants

36 new Duplicants shipped with the mod, one per new hairstyle. Option `ExtraDuplicants`, on by default, live (no
restart). Code: `src/GravitasToolkit/Features/ExtraDuplicants/`; data: `src/GravitasToolkit/duplicants/extra_duplicants.json`
and the kanims in `src/GravitasToolkit/anim/gravitas/`; generator: `tools/HairKanim/`.

## What the player gets

- The Printing Pod, a new colony and the Duplicant browser can offer the 36 personalities (names, one-sentence bios in
  Klei's style, gender, personality type, stress and joy reactions, head/skin 1-5, eyes 1-6, mouth = head), each with its
  own hairstyle in its own colour.
- Faces follow Klei's own split: women always have eyes 2 or 4 (the lashed ones), men 1, 3, 5 or 6; long hair goes to
  women (the owner wants the game's stereotypes kept). A Duplicant already in a colony keeps the eyes it was printed with.
- Off: they are no longer offered (`Personality.Disabled`); Duplicants already in a colony keep their look.
- Everything is registered at every start (through `HairstyleContentLoader.LoadBuiltIn`, independent of
  `HairstyleContent` and of Dupery, which reads only files named `*personalities.json`), so a colony that has them loads.

## Two hair layers

The game draws a hairstyle as one symbol (`snapto_hair`, frames 0 front three-quarter, 1 back, 2 profile) over the head
and body, so long hair would cover the shirt in the front view. Each new hairstyle is therefore split:

| View (snapto_hair frame) | Game hair layer (`hair_gt_<style>`) | Second layer (`gt_hairlayer`, `HairLayer`) |
|---|---|---|
| Front (0) | hair over the head | the rest, **behind the whole body** |
| Back (1) | the whole hairstyle, drawn again over the torso (below) | hidden |
| Profile (2) | the whole hairstyle | hidden |

Layering rule: anything that must stay under a Duplicant standing in front belongs in the game's hair symbol. All
Duplicants sit at the same depth (`SceneLayer.Move`); each is its own anim batch, drawn at that depth plus
0.01 / (1 + batch id % 256) (`KAnimBatchManager.Render`), so which one is in front follows batch ids, and neighbours can
be as little as 1e-7 apart. A separate anim such as the second layer cannot be placed between two Duplicants: it is only
used behind, at +0.011 (past the largest batch offset, so behind its own body too), where it is behind every Duplicant,
which still looks right. In profile the hair symbol draws over the near arm, as the game's own hair does.

Long hair from behind: 99% of the game's back-view frames (17,663 of 17,859 in U60) draw the torso over the hair, which
cut every ponytail off at the collar. `HairBackOrder` adds five places to each of those frames, just above the shoulders
and torso, before the Duplicants' anim data goes to the graphics card (`KAnimBatchGroup`'s constructor): the hair, the hat
hair, and what the game draws over the hair (goggles and oxygen mask, hat, neck gear). Their pictures are empty; `HairLayer`
fills them on Duplicants wearing one of our hairstyles only, so everybody else looks as before. Being part of the
Duplicant's own frames, they sort with it among other Duplicants.

Frame 3: some anims (incapacitated, drowning, narcoleptic sleep, out of reach, the centrifuge, stickers; 64 in U60) ask
for snapto_hair frame 3, past the symbol's 3 frames; the GPU then draws the next symbol, `snapto_hair_always` frame 0,
which `MinionIdentity.OnSpawn` overrides with the hair symbol (and `snapto_hat_hair` with its hat version, both at
priority 1): the front of the hair. `HairLayer` treats frame 3 as the front view, and when a hairstyle is put on after
spawning it moves those two priority-1 overrides to it (`FollowHair`).

"Over the head" (front split, `PsdTool.OverHead`): a hair pixel on the head's outline dilated by 5 units (so the head's
own contour never shows between the parts; those pixels are in both parts), except in the middle of the face (the head
eroded by 12 units) below the mouth line (y 80 in hair space) when it is not an unbroken vertical run from the hair at
that line: a beard band goes behind, a lock falling over the face stays. In the PSDs the owner can override the split
per style ("Hair front (over body)" / "Hair front (behind body)").

`HairLayer` is an effect sprite on a `KBatchedAnimTracker` that follows `snapto_hair` (or `snapto_hat_hair` under a hat;
hidden when neither shows), plays `<style>_front` (`<style>_front_hat` under a hat) while snapto_hair shows frame 0 or 3 in the body's current frame (hidden
otherwise), behind the body. Known limits: the Printing Pod and new-colony cards (UI anims) get the layer as a UI anim beside the body, drawn before it in the canvas; other portraits in menus draw only the game layer (front part over the head), and the main menu and item-drop screen (`UIDupeRandomizer`) never pick these personalities, since they could not carry the behind-body part of the front view.

### Under a hat

The hat is drawn over `snapto_hat_hair`, in the same place, so a hat hides only the hair inside its crown. The hat
pictures (`hat_hair_gt_<style>` and the layer's `<style>_front_hat`) are the style's own art, cut by `HairKanim.cs`
(`HatCut`):

- The hat presses the hair in (`Pinch`): at the brim it is no wider than the narrowest hat, and it eases back to its own
  width below, so wide hair comes out from under the hat instead of ending in a flat shelf beside it. Only the outer
  part of each side moves; the face and the middle of a braid stay.
- Above the brim, hair stays only inside the zone that all of the game's closed hats cover (`HatLine`, measured on the 46
  of them; the game's own hat hair fills the same dome). That dome shows through the open hats (headband, research).
- Outside it, hair starts at the brim and widens on a slope (`ShoulderSlope`), so a ponytail or an afro comes out from
  under the hat. Everything below stays.
- The black contour is drawn again along the cut; small pieces the cut leaves loose (hairpin beads) go, before the width is measured.
- Front view: the hair inside the crown is all in the game's hat-hair symbol, and the layer has only what is below the
  brim, because an event popup draws the layer in front of the body.
- They are at half scale, or the atlas would double.

Seen in game and handled: a Duplicant whose hair comes from a mod kanim was not drawn after a paused load or print until
its symbol overrides were re-applied after the load (`HairLayer` re-applies them 3, 30, 90 and 240 frames after it
starts). The Bio tab reads `STRINGS.DUPLICANTS.PERSONALITIES.<ID>.DESC` from the string table, so the loader registers
every content personality's name and bio there (this also fixed other mods' Duplicants).

In a canvas the layer is the body's sibling. A UI anim that is turned off keeps its last picture on its canvas renderer, so
`HairLayer` clears it when the layer hides, and hides it when the body alone is turned off.

Each layer in a canvas needs a batch of its own (`SetBatchGroupOverride`): a canvas renderer draws the whole batch of
its anim, and up to 30 anims of one group share a batch, so in a list of Duplicants every row's hair was drawn again by
the rows after it, over the hats.

The second layer uses the Default material: an effect's own (Simple) shader ignores the highlight colour, so the
hair outside the head stayed dark while the Duplicant was selected or hovered. `HairLayer` copies the body's highlight,
tint and overlay colours while it is shown.

Faces: never give one of ours face or mouth 5. It is Jorge's, with his beard painted into the pictures: head_swap's
`headshape_005` (frames 1-3), `mouth_005` (frames 7, 12, 15, 16, 53) and `cheek_005`. Those that wore it have face 4; a
colony saved before gets it when it loads (`ExtraDuplicants`, before `MinionIdentity.OnSpawn`).

## Save safety

The game cannot spawn a Duplicant whose personality or hairstyle it does not know. Around every save
(`Core/ModPersonalitySaves.cs`, save bracket) each of these Duplicants (live or stored) is written as a base-game stand-in of
the same model and gender (fixed per personality) with that Duplicant's hairstyle, and its real identity goes into
`ExtraDuplicantIdentity` (declared optional on the Minion and StoredMinion prefabs). Loaded with the mod, the component
restores personality, name key and hair before anything spawns; without the mod the game skips it and the Duplicant is a
base-game one that keeps its name. Tested 2026-11-30: reload with the mod restores; load without the mod: 0 errors.

## Art pipeline

Local job folder (git-ignored): `_previews/art/hair-triples/`.

1. Gemini fills a template of triples (front, back, profile per hairstyle) on a darker-green Duplicant silhouette with
   the chin dashed (`make-long-triples.ps1`, `hair-long.png`); `oni-art cut` cuts it.
2. `fix-fringe.ps1`: the cutter's green-spill removal and Gemini's JPEG leave olive edge pixels; they take the colour of
   the nearest clean pixel.
3. The owner fits each kept hairstyle in a layered PSD (`make-psd.ps1`, `PsdTool.cs`): bald Duplicant in the three
   poses drawn in hair space, the game's own layering shown on top ("Body over hair", "In front of all hair"), a red
   guide of the climbing hands. `PsdTool.ReadBack` reads the hair layers back.
4. `layer-split.ps1` + `pad-fronts.ps1` make the front split; `recolor.ps1` makes palette colour variants (greyscale
   lightness mapped to 3 tones; accessories would need their own layer; colours are shelved except A3 blue, B6 black,
   E6 blonde).
5. `overview.html` and `personalities.html` preview everything animated from the game's exported frames.
6. `tools/HairKanim/hair-kanim.ps1 -Source _previews/art/hair-triples` writes the two kanims (style list and colour
   choices in `tools/HairKanim/hairstyles.json`).
   It also seals the cut between the two front parts: both fade out along it, so the background showed through as a
   thin line (Printing Pod cards, close zoom). The behind-body part is made opaque under the front part's pixels
   near it, and transparent pixels take their neighbours' colour (black ones darkened the edges when sampled).

### Catalog faces

The Duplicant catalog, the Skills and Jobs tables and other lists show a small front face per personality
(`Personality.GetMiniIcon`, sprite `dreamIcon_<Name>`). Ours are `src/GravitasToolkit/dreamicons/dreamicon_<id>.png`,
registered under that sprite name by the loader. Made in `_previews/art/dupe-icons/` (local): a game render of each
Duplicant's head, a blank front-facing catalog head drawn beside it in its skin colour, Gemini adds the simplified hair
(Klei's faces as a style-only reference; a render-to-face example sheet made it copy Klei's Duplicants), then cut and
placed like Klei's (`final.py`): 128x128 canvas, head 88 px wide, centred, chin 13 px above the bottom; hair that
would leave the canvas shrinks the whole face. The loader clamps the texture (a repeating edge bleeds onto the top). A new personality needs its face, or it shows the "unknown" icon.

## Follow-ups

- Personality names and bios are English only, in the JSON; translation keys could come from a `strings` table.
- The hair atlases (`gt_hair` 2048x4096, `gt_hairlayer` 2048x2048) are at 1 px per anim unit, hat pictures at 0.5; halving them (the game's own atlases are 0.5) would
  save memory.
- A hairdresser (change a Duplicant's hairstyle) and hair colour variants are ideas the owner raised, not built.
