// Gravitas Toolkit's hooks and steps for the toolbox's acceptance runs (the toolbox's harness\ACCEPTANCE.md). oniprobe
// compiles a single step file (it passes several as one path), so every step class lives here.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GravitasToolkit.Core;
using GravitasToolkit.Features.DupeLife.Events;
using GravitasToolkit.Features.DupeLife.Life;
using GravitasToolkit.Features.DupeLife.Places;
using GravitasToolkit.Features.DupeLife.Social;
using GravitasToolkit.Features.DupeLife.Ui;
using Klei.AI;
using OniTests.Acceptance;
using UnityEngine;

namespace OniTests
{
    /// <summary>An on/off option is the property named after its feature's Id.</summary>
    public sealed class GravitasAcceptance : AcceptanceMod
    {
        private static PropertyInfo Property(string id) =>
            typeof(Options).GetProperty(id, BindingFlags.Public | BindingFlags.Instance) is PropertyInfo p && p.PropertyType == typeof(bool)
                ? p : throw new Exception("no on/off option " + id);

        public override IEnumerable<string> OptionIds() =>
            FeatureRegistry.All.Select(f => f.Id).Where(id => typeof(Options).GetProperty(id)?.PropertyType == typeof(bool)).ToList();

        public override bool GetOption(string id) => (bool)Property(id).GetValue(Options.Instance);

        public override void SetOption(string id, bool on)
        {
            Property(id).SetValue(Options.Instance, on);
            FeatureRegistry.ApplyOptions();
        }
    }

    public static class GravitasSteps
    {
        // A Neural Vacillator built with BuildableVacillator starts empty: a Vacillator Recharge delivered to its storage
        // charges it, as a Duplicant's delivery does.
        [Given("the Neural Vacillator is charged")]
        public static IEnumerator VacillatorCharged()
        {
            ScenarioContext.SetupOnly("charging the vacillator");
            GeneShuffler vac = ScenarioContext.Get("the Neural Vacillator").GetComponent<GeneShuffler>();
            if (vac.IsConsumed)
            {
                vac.storage.Store(TestLab.Spawn("GeneShufflerRecharge", Grid.PosToCell(vac)), true);
            }
            yield return Wait.GameTime(30f, () => !vac.IsConsumed && vac.geneShufflerSMI.IsInsideState(vac.geneShufflerSMI.sm.idle), "the vacillator charged and ready");
        }

        // AutoEject: the Neural Vacillator. Assigning is what the building's assignment side screen does.
        [When("the Duplicant is assigned to the Neural Vacillator")]
        public static IEnumerator AssignToVacillator()
        {
            GeneShuffler vac = ScenarioContext.Get("the Neural Vacillator").GetComponent<GeneShuffler>();
            MinionIdentity dupe = ScenarioContext.Get("the Duplicant").GetComponent<MinionIdentity>();
            Klei.AI.Traits traits = dupe.GetComponent<Klei.AI.Traits>();
            Expect.That(TUNING.DUPLICANTSTATS.GENESHUFFLERTRAITS.Any(t => !traits.HasTrait(t.id)),
                dupe.GetProperName() + " already has every trait the vacillator gives");
            vac.assignable.Assign(dupe.assignableProxy.Get());
            yield return Kit.Frames(5);
        }

        [Then("the Neural Vacillator is used up within {int} minute(s)")]
        public static IEnumerator VacillatorUsedUp(int minutes)
        {
            GeneShuffler vac = ScenarioContext.Get("the Neural Vacillator").GetComponent<GeneShuffler>();
            yield return Wait.GameTime(minutes * 60f, () => vac.IsConsumed, () => "the vacillator used up (it is in state " + vac.geneShufflerSMI.GetCurrentState().name + ")");
        }
    }

    // Dupe Life (tools/acceptance/DupeLife*.feature). Every scenario that touches Dupe Life's state notes it first (ties,
    // plans, the Duplicants' records) and puts it back when it ends, so scenarios do not feed each other.
    public static class DupeLifeSteps
    {
        // ---------------------------------------------------------------- the Duplicants

        private static MinionIdentity First => Dupe("the first Duplicant");
        private static MinionIdentity Second => Dupe("the second Duplicant");
        private static MinionIdentity TheDuplicant => Dupe("the Duplicant");

        private static MinionIdentity Dupe(string name) => ScenarioContext.Get(name).GetComponent<MinionIdentity>();

        private static string Name(MinionIdentity m) => m.GetProperName();

        private static List<MinionIdentity> Ordinary() =>
            Kit.Dupes().Where(m => !m.HasTag(GameTags.Minions.Models.Bionic) && m.GetMyWorldId() == Lab.World).OrderBy(m => m.GetProperName()).ToList();

        [Given("two Duplicants in the lab")]
        public static IEnumerator TwoDuplicants()
        {
            ScenarioContext.SetupOnly("moving two Duplicants");
            if (!Lab.Exists) throw new Exception("no lab: start the scenario with \"Given a lab\"");
            KeepLife();
            List<MinionIdentity> d = Ordinary();
            if (d.Count < 2) throw new Exception("two non-Bionic Duplicants on the lab's world are needed; there are " + d.Count);
            Place(d[0], "the first Duplicant", Lab.W - 3);
            Place(d[1], "the second Duplicant", Lab.W - 2);
            yield return Kit.Frames(5);
        }

        [Given("the Duplicant has closed a day")]
        public static void ClosedADay()
        {
            ScenarioContext.SetupOnly("closing a day");
            KeepLife();
            LifeRecord rec = Expect.NotNull(LifeRecord.Of(TheDuplicant), "a Dupe Life record on " + Name(TheDuplicant));
            rec.Add(LifeEvent.Showered);
            rec.Add(LifeEvent.AteGoodMeal);
            rec.CloseDay();
            rec.Add(LifeEvent.WetFeet);
            ScenarioContext.Values["noted"] = Fields(rec);
            ScenarioContext.Values["noted name"] = Name(TheDuplicant);
            ScenarioContext.Note(Name(TheDuplicant) + ": " + Fields(rec));
        }

