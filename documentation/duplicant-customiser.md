# Duplicant customiser and Printing Pod options

Feature id `DupeGeneration` (card title "Duplicant editing and Printing Pod", category Duplicants, chip "Changes balance").
Code: `src/GravitasToolkit/Features/DupeGeneration/DupeGenerationFeature.cs` (hooks, pod options) and `Features/DupeGeneration/`
(`DupeModel.cs` points engine, `DupeCatalog.cs` game tables, `DupeSession.cs` undo/actions/rerolls and the trait roller,
`DupeGame.cs` read/write of the card, `DupeStartPoints.cs` the colony-start points rule, `DupeCarePackages.cs`, `DupeContract.cs` entry points (`DupeCustomiser`) and shared types, `Ui/` the windows).
Mock-up (local only, not committed): `_previews/dupes/customise/index.html`.

## Purpose

Let the player shape a Duplicant on its selection card (traits, interests, attribute levels, reactions, outfit, name)
without making it stronger than the game would have rolled it, unless they deliberately add points.
Plus small Printing Pod options: reroll, choose the care package, number of choices.

## Options

| Option | Default | What it does |
|---|---|---|
| `DupeGeneration` | At colony start only | Where cards get the gear: Never / At colony start only / At colony start and the Printing Pod |
| `DupeGenerationPoints` | off | Label "Duplicant editing: change points". Lets the editor raise the points, up to 40; with added points an attribute can reach 20 instead of 12 |
| `DupeGenerationStartPoints` | 8 | Label "Starting Duplicant points", 0-40. Colony-start Duplicants are built from this many points (below); 0 keeps the game's rolls. Only while `DupeGeneration` is not Never |
| `DupeGenerationCarePackages` | off | Care package cards get a chooser of every package the pod could offer now |
| `DupeGenerationPodReroll` | off | Pod cards get the colony-start reroll button and filters, and care packages a reroll |
| `DupeGenerationPodDuplicants` | 0 (game rule) | Duplicants per pod offer, 0-6; more than 4 cards are drawn smaller |
| `DupeGenerationPodCarePackages` | 0 (game rule) | Care packages per pod offer, 0-4; Duplicants come first within 6 cards |

The feature is wanted when any of these differs from "off" (`IsWanted`). No restart needed. Its patches are
installed at load and inert while it is off (project convention for options without `[RestartRequired]`).

## What the player sees

- Selection card (colony start; pod when allowed): a gear in the name bar in place of the game's pencil. The name
  itself is the rename control (dotted hairline underline; Enter or click away keeps, Esc reverts, empty refused).
  A "n pts" chip appears only when the points were changed. Everything else on the card is the game's.
- Editor window "CUSTOMIZE <NAME>": live card on the left (portrait in the chosen outfit with a "New look" dice in its
  top-right corner, interests, traits);
  Outfit / Stress Reaction / Overjoyed Response rows; Interests rows (icon, name, attribute, − value +, ✕);
  Traits rows with price pills; toolbar with undo/redo, "0 of 3 points left", "?" ledger, boxed Reroll;
  footer Reset / Cancel / OK.
- Choosers (traits, interests) dock inside the window: the chosen list stays on the left with n/8, Positive and
  Negative tabs, a filter that is always visible and focused, sort by type / A-Z / points. Back / OK are scoped to
  the chooser: Back reverts everything since it opened. Outfit, reactions, booster, bug and the ledger are anchored
  popovers.
- Bionic Duplicants: same window; a Bionic systems section with booster and bug (choosers where rerolls exist), no
  interests or points.
- Care package card (option on): a ▾ in its name bar opens a grouped, filterable list; one click picks and closes.

## The points model

Numbers checked against `DupeModel.cs` (`DupeRules`) and `DupeCatalog.cs`.

| Item | Points |
|---|---|
| Positive trait | costs its rarity (1-5) minus its statBonus; skill traits (statBonus −4) cost rarity + 4 (8-9) |
| Negative trait | gives its statBonus (0-5): the attribute points the game adds for it |
| Booster, bug, other | 0 |
| Interest base | free: +7 for one interest, +3 each for two, +1 each for three or more (`APTITUDE_ATTRIBUTE_BONUSES`) |
| Each level above the base | 1 |
| 4th / 5th / 6th interest | 2 / 3 / 4 extra (cumulative 2 / 5 / 9) |
| Each trait past the game's 4 | 1 (`TraitSurcharge`), shown inside the pill |

