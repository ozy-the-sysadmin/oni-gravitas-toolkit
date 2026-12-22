// Steps for what Duplicants and critters do over game time (tools/acceptance/): RefuelWhenDisabled, WrangleAndCarry,
// FallingSand, EfficientSupply, NoDrop, StuckRecovery, CrittersFallThroughOpenDoors, PipPlantNotice, IncubatorSignal,
// SuitTrashOutput, MiniPodDeconstruct, CritterInventory, WasteNot.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GravitasToolkit.Features;
using OniTests.Acceptance;
using UnityEngine;

namespace OniTests
{
    public static class BehaviourSpecsSteps
    {
        // ---------------------------------------------------------------- shared

        private static GameObject Named(string name) => ScenarioContext.Get(name);

        private static string NameOf(BuildingDef def) => "the " + Names.Plain(def.Name);

        private static string Show(Tag item) => item.ProperNameStripLink();

        private static GameObject Dupe() => Named("the Duplicant");

        /// <summary>What a Duplicant or critter is doing now: its errand's id, or "nothing".</summary>
        private static string Doing(GameObject go)
        {
            if (go == null) return "gone";
            ChoreDriver driver = go.GetComponent<ChoreDriver>();
            Chore chore = driver != null ? driver.GetCurrentChore() : null;
            return chore == null ? "nothing" : chore.choreType.Id;
        }

        /// <summary>Lab-relative "x, y" of an object or a cell.</summary>
        private static string Where(int cell)
        {
            int x, y;
            Grid.CellToXY(cell, out x, out y);
            return "x " + (x - Lab.X0) + ", y " + (y - Lab.Y0);
        }

        private static string Where(GameObject go) => go == null ? "nowhere (gone)" : Where(Grid.PosToCell(go));

        private static string DupeDoing() => "the Duplicant does " + Doing(Dupe()) + " at " + Where(Dupe());

        private static bool InRect(int cell, int x0, int y0, int w, int h)
        {
            int x, y;
            Grid.CellToXY(cell, out x, out y);
            return x >= x0 && x < x0 + w && y >= y0 && y < y0 + h;
        }

        private static bool InLab(int cell) => InRect(cell, Lab.X0, Lab.Y0, Lab.W, Lab.H);

        /// <summary>After the scenario, every object of this prefab inside this lab goes (a critter that moved, a plant a Pip made).</summary>
        private static void RemoveFromLabAfter(Tag prefab)
        {
            int x0 = Lab.X0, y0 = Lab.Y0, w = Lab.W, h = Lab.H, world = Lab.World;
            ScenarioContext.OnCleanup(() =>
            {
                foreach (GameObject go in Kit.Find(prefab.Name, world))
                    if (go != null && InRect(Grid.PosToCell(go), x0, y0, w, h)) Util.KDestroyGameObject(go);
            });
        }

        /// <summary>Loose (not stored, not carried) items of this kind in the lab.</summary>
        private static List<Pickupable> LooseInLab(Tag prefab) =>
            Components.Pickupables.Items.Where(p => p != null && p.storage == null && p.KPrefabID != null && p.KPrefabID.PrefabTag == prefab
                && InLab(Grid.PosToCell(p))).ToList();

        private static float Carried(GameObject dupe, Tag tag) => dupe.GetComponents<Storage>().Sum(s => s.GetMassAvailable(tag));

        private static GameObject SpawnCritter(Tag critter, int cell)
        {
            GameObject go = TestLab.Spawn(critter.Name, cell, Grid.SceneLayer.Creatures);
            ScenarioContext.Add("the " + Show(critter), go);
            RemoveFromLabAfter(critter);
            return go;
        }

        // ---------------------------------------------------------------- RefuelWhenDisabled

        /// <summary>What a Signal Switch set to red on the building's automation input does (LogicOperationalController).</summary>
        [When("a red automation signal switches the {building} off")]
        public static IEnumerator RedSignalSwitchesOff(BuildingDef def)
        {
            GameObject go = Named(NameOf(def));
            LogicOperationalController controller = Expect.NotNull(go.GetComponent<LogicOperationalController>(), "an automation input on the " + Names.Plain(def.Name));
            controller.unNetworkedValue = 0;
            go.GetComponent<Operational>().SetFlag(LogicOperationalController.LogicOperationalFlag, false);
            yield return Kit.Frames(2);
            Expect.That(!go.GetComponent<Operational>().IsOperational, "the " + Names.Plain(def.Name) + " still runs");
        }

        [Then("Duplicants bring {element} to the switched-off {building} within {int} minute(s)")]
        public static IEnumerator BringToSwitchedOff(Element element, BuildingDef def, int minutes)
        {
            GameObject go = Named(NameOf(def));
            Storage storage = go.GetComponent<Storage>();
            Operational op = go.GetComponent<Operational>();
            ManualDeliveryKG delivery = go.GetComponent<ManualDeliveryKG>();
            yield return Wait.GameTime(minutes * 60f, () => storage.GetMassAvailable(element.tag) > 0f,
                () => "the " + Names.Plain(def.Name) + " holds no " + Names.Plain(element.name) + " (it is " + (op.IsOperational ? "running" : "switched off")
                    + "; its delivery request is " + (delivery == null ? "missing" : delivery.IsPaused ? "paused" : "open") + "); " + DupeDoing());
            Expect.That(!op.IsOperational, "the " + Names.Plain(def.Name) + " was switched on again while it was being supplied");
        }

        // ---------------------------------------------------------------- WrangleAndCarry

        [Given("a wild {item} in the lab")]
        public static IEnumerator WildCritter(Tag critter)
        {
            ScenarioContext.SetupOnly("placing a critter");
            Expect.That(Assets.GetPrefab(critter).GetComponent<CreatureBrain>() != null, Show(critter) + " is not a critter");
            SpawnCritter(critter, Lab.NextFloorCell(1));
            yield return Kit.Frames(5);
        }