        private static void Place(MinionIdentity m, string name, int x)
        {
            Vector3 home = m.transform.position;
            TestLab.FillDupe(m);
            Teleport(m, x);
            ScenarioContext.Objects[name] = m.gameObject;
            ScenarioContext.OnCleanup(() =>
            {
                if (m == null) return;
                m.GetComponent<ChoreDriver>().StopChore();
                m.transform.SetPosition(home);
            });
        }

        private static void Teleport(MinionIdentity m, int x)
        {
            m.GetComponent<Navigator>().Stop();
            m.transform.SetPosition(Grid.CellToPosCBC(Lab.Cell(x, 1), Grid.SceneLayer.Move));
            m.GetComponent<Navigator>().UpdateProbe(true);
        }

        // ---------------------------------------------------------------- schedules

        /// <summary>Puts the Duplicants on a schedule of one block type all day (a test schedule, removed afterwards).</summary>
        private static void AllDay(ScheduleGroup group, params MinionIdentity[] dupes)
        {
            string name = "Acceptance " + group.Id;
            Schedule s = ScheduleManager.Instance.GetSchedules().FirstOrDefault(x => x.name == name);
            if (s == null)
            {
                s = ScheduleManager.Instance.AddSchedule(Db.Get().ScheduleGroups.allGroups, name);
                for (int i = 0; i < s.GetBlocks().Count; i++) s.SetBlockGroup(i, group);
                Schedule made = s;
                // Cleanups run last-first: this one, added before the Duplicants' own, runs after they are back on theirs.
                ScenarioContext.OnCleanup(() => { if (ScheduleManager.Instance.GetSchedules().Contains(made)) ScheduleManager.Instance.DeleteSchedule(made); });
            }
            foreach (MinionIdentity m in dupes)
            {
                Schedulable sch = m.GetComponent<Schedulable>();
                Schedule old = ScheduleManager.Instance.GetSchedule(sch);
                if (old == s) continue;
                old?.Unassign(sch);
                s.Assign(sch);
                if (old != null && !old.name.StartsWith("Acceptance "))
                    ScenarioContext.OnCleanup(() =>
                    {
                        if (m == null) return;
                        ScheduleManager.Instance.GetSchedule(sch)?.Unassign(sch);
                        old.Assign(sch);
                    });
                m.GetComponent<ChoreDriver>().StopChore();
            }
        }

        [When("the two Duplicants have a break")]
        public static IEnumerator TwoHaveABreak()
        {
            Fresh(First);
            Fresh(Second);
            AllDay(Db.Get().ScheduleGroups.Recreation, First, Second);
            yield return Kit.Frames(3);
        }

        [When("the two Duplicants go to bed")]
        public static IEnumerator TwoGoToBed()
        {
            foreach (MinionIdentity m in new[] { First, Second })
            {
                TestLab.FillDupe(m);
                m.GetAmounts().Get(Db.Get().Amounts.Stamina).SetValue(20f);
            }
            AllDay(Db.Get().ScheduleGroups.Sleep, First, Second);
            yield return Kit.Frames(3);
        }

        /// <summary>Full needs and none of the recreation effects that keep a Duplicant off a recreation building.</summary>
        private static void Fresh(MinionIdentity m)
        {
            TestLab.FillDupe(m);
            Effects fx = m.GetComponent<Effects>();
            foreach (string id in new[] { GameTable.PlayedEffect, GameTable.RecentEffect, "RecentlyPlayedArcade", "PlayedArcade", "RecentlySocialized", "Socialized",
                         "RecentlyBeachChair", "BeachChairLit", "BeachChairUnlit" })
                if (fx.HasEffect(id)) fx.Remove(id);
        }

        // ---------------------------------------------------------------- ties

        [Given("the two Duplicants are friends")]
        public static void Friends() => SetTie(First, Second, Tie.Friend, 55f);

        [Given("the two Duplicants are close friends")]
        public static void CloseFriends()
        {
            ScenarioContext.SetupOnly("setting a tie");
            // Neither may already have a best friend or a partner: one each.
            SocialLedger l = Ledger();
            foreach (PairData other in l.pairs)
                if ((other.Tie == Tie.BestFriend || other.Tie == Tie.Partner) && (other.Involves(Id(First)) || other.Involves(Id(Second))))
                    Hold(other, Tie.Friend, 50f);
            SetTie(First, Second, Tie.Friend, 62f);
        }

        [Given("the two Duplicants are partners")]
        public static void Partners()
        {
            ScenarioContext.SetupOnly("setting a tie");
            SocialLedger l = Ledger();
            foreach (PairData other in l.pairs)
                if (other.Tie == Tie.Partner && (other.Involves(Id(First)) || other.Involves(Id(Second))))
                    Hold(other, Tie.Friend, 50f);
            SetTie(First, Second, Tie.Partner, 80f);
        }

        [Given("the two Duplicants are rivals")]
        public static void Rivals() => SetTie(First, Second, Tie.Rival, -55f);

        [Given("the two Duplicants have never met")]
        public static void NeverMet()
        {
            ScenarioContext.SetupOnly("setting a tie");
            KeepLife();
            PairData p = Ledger().Find(Id(First), Id(Second));
            if (p == null) return;
            Hold(p, Tie.None, 0f);
            p.Memories.Clear();
        }

        private static int Id(MinionIdentity m) => SocialLedger.IdOf(m);

        // The ledger itself, also while the part is off (its Instance is null then).
        private static SocialLedger Ledger() => Expect.NotNull(SocialLedger.instance, "the colony's Dupe Life ledger");