- Spent = trait prices + trait surcharge + levels above base + interest surcharge. Left = Budget − Spent.
- Budget = what the roll is worth: an untouched roll opens with 0 left. Rolls are the game's, except at colony start
  under the start points rule (next section).
- Limits: 8 traits, 6 interests (game rolls 1-3), budget 0-40 (`MaxPoints`), never below what is spent.
- Attribute cap: 12 (`APTITUDE_ATTRIBUTE_BONUSES[0] + HUGE_STATPOINT_BONUS`, vanilla's best starting level) while the
  budget equals the roll; 20 (`MAX_GAINED_ATTRIBUTE_LEVEL`) once points were added. An attribute at 20 never gains
  experience, so more points would be wasted.
- Adding an interest keeps every level; the new one starts at the new base and the others' lost base share is paid
  in points. Removing refunds and raises levels below the new base, remembering the raise so add/remove are exact
  inverses (also on an attribute two interests share).
- Every pill is the real change to "left" if clicked now. A refused action shows one line: "Needs 2 more points",
  "Max 12", "Not with Cooking", "Max 8 traits", "Every point is spent".
- Section rerolls (interests, traits, reactions, booster, bug) and the whole-Duplicant reroll exist only where the
  game's card reroll does: colony start, or the pod with `DupeGenerationPodReroll`. Trait reroll takes the best of 80
  game-like rolls by points without exceeding old traits + left. The outfit reroll and chooser exist everywhere.
- Reactions and outfits are free. Personality traits (congenital) are locked ("Comes with X").
- New look (the dice on the portrait, in the name bar when the card has no room for it; everywhere the editor opens, as
  it changes no stats): another personality, picked at random, each as likely, from those the game could give this card
  (same model, enabled, starting personalities at colony start and all at the pod, DLC active, not on another card nor,
  unless Bionic, a living Duplicant) with the same congenital trait as the current one (usually none; a different one
  would add or drop a trait). Kept: attributes, interests, traits, points, the chosen reactions, booster and bug. The name
  follows the personality unless the player renamed the Duplicant; the outfit follows it unless the player chose one
  other than the old personality's default. One undo step; Reset brings the rolled personality back. Disabled with a
  one-line reason when no personality fits. On OK the card's personality, name and gender keys and sticker are the new
  personality's; Apply takes the look from the personality, so the printed Duplicant is an ordinary one.
- Care package choice: exactly the game's eligible set at that moment (base or Spaced Out list + each active DLC's
  list, each entry's cycle / discovery / living-Bionic requirement). Quantity is the game's. Free pick, one per card.

## Colony start points

`DupeGenerationStartPoints` (default 8, 0 = off). Hook: a prefix on `CharacterContainer.GenerateCharacter` marks a
colony-start card, and a postfix on the `MinionStartingStats(List<Tag>, bool, ...)` constructor rebuilds each roll it
makes before the card draws it (first fill, the card's Reroll, the start screen's reroll-all); the customiser's whole
Duplicant reroll goes through `DupeGame.RollFor`, which applies the same rule. The Printing Pod and Bionic Duplicants
keep the game's rolls.

- Kept from the game's roll: personality, interests, reactions, locked traits (personality's own, the aquatic start's
  Basic Swimming, added before the rule so it is kept).
- Traits: 2 to 5 in all (uniform), the locked ones counted; the new ones are a random mix of positive and negative
  (none of either is possible), drawn by `DupeTraitRoller` the game's way (rarity deck and balance, starter-valid,
  exclusions with traits and interests, DLC, the interest filter's `ARCHETYPE_TRAIT_EXCLUSIONS`). The points keep
  every Duplicant at the same worth, whatever the mix.
- Left = points − every trait's price, locked ones included − the surcharge past 4 traits. A roll that would leave less than 0 is drawn again;
  of up to 100 rolls the first that fits wins, else the one that wastes fewest points.
