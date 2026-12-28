# Dupe Life

Duplicants form friendships, partnerships and rivalries from what already happens in the colony, and those ties change
where they like to be and feed their Fulfilment. Dupe Life adds nothing to the game's morale. Option `DupeLife`
(off by default, restart), code in `src/GravitasToolkit/Features/DupeLife/`. It was a standalone mod (staticID
`DupeLife`) before it moved here; see "Saves of the standalone mod" below.

## How it works

- Every pair of Duplicants has a **bond** from -100 to +100. It follows three things with a lag of about a cycle:
  a fixed **compatibility** (shared interests and a stable per-pair spread), today's **mood** from their chats (capped:
  chats alone never make a tie) and **memories** of moments that fade by 5 % a cycle.
- Moments come from the game: eating together, sharing a break, flying in the same rocket, a phone call (also between
  worlds), a balloon from a Balloon Artist, a thumbs-up at work, being woken by a sneeze or by someone climbing past a
  ladder bed, catching a Stinky Duplicant's smell, celebrating a print day. Chat lines set the mood; a disagreement
  weighs more between incompatible Duplicants. Rare events (a Banshee's wail, a Shocker's zap, a snore through a wall)
  are highlights: a log line and a small memory only.
- Ties form with hysteresis: friend at +45 (until +30), rival at -45 (until -30), best friend (one each) at +60 (until
  +45), partner (platonic, one each) at +70 (until +50). These are
  the Normal pace; `DupeLifeTiePace` Fast lowers them (41/27, 52/39, 60/43), Slow raises only where a tie forms (52, 70,
  82). `DupeLifePartners` off stops at best friends; `DupeLifeConflicts` sets how often rivals and arguments come.
- Events of a Duplicant's day: good company with a friend or partner on breaks and meals, friction with a rival,
  "Slept beside my partner" for partners asleep in the same room, missing a partner on another world, grief when a
  friend or partner dies, a print day once a year (`DupeLifeYearCycles`, 50 cycles by default).
- **Competition on existing buildings** (part of the ties, no morale): two Duplicants playing the Arcade Cabinet
  together play a match (winner weighted a little by Athletics); it strengthens the tie, or, taken badly (more often
  between low, falling or rival pairs and after a losing streak), weakens it. Pairs talking at a Water Cooler sometimes
  argue instead of chat, rarely between friends (`Social/Competition.cs`). Both show in Lately and the chronicle.
- **Game Table** (`Places/GameTable.cs`): a 4 x 2 recreation building (200 kg Lumber, Home Luxuries research, no
  power; counts for the Recreation Room), its own kanim (`anim/gametable/dupelife_gametable`). Two Duplicants on their
  break sit down with the Communal Dining Table's seated anims and play a board game for 30 s; a lone player waits 30 s
  and leaves. Both get "Played a board game" (Company, fills the Social need, counts as recreation), the winner
  (weighted by Learning) "Won a board game" (Discovery), the pair a small good memory, the chronicle a line.
- **Seats near friends** (`Social/Affinity.cs`): Duplicants walk up to 30 cells farther (best friends 40, partners 50)
  to relax or eat beside a friend, and up to 30 farther to keep away from a rival.
- **Shared Comfy Bed** (`Places/SharedBed*.cs`): a Comfy Bed has a second sleeper spot ("side B", its own prefab
  `DupeLife_SharedBedSide`) for its owner's partner, assigned from the bed's menu; never auto-assigned; a room with one
  shared bed is a Private Bedroom for both. **Partner bedroom**: a room with exactly two Comfy Beds owned by two
  partners counts as a Private Bedroom.
- A **Life** tab in a Duplicant's details panel: Morale & Fulfilment (the game's morale, the two tracks with their
  level, trend, perks and a waiting perk choice, today's gain, the last 20 cycles), Needs, Likes, Relationships and
  Lately.