        private static void SetTie(MinionIdentity x, MinionIdentity y, Tie tie, float bond)
        {
            ScenarioContext.SetupOnly("setting a tie");
            KeepLife();
            PairData p = Expect.NotNull(Ledger().Get(x, y), "a pair for " + Name(x) + " and " + Name(y));
            Hold(p, tie, bond);
        }

        /// <summary>The tie with a bond where it holds, so the ledger's own update keeps it.</summary>
        private static void Hold(PairData p, Tie tie, float bond)
        {
            p.Tie = tie;
            p.Bond = bond;
            p.Mood = 0f;
            p.Memories.Clear();
            float baseline = float.IsNaN(p.Compatibility) ? 0f : p.Compatibility * Tuning.CompatibilityWeight;
            if (bond != 0f) p.Memories.Add(new MemoryData { KindValue = (int)MomentKind.FlewTogether, Value = bond - baseline, Start = SocialLedger.Now });
            PairData.TieVersion++;
        }

        private static PairData Pair() => Ledger().Find(Id(First), Id(Second));

        private static string Memories(PairData p) =>
            p == null ? "no pair" : p.Tie + ", bond " + p.Bond.ToString("0.#") + ", memories " + (p.Memories.Count == 0 ? "none" : string.Join(", ", p.Memories.Select(m => m.Kind + " " + m.Value.ToString("0.#")).ToArray()));

        [Then("the two Duplicants remember a shared break within {int} seconds")]
        public static IEnumerator RememberBreak(int seconds)
        {
            yield return Wait.GameTime(seconds, () => Pair()?.Memories.Any(m => m.Kind == MomentKind.SharedBreak) == true,
                () => Name(First) + " and " + Name(Second) + " remember no shared break: " + Memories(Pair()));
        }

        [Then("the two Duplicants are best friends")]
        public static void BestFriends()
        {
            PairData p = Pair();
            Expect.That(p != null && p.Tie == Tie.BestFriend, Name(First) + " and " + Name(Second) + " are not best friends: " + Memories(p));
        }

        [Then("the two Duplicants remember the board game")]
        public static void RememberBoardGame()
        {
            PairData p = Pair();
            Expect.That(p != null && p.Memories.Any(m => m.Kind == MomentKind.BoardGame), "no board-game memory: " + Memories(p));
        }

        // ---------------------------------------------------------------- days

        private static bool Met(MinionIdentity m, LifeEvent e) => LifeRecord.Of(m)?.Met(e) == true;

        private static string Today(MinionIdentity m)
        {
            LifeRecord rec = LifeRecord.Of(m);
            return rec == null ? "no record" : rec.TodayRaw.Count == 0 ? "nothing today" : string.Join(", ", rec.TodayRaw.Select(k => ((LifeEvent)k).ToString()).ToArray());
        }

        [Then("both Duplicants played a board game today")]
        public static void PlayedBoardGame() => Both(LifeEvent.PlayedBoardGame, "played a board game");

        [Then("both Duplicants slept near their partner today")]
        public static void SleptNearPartner() => Both(LifeEvent.SleptBesidePartner, "slept beside their partner");

        [Then("both Duplicants argued today")]
        public static void ArguedToday() => Both(LifeEvent.Argued, "argued");

        [Then("both Duplicants went to a party today")]
        public static void PartiedToday() => Both(LifeEvent.Partied, "went to a party");

        private static void Both(LifeEvent e, string what)
        {
            foreach (MinionIdentity m in new[] { First, Second })
                Expect.That(Met(m, e), Name(m) + " has not " + what + " today: " + Today(m));
        }

        [Then("one Duplicant won the match today and the other lost it")]
        public static void WonAndLost()
        {
            bool aWon = Met(First, LifeEvent.WonMatch) && Met(Second, LifeEvent.LostMatch);
            bool bWon = Met(Second, LifeEvent.WonMatch) && Met(First, LifeEvent.LostMatch);
            Expect.That(aWon || bWon, "no winner and loser: " + Name(First) + ": " + Today(First) + "; " + Name(Second) + ": " + Today(Second));
        }

        [Given("the cycle is about to end")]
        public static void CycleAboutToEnd()
        {
            ScenarioContext.SetupOnly("moving the clock to the end of the cycle");
            KeepLife();
            GameClock.Instance.timeSinceStartOfCycle = Mathf.Max(GameClock.Instance.timeSinceStartOfCycle, 590f);
            int cycle = GameClock.Instance.GetCycle();
            ScenarioContext.Values["cycle"] = cycle;
            ScenarioContext.Values["days"] = Kit.Dupes().ToDictionary(m => m, m => LifeRecord.Of(m)?.History.Count ?? -1);
        }

        [Then("every Duplicant has one more day in its history")]
        public static void OneMoreDay()
        {
            int cycle = (int)ScenarioContext.Values["cycle"];
            Expect.That(GameClock.Instance.GetCycle() > cycle, "the cycle did not end");
            var before = (Dictionary<MinionIdentity, int>)ScenarioContext.Values["days"];
            foreach (KeyValuePair<MinionIdentity, int> kv in before)
            {
                if (kv.Key == null) continue;
                LifeRecord rec = Expect.NotNull(LifeRecord.Of(kv.Key), "a Dupe Life record on " + Name(kv.Key));
                int want = Math.Min(LifeRecord.HistoryDays, kv.Value + 1);
                Expect.Equal(want, rec.History.Count, Name(kv.Key) + "'s days in its history");
                Expect.Equal(cycle + 1, rec.Day, Name(kv.Key) + "'s current day");
            }
        }

        // ---------------------------------------------------------------- the Life tab

        private static DetailTabHeader Header => DetailsScreen.Instance.tabHeader;