        [Given("the Duplicant is a Critter Rancher")]
        public static void IsRancher()
        {
            ScenarioContext.SetupOnly("giving a skill");
            MinionResume resume = Dupe().GetComponent<MinionResume>();
            resume.GrantSkill(Db.Get().Skills.Ranching1.Id);
            Expect.That(resume.HasPerk(Db.Get().SkillPerks.CanWrangleCreatures), "the Duplicant still cannot wrangle");
        }

        /// <summary>The drop-off's critter list in its side screen (a TreeFilterable).</summary>
        [Given("the Critter Drop-Off takes {item}")]
        public static void DropOffTakes(Tag critter)
        {
            ScenarioContext.SetupOnly("setting a drop-off");
            TreeFilterable filter = Expect.NotNull(Named("the Critter Drop-Off").GetComponent<TreeFilterable>(), "a critter list on the Critter Drop-Off");
            filter.UpdateFilters(new HashSet<Tag> { critter });
        }

        /// <summary>The wrangle tool on the critter (CaptureTool marks it as its user-menu button does).</summary>
        [When("the player marks the {item} for wrangling")]
        public static IEnumerator MarkForWrangling(Tag critter)
        {
            Capturable capturable = Expect.NotNull(Named("the " + Show(critter)).GetComponent<Capturable>(), Show(critter) + " that can be wrangled");
            Expect.That(capturable.IsCapturable(), "the " + Show(critter) + " cannot be wrangled now");
            capturable.MarkForCapture(true);
            yield return Kit.Frames(2);
        }

        /// <summary>
        /// The wrangler's first errand after the critter is bagged (passing moments of idling aside) is the drop-off's
        /// critter delivery. Without the feature the critter is not deliverable yet when the wrangler looks for work, so
        /// the wrangler starts something else first (the lab offers a storage errand for that).
        /// </summary>
        [Then("the Duplicant carries the {item} to the Critter Drop-Off right after wrangling it, within {int} seconds")]
        public static IEnumerator CarriesRightAfterWrangling(Tag item, int seconds)
        {
            GameObject critter = Named("the " + Show(item));
            GameObject dupe = Dupe();
            ChoreDriver driver = dupe.GetComponent<ChoreDriver>();
            ChoreType capture = Db.Get().ChoreTypes.Capture, fetch = Db.Get().ChoreTypes.CreatureFetch;
            bool wrangled = false;
            string first = null;
            yield return Wait.GameTime(seconds, () =>
            {
                if (!wrangled)
                {
                    if (critter == null || !critter.HasTag(GameTags.Creatures.Bagged)) return false;
                    wrangled = true;
                }
                Chore chore = driver.GetCurrentChore();
                if (first == null && chore != null && !(chore is IdleChore) && chore.choreType != capture) first = chore.choreType.Id;
                return first != null;
            }, () => wrangled
                ? "the " + Show(item) + " was wrangled but the Duplicant took no errand after it (" + DupeDoing() + ")"
                : "the " + Show(item) + " was not wrangled (it is at " + Where(critter) + "); " + DupeDoing());
            Expect.That(first == fetch.Id, "after wrangling the " + Show(item) + ", the Duplicant started " + first + " first instead of carrying it to the Critter Drop-Off (the "
                + Show(item) + " is at " + Where(critter) + ")");
        }

        // ---------------------------------------------------------------- FallingSand

        private static int Block() =>
            ScenarioContext.Values.TryGetValue("the block", out object c) ? (int)c : throw new Exception("no block: \"Given a block of <element> in the lab\" first");

        /// <summary>
        /// One cell of the element on the floor's second row, with an empty cell under it: what rests on it falls past the dug
        /// cell. (Material that falls into the dug cell itself the game handles: its dig order waits for it.)
        /// </summary>
        [Given("a block of {element} one cell above the lab floor")]
        public static IEnumerator HangingBlock(Element element)
        {
            ScenarioContext.SetupOnly("placing a block of " + element.name);
            int cell = Grid.CellAbove(Lab.NextFloorCell(1));
            SimMessages.ReplaceAndDisplaceElement(cell, element.id, CellEventLogger.Instance.SandBoxTool, 1000f, 293f);
            ScenarioContext.Values["the block"] = cell;
            yield return Wait.Until(() => Grid.Element[cell].id == element.id, 10f, "the block of " + Names.Plain(element.name));
        }

        [Given("a block of {element} on top of the block")]
        public static IEnumerator BlockOnTop(Element element)
        {
            ScenarioContext.SetupOnly("placing a block of " + element.name);
            int cell = Grid.CellAbove(Block());
            SimMessages.ReplaceAndDisplaceElement(cell, element.id, CellEventLogger.Instance.SandBoxTool, 1000f, 293f);
            yield return Wait.Until(() => Grid.Element[cell].id == element.id, 10f, "the block of " + Names.Plain(element.name) + " on top of the block");
        }

