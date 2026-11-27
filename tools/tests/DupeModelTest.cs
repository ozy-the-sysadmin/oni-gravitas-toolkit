// Duplicant customiser, stage A: the points model against the game's real tables, and spawn checks. Run in a loaded colony
// (any; DLC content is used when the save has it). arg: ';'-separated steps (default: all of them in this order).
//   prices          trait prices = the game's rarity / statBonus (and the mock-up's sample values)
//   rolls[:n]       n game rolls (starter and pod): untouched = 0 left, budget = worth, no interest below base,
//                   an untouched session writes the stats back byte for byte
//   invariants[:n]  the mock-up's invariants over n rolls: remove→add restorable, add→remove exact, chip = change, traits round-trip
//   random[:n]      n random action sequences: every preview equals the real change, refusals change nothing, undo/redo exact,
//                   Reset = roll, chooser Back reverts
//   limits          8 traits, 6 interests, 40 points, cap 12 / 20, conflicts from the game's exclusion data
//   spawn           an edited standard (5 interests, 8 traits incl. a skill trait) and Bionic Duplicant spawn with exactly the shown values
//   carepackages    the eligible list equals the game's own filter of Immigration.carePackages
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Klei.AI;
using GravitasToolkit.Features.DupeGeneration;
using TUNING;
using UnityEngine;

namespace ToolkitTests
{
    public static class DupeModelTest
    {
        private const string All = "prices;rolls:200;invariants:40;random:60;limits;spawn;carepackages";

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("DupeModel " + arg, output);
            foreach (string raw in (string.IsNullOrEmpty(arg) ? All : arg).Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                int colon = step.IndexOf(':');
                string name = colon < 0 ? step : step.Substring(0, colon);
                int n = colon < 0 ? 0 : int.Parse(step.Substring(colon + 1));
                r.Info("> " + step);
                try
                {
                    switch (name)
                    {
                        case "prices": Prices(r); break;
                        case "rolls": Rolls(r, n > 0 ? n : 200); break;
                        case "invariants": Invariants(r, n > 0 ? n : 40); break;
                        case "random": RandomActions(r, n > 0 ? n : 60); break;
                        case "limits": Limits(r); break;
                        case "spawn": Spawn(r); break;
                        case "carepackages": CarePackages(r); break;
                        default: r.Check(false, "unknown step " + name); break;
                    }
                }
                catch (Exception e)
                {
                    r.Check(false, step + " threw", e.ToString());
                }
                yield return null;
            }
            r.Summary();
        }

        private static DupeCatalog C => DupeCatalog.Current;

        private static MinionStartingStats NewRoll(bool starter, bool bionic = false)
        {
            Tag model = bionic ? GameTags.Minions.Models.Bionic : GameTags.Minions.Models.Standard;
            return new MinionStartingStats(new List<Tag> { model }, starter);
        }

        private static DupeSession Session(MinionStartingStats stats, bool starter, int seed, bool points = true) =>
            new DupeSession(null, stats, starter, canReroll: true, pointsOption: points, aquatic: false, seed: seed);

        // ------------------------------------------------------------------ prices

        private static void Prices(Report r)
        {
            int bad = 0;
            foreach (DupeTraitInfo t in C.RollableTraits)
            {
                DUPLICANTSTATS.TraitVal v = DUPLICANTSTATS.GetTraitVal(t.Id);
                int want = t.Kind == DupeTraitKind.Positive ? v.rarity - v.statBonus : -v.statBonus;
                if (t.Price != want) { bad++; r.Info("price " + t.Id + " " + t.Price + " want " + want); }
            }
            r.Check(bad == 0, "every rollable trait: positive = rarity − statBonus, negative = −statBonus (" + C.RollableTraits.Count + " traits)");
            void Is(string id, int price)
            {
                DupeTraitInfo t = C.TraitOf(id);
                if (t != null) r.Equal(price, t.Price, "price " + id);
            }
            Is("MoleHands", 3); Is("SlowLearner", -3); Is("CantResearch", 0); Is("Hemophobia", 0); Is("CantDig", -4); Is("Anemic", -5); Is("Narcolepsy", -5);
            DupeTraitInfo skill = C.RollableTraits.FirstOrDefault(t => t.Group == DupeTraitGroup.Skill);
            r.Check(skill == null || skill.Price == skill.Rarity + 4, "skill traits cost rarity + 4", skill?.Id + " " + skill?.Price);
            r.Check(C.RollableTraits.Where(t => t.Kind == DupeTraitKind.Negative).Any(t => t.Group == DupeTraitGroup.CannotDo), "a negative trait is grouped Cannot do");
            r.Check(C.RollableTraits.Any(t => t.Group == DupeTraitGroup.Skill && t.SkillTier >= 1 && t.SkillTier <= 3), "skill traits carry their tier 1-3");
        }