        [When("the player selects a Duplicant")]
        public static IEnumerator SelectADuplicant()
        {
            MinionIdentity m = Kit.Dupes().Where(d => !d.HasTag(GameTags.Minions.Models.Bionic)).OrderBy(d => d.GetProperName()).First();
            ScenarioContext.Objects["the Duplicant"] = m.gameObject;
            ScenarioContext.OnCleanup(Kit.Deselect);
            Kit.Select(m.gameObject);
            yield return Kit.Frames(10);
        }

        [Then("the details have a Life tab")]
        public static void HasLifeTab()
        {
            Expect.That(Header.tabs.TryGetValue(DupeTabs.LifeId, out MultiToggle tab), "the details panel has no Life tab");
            Expect.That(tab.gameObject.activeSelf, "the Life tab is hidden for " + Name(TheDuplicant));
        }

        [When("the player opens the Life tab")]
        public static IEnumerator OpenLifeTab()
        {
            Expect.That(Header.TryChangeTab(DupeTabs.LifeId), "the Life tab does not open");
            yield return Kit.RealSeconds(1.3f);
        }

        private static LifePanel Panel() => DetailsScreen.Instance.GetActiveTab() as LifePanel;

        [Then("the Life tab shows the sections {string}")]
        public static void LifeTabSections(string list)
        {
            LifePanel life = Expect.NotNull(Panel(), "the Life tab is not open");
            CollapsibleDetailContentPanel[] order = { life.moraleSection, life.needsSection, life.likesSection, life.relSection, life.latelySection };
            string shown = string.Join(", ", order.Where(s => s.gameObject.activeSelf).Select(s => s.HeaderLabel.text).ToArray());
            Expect.Equal(list, shown, "the Life tab's sections");
        }

        [Then("the Duplicant still has its days and its two Fulfilment tracks")]
        public static IEnumerator StillHasDays()
        {
            string name = (string)ScenarioContext.Values["noted name"];
            MinionIdentity m = Expect.NotNull(Kit.Dupes().FirstOrDefault(d => d.GetProperName() == name), name + " in the colony");
            LifeRecord rec = Expect.NotNull(LifeRecord.Of(m), "a Dupe Life record on " + name);
            Expect.Equal((string)ScenarioContext.Values["noted"], Fields(rec), name + "'s days and tracks");
            Kit.Select(m.gameObject);
            ScenarioContext.OnCleanup(Kit.Deselect);
            yield return Kit.Frames(10);
            Expect.That(Header.TryChangeTab(DupeTabs.LifeId), "the Life tab does not open for " + name);
        }

        private static string Fields(LifeRecord rec) =>
            "history " + string.Join(" ", rec.History.Select(v => v.ToString("0.##")).ToArray())
            + "; today " + string.Join(" ", rec.TodayRaw.Select(k => ((LifeEvent)k).ToString()).ToArray())
            + "; tracks " + rec.TrackA + " " + rec.TrackValue(rec.TrackA).ToString("0.##") + ", " + rec.TrackB + " " + rec.TrackValue(rec.TrackB).ToString("0.##");

        [When("the Duplicant boards a rocket and comes back")]
        public static IEnumerator RocketTrip()
        {
            // A crew module keeps its Duplicants in a MinionStorage while the rocket flies, and lets them out on landing.
            MinionIdentity m = TheDuplicant;
            GameObject holder = new GameObject("Acceptance crew module");
            ScenarioContext.OnCleanup(() => UnityEngine.Object.Destroy(holder));
            MinionStorage storage = holder.AddComponent<MinionStorage>();
            Vector3 at = m.transform.position;
            storage.SerializeMinion(m.gameObject);
            yield return Kit.Frames(10);
            Guid guid = storage.GetStoredMinionInfo().Last().id;
            GameObject back = Expect.NotNull(storage.DeserializeMinion(guid, at), "the Duplicant back from the trip");
            yield return Kit.Frames(10);
            ScenarioContext.Objects["the Duplicant"] = back;
        }

        // ---------------------------------------------------------------- Fulfilment

        [Given("a new Duplicant is printed in the lab")]
        public static IEnumerator NewDuplicant()
        {
            ScenarioContext.SetupOnly("printing a Duplicant");
            HashSet<MinionIdentity> before = new HashSet<MinionIdentity>(Kit.Dupes());
            new MinionStartingStats(GameTags.Minions.Models.Standard, false).Deliver(Grid.CellToPosCBC(Lab.Cell(Lab.W / 2, 1), Grid.SceneLayer.Move));
            MinionIdentity printed = null;
            yield return Wait.Until(() => (printed = Kit.Dupes().FirstOrDefault(d => !before.Contains(d))) != null, 10f, "the new Duplicant");
            ScenarioContext.Objects["the new Duplicant"] = printed.gameObject;
            ScenarioContext.OnCleanup(() => { if (printed != null) Util.KDestroyGameObject(printed.gameObject); });
        }

        [Then("the new Duplicant follows two different Fulfilment tracks within {int} seconds")]
        public static IEnumerator FollowsTwo(int seconds)
        {
            MinionIdentity m = Dupe("the new Duplicant");
            LifeRecord rec = null;
            yield return Wait.GameTime(seconds, () => (rec = LifeRecord.Of(m)) != null && LifeTracks.Valid(rec.TrackA) && LifeTracks.Valid(rec.TrackB) && rec.TrackA != rec.TrackB,
                () => Name(m) + " follows " + (rec == null ? "no record" : rec.TrackA + " and " + rec.TrackB));
        }

        [Given("the Duplicant's first track is just under 33")]
        public static void JustUnder33()
        {
            ScenarioContext.SetupOnly("setting a track");
            KeepLife();
            LifeRecord rec = Expect.NotNull(LifeRecord.Of(TheDuplicant), "a Dupe Life record");
            if (!LifeTracks.Valid(rec.TrackA))
            {
                ScenarioContext.Note(Name(TheDuplicant) + " follows no track");
                return;
            }
            // A day left open from an earlier cycle closes first, so the next close is the one of this good day.
            rec.RollIfNewDay();
            rec.SetTrackForTest(rec.TrackA, 32.5f);
            Expect.Equal(0, rec.PendingCount, "choices waiting at 32.5");
        }