        /// <summary>
        /// The material above the dug block falls and lands in the block's column, at or below the block; that cell must then
        /// get a dig order (or be dug out already).
        /// </summary>
        [Then("the {element} that falls is marked for digging where it lands within {int} seconds")]
        public static IEnumerator FallenIsMarked(Element element, int seconds)
        {
            int block = Block();
            var column = new List<int>();
            for (int c = block; InLab(c) && Grid.CellToXY(c).y > Lab.Y0; c = Grid.CellBelow(c)) column.Add(c);
            int landed = -1;
            yield return Wait.GameTime(seconds, () =>
            {
                if (landed < 0)
                {
                    if (Grid.Solid[block] && Grid.Element[block].id != element.id) return false;   // not dug yet
                    foreach (int c in column)
                        if (Grid.Solid[c] && Grid.Element[c].id == element.id) { landed = c; break; }
                    if (landed < 0) return false;
                }
                return Grid.Objects[landed, (int)ObjectLayer.DigPlacer] != null || !Grid.Solid[landed];
            }, () => landed >= 0
                ? "the " + Names.Plain(element.name) + " landed at " + Where(landed) + " and has no dig order; " + DupeDoing()
                : "no " + Names.Plain(element.name) + " landed under the dug block at " + Where(block) + " (it holds " + Names.Plain(Grid.Element[block].name) + "); " + DupeDoing());
        }

        // ---------------------------------------------------------------- EfficientSupply

        /// <summary>Stacks along the floor from the right end, 5 cells apart: further apart than the game's own 3-cell gathering box.</summary>
        [Given("{int} stacks of {float} kg of {element} lie 5 cells apart across the lab")]
        public static IEnumerator StacksApart(int n, float kg, Element element)
        {
            ScenarioContext.SetupOnly("spawning " + element.name);
            for (int i = 0; i < n; i++)
            {
                int x = Lab.W - 3 - 5 * i;
                if (x < 2) throw new Exception("the lab is too narrow for " + n + " stacks: make it wider");
                GameObject go = element.substance.SpawnResource(Grid.CellToPosCCC(Lab.Cell(x, 1), Grid.SceneLayer.Ore), kg, 293f, byte.MaxValue, 0, prevent_merge: true);
                ScenarioContext.Add("the " + Names.Plain(element.name) + " stack " + (i + 1), go);
            }
            ScenarioContext.Values["the stacks' total"] = n * kg;
            yield return Kit.Frames(3);
        }

        [Then("the Duplicant carries all the {element} to the Storage Bin in one trip within {int} seconds")]
        public static IEnumerator AllInOneTrip(Element element, int seconds)
        {
            float total = ScenarioContext.Values.TryGetValue("the stacks' total", out object t) ? (float)t : throw new Exception("no stacks: \"Given <n> stacks of ...\" first");
            GameObject dupe = Dupe();
            Storage bin = Named("the Storage Bin").GetComponent<Storage>();
            float most = 0f;
            yield return Wait.GameTime(seconds, () =>
            {
                most = Mathf.Max(most, Carried(dupe, element.tag));
                return most >= total * 0.95f;
            }, () => "the most the Duplicant carried at once was " + most.ToString("0.#") + " of " + total.ToString("0.#") + " kg of " + Names.Plain(element.name)
                + "; the Storage Bin holds " + bin.GetMassAvailable(element.tag).ToString("0.#") + " kg; " + DupeDoing());
        }

        // ---------------------------------------------------------------- NoDrop

        [Given("{float} kg of {element} lie at the right end of the lab")]
        public static IEnumerator AtRightEnd(float kg, Element element)
        {
            ScenarioContext.SetupOnly("spawning " + element.name);
            GameObject go = element.substance.SpawnResource(Grid.CellToPosCCC(Lab.Cell(Lab.W - 3, 1), Grid.SceneLayer.Ore), kg, 293f, byte.MaxValue, 0, prevent_merge: true);
            ScenarioContext.Add("the " + Names.Plain(element.name), go);
            yield return Kit.Frames(3);
        }

        /// <summary>
        /// Once the Duplicant has the material in hand, its breath drops below the point where it goes to catch it (BreathMonitor
        /// RETREAT_AMOUNT): the game's "recover breath" errand, one of the short interruptions, then cuts the delivery short.
        /// </summary>
        [When("the Duplicant runs short of breath while carrying the {element}")]
        public static IEnumerator ShortOfBreath(Element element)
        {
            GameObject dupe = Dupe();
            yield return Wait.GameTime(120f, () => Carried(dupe, element.tag) > 0f, () => "the Duplicant never picked up the " + Names.Plain(element.name) + "; " + DupeDoing());
            ScenarioContext.Values["carried kg"] = Carried(dupe, element.tag);
            ScenarioContext.Values["loose kg"] = LooseInLab(element.tag).Sum(p => p.TotalAmount);
            Db.Get().Amounts.Breath.Lookup(dupe).SetValue(TUNING.DUPLICANTSTATS.STANDARD.Breath.RETREAT_AMOUNT * 0.5f);
            yield return Kit.Frames(1);
        }

        [Then("the Duplicant delivers the {element} to the Storage Bin without dropping it within {int} seconds")]
        public static IEnumerator DeliversWithoutDropping(Element element, int seconds)
        {
            GameObject dupe = Dupe();
            Storage bin = Named("the Storage Bin").GetComponent<Storage>();
            float carried = (float)ScenarioContext.Values["carried kg"], looseBefore = (float)ScenarioContext.Values["loose kg"];
            bool recovered = false;
            string dropped = null;
            ChoreType recover = Db.Get().ChoreTypes.RecoverBreath;
            yield return Wait.GameTime(seconds, () =>
            {
                Chore chore = dupe.GetComponent<ChoreDriver>().GetCurrentChore();
                recovered |= chore != null && chore.choreType == recover;
                List<Pickupable> loose = LooseInLab(element.tag);
                if (loose.Sum(p => p.TotalAmount) > looseBefore + 0.5f)
                {
                    Pickupable p = loose.OrderByDescending(l => l.TotalAmount).First();
                    dropped = p.TotalAmount.ToString("0.#") + " kg at " + Where(p.gameObject) + " while doing " + Doing(dupe);
                    return true;
                }
                return bin.GetMassAvailable(element.tag) >= carried - 0.5f;
            }, () => "the Storage Bin holds " + bin.GetMassAvailable(element.tag).ToString("0.#") + " of the " + carried.ToString("0.#") + " kg carried; the Duplicant has "
                + Carried(dupe, element.tag).ToString("0.#") + " kg in hand" + (recovered ? "" : " and never stopped to catch its breath") + "; " + DupeDoing());
            Expect.That(dropped == null, "the Duplicant dropped " + Names.Plain(element.name) + ": " + dropped);
            Expect.That(recovered, "the Duplicant delivered without stopping to catch its breath, so the interruption was not tested");
        }