        // ------------------------------------------------------------------ rolls

        private static void Rolls(Report r, int n)
        {
            int notZero = 0, below = 0, notRolled = 0, rewrite = 0, swapped = 0;
            for (int i = 0; i < n; i++)
            {
                bool starter = i % 2 == 0;
                MinionStartingStats stats = NewRoll(starter, bionic: i % 10 == 9 && Game.IsDlcActiveForCurrentSave(DlcManager.DLC3_ID));
                string before = Describe(stats);
                DupeSession s = Session(stats, starter, i);
                DupeState d = s.State;
                if (DupeRules.Left(d) != 0 || d.Budget != DupeRules.Spent(d) || d.Budget != d.RolledBudget) notZero++;
                for (int a = 0; a < DupeCatalog.AttributeCount; a++)
                {
                    if (DupeRules.HasAttribute(d, a) && DupeRules.Level(d, a) < DupeRules.BaseOf(d, a)) below++;
                }
                int sum = DUPLICANTSTATS.ALL_ATTRIBUTES.Sum(id => stats.StartingLevels.TryGetValue(id, out int v) ? v : 0);
                int modelSum = Enumerable.Range(0, DupeCatalog.AttributeCount).Sum(a => DupeRules.HasAttribute(d, a) ? DupeRules.Level(d, a) : 0);
                if (!d.Bionic && sum != modelSum) swapped++;
                if (!s.IsRolled) notRolled++;
                s.Commit();
                if (Describe(stats) != before) { rewrite++; r.Info("rewrite changed " + before + " -> " + Describe(stats)); }
            }
            r.Check(notZero == 0, n + " untouched rolls price out to their own budget (0 left)", notZero + " failed");
            r.Check(below == 0, "no interest below its base", below + " found");
            r.Check(notRolled == 0, "an untouched session is the roll (Reset disabled)", notRolled + " failed");
            r.Check(rewrite == 0, "OK on an untouched session leaves the game's stats exactly as rolled", rewrite + " changed");
            r.Info(swapped + " rolls had the game's disabled-chore attribute swap (normalised in the model)");
        }

        private static string Describe(MinionStartingStats s)
        {
            return s.Name + "|" + string.Join(",", s.Traits.Select(t => t.Id)) + "|" + string.Join(",", s.skillAptitudes.Select(p => p.Key.Id + "=" + p.Value))
                + "|" + string.Join(",", s.StartingLevels.Select(p => p.Key + "=" + p.Value)) + "|" + s.stressTrait?.Id + "|" + s.joyTrait?.Id + "|" + s.overrideOutfitID;
        }

        // ------------------------------------------------------------------ the mock-up's invariants