- Left is spread one level at a time on random interests (`DupeRules.Spread`, as `GenerateAttributes` spreads a
  negative trait's points), up to 12. A single interest holds only 5 above its base of 7, so points that find no
  room are lost; the roll then reads as worth what it holds.
- The customiser reads the result as any roll: worth exactly the points, 0 left, Reset returns to it.
- The trait section reroll on such a card also rolls 2 to 5 traits in all, with its usual choice (closest to the old traits'
  points without exceeding them plus what is left). Interest reroll unchanged.

## Decisions and why

- Points are priced only from the game's own tables (rarity, statBonus, interest bonuses): no invented values.
  Common +3 traits cost 1 because Klei's rarity says so.
- Default stays near vanilla: an untouched Duplicant is exactly the game's, and without added points nothing exceeds
  vanilla's best (cap 12). The earlier ±2 random offset per roll was removed: rolls are pure vanilla.
- Adding points is the deliberate way beyond vanilla: ceiling 40 (enough to take three interests most of the way to
  20), attribute cap 20.
  owner: "change points" (the option's name; "add points" and "talent" were dropped)
- More than 4 traits is allowed because the owner asked for more traits; `Traits.Add` has no cap and the Neural
  Vacillator already adds traits to live Duplicants. The 1-point surcharge was dropped once and restored, always
  inside the pill, so no hidden rule.
- Care package chooser defaults off: the game rolls uniformly among eligible packages, so a pick is what patience
  gives, minus the wait.
- Starting Duplicants stay on the game's screens (not inside the New colony window): the game's generator does not
  work at the main menu (`Game.IsCorrectDlcActiveForCurrentSave` is false without a `Game`).
- Currency word is "points", never "skill" (the game's Skill Points mean something else).
- No floating notices, no ✕ on windows with Cancel/Back, no helper sentences; reasons are one-line hovers.

## Impossible or not done, and how it is handled

- The game's attribute swap for disabled chore groups (`MinionStartingStats` 502-538) is not applied to edited levels;
  read-back lifts interest levels below base and keeps the total, and an untouched card keeps the game's values.
- `ARCHETYPE_TRAIT_EXCLUSIONS` is a roll preference, not a rule: the trait roller follows it, editing does not.
- On an aquatic start the game inserts Basic Swimming after each reshuffle; it is read as locked, not charged.
- The game's card reroll always rolls a starter; at the pod the feature makes it roll a pod Duplicant, and calls the
  card's selection-limit handler after a reroll (the game otherwise leaves a plain select handler that hits a
  `Debug.LogError`). The care package card's reroll, never wired by the game, is wired and deselects first.
- Saves: an edit writes only the card's `MinionStartingStats` before the game's own `Apply`. The printed Duplicant is
  ordinary; nothing of the mod is saved and the colony loads without it.

## Known gaps

- Selection cards with 5-8 traits keep the game's layout and scroll (the mock-up's tightening is not built).
- "Comes with X" names the Duplicant's current name, not the personality.
- Popovers keep a ✕ (they have no Cancel).
- Swimming skill tile uses the skill group's attribute sprite.
- Bionic card trait order follows the roll.
- Pod choice counts and pod reroll: no result in the 2026-11-23 test notes; status unknown.

## Tests

Checked in game:

| Check | Covers |
|---|---|
| Editor | `all` (colony start, every editor control), `podall` (pod), `renameesc`, `pointsoff`, `editoff`, `cpoff` |
| Layout | `all`: baselines, nothing cut or outside, hairline underlines, font roles, trait tile grid |
| Spawn | `edit` → embark → `verify` (spawned = card, also after save/reload); `pod:<i>`; `cp` care-package pick + print + contents |

Status (test 1, 2026-11-23, 16 background launches under Moono): all pass. Editor 252/252;
layout 238/238 (latest) at UI scale 100 % and 135 %, 2560x1440, 1920x1080 and 1280x800; podall 176/176;
spawn 20/20 and 17/17 after save/reload; care-package pick printed the chosen package; options off restore the
game's cards. Not yet confirmed on the original player: look, fonts, tooltips and hover states, real mouse and
keyboard on the rename field (only the game's Esc path was simulated), hold-to-repeat steppers, cost of the live
outfit portraits on a slow machine.