        // ---------------------------------------------------------------- StuckRecovery

        /// <summary>A Move To order (MoveToLocationMonitor, as the player's Move To tool gives it) from the right end to the middle.</summary>
        [Given("the Duplicant has just walked from the right end of the lab to its middle")]
        public static IEnumerator WalkedToMiddle()
        {
            ScenarioContext.SetupOnly("walking a Duplicant");
            GameObject dupe = Dupe();
            Navigator nav = dupe.GetComponent<Navigator>();
            int target = Lab.Cell(Lab.W / 2 - 2, 1);
            Expect.NotNull(dupe.GetSMI<MoveToLocationMonitor.Instance>(), "a Move To order for the Duplicant").MoveToLocation(target);
            yield return Wait.GameTime(60f, () => Grid.PosToCell(dupe) == target && !nav.IsMoving(), () => "the Duplicant did not get to the middle; " + DupeDoing());
        }

        /// <summary>Sand fills the Duplicant's cell and the two cells behind it, two cells high, as a cave-in does.</summary>
        [When("sand buries the Duplicant and the two cells behind it")]
        public static IEnumerator SandBuries()
        {
            GameObject dupe = Dupe();
            int cell = Grid.PosToCell(dupe);
            int back = dupe.GetComponent<Facing>().GetFacing() ? 1 : -1;   // facing left: behind is to the right
            var buried = new List<int>();
            for (int i = 0; i <= 2; i++)
            {
                int c = Grid.OffsetCell(cell, new CellOffset(i * back, 0));
                buried.Add(c);
                buried.Add(Grid.CellAbove(c));
            }
            foreach (int c in buried) SimMessages.ReplaceAndDisplaceElement(c, SimHashes.Sand, CellEventLogger.Instance.SandBoxTool, 500f, 293f);
            ScenarioContext.Values["buried cells"] = buried;
            ScenarioContext.Values["buried at"] = cell;
            ScenarioContext.Values["behind"] = back;
            yield return Kit.Frames(2);
        }

        /// <summary>The spot it stood on three cells back (the first open one it walked through), not the open cell in front of it.</summary>
        [Then("the Duplicant steps back to where it walked a moment ago within {int} seconds")]
        public static IEnumerator StepsBack(int seconds)
        {
            GameObject dupe = Dupe();
            var buried = (List<int>)ScenarioContext.Values["buried cells"];
            int at = (int)ScenarioContext.Values["buried at"], back = (int)ScenarioContext.Values["behind"];
            bool covered = false;
            yield return Wait.GameTime(seconds, () =>
            {
                covered |= buried.All(c => Grid.Solid[c]);
                return covered && !buried.Contains(Grid.PosToCell(dupe));
            }, () => covered ? "the Duplicant is still entombed at " + Where(dupe) + "; " + DupeDoing()
                : "the sand never filled the cells (the Duplicant's cell holds " + Names.Plain(Grid.Element[at].name) + ")");
            int ax, ay, dx, dy;
            Grid.CellToXY(at, out ax, out ay);
            Grid.CellToXY(Grid.PosToCell(dupe), out dx, out dy);
            int stepped = (dx - ax) * back;
            Expect.That(stepped >= 3, "the Duplicant was moved to " + Where(dupe) + ", " + (stepped < 0 ? "in front of where it was buried" : "into the sand")
                + ", not back to " + Where(Grid.OffsetCell(at, new CellOffset(3 * back, 0))) + " where it walked");
        }

        // ---------------------------------------------------------------- CrittersFallThroughOpenDoors

        private static int TopCell(GameObject building)
        {
            int top = Grid.PosToCell(building);
            foreach (int c in building.GetComponent<Building>().PlacementCells)
                if (Grid.CellToXY(c).y > Grid.CellToXY(top).y) top = c;
            return top;
        }

        /// <summary>
        /// The critter on the cell above the building, in a shaft of granite up to the lab's ceiling: a walker on top of a
        /// 1-wide door otherwise walks off its edge, or, once the door is no longer ground, takes the game's escape jump up to
        /// two cells onto whatever is beside it (WalkerNavGrid1x1's Floor (1, 2) transition). The only way down is the door.
        /// </summary>
        [Given("a {item} is penned in on top of the {building}")]
        public static IEnumerator PennedOnTop(Tag critter, BuildingDef def)
        {
            ScenarioContext.SetupOnly("placing a critter");
            int above = Grid.CellAbove(TopCell(Named(NameOf(def))));
            var pen = new List<int>();
            int ceiling = Lab.Y0 + Lab.H - 1;
            foreach (int side in new[] { Grid.CellLeft(above), Grid.CellRight(above) })
                for (int c = side; Grid.CellToXY(c).y < ceiling; c = Grid.CellAbove(c)) pen.Add(c);
            foreach (int c in pen) SimMessages.ReplaceAndDisplaceElement(c, SimHashes.Granite, CellEventLogger.Instance.SandBoxTool, 1000f, 293f);
            yield return Wait.Until(() => pen.All(c => Grid.Solid[c]), 10f, "the granite beside the cell above the " + Names.Plain(def.Name));
            SpawnCritter(critter, above);
            yield return Kit.Frames(10);
        }