        [Given("the Duplicant had a good day for its first track")]
        public static void GoodDay()
        {
            ScenarioContext.SetupOnly("recording a good day");
            LifeRecord rec = LifeRecord.Of(TheDuplicant);
            List<LifeEvent> good = Enumerable.Range(0, LifeEvents.Count).Select(k => (LifeEvent)k)
                .Where(e => LifeEvents.TrackOf(e) == rec.TrackA && LifeEvents.Value(e) > 0f).ToList();
            foreach (LifeEvent e in good) rec.Add(e);
            ScenarioContext.Note(Name(TheDuplicant) + " follows " + rec.TrackA + "; today " + Today(TheDuplicant));
        }

        [Then("a perk choice waits for the Duplicant within {int} seconds")]
        public static IEnumerator ChoiceWaits(int seconds)
        {
            LifeRecord rec = LifeRecord.Of(TheDuplicant);
            yield return Wait.GameTime(seconds, () => rec.PendingCount > 0,
                () => Name(TheDuplicant) + " has no perk to choose; " + rec.TrackA + " is at " + rec.TrackValue(rec.TrackA).ToString("0.##") + ", day " + rec.Day + " of cycle " + GameClock.Instance.GetCycle());
        }

        [When("the player chooses the first perk in the Duplicant's Life tab")]
        public static IEnumerator ChooseFirstPerk()
        {
            MinionIdentity m = TheDuplicant;
            Kit.Select(m.gameObject);
            ScenarioContext.OnCleanup(Kit.Deselect);
            yield return Kit.Frames(10);
            Expect.That(Header.TryChangeTab(DupeTabs.LifeId), "the Life tab does not open");
            yield return Kit.RealSeconds(1.3f);
            LifePanel life = Expect.NotNull(Panel(), "the Life tab");
            LifePanel.TrackView view = life.trackViews.FirstOrDefault(v => v.Gold.Shown);
            Expect.That(view != null, "no Choose row in the Life tab");
            view.Gold.Button.onClick.Invoke();
            yield return Kit.Frames(5);
            PerkWindow w = PerkWindow.Current;
            Expect.That(w != null && w.gameObject.activeInHierarchy && w.Cards.Count > 0, "Choose opens no perk window");
            ScenarioContext.Values["perk"] = w.Cards[0].TraitId;
            w.Select(0);
            w.Confirm();
            yield return Kit.Frames(5);
        }

        [Then("the Duplicant has that perk")]
        public static void HasThatPerk()
        {
            string perk = (string)ScenarioContext.Values["perk"];
            Expect.That(TheDuplicant.GetComponent<Traits>().HasTrait(perk), Name(TheDuplicant) + " does not have the perk " + perk);
        }

        // ---------------------------------------------------------------- the Game Table

        [Then("the two Duplicants finish a game at the Game Table within {int} minutes")]
        public static IEnumerator FinishGame(int minutes)
        {
            GameTable table = ScenarioContext.Get("the Game Table").GetComponent<GameTable>();
            int games = GameTable.Games;
            yield return Wait.GameTime(minutes * 60f, () => GameTable.Games > games,
                () => "no game finished; " + Name(First) + ": " + Doing(First) + ", " + Name(Second) + ": " + Doing(Second) + ", seats taken " + table.Seats.Count(s => s.worker != null));
        }

        private static string Doing(MinionIdentity m)
        {
            Chore ch = m.GetComponent<ChoreDriver>().GetCurrentChore();
            return ch == null ? "idle" : ch.choreType.Id;
        }

        // ---------------------------------------------------------------- the shared Comfy Bed

        private static GameObject Bed(string which) => ScenarioContext.Get(which);

        [Given("two finished Comfy Beds in the lab")]
        public static IEnumerator TwoComfyBeds()
        {
            ScenarioContext.SetupOnly("placing two beds");
            BuildingDef def = Assets.GetBuildingDef("LuxuryBed");
            for (int i = 0; i < 2; i++)
            {
                GameObject go = BuildAt("LuxuryBed", Lab.NextFloorCell(def.WidthInCells));
                ScenarioContext.Objects[i == 0 ? "the first Comfy Bed" : "the second Comfy Bed"] = go;
            }
            yield return Kit.Frames(5);
        }

        [Given("the lab is decorated")]
        public static IEnumerator Decorated()
        {
            ScenarioContext.SetupOnly("placing crown mouldings");
            for (int x = 2; x < Lab.W - 2; x += 4) BuildAt("CrownMoulding", Lab.Cell(x, Lab.H - 2));
            yield return Kit.Frames(5);
        }

        private static GameObject BuildAt(string id, int cell)
        {
            var log = new System.Text.StringBuilder();
            GameObject go = TestLab.Build(id, cell, log, "lab");
            if (go == null) throw new Exception("could not place " + id + ": " + log.ToString().Trim());
            ScenarioContext.OnCleanup(() => { if (go != null) Util.KDestroyGameObject(go); });
            return go;
        }

        [When("the player gives the {word} Comfy Bed to the {word} Duplicant")]
        public static IEnumerator GiveBed(string bed, string dupe)
        {
            Assign(Bed("the " + bed + " Comfy Bed").GetComponent<Ownable>(), Dupe("the " + dupe + " Duplicant"));
            yield return Kit.Frames(5);
        }

        [When("the player gives the Comfy Bed to the {word} Duplicant")]
        public static IEnumerator GiveTheBed(string dupe)
        {
            Assign(Bed("the Comfy Bed").GetComponent<Ownable>(), Dupe("the " + dupe + " Duplicant"));
            yield return Kit.Frames(5);
        }