        private static void Invariants(Report r, int n)
        {
            var bad = new List<string>();
            int checks = 0;
            var rnd = new System.Random(77);
            int[] ex = new int[DupeCatalog.AttributeCount], ra = new int[DupeCatalog.AttributeCount];
            for (int i = 0; i < n; i++)
            {
                bool starter = i % 2 == 0;
                DupeState d = Session(NewRoll(starter), starter, i).State.Clone();
                d.Budget += 20;   // room to move, as the mock-up's test
                Array.Clear(d.Raised, 0, d.Raised.Length);
                for (int step = 0; step < 25; step++)
                {
                    foreach (DupeInterestInfo x in d.Interests.ToList())
                    {
                        if (d.Interests.Count < 2) break;
                        checks++;
                        DupeState t1 = d.Clone();
                        DupeRules.ApplyRemoveInterest(t1, x, ex, ra);
                        DupePreview why = DupeRules.AddInterest(t1, x, ex);
                        if (!why.Allowed) { bad.Add("re-add " + x.Id + ": " + why.Reason); continue; }
                        DupeState t2 = t1.Clone();
                        DupeRules.ApplyAddInterest(t2, x, ex);
                        int need = 0;
                        for (int a = 0; a < DupeCatalog.AttributeCount; a++)
                        {
                            if (!DupeRules.HasAttribute(d, a)) continue;
                            if (DupeRules.Level(t2, a) > DupeRules.Level(d, a)) bad.Add("re-add " + x.Id + " left a level higher");
                            need += DupeRules.Level(d, a) - DupeRules.Level(t2, a);
                        }
                        if (DupeRules.Left(t2) - need != DupeRules.Left(d)) bad.Add("re-add " + x.Id + " not restorable");
                    }
                    foreach (DupeInterestInfo y in C.Interests)
                    {
                        if (d.Interests.Contains(y) || !DupeRules.AddInterest(d, y, ex).Allowed) continue;
                        checks++;
                        int chip = DupeRules.AddInterest(d, y, ex).LeftChange;
                        DupeState t = d.Clone();
                        DupeRules.ApplyAddInterest(t, y, ex);
                        if (DupeRules.Left(t) - DupeRules.Left(d) != chip) bad.Add("chip " + y.Id);
                        DupeState back = t.Clone();
                        DupeRules.ApplyRemoveInterest(back, y, ex, ra);
                        if (!SameLevels(back, d) || DupeRules.Left(back) != DupeRules.Left(d)) bad.Add("add-remove " + y.Id);
                    }
                    foreach (DupeTraitInfo x in d.Traits.Where(z => !d.Locked.Contains(z)).ToList())
                    {
                        if (!DupeRules.RemoveTrait(d, x, "").Allowed) continue;
                        checks++;
                        DupeState t = d.Clone();
                        t.Traits.Remove(x);
                        DupePreview re = DupeRules.AddTrait(t, x);
                        if (!re.Allowed) bad.Add("re-add trait " + x.Id + ": " + re.Reason);
                        t.Traits.Add(x);
                        if (DupeRules.Left(t) != DupeRules.Left(d)) bad.Add("trait round trip " + x.Id);
                    }
                    // a random move: a stepper, an add or a remove
                    double p = rnd.NextDouble();
                    List<int> attrs = Enumerable.Range(0, DupeCatalog.AttributeCount).Where(a => DupeRules.HasAttribute(d, a)).ToList();
                    int at = attrs[rnd.Next(attrs.Count)];
                    if (p < .3 && DupeRules.StepUp(d, at).Allowed) { d.Extra[at]++; d.Raised[at] = 0; }
                    else if (p < .5 && DupeRules.StepDown(d, at).Allowed) { d.Extra[at]--; d.Raised[at] = 0; }
                    else if (p < .75)
                    {
                        DupeInterestInfo y = C.Interests[rnd.Next(C.Interests.Count)];
                        if (!d.Interests.Contains(y) && DupeRules.AddInterest(d, y, ex).Allowed) DupeRules.ApplyAddInterest(d, y, ex);
                    }
                    else if (d.Interests.Count > 1) DupeRules.ApplyRemoveInterest(d, d.Interests[rnd.Next(d.Interests.Count)], ex, ra);
                    if (DupeRules.Left(d) < 0 || attrs.Any(a => DupeRules.Level(d, a) < DupeRules.BaseOf(d, a))) bad.Add("invalid state");
                }
            }
            r.Check(bad.Count == 0 && checks > 1000, "invariants over " + n + " Duplicants, " + checks + " checks: remove→add restorable, add→remove exact, chip = change, traits round-trip",
                string.Join("; ", bad.Distinct().Take(6).ToArray()));
        }