        /// <summary>
        /// The door's Open button in its side screen (Door.QueueStateChange). The change is not applied at once: it makes a
        /// Toggle errand at the door, and the door is Open once a Duplicant has done it.
        /// </summary>
        [When("the player sets the {building} to Open")]
        public static IEnumerator SetsDoorOpen(BuildingDef def)
        {
            Door door = Expect.NotNull(Named(NameOf(def)).GetComponent<Door>(), "a door in the " + Names.Plain(def.Name));
            door.QueueStateChange(Door.ControlState.Opened);
            yield return Wait.GameTime(90f, () => door.CurrentState == Door.ControlState.Opened,
                () => "the " + Names.Plain(def.Name) + " is still set to " + door.CurrentState + " (asked: " + door.RequestedState + "); "
                    + (ScenarioContext.Objects.ContainsKey("the Duplicant") ? DupeDoing() : "no Duplicant in the lab to do the door's errand"));
        }

        /// <summary>Down the door's own column: a critter that left the column did not fall through the door.</summary>
        [Then("the {item} falls through the {building} within {int} seconds")]
        public static IEnumerator FallsThrough(Tag critter, BuildingDef def, int seconds)
        {
            GameObject go = Named("the " + Show(critter));
            GameObject doorGo = Named(NameOf(def));
            Vector2I top = Grid.CellToXY(TopCell(doorGo));
            Door door = doorGo.GetComponent<Door>();
            string left = null;
            yield return Wait.GameTime(seconds, () =>
            {
                if (go == null) return false;
                Vector2I at = Grid.CellToXY(Grid.PosToCell(go));
                if (at.x != top.x)
                {
                    left = Where(go);
                    return true;
                }
                return at.y <= top.y;
            }, () => "the " + Show(critter) + " is still at " + Where(go) + ", on top of the " + Names.Plain(def.Name) + " (set to " + door.CurrentState + ")");
            Expect.That(left == null, "the " + Show(critter) + " left the " + Names.Plain(def.Name) + "'s column to " + left + " instead of falling through it");
        }

        // ---------------------------------------------------------------- PipPlantNotice

        [Given("a {item} lies near the Pip")]
        public static IEnumerator LiesNearPip(Tag item)
        {
            ScenarioContext.SetupOnly("placing an item");
            GameObject go = TestLab.Spawn(item.Name, Lab.NextFloorCell(1));
            ScenarioContext.Add("the " + Show(item), go);
            yield return Kit.Frames(3);
        }

        /// <summary>A Pip looks for a seed to plant every 60 to 300 s (SeedPlantingMonitor); its next search is now.</summary>
        [When("the Pip goes looking for a seed to plant")]
        public static IEnumerator PipLooksForSeed()
        {
            GameObject pip = Named("the Pip");
            SeedPlantingMonitor.Instance smi = Expect.NotNull(pip.GetSMI<SeedPlantingMonitor.Instance>(), "a Pip that plants seeds");
            smi.nextSearchTime = 0f;
            // Whatever it plants goes with the lab.
            foreach (PlantableSeed seed in Components.PlantableSeeds.Items.Where(s => s != null && InLab(Grid.PosToCell(s))).ToList())
                RemoveFromLabAfter(seed.PlantID);
            yield return Kit.Frames(2);
        }

        private static List<Notification> Notices()
        {
            NotificationManager m = NotificationManager.Instance;
            return m == null ? new List<Notification>() : m.pendingNotifications.Concat(m.notifications).Where(n => n != null).ToList();
        }

        [Then("the player gets a notice that a Pip planted a seed within {int} minute(s)")]
        public static IEnumerator PipPlantedNotice(int minutes)
        {
            string title = Names.Plain(PipPlantNotice.Title);
            GameObject pip = Named("the Pip");
            ScenarioContext.OnCleanup(() =>
            {
                foreach (Notification n in Notices().Where(n => n.titleText == title)) n.Clear();
            });
            yield return Wait.GameTime(minutes * 60f, () => Notices().Any(n => Names.Plain(n.titleText) == title),
                () => "no \"" + title + "\" notice; the Pip does " + Doing(pip) + " at " + Where(pip) + "; seeds left in the lab: "
                    + Components.PlantableSeeds.Items.Count(s => s != null && InLab(Grid.PosToCell(s))));
        }

        /// <summary>The notice's tooltip as the notification bar shows it (one line per plant, its asteroid after it in Spaced Out).</summary>
        [Then("the Pip planting notice names the new plant with no asteroid")]
        public static void PipNoticeNoAsteroid()
        {
            string title = Names.Plain(PipPlantNotice.Title);
            Notification n = Notices().FirstOrDefault(x => Names.Plain(x.titleText) == title);
            Expect.That(n != null, "there is no \"" + title + "\" notice");
            Expect.That(n.ToolTip != null, "the notice has no tooltip");
            string tip = Names.Plain(n.ToolTip(new List<Notification> { n }, n.tooltipData));
            string plant = Names.Plain(((PipPlantNotice.Planting)n.tooltipData).CurrentName);
            string line = Names.Plain(string.Format(PipPlantNotice.TooltipLine, plant));
            string onWorld = Names.Plain(string.Format(PipPlantNotice.TooltipLineOnWorld, plant, ""));
            Expect.That(tip.Contains(line), "the notice's tooltip does not name the " + plant + ": " + tip.Replace("\n", " / "));
            Expect.That(!tip.Contains(onWorld), "the notice's tooltip names an asteroid in the base game: " + tip.Replace("\n", " / "));
        }

        // ---------------------------------------------------------------- IncubatorSignal