        [When("the player gives the Comfy Bed's second sleeper spot to the {word} Duplicant")]
        public static IEnumerator GiveSideB(string dupe)
        {
            SharedBed shared = Expect.NotNull(Bed("the Comfy Bed").GetComponent<SharedBed>(), "a second sleeper spot on the Comfy Bed");
            Ownable side = Expect.NotNull(shared.SideB, "a second sleeper spot on the Comfy Bed");
            Assign(side, Dupe("the " + dupe + " Duplicant"));
            yield return Kit.Frames(5);
        }

        private static void Assign(Ownable o, MinionIdentity m)
        {
            o.Unassign();
            o.Assign(m);
            ScenarioContext.OnCleanup(() => { if (o != null) o.Unassign(); });
        }

        [Then("the Comfy Bed has a second sleeper spot")]
        public static void HasSideB()
        {
            SharedBed shared = Bed("the Comfy Bed").GetComponent<SharedBed>();
            Expect.That(shared != null && shared.SideB != null, "the Comfy Bed has no second sleeper spot");
        }

        [Then("the second Duplicant may not take the Comfy Bed's second sleeper spot")]
        public static IEnumerator SideBRefused()
        {
            SharedBed shared = Bed("the Comfy Bed").GetComponent<SharedBed>();
            MinionAssignablesProxy proxy = Second.assignableProxy.Get();
            Expect.That(!shared.SideB.CanAssignTo(proxy), Name(Second) + " (not the owner's partner) may take the second spot");
            shared.SideB.Assign(Second);
            yield return Kit.Frames(5);
            Expect.That(!shared.SideB.IsAssignedTo(Second), Name(Second) + " took the second spot");
        }

        [Then("both Duplicants sleep in the Comfy Bed within {int} minutes")]
        public static IEnumerator BothSleep(int minutes)
        {
            GameObject bed = Bed("the Comfy Bed");
            SharedBed shared = bed.GetComponent<SharedBed>();
            GameObject sideB = shared != null && shared.SideB != null ? shared.SideB.gameObject : null;
            yield return Wait.GameTime(minutes * 60f, () => SleepsOn(First, bed) && sideB != null && SleepsOn(Second, sideB),
                () => Name(First) + ": " + Doing(First) + ", " + Name(Second) + ": " + Doing(Second));
            // Long enough for the ledger's presence check (every 4 s) to see them asleep together.
            yield return Wait.GameTime(10f);
        }

        private static bool SleepsOn(MinionIdentity m, GameObject spot)
        {
            Workable w = m.GetComponent<WorkerBase>().GetWorkable();
            return m.GetComponent<ChoreDriver>().GetCurrentChore() is SleepChore && w is Sleepable && w.gameObject == spot;
        }

        [Then("the lab is a Private Bedroom within {int} seconds")]
        public static IEnumerator PrivateBedroom(int seconds)
        {
            Room room = null;
            yield return Wait.GameTime(seconds, () => (room = Game.Instance.roomProber.GetCavityForCell(Lab.Cell(Lab.W / 2, 2))?.room) != null
                    && room.roomType == Db.Get().RoomTypes.PrivateBedroom,
                () => "the lab is " + (room == null ? "no room" : Names.Plain(room.roomType.Name)));
        }

        // ---------------------------------------------------------------- seats near friends

        [Given("Beach Chairs at {int}, {int} and {int} cells along the lab")]
        public static IEnumerator Chairs(int x1, int x2, int x3)
        {
            ScenarioContext.SetupOnly("placing chairs");
            foreach (int x in new[] { x1, x2, x3 }) ScenarioContext.Objects["the chair at " + x] = BuildAt("BeachChair", Lab.Cell(x, 1));
            yield return Kit.Frames(5);
        }

        private static GameObject RelaxTarget(MinionIdentity m)
        {
            Chore c = m.GetComponent<ChoreDriver>().GetCurrentChore();
            return c != null && c.choreType == Db.Get().ChoreTypes.Relax ? c.gameObject : null;
        }

        private static string ChairOf(GameObject go)
        {
            if (go == null) return "no chair";
            foreach (KeyValuePair<string, GameObject> kv in ScenarioContext.Objects)
                if (kv.Value == go) return kv.Key;
            return go.name;
        }

        [Given("the first Duplicant relaxes on the chair at {int}")]
        public static IEnumerator FirstRelaxes(int x)
        {
            ScenarioContext.SetupOnly("seating a Duplicant");
            GameObject chair = ScenarioContext.Get("the chair at " + x);
            Teleport(Second, 1);
            for (int attempt = 0; attempt < 3 && RelaxTarget(First) != chair; attempt++)
            {
                Fresh(First);
                Teleport(First, x - 1);
                AllDay(Db.Get().ScheduleGroups.Recreation, First);
                First.GetComponent<ChoreDriver>().StopChore();
                yield return Wait.GameTime(30f, () => RelaxTarget(First) != null);
                if (RelaxTarget(First) != chair) AllDay(Db.Get().ScheduleGroups.Worktime, First);
            }
            Expect.That(RelaxTarget(First) == chair, Name(First) + " relaxes on " + ChairOf(RelaxTarget(First)));
        }

        [When("the second Duplicant has a break at the start of the lab")]
        public static IEnumerator SecondBreak()
        {
            Fresh(Second);
            Teleport(Second, 2);
            AllDay(Db.Get().ScheduleGroups.Recreation, Second);
            yield return Kit.Frames(3);
        }

        [Then("the second Duplicant heads for the chair at {int}")]
        public static IEnumerator HeadsFor(int x)
        {
            GameObject chair = ScenarioContext.Get("the chair at " + x);
            yield return Wait.GameTime(30f, () => RelaxTarget(Second) != null, () => Name(Second) + " does not relax: " + Doing(Second));
            Expect.That(RelaxTarget(Second) == chair, Name(Second) + " heads for " + ChairOf(RelaxTarget(Second)) + ", not the chair at " + x);
        }