        private static bool SameLevels(DupeState a, DupeState b)
        {
            for (int i = 0; i < DupeCatalog.AttributeCount; i++)
            {
                bool ha = DupeRules.HasAttribute(a, i), hb = DupeRules.HasAttribute(b, i);
                if (ha != hb || (ha && DupeRules.Level(a, i) != DupeRules.Level(b, i))) return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ random sequences through the session

        private static void RandomActions(Report r, int n)
        {
            var bad = new List<string>();
            int acted = 0, refused = 0;
            var rnd = new System.Random(31);
            for (int run = 0; run < n; run++)
            {
                bool starter = run % 2 == 0;
                DupeSession s = Session(NewRoll(starter), starter, run);
                DupeState rolled = s.State.Roll;
                for (int k = 0; k < 40; k++)
                {
                    int left0 = s.Left;
                    DupeState before = s.State.Clone();
                    int pick = rnd.Next(12);
                    DupePreview pv = default;
                    bool did = false, priced = true;
                    switch (pick)
                    {
                        case 0:
                        case 1:
                        {
                            IReadOnlyList<DupeTraitInfo> list = s.TraitChoices(rnd.Next(2) == 0);
                            if (list.Count == 0) continue;
                            DupeTraitInfo t = list[rnd.Next(list.Count)];
                            pv = s.PreviewAddTrait(t);
                            did = s.AddTrait(t);
                            break;
                        }
                        case 2:
                        {
                            if (s.State.Traits.Count == 0) continue;
                            DupeTraitInfo t = s.State.Traits[rnd.Next(s.State.Traits.Count)];
                            pv = s.PreviewRemoveTrait(t);
                            did = s.RemoveTrait(t);
                            break;
                        }
                        case 3:
                        {
                            IReadOnlyList<DupeInterestInfo> list = s.InterestChoices();
                            if (list.Count == 0) continue;
                            DupeInterestInfo i = list[rnd.Next(list.Count)];
                            pv = s.PreviewAddInterest(i);
                            int after = s.LevelAfterAdding(i, i.MainAttribute);
                            did = s.AddInterest(i);
                            if (did && s.Level(i.MainAttribute) != after) bad.Add("LevelAfterAdding " + i.Id);
                            break;
                        }
                        case 4:
                        {
                            DupeInterestInfo i = s.State.Interests[rnd.Next(s.State.Interests.Count)];
                            pv = s.PreviewRemoveInterest(i);
                            if (pv.Allowed && pv.LeftChange < 0) bad.Add("removing an interest cost points");
                            did = s.RemoveInterest(i);
                            break;
                        }
                        case 5:
                        case 6:
                        {
                            int a = s.State.Interests[rnd.Next(s.State.Interests.Count)].MainAttribute;
                            int delta = pick == 5 ? 1 : -1;
                            pv = s.PreviewStep(a, delta);
                            did = s.Step(a, delta);
                            break;
                        }
                        case 7:
                        {
                            int delta = rnd.Next(3) == 0 ? -1 : 1;
                            priced = false;
                            bool allowed = s.PreviewBudgetStep(delta).IsNone;
                            did = s.StepBudget(delta);
                            if (did != allowed) bad.Add("budget step preview");
                            if (did && s.Budget != before.Budget + delta) bad.Add("budget step");
                            break;
                        }
                        case 8:
                            priced = false;
                            did = s.Undo();
                            break;
                        case 9:
                            priced = false;
                            did = s.Redo();
                            break;
                        case 10:
                        {
                            priced = false;
                            s.BeginChooser();
                            IReadOnlyList<DupeTraitInfo> list = s.TraitChoices(true);
                            for (int j = 0; j < 3 && list.Count > 0; j++) s.AddTrait(list[rnd.Next(list.Count)]);
                            bool keep = rnd.Next(2) == 0;
                            s.EndChooser(keep);
                            if (!keep && !s.State.SameAs(before)) bad.Add("chooser Back did not revert");
                            break;
                        }
                        default:
                            priced = false;
                            did = s.SetLevel(s.State.Interests[0].MainAttribute, rnd.Next(0, 25));
                            break;
                    }
                    if (priced)
                    {
                        if (did)
                        {
                            acted++;
                            if (!pv.Allowed) bad.Add("acted although refused: " + pick + " " + pv.Reason);
                            if (s.Left - left0 != pv.LeftChange) bad.Add("pill " + pick + " " + pv.LeftChange + " but " + (s.Left - left0));
                        }
                        else
                        {
                            refused++;
                            if (pv.Allowed) bad.Add("allowed but not done: " + pick);
                            if (!s.State.SameAs(before)) bad.Add("refusal changed the state: " + pick);
                            if (pv.Reason.Code == DupeReasonCode.NeedsPoints && pv.Reason.Number != -pv.LeftChange - left0) bad.Add("Needs n disagrees with the pill");
                        }
                    }
                    DupeState st = s.State;
                    if (DupeRules.Left(st) < 0) bad.Add("negative left after " + pick);
                    if (st.Traits.Count > DupeRules.MaxTraits || st.Interests.Count > DupeRules.MaxInterests || st.Interests.Count < 1) bad.Add("limits broken");
                    if (st.Budget > DupeRules.MaxPoints && st.Budget > st.RolledBudget) bad.Add("budget over 40");
                    for (int a = 0; a < DupeCatalog.AttributeCount; a++)
                    {
                        if (DupeRules.HasAttribute(st, a) && DupeRules.Level(st, a) < DupeRules.BaseOf(st, a)) bad.Add("below base");
                        if (!DupeRules.HasAttribute(st, a) && st.Extra[a] != 0) bad.Add("extra on a non-interest attribute");
                    }
                }
                // undo everything returns to the opening state; Reset equals the roll
                while (s.Undo()) { }
                if (!s.State.SameAs(rolled)) bad.Add("undo to the start differs from the roll");
                while (s.Redo()) { }
                bool changed = !s.IsRolled;
                s.Reset();
                if (!s.State.SameAs(rolled)) bad.Add("Reset differs from the roll");
                if (changed && s.UndoLabel != "reset") bad.Add("Reset is not one undo step");
            }
            r.Check(bad.Count == 0 && acted > 200, n + " random sequences: " + acted + " actions, " + refused + " refusals; every pill = real change, refusals change nothing, undo/redo exact, Reset = roll",
                string.Join("; ", bad.Distinct().Take(8).ToArray()));
        }

        // ------------------------------------------------------------------ limits and conflicts

        private static void Limits(Report r)
        {
            DupeSession s = Session(NewRoll(false), false, 5);
            for (int i = 0; i < 40; i++) s.StepBudget(1);
            r.Equal(DupeRules.MaxPoints, s.Budget, "budget stops at 40");
            r.Equal(DupeReasonCode.MaxPoints, s.PreviewBudgetStep(1).Code, "\"Max 40 points\"");
            r.Equal(DupeRules.AttributeCap, s.Cap, "with added points the cap is 20");
            foreach (DupeInterestInfo i in C.Interests) s.AddInterest(i);
            r.Equal(DupeRules.MaxInterests, s.State.Interests.Count, "at most 6 interests");
            r.Equal(DupeReasonCode.MaxInterests, s.AddInterestReason.Code, "\"Max 6 interests\"");
            r.Equal(2 + 3 + 4, DupeRules.InterestSurcharge(6), "interests past 3 cost 2, 3, 4");
            for (int i = 0; i < 30; i++) s.StepBudget(-1);
            foreach (DupeTraitInfo t in s.TraitChoices(false)) s.AddTrait(t);
            foreach (DupeTraitInfo t in s.TraitChoices(true)) s.AddTrait(t);
            r.Check(s.State.Traits.Count <= DupeRules.MaxTraits, "at most 8 traits", s.State.Traits.Count.ToString());
            if (s.State.Traits.Count == DupeRules.MaxTraits) r.Equal(DupeReasonCode.MaxTraits, s.AddTraitReason.Code, "\"Max 8 traits\"");
            r.Equal(Math.Max(0, s.State.Traits.Count - 4), s.TraitSurcharge, "1 point per trait past 4");

            // default cap 12 without added points
            DupeSession v = Session(NewRoll(true), true, 6);
            DupeTraitInfo[] huge = { C.TraitOf("Anemic"), C.TraitOf("MouthBreather"), C.TraitOf("Narcolepsy") };
            foreach (DupeTraitInfo t in huge) if (t != null) v.AddTrait(t);
            while (v.State.Interests.Count > 1) v.RemoveInterest(v.State.Interests[0]);
            int a = v.State.Interests[0].MainAttribute;
            int start = v.Level(a);
            for (int i = 0; i < 30; i++) v.Step(a, 1);
            r.Check(v.Level(a) <= Math.Max(start, DupeRules.VanillaCap), "no points added: an interest stops at 12", v.Level(a) + " (from " + start + ", " + v.Left + " left)");
            DupeReasonCode stop = v.PreviewStep(a, 1).Reason.Code;
            r.Check(v.Level(a) >= DupeRules.VanillaCap ? stop == DupeReasonCode.MaxLevel : stop == DupeReasonCode.NoPointsLeft, "the + refuses with \"Max 12\" or \"No points left\"", stop.ToString());

            // conflicts straight from the game's exclusion data
            int conflicts = 0, missed = 0;
            foreach (DUPLICANTSTATS.TraitVal val in DUPLICANTSTATS.BADTRAITS.Concat(DUPLICANTSTATS.GOODTRAITS))
            {
                if (val.mutuallyExclusiveTraits == null) continue;
                DupeTraitInfo t = C.TraitOf(val.id);
                foreach (string other in val.mutuallyExclusiveTraits)
                {
                    DupeTraitInfo o = C.TraitOf(other);
                    if (t == null || o == null) continue;
                    var d = new DupeState();
                    d.CopyFrom(s.State);
                    d.Traits.Clear();
                    d.Traits.Add(o);
                    d.Budget = 40;
                    conflicts++;
                    if (DupeRules.AddTrait(d, t).Reason.Code != DupeReasonCode.NotWith) missed++;
                    d.Traits[0] = t;
                    if (DupeRules.AddTrait(d, o).Reason.Code != DupeReasonCode.NotWith) missed++;
                }
                if (val.mutuallyExclusiveAptitudes == null) continue;
                foreach (DupeInterestInfo interest in C.Interests.Where(i => val.mutuallyExclusiveAptitudes.Contains(i.Group.IdHash)))
                {
                    DupeTraitInfo t2 = C.TraitOf(val.id);
                    var d = new DupeState();
                    d.CopyFrom(s.State);
                    d.Traits.Clear();
                    d.Interests.Clear();
                    d.Interests.Add(interest);
                    Array.Clear(d.Extra, 0, d.Extra.Length);
                    d.Budget = 40;
                    conflicts++;
                    if (DupeRules.AddTrait(d, t2).Reason.Code != DupeReasonCode.NotWith) missed++;
                }
            }
            r.Check(missed == 0 && conflicts > 10, conflicts + " trait/trait and trait/interest exclusions refused both ways", missed + " missed");
        }

        // ------------------------------------------------------------------ spawn checks

        private static void Spawn(Report r)
        {
            // standard: 5 interests, 8 traits with a skill trait, levels, reactions, outfit, name
            MinionStartingStats stats = NewRoll(false);
            DupeSession s = Session(stats, false, 9);
            for (int i = 0; i < 40; i++) s.StepBudget(1);
            DupeTraitInfo skill = s.TraitChoices(true).FirstOrDefault(t => t.Group == DupeTraitGroup.Skill && !t.Id.Contains("Swimming"));
            if (skill != null) s.AddTrait(skill);
            foreach (DupeInterestInfo i in s.InterestChoices().ToList())
            {
                if (s.State.Interests.Count >= 5) break;
                s.AddInterest(i);
            }
            foreach (DupeTraitInfo t in s.TraitChoices(false).ToList())
            {
                if (s.State.Traits.Count >= 8) break;
                s.AddTrait(t);
            }
            foreach (DupeInterestInfo i in s.State.Interests) s.SetLevel(i.MainAttribute, 9);
            IReadOnlyList<DupeTraitInfo> stress = s.StressChoices();
            if (stress.Count > 1) s.SetStress(stress.First(t => t != s.State.Stress));
            IReadOnlyList<DupeOutfitInfo> outfits = s.OutfitChoices();
            if (outfits.Count > 1) s.SetOutfit(outfits[outfits.Count - 1].Id);
            s.Rename("Testbert");
            r.Check(s.State.Interests.Count == 5 && s.State.Traits.Count == 8, "edited: 5 interests, 8 traits",
                s.State.Interests.Count + " / " + s.State.Traits.Count + " left " + s.Left);
            s.Commit();
            CheckSpawn(r, "standard", s.State, stats, skill);

            if (Game.IsDlcActiveForCurrentSave(DlcManager.DLC3_ID))
            {
                MinionStartingStats bio = NewRoll(false, bionic: true);
                DupeSession b = Session(bio, false, 10);
                DupeTraitInfo booster = b.BoosterChoices().FirstOrDefault(t => t != b.Booster);
                DupeTraitInfo bug = b.BugChoices().FirstOrDefault(t => t != b.Bug);
                r.Check(b.SetBooster(booster) && b.SetBug(bug), "Bionic: booster and bug replaced");
                r.Check(b.State.Traits.Count(t => t.Kind == DupeTraitKind.Booster) == 1 && b.State.Traits.Count(t => t.Kind == DupeTraitKind.Bug) == 1, "Bionic: exactly one booster and one bug");
                b.Commit();
                CheckSpawn(r, "Bionic", b.State, bio, null);
            }
        }

        private static void CheckSpawn(Report r, string what, DupeState d, MinionStartingStats stats, DupeTraitInfo skill)
        {
            GameObject prefab = Assets.GetPrefab(BaseMinionConfig.GetMinionIDForModel(stats.personality.model));
            GameObject go = Util.KInstantiate(prefab);
            try
            {
                MinionIdentity any = Components.LiveMinionIdentities.Items.FirstOrDefault(m => m != null);
                go.transform.SetLocalPosition(any != null ? any.transform.GetPosition() : Vector3.zero);
                go.SetActive(true);
                Immigration.Instance.ApplyDefaultPersonalPriorities(go);
                stats.Apply(go);

                // GetTraitIds lists the saved traits only: the model's base trait is applied but not saved (ShouldSave false).
                string baseTrait = BaseMinionConfig.GetMinionBaseTraitIDForModel(stats.personality.model);
                List<string> want = new List<string>();
                want.AddRange(d.Traits.Select(t => t.Id));
                want.Add(d.Stress.Id);
                want.Add(d.Joy.Id);
                Traits traits = go.GetComponent<Traits>();
                List<string> got = traits.GetTraitIds().Where(t => t != baseTrait).ToList();
                r.Check(want.SequenceEqual(got) && traits.HasTrait(baseTrait), what + ": traits exactly as shown (no loss, no double), base trait applied",
                    "want " + string.Join(",", want.ToArray()) + " got " + string.Join(",", got.ToArray()));

                MinionResume resume = go.GetComponent<MinionResume>();
                var wantInterests = new HashSet<string>(d.Interests.Select(i => i.Id));
                var gotInterests = new HashSet<string>(resume.AptitudeBySkillGroup.Where(p => p.Value > 0).Select(p => Db.Get().SkillGroups.TryGet(p.Key)?.Id));
                r.Check(wantInterests.SetEquals(gotInterests), what + ": interests exactly as shown", string.Join(",", gotInterests.ToArray()));

                AttributeLevels levels = go.GetComponent<AttributeLevels>();
                var wrong = new List<string>();
                for (int a = 0; a < DupeCatalog.AttributeCount; a++)
                {
                    string id = DUPLICANTSTATS.ALL_ATTRIBUTES[a];
                    int shown = DupeRules.HasAttribute(d, a) ? DupeRules.Level(d, a) : (stats.StartingLevels.TryGetValue(id, out int v) ? v : 0);
                    int level = levels.GetLevel(Db.Get().Attributes.Get(id));
                    if (level != shown) wrong.Add(id + " " + level + "≠" + shown);
                }
                r.Check(wrong.Count == 0, what + ": attribute levels exactly as shown", string.Join(", ", wrong.ToArray()));

                if (skill != null)
                {
                    string skillId = skill.Id.Substring("GrantSkill_".Length);
                    r.Check(resume.HasBeenGrantedSkill(skillId), what + ": the skill trait granted " + skillId);
                }
                r.Equal(d.Name, go.GetComponent<MinionIdentity>().GetProperName(), what + ": name");
                if (d.Outfit != null)
                {
                    Option<ClothingOutfitTarget> outfit = ClothingOutfitTarget.TryFromTemplateId(d.Outfit);
                    string[] items = go.GetComponent<WearableAccessorizer>().GetClothingItemsIds(ClothingOutfitUtility.OutfitType.Clothing);
                    r.Check(outfit.IsSome() && new HashSet<string>(outfit.Unwrap().ReadItems()).SetEquals(items), what + ": outfit worn");
                }
            }
            finally
            {
                Util.KDestroyGameObject(go);
            }
        }

        // ------------------------------------------------------------------ care packages

        private static void CarePackages(Report r)
        {
            List<DupeCarePackage> list = DupeCustomiser.EligibleCarePackages();
            var game = new HashSet<string>(Immigration.Instance.carePackages.Where(c => c.requirement == null || c.requirement()).Select(c => c.id + "|" + c.facadeID));
            var ours = new HashSet<string>(list.Select(c => c.Info.id + "|" + c.Info.facadeID));
            r.Check(game.SetEquals(ours), "eligible care packages = the game's own filter (" + ours.Count + ")");
            r.Check(list.All(c => !string.IsNullOrEmpty(c.Name) && !string.IsNullOrEmpty(c.Quantity) && Array.IndexOf(DupeCarePackagesGroups, c.Group) >= 0), "every package has a name, quantity and group");
        }

        private static readonly string[] DupeCarePackagesGroups = { "Food", "Seeds", "Critters", "Eggs", "Medicine", "Equipment", "Items", "Boosters", "Materials" };
    }
}