        /// <summary>The egg as a Duplicant's delivery leaves it: in the Incubator's store, then its occupant (SingleEntityReceptacle.ForceDeposit).</summary>
        [Given("the Incubator holds a {item}")]
        public static IEnumerator IncubatorHolds(Tag egg)
        {
            ScenarioContext.SetupOnly("placing an egg");
            EggIncubator incubator = Expect.NotNull(Named("the Incubator").GetComponent<EggIncubator>(), "an Incubator");
            GameObject go = TestLab.Spawn(egg.Name, Grid.PosToCell(incubator));
            ScenarioContext.Add("the " + Show(egg), go);
            incubator.storage.Store(go);
            incubator.ForceDeposit(go);
            yield return Kit.Frames(5);
            Expect.That(incubator.Occupant == go, "the Incubator did not take the " + Show(egg));
        }

        [Then("the Incubator's lullaby output is green")]
        public static void LullabyGreen()
        {
            GameObject go = Named("the Incubator");
            LogicPorts ports = go.GetComponent<LogicPorts>();
            bool hasPort = ports != null && ports.outputPortInfo != null && ports.outputPortInfo.Any(p => p.id == IncubatorSignal.PortId);
            Expect.That(hasPort, "the Incubator has no lullaby automation output");
            IncubationMonitor.Instance monitor = go.GetComponent<EggIncubator>().Occupant?.GetSMI<IncubationMonitor.Instance>();
            Expect.That(ports.GetOutputValue(IncubatorSignal.PortId) == 1, "the lullaby output is red (the egg " + (monitor == null ? "is missing" : monitor.HasSongBuff() ? "has been sung to" : "waits for a lullaby") + ")");
        }

        // ---------------------------------------------------------------- SuitTrashOutput

        [Given("the Duplicant wears a worn-out Atmo Suit")]
        public static IEnumerator WearsWornSuit()
        {
            ScenarioContext.SetupOnly("dressing a Duplicant");
            GameObject dupe = Dupe();
            GameObject suit = TestLab.Spawn(AtmoSuitConfig.ID, Grid.PosToCell(dupe));
            ScenarioContext.Add("the Atmo Suit", suit);
            yield return Kit.Frames(3);
            Equipment equipment = dupe.GetComponent<MinionIdentity>().GetEquipment();
            Equippable equippable = suit.GetComponent<Equippable>();
            equippable.Assign(equipment.GetComponent<IAssignableIdentity>());
            if (!equippable.isEquipped) equipment.Equip(equippable);
            suit.GetComponent<Durability>().durability = 0f;
            RemoveFromLabAfter(AtmoSuitConfig.WORN_ID);
            yield return Kit.Frames(3);
            Expect.That(equippable.isEquipped, "the Duplicant does not wear the Atmo Suit");
        }

        /// <summary>The end of the dock's "return suit" errand (SuitLocker.ReturnSuitWorkable.OnCompleteWork): the dock takes the suit off.</summary>
        [When("the Duplicant gives its Atmo Suit back to the Atmo Suit Dock")]
        public static IEnumerator GivesSuitBack()
        {
            SuitLocker dock = Named("the Atmo Suit Dock").GetComponent<SuitLocker>();
            dock.UnequipFrom(Dupe().GetComponent<MinionIdentity>().GetEquipment());
            yield return Kit.Frames(3);
        }

        [Then("a Worn Atmo Suit leaves on the Conveyor Rail within {int} seconds")]
        public static IEnumerator WornSuitOnRail(int seconds)
        {
            int rail = Grid.PosToCell(Named("the Conveyor Rail"));
            SolidConduitFlow flow = Game.Instance.solidConduitFlow;
            ScenarioContext.OnCleanup(() =>
            {
                // Taken off the rail first: the rail and the item each go with the scenario.
                if (Game.Instance != null && Game.Instance.solidConduitFlow.HasConduit(rail) && !Game.Instance.solidConduitFlow.IsConduitEmpty(rail))
                {
                    Pickupable p = Game.Instance.solidConduitFlow.RemovePickupable(rail);
                    if (p != null) Util.KDestroyGameObject(p.gameObject);
                }
            });
            Func<Pickupable> onRail = () =>
            {
                if (flow.IsConduitEmpty(rail)) return null;
                return flow.GetPickupable(flow.GetContents(rail).pickupableHandle);
            };
            yield return Wait.GameTime(seconds, () => onRail() != null && onRail().KPrefabID.PrefabTag.Name == AtmoSuitConfig.WORN_ID, () =>
            {
                GameObject worn = Kit.Find(AtmoSuitConfig.WORN_ID, Lab.World).FirstOrDefault(g => g != null && InLab(Grid.PosToCell(g)));
                return "the rail carries " + (onRail() == null ? "nothing" : onRail().GetProperName()) + "; "
                    + (worn == null ? "no Worn Atmo Suit in the lab" : "the Worn Atmo Suit lies at " + Where(worn));
            });
        }

        // ---------------------------------------------------------------- MiniPodDeconstruct

        /// <summary>The Deconstruct tool on the building (DeconstructTool sends MarkForDeconstruct to what is in the cell).</summary>
        [When("the player marks the {building} for deconstruction")]
        public static IEnumerator MarksForDeconstruction(BuildingDef def)
        {
            Named(NameOf(def)).Trigger((int)GameHashes.MarkForDeconstruct);
            yield return Kit.Frames(2);
        }

        [Then("a Duplicant deconstructs the {building} within {int} minute(s)")]
        public static IEnumerator Deconstructs(BuildingDef def, int minutes)
        {
            GameObject go = Named(NameOf(def));
            Deconstructable d = go.GetComponent<Deconstructable>();
            Expect.That(d.IsMarkedForDeconstruction(), "the " + Names.Plain(def.Name) + " is not marked for deconstruction: it cannot be deconstructed");
            yield return Wait.GameTime(minutes * 60f, () => go == null, () => "the " + Names.Plain(def.Name) + " is still there; " + DupeDoing());
        }