        // ---------------------------------------------------------------- matches and arguments

        [Given("the Arcade Cabinet is powered")]
        public static void ArcadePowered()
        {
            ScenarioContext.SetupOnly("powering the arcade");
            Power();
        }

        /// <summary>Power the arcade by hand (no wires in the lab): off every circuit, marked powered.</summary>
        private static void Power()
        {
            GameObject arcade = ScenarioContext.Get("the Arcade Cabinet");
            if (arcade.TryGetComponent(out EnergyConsumer ec) && !ec.IsPowered)
            {
                Game.Instance.circuitManager.Disconnect(ec, false);
                Game.Instance.energySim.RemoveEnergyConsumer(ec);
                ec.SetConnectionStatus(CircuitManager.ConnectionStatus.Powered);
            }
        }

        [Then("the two Duplicants finish a match at the Arcade Cabinet within {int} minutes")]
        public static IEnumerator FinishMatch(int minutes)
        {
            int matches = Competition.Matches;
            ArcadeMachine arcade = ScenarioContext.Get("the Arcade Cabinet").GetComponent<ArcadeMachine>();
            yield return Wait.GameTime(minutes * 60f, () => { Power(); return Competition.Matches > matches; },
                () => "no match; players " + arcade.players.Count + ", " + Name(First) + ": " + Doing(First) + ", " + Name(Second) + ": " + Doing(Second));
        }

        [Given("the Water Cooler is full")]
        public static IEnumerator CoolerFull()
        {
            ScenarioContext.SetupOnly("filling the water cooler");
            GameObject cooler = ScenarioContext.Get("the Water Cooler");
            cooler.GetComponent<Storage>().AddLiquid(SimHashes.Water, 50f, 293f, byte.MaxValue, 0);
            cooler.GetComponent<WaterCooler>().UpdateDrinkChores();
            yield return Kit.Frames(3);
        }

        [Given("every argument roll goes against them")]
        public static void RollsAgainst()
        {
            ScenarioContext.SetupOnly("fixing the dice");
            Competition.RollOverride = 0f;
            Competition.ResetDay();
            ScenarioContext.OnCleanup(() => Competition.RollOverride = null);
        }

        [Then("the two Duplicants argue within {int} minutes")]
        public static IEnumerator Argue(int minutes)
        {
            int arguments = Competition.Arguments;
            yield return Wait.GameTime(minutes * 60f, () => Competition.Arguments > arguments,
                () => "no argument; " + Name(First) + ": " + Doing(First) + ", " + Name(Second) + ": " + Doing(Second));
        }

        // ---------------------------------------------------------------- parties

        [Given("a Recreation Room lab with {int} Mush Bars")]
        public static IEnumerator RecRoomLab(int bars)
        {
            yield return Lab.Make(20, 7);
            KeepLife();
            BuildAt("BeachChair", Lab.Cell(3, 1));
            BuildAt("CrownMoulding", Lab.Cell(10, 5));
            GameObject food = TestLab.Spawn("MushBar", Lab.Cell(14, 1));
            food.GetComponent<PrimaryElement>().Units = bars;
            ScenarioContext.OnCleanup(() => { if (food != null) Util.KDestroyGameObject(food); });
            LifePlanner pl = LifePlanner.Instance;
            if (pl != null)
            {
                foreach (PlannedEvent old in pl.Plans.ToList()) pl.Remove(old.Id);
                foreach (DupeLifeCake stray in DupeLifeCake.Live.ToList()) stray.Remove();
                pl.SetRegularEvery(0);
                pl.bonusIds.Clear();
                pl.bonusCycles.Clear();
            }
            yield return Wait.GameTime(3f);
            Room room = LabRoom();
            Expect.That(room != null && room.roomType == Db.Get().RoomTypes.RecRoom, "the lab is " + (room == null ? "no room" : Names.Plain(room.roomType.Name)));
        }

        private static Room LabRoom() => Game.Instance.roomProber.GetCavityForCell(Lab.Cell(9, 2))?.room;

        [When("the player plans a party in the lab for today from the Colony life screen")]
        public static IEnumerator PlanParty()
        {
            foreach (MinionIdentity m in new[] { First, Second }) AllowAll(m);
            AllDay(Db.Get().ScheduleGroups.Worktime, First, Second);
            Kit.Deselect();
            Expect.That(ColonyLifeMenu.Open(), "the Colony life screen does not open");
            ScenarioContext.OnCleanup(() => ManagementMenu.Instance?.CloseAll());
            yield return Kit.RealSeconds(1f);
            ColonyLifeScreen s = Expect.NotNull(ColonyLifeScreen.Instance, "the Colony life screen");
            s.ShowPage(ColonyLifeScreen.Page.Overview);
            yield return Kit.Frames(3);
            s.days[0].Root.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            yield return Kit.Frames(5);
            PlanWindow w = Expect.NotNull(PlanWindow.Current, "Plan an event (the first day of the calendar does not open it)");
            List<Room> rooms = LifePlanner.RecRooms();
            w.roomIndex = Math.Max(0, rooms.IndexOf(LabRoom()));
            w.kind = EventKind.Party;
            w.Fill();
            Expect.That(w.CanPlan, "the party cannot be planned: " + string.Join(" | ", Kit.Texts(w.gameObject).ToArray()));
            w.Confirm();
            yield return Kit.Frames(3);
            ManagementMenu.Instance.CloseAll();
            yield return Kit.Frames(3);
        }