- A **Colony life** screen in the top-right menu (with `PcHud` on, its own window: [pc-hud.md](pc-hud.md); both draw
  from `Ui/LifeBoard.cs` and `Events/EventPlan.cs`): figures (ties, lonely, cohesion, thriving, perks to choose), the
  tracks followed, the next 14 cycles (planned events, print days, anniversaries), who to keep an eye on, the standing
  orders and the chronicle; a Relationships page lists every tie.
- **Planned events** (`Events/`): click a cycle of the calendar to plan a party, a celebration (a Duplicant and their
  friends) or a dinner for two. A party needs a Recreation Room and a party cake: the cycle before, Klei's unused party
  cake (three tiers; five kinds: Mush, Berry, Dusk Cap, Frost, Bog Jelly) is baked in the room; on the day, guests on
  downtime chat and dance at party spots. Parties, celebrations and the regular party need the Frosty Planet Pack
  (Klei's cake is in its files; the mod ships one texture per kind, embedded in the DLL, `Features/DupeLife/art/`).
  Without it they are not offered; party plans in a save wait, inert. Standing orders: print days, partnership
  anniversary dinners, memorials at the grave, a regular party every 5 or 10 cycles. Guests get the game's own
  "Partied Hard" (less stress, no morale), at most once every 5 cycles. Nothing pops up.
- **A Duplicant's days** (`Life/`): each Duplicant records the day's good and bad events from the game (sleep, meals,
  rooms, recreation, chats, work, wet feet, popped eardrums...), each counting once a day. At each new cycle the day is
  scored (clamped to -3..+3) into a 20-cycle history. Favourite meal and pastime are learned from what they eat and use
  most; the bad event met on most days is their pet peeve and counts double.
- **Fulfilment**: each Duplicant follows two of six tracks (Craft, Comfort, Company, Discovery, Care, Expression), one
  led by work and one by lifestyle, fed by the day's events of that kind (work in one of their interests feeds the
  work track). Bad events, the pet peeve doubled, take half their value off the lifestyle track only: work
  satisfaction comes only from doing work they like. A track nothing fed loses 1 a day. At 33, 66 and 100 a perk choice waits (three cards, from the Life tab's gold row or
  the colony screen); a perk holds while the track stays within 5 of its level. Thriving (Fulfilment 50, until 40):
  learns 10 % faster, overjoyed more easily.
- **Social need**: chats, greetings, meals and breaks with others fill it, each cycle drains it. It feeds the Company
  track (no morale); "Lonely" shows after three cycles low.

Every number is in `Social/Tuning.cs`, `Social/Moments.cs`, `Life/LifeEvent.cs` and `Life/LifeRecord*.cs`.

### Tuning check (2026-12-15)

Transdimensional test colony (11 Duplicants, cycle 347, records fresh at load), about 9 cycles at speed 3 with the
game's time scale raised to 8 to save time.

- **Ties.** Before: compatibility `0.25 x shared interests - 0.25 + 0.35 x noise`, weight 20. Most pairs share no
  interest, so compatibility sat between -0.54 and +0.26 (mean -0.2). Pairs in daily contact reach about +30 from mood
  (up to 15-18) and memories (meal 6, break 8, thumbs-up 3-4, up to about 21), so the best bond was 37.7 and no tie
  formed in 9 cycles. After: no offset, noise 0.5, weight 40. Compatibility alone still makes no tie (at most
  40 x 0.75 = 30), but it picks which of the pairs in daily contact become friends: 3 friendships by cycle 356 (bonds
  54.6, 52.1, 42.0; best pair without a tie 42.8), lowest bond -12.3, no rival yet (rivals come from arguments over
  time).