        // ---------------------------------------------------------------- CritterInventory

        /// <summary>The "See all" button under the resources panel.</summary>
        [When("the player opens the All Resources window")]
        public static IEnumerator OpensAllResources()
        {
            AllResourcesScreen screen = Expect.NotNull(AllResourcesScreen.Instance, "the All Resources window");
            if (!screen.IsScreenActive()) PinnedResourcesPanel.Instance.seeAllButton.onClick();
            ScenarioContext.OnCleanup(() =>
            {
                if (AllResourcesScreen.Instance != null && AllResourcesScreen.Instance.IsScreenActive()) AllResourcesScreen.Instance.Show(false);
            });
            yield return Kit.Frames(5);
            Expect.That(screen.IsScreenActive(), "the All Resources window did not open");
        }

        /// <summary>The row of the kind, by the text the player reads: under the "Critters (Wild)" heading, a row named after the critter.</summary>
        private static GameObject WildRow(Tag critter)
        {
            AllResourcesScreen screen = AllResourcesScreen.Instance;
            if (screen == null || !screen.IsScreenActive()) return null;
            string heading = Names.Plain(CritterText.CategoryWild), name = Show(critter);
            foreach (HierarchyReferences category in screen.rootListContainer.GetComponentsInChildren<HierarchyReferences>(false))
            {
                LocText label = category.GetReference<LocText>("NameLabel");
                if (label == null || Names.Plain(label.text) != heading || category.transform.parent != screen.rootListContainer.transform) continue;
                foreach (HierarchyReferences row in category.GetComponentsInChildren<HierarchyReferences>(false))
                {
                    if (row == category || !row.HasReference("NameLabel")) continue;
                    LocText rowLabel = row.GetReference<LocText>("NameLabel");
                    if (rowLabel != null && Names.Plain(rowLabel.text) == name) return row.gameObject;
                }
            }
            return null;
        }

        private static string Headings()
        {
            AllResourcesScreen screen = AllResourcesScreen.Instance;
            if (screen == null) return "no window";
            List<string> names = new List<string>();
            foreach (Transform child in screen.rootListContainer.transform)
            {
                HierarchyReferences refs = child.GetComponent<HierarchyReferences>();
                if (child.gameObject.activeSelf && refs != null && refs.HasReference("NameLabel")) names.Add(Names.Plain(refs.GetReference<LocText>("NameLabel").text));
            }
            return names.Count == 0 ? "none" : string.Join(", ", names.ToArray());
        }

        [Then("the All Resources window lists the {item} among the wild critters")]
        public static IEnumerator ListsWild(Tag critter)
        {
            yield return Wait.GameTime(20f, () => WildRow(critter) != null,
                () => "no " + Show(critter) + " row under \"" + Names.Plain(CritterText.CategoryWild) + "\"; the window's headings: " + Headings());
        }

        /// <summary>The pin button of the critter's row in the All Resources window.</summary>
        [When("the player pins the wild {item} in the All Resources window")]
        public static IEnumerator PinsWild(Tag critter)
        {
            yield return OpensAllResources();
            GameObject row = null;
            yield return Wait.GameTime(20f, () => (row = WildRow(critter)) != null,
                () => "no " + Show(critter) + " row to pin under \"" + Names.Plain(CritterText.CategoryWild) + "\"; the window's headings: " + Headings());
            MultiToggle pin = Expect.NotNull(row.GetComponent<HierarchyReferences>().GetReference<MultiToggle>("PinToggle"), "a pin button on the row");
            pin.onClick();
            var kind = new CritterKind(critter, false);
            ScenarioContext.OnCleanup(() =>
            {
                if (CritterInventoryPins.Instance != null && ClusterManager.Instance != null) CritterInventoryPins.Instance.SetPinned(ClusterManager.Instance.activeWorldId, kind, false);
            });
            yield return Kit.Frames(5);
        }

        [Then("the resources panel shows the pinned wild {item}")]
        public static IEnumerator PanelShowsPinned(Tag critter)
        {
            string text = string.Format(CritterText.PinnedNameFormat, Show(critter), CritterText.Wild);
            Func<List<string>> shown = () => PinnedResourcesPanel.Instance == null ? new List<string>() : Kit.Texts(PinnedResourcesPanel.Instance.gameObject);
            yield return Wait.GameTime(20f, () => shown().Any(s => Names.Plain(s) == text),
                () => "the resources panel shows " + string.Join(", ", shown().ToArray()) + "; no \"" + text + "\"");
        }

        // ---------------------------------------------------------------- WasteNot

        private static Rottable.Instance Rot(GameObject go) => Expect.NotNull(go.GetSMI<Rottable.Instance>(), Show(go.PrefabID()) + " that rots");

        private static float Freshness(GameObject go) => go.GetSMI<Rottable.Instance>() is Rottable.Instance r ? r.RotConstitutionPercentage * 100f : 100f;

        private static GameObject SpawnFood(Tag food, int cell, float freshPercent, string name)
        {
            GameObject go = TestLab.Spawn(food.Name, cell);
            Rottable.Instance rot = Rot(go);
            rot.RotValue = rot.def.spoilTime * freshPercent / 100f;
            ScenarioContext.Add(name, go);
            return go;
        }