        private static void AllowAll(MinionIdentity m)
        {
            ChoreConsumer consumer = m.GetComponent<ChoreConsumer>();
            foreach (ChoreGroup g in Db.Get().ChoreGroups.resources)
            {
                if (consumer.IsPermittedByUser(g)) continue;
                consumer.SetPermittedByUser(g, true);
                ScenarioContext.OnCleanup(() => { if (consumer != null) consumer.SetPermittedByUser(g, false); });
            }
        }

        private static PlannedEvent Party() =>
            LifePlanner.Instance?.Plans.FirstOrDefault(x => x.Kind == EventKind.Party && !x.Standing);

        [Then("a party cake appears in the lab within {int} seconds")]
        public static IEnumerator CakeAppears(int seconds)
        {
            DupeLifeCake cake = null;
            yield return Wait.GameTime(seconds, () => Party() != null && (cake = LifePlanner.Instance.CakeOf(Party().Id)) != null,
                () => Party() == null ? "no party planned" : "no cake");
            Expect.That(LifePlanner.RecRoomAt(Grid.PosToCell(cake)) == LabRoom(), "the cake is not in the lab");
        }

        [Then("the cake is baked within {int} minutes")]
        public static IEnumerator CakeBaked(int minutes)
        {
            PlannedEvent party = Party();
            DupeLifeCake cake = LifePlanner.Instance.CakeOf(party.Id);
            yield return Wait.GameTime(minutes * 60f, () => cake == null || cake.Ready,
                () => "the cake has " + cake.TiersDone + " tiers; " + Name(First) + ": " + Doing(First) + ", " + Name(Second) + ": " + Doing(Second));
            Expect.That(cake != null, "the cake is gone");
        }

        [Then("both Duplicants come to the party within {int} minutes")]
        public static IEnumerator ComeToParty(int minutes)
        {
            PlannedEvent party = Party();
            foreach (MinionIdentity m in new[] { First, Second })
                m.GetComponent<Effects>().Remove(LifePlanner.RecentlyPartied);
            yield return Wait.GameTime(minutes * 60f, () => party.Came.Contains(Id(First)) && party.Came.Contains(Id(Second)),
                () => "came: " + party.Came.Count + "; " + Name(First) + ": " + Doing(First) + ", " + Name(Second) + ": " + Doing(Second));
        }

        // ---------------------------------------------------------------- Dupe Life's state

        private const string Kept = "dupe life kept";

        /// <summary>Notes the ledger, the planner, the colony settings and every record, put back when the scenario ends.</summary>
        private static void KeepLife()
        {
            if (ScenarioContext.Values.ContainsKey(Kept)) return;
            ScenarioContext.Values[Kept] = true;
            Game game = Game.Instance;
            SocialLedger ledger = SocialLedger.instance;
            LifePlanner planner = LifePlanner.Instance;
            LifeColony colony = LifeColony.Instance;
            var noted = new Dictionary<object, Dictionary<FieldInfo, object>>();
            if (ledger != null) noted[ledger] = Note(ledger);
            if (planner != null) noted[planner] = Note(planner);
            if (colony != null) noted[colony] = Note(colony);
            var records = new Dictionary<LifeRecord, Dictionary<FieldInfo, object>>();
            foreach (MinionIdentity m in Kit.Dupes())
            {
                LifeRecord rec = LifeRecord.Of(m);
                if (rec != null) records[rec] = Note(rec);
            }
            ScenarioContext.OnCleanup(() =>
            {
                if (Game.Instance != game) return;
                if (ledger != null)
                {
                    Apply(ledger, noted[ledger]);
                    ledger.byKey.Clear();
                    foreach (PairData p in ledger.pairs) ledger.byKey[PairData.Key(p.A, p.B)] = p;
                    PairData.TieVersion++;
                }
                if (planner != null)
                {
                    foreach (PlannedEvent p in planner.Plans.ToList()) planner.Remove(p.Id);
                    foreach (DupeLifeCake stray in DupeLifeCake.Live.ToList()) stray.Remove();
                    int nextId = planner.nextId, lastDay = planner.lastDay, anniversaryDay = planner.anniversaryDay;
                    Apply(planner, noted[planner]);
                    planner.nextId = Math.Max(nextId, planner.nextId);
                    planner.lastDay = lastDay;
                    planner.anniversaryDay = anniversaryDay;
                }
                if (colony != null) Apply(colony, noted[colony]);
                foreach (KeyValuePair<LifeRecord, Dictionary<FieldInfo, object>> kv in records)
                {
                    if (kv.Key == null) continue;
                    // The day moves on with the clock: a day noted before a new cycle put back would be closed again.
                    int day = kv.Key.day;
                    Apply(kv.Key, kv.Value);
                    kv.Key.day = day;
                    kv.Key.UpdateThrivingEffect();
                    kv.Key.SyncPerks();
                }
            });
        }

        private static Dictionary<FieldInfo, object> Note(object component) =>
            component.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Where(f => f.IsDefined(typeof(KSerialization.Serialize), true)).ToDictionary(f => f, f => DeepCopy(f.GetValue(component)));

        private static void Apply(object component, Dictionary<FieldInfo, object> noted)
        {
            foreach (KeyValuePair<FieldInfo, object> f in noted) f.Key.SetValue(component, DeepCopy(f.Value));
        }

        /// <summary>Copies lists and plain data objects (every field), keeping values and strings as they are.</summary>
        private static object DeepCopy(object v)
        {
            if (v == null) return null;
            Type t = v.GetType();
            if (t.IsValueType || v is string) return v;
            if (v is IList list)
            {
                IList copy = (IList)Activator.CreateInstance(t);
                foreach (object x in list) copy.Add(DeepCopy(x));
                return copy;
            }
            object o = Activator.CreateInstance(t, true);
            for (Type b = t; b != null && b != typeof(object); b = b.BaseType)
                foreach (FieldInfo f in b.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    f.SetValue(o, DeepCopy(f.GetValue(v)));
            return o;
        }
    }
}