- **Fulfilment.** Work in an interest was counted only when the work completed, and much of it never completes (dug
  tiles, building, harvests interrupted): it now counts when the work starts. It fed Craft whatever the Duplicant's
  work track; it now feeds the followed work track (picked from the interests). In that colony every Duplicant also
  gets the game's "Ugly" decor effect each night, so Dull surroundings is everyone's pet peeve; x2 and halved by the bad
  share it took 1 a day off both tracks, as much as a day of interest work brings. Owner's decision: bad events now
  count against the lifestyle track only. At cycle 356, before (all three changes absent): work tracks 0 for all 11,
  lifestyle tracks mean 12.4 (0 to 24.8), Fulfilment mean 4.4. After: work tracks mean 3.7, moving for 8 of 11 (up to
  9.5; interest work met on up to 8 of 9 days), lifestyle tracks mean 8.8 (0 to 22.5, run to run spread), Fulfilment
  mean 6.3. A Duplicant who rarely does work in an interest still sees the idle decay hold its work track near 0.

## Options

`DupeLife` (off, restart) and one sub-option per part, all on by default and all `[RestartRequired]`: `DupeLifeSocial`
(ties), `DupeLifeLifeTab`, `DupeLifeColonyLife`, `DupeLifeSharedBed`, `DupeLifeAffinity`, `DupeLifeFulfilment`,
`DupeLifeSocialNeed`, `DupeLifePartnerBedroom`, `DupeLifeParties`, `DupeLifeGameTable`, and `DupeLifeYearCycles`
(10-500, 50). `LifeOptions` snapshots the parts at load: a part runs while the feature is active, its option was on at
load and is on now. Turning a part off works at once (the Life tab and the Colony life button hide, the Game Table
leaves the build menu); turning one on needs a restart. Perks and Thriving already on a Duplicant, and a second
sleeper already in a shared bed, stay until the next restart. Affinity, the partner bed and bedroom, and planned
events need the ties.

## Saved data

| What | Where |
|---|---|
| `SocialLedger` (pairs, memories, chronicle), `LifePlanner` (plans, orders, bonus timers), `LifeColony` (perk settings) | the SaveGame object |
| `LifeRecord` (days, history, tracks, perks, likes, Social need) | each Duplicant and the stored-minion prefab (rocket crews) |
| `SharedBed` (side B's sleeper) | Comfy Beds |
| `DupeLife_GameTable`, `DupeLife_PartyCake`, `DupeLife_SharedBedSide` | buildings and objects of their own |

All are placed with `PrefabComponents.KeepIfSaved` in `KeepWhileOff`: off at load, a colony that never used Dupe Life
gets nothing, and one that did keeps its data inert. Effects, traits and tags are the mod's own ids. Without the mod
the game skips the unknown components; tables, cakes and side B disappear from the save (a cake's Mush Bars are lost).

### Saves of the standalone mod

The standalone mod's components were named `DupeLife.Social.SocialLedger` and so on; here they are
`GravitasToolkit.Features.DupeLife.*`. Keeping the old names was not possible: with both mods installed, two
assemblies would hold the same full type names and KSerialization would resolve them to either. `SaveAliases.cs`
maps the old names to the new types while loading (a prefix on `KSerialization.Manager.GetType` and a rename of the
component names `SaveLoadRoot` reads), only while the standalone mod is not enabled, so a colony played with the
standalone mod keeps its ties, records, plans, beds and tables. Prefab, effect, trait, tag and room ids are unchanged.
While the standalone mod is enabled, `DupeLife` stands down (`ConflictingMods`) and registers no prefab of its own.

## Tests

Acceptance specs `tools/acceptance/DupeLife*.feature` (Game Table, shared bed and partner bedroom, days and the Life
tab, saves and rocket trips, Fulfilment and perks, ties and seats near friends, matches and arguments, parties), steps
in `tools/acceptance/steps/GravitasAcceptance.cs`. The standalone mod's 14 scripted tests were not carried over.

## For the original player

The Life tab, the Colony life screen, the perk and plan windows, the Game Table's art and the party cake's look; hover
cards and real-mouse clicks in those windows.