        /// <summary>Two stacks of the same food in the same box: fresh (100 %) and older (60 %), too far apart to merge.</summary>
        [Given("the Ration Box holds a fresh and an older {item}")]
        public static IEnumerator BoxHoldsFreshAndOlder(Tag food)
        {
            ScenarioContext.SetupOnly("filling a Ration Box");
            Storage box = Named("the Ration Box").GetComponent<Storage>();
            int cell = Grid.PosToCell(box);
            GameObject fresh = SpawnFood(food, cell, 100f, "the fresh " + Show(food));
            GameObject older = SpawnFood(food, cell, 60f, "the older " + Show(food));
            yield return Kit.Frames(3);
            box.Store(older, true);
            box.Store(fresh, true);
            yield return Kit.Frames(3);
            Expect.That(box.items.Contains(fresh) && box.items.Contains(older), "the two stacks merged in the Ration Box");
        }

        [When("the Duplicant gets very hungry")]
        public static IEnumerator GetsVeryHungry()
        {
            Klei.AI.AmountInstance calories = Db.Get().Amounts.Calories.Lookup(Dupe());
            calories.SetValue(calories.GetMax() * TUNING.DUPLICANTSTATS.STANDARD.BaseStats.STARVING_THRESHOLD * 0.5f);
            yield return Kit.Frames(2);
        }

        [Then("the Duplicant eats the older {item} first within {int} seconds")]
        public static IEnumerator EatsOlderFirst(Tag food, int seconds)
        {
            GameObject fresh = Named("the fresh " + Show(food)), older = Named("the older " + Show(food));
            Storage box = Named("the Ration Box").GetComponent<Storage>();
            float freshKg = fresh.GetComponent<PrimaryElement>().Mass, olderKg = older.GetComponent<PrimaryElement>().Mass;
            float freshPct = Freshness(fresh), olderPct = Freshness(older);
            Func<GameObject, float, bool> taken = (go, kg) => go == null || !box.items.Contains(go) || go.GetComponent<PrimaryElement>().Mass < kg - 0.001f;
            yield return Wait.GameTime(seconds, () => taken(older, olderKg) || taken(fresh, freshKg), () => "the Duplicant took no food from the Ration Box; " + DupeDoing());
            Expect.That(!taken(fresh, freshKg), "the Duplicant took the fresh " + Show(food) + " (" + freshPct.ToString("0") + " % fresh) and left the older one ("
                + olderPct.ToString("0") + " %)" + (taken(older, olderKg) ? " (it took both at once)" : ""));
        }

        /// <summary>The food list of the Ration Box's side screen, with only this food ticked.</summary>
        [Given("the Ration Box stores only {item}")]
        public static void BoxStoresOnly(Tag food)
        {
            ScenarioContext.SetupOnly("setting a storage filter");
            Expect.NotNull(Named("the Ration Box").GetComponent<TreeFilterable>(), "a food list on the Ration Box").UpdateFilters(new HashSet<Tag> { food });
        }

        [Given("a fresh and a stale {item} lie on the lab floor")]
        public static IEnumerator FreshAndStaleOnFloor(Tag food)
        {
            ScenarioContext.SetupOnly("placing food");
            SpawnFood(food, Lab.NextFloorCell(1), 100f, "the fresh " + Show(food));
            SpawnFood(food, Lab.NextFloorCell(1), 60f, "the stale " + Show(food));
            ScenarioContext.OnCleanup(() =>
            {
                foreach (Pickupable p in LooseInLab(food)) Util.KDestroyGameObject(p.gameObject);
            });
            yield return Kit.Frames(5);
        }

        private static FoodFreshnessFilter FreshnessSlider() =>
            Expect.NotNull(Named("the Ration Box").GetComponent<FoodFreshnessFilter>(), "a Minimum Freshness slider on the Ration Box");

        /// <summary>The Minimum Freshness slider in the Ration Box's side screen (SingleSliderSideScreen), shown only when its range is not empty.</summary>
        [When("the player sets the Ration Box's minimum freshness to {int} %")]
        public static IEnumerator SetsMinimumFreshness(int percent)
        {
            FoodFreshnessFilter slider = FreshnessSlider();
            Expect.That(slider.GetSliderMax(0) > slider.GetSliderMin(0), "the Ration Box's side screen shows no Minimum Freshness slider");
            slider.SetSliderValue(percent, 0);
            ScenarioContext.Values["minimum freshness"] = (float)percent;
            yield return Kit.Frames(2);
        }

        /// <summary>The fresh food is stored; the stale one is still left out 30 s of game time after that.</summary>
        [Then("the Ration Box takes the fresh {item} but not the stale one within {int} seconds")]
        public static IEnumerator TakesFreshNotStale(Tag food, int seconds)
        {
            Storage box = Named("the Ration Box").GetComponent<Storage>();
            float min = (float)ScenarioContext.Values["minimum freshness"];
            Func<bool, bool> holds = stale => box.items.Any(i => i != null && i.PrefabID() == food && (Freshness(i) < min) == stale);
            float freshAt = -1f;
            yield return Wait.GameTime(seconds, () =>
            {
                if (holds(true)) return true;
                if (freshAt < 0f && holds(false)) freshAt = GameClock.Instance.GetTime();
                return freshAt >= 0f && GameClock.Instance.GetTime() - freshAt >= 30f;
            }, () => "the Ration Box " + (freshAt < 0f ? "never got the fresh " + Show(food) : "got the fresh " + Show(food)) + "; " + DupeDoing());
            Expect.That(!holds(true), "the Ration Box took the stale " + Show(food) + " under its " + min.ToString("0") + " % minimum freshness");
        }

        [Then("the Ration Box's minimum freshness is {int} %")]
        public static void MinimumFreshnessIs(int percent)
        {
            float value = FreshnessSlider().GetSliderValue(0);
            Expect.That(Mathf.Approximately(value, percent), "the Ration Box's minimum freshness is " + value.ToString("0") + " %");
        }
    }
}
