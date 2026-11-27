// Duplicant customiser: spawn truth. Edits the selection cards through the session API (what the editor's OK writes),
// records what each card then shows, and after Embark / Print checks every spawned Duplicant against it.
// Expected values are kept in <Kit.StateDir>\dupespawn.txt between calls (statics do not survive a test call).
// arg: ';'-separated steps:
//   edit             colony start: card 0 standard (40 points, 6 interests, 8 traits incl. a skill trait, levels, reactions,
//                    outfit, rename), card 1 Bionic when the Bionic Booster Pack is on (booster, bug, Bionic reactions, outfit,
//                    rename), card 2 untouched (must spawn as the game rolled it); records all three
//   pod:<i>          Printing Pod (open): edits card i (standard; Bionic when it is one), selects it, prints it, records it
//   verify           every recorded Duplicant alive with exactly the recorded name, traits, stress/joy, interests, levels,
//                    granted skills and outfit
//   cp               Printing Pod (open, care-package option on): replaces a package card with another eligible one,
//                    prints it, checks the delivered package and, after it opens, its contents
//   cpoff            care-package option off: no chooser on the package cards and Replace refused
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Klei.AI;
using GravitasToolkit.Features.DupeGeneration;
using TUNING;
using UnityEngine;

namespace ToolkitTests
{
    public static class DupeSpawnTest
    {
        private static string File_ => Path.Combine(Kit.StateDir, "dupespawn.txt");

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("DupeSpawn " + arg, output);
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                r.Info("> " + step);
                int colon = step.IndexOf(':');
                string name = colon < 0 ? step : step.Substring(0, colon);
                string rest = colon < 0 ? "" : step.Substring(colon + 1);
                IEnumerator body = null;
                try
                {
                    switch (name)
                    {
                        case "edit": Edit(r); break;
                        case "pod": body = Pod(r, int.Parse(rest)); break;
                        case "verify": Verify(r); break;
                        case "cp": body = CarePackage(r); break;
                        case "cpoff": CarePackageOff(r); break;
                        default: r.Check(false, "unknown step " + step); break;
                    }
                }
                catch (Exception e)
                {
                    r.Check(false, step + " threw", e.ToString());
                }
                if (body != null)
                {
                    yield return Guarded(body, r, step);
                }
            }
            r.Summary();
        }

        private static IEnumerator Guarded(IEnumerator body, Report r, string step)
        {
            while (true)
            {
                object current;
                try
                {
                    if (!body.MoveNext()) yield break;
                    current = body.Current;
                }
                catch (Exception e)
                {
                    r.Check(false, step + " threw", e.ToString());
                    yield break;
                }
                yield return current;
            }
        }

        private static List<CharacterContainer> Cards() =>
            CharacterContainer.containers == null ? new List<CharacterContainer>()
                : CharacterContainer.containers.Where(c => c != null && c.stats != null && c.isActiveAndEnabled).ToList();

        // ------------------------------------------------------------------------------------------------ editing

        private static void EditStandard(Report r, IDupeSession s, string newName, bool sixInterests)
        {
            System.Random rnd = new System.Random(newName.GetHashCode());
            if (s.PointsAdjustable) s.SetBudget(DupeRules.MaxPoints);
            DupeTraitInfo skill = s.TraitChoices(true).FirstOrDefault(t => t.Group == DupeTraitGroup.Skill && !t.Id.Contains("Swimming") && s.PreviewAddTrait(t).Allowed);
            if (skill != null) s.AddTrait(skill);
            int wantInterests = sixInterests ? 6 : 4;
            foreach (DupeInterestInfo i in s.InterestChoices().ToList())
            {
                if (s.State.Interests.Count >= wantInterests) break;
                s.AddInterest(i);
            }
            bool positive = false;
            for (int guard = 0; guard < 40 && s.State.Traits.Count < DupeRules.MaxTraits; guard++)
            {
                positive = !positive;
                DupeTraitInfo t = s.TraitChoices(positive).FirstOrDefault(x => s.PreviewAddTrait(x).Allowed);
                if (t != null) s.AddTrait(t);
            }
            foreach (DupeInterestInfo i in s.State.Interests.ToList())
            {
                s.SetLevel(i.MainAttribute, s.BaseLevel(i.MainAttribute) + rnd.Next(0, 6));
            }
            IReadOnlyList<DupeTraitInfo> stress = s.StressChoices();
            if (stress.Count > 1) s.SetStress(stress.First(t => t != s.State.Stress));
            IReadOnlyList<DupeTraitInfo> joy = s.JoyChoices();
            if (joy.Count > 1) s.SetJoy(joy.First(t => t != s.State.Joy));
            IReadOnlyList<DupeOutfitInfo> outfits = s.OutfitChoices();
            DupeOutfitInfo outfit = outfits.LastOrDefault(o => o.Id != null && o.Id != s.State.Outfit);
            if (outfit != null) s.SetOutfit(outfit.Id);
            r.Check(s.Rename(newName), "rename to " + newName);
            r.Info(newName + ": " + s.State.Interests.Count + " interests, " + s.State.Traits.Count + " traits (" + string.Join(", ", s.State.Traits.Select(t => t.Id).ToArray())
                + "), skill " + (skill != null ? skill.Id : "none") + ", " + s.Left + " of " + s.Budget + " left");
            r.Check(s.State.Interests.Count >= 4 && s.State.Traits.Count >= 6, newName + ": edited (4+ interests, 6+ traits)", s.State.Interests.Count + " / " + s.State.Traits.Count);
        }

        private static void EditBionic(Report r, IDupeSession s, string newName)
        {
            DupeTraitInfo booster = s.BoosterChoices().FirstOrDefault(t => t != s.Booster);
            DupeTraitInfo bug = s.BugChoices().FirstOrDefault(t => t != s.Bug);
            r.Check(booster == null || s.SetBooster(booster), "Bionic booster set to " + booster?.Id);
            r.Check(bug == null || s.SetBug(bug), "Bionic bug set to " + bug?.Id);
            IReadOnlyList<DupeTraitInfo> stress = s.StressChoices();
            r.Info("Bionic stress choices: " + string.Join(", ", stress.Select(t => t.Id).ToArray()) + "; joy: " + string.Join(", ", s.JoyChoices().Select(t => t.Id).ToArray()));
            if (stress.Count > 1) s.SetStress(stress.First(t => t != s.State.Stress));
            IReadOnlyList<DupeTraitInfo> joy = s.JoyChoices();
            if (joy.Count > 1) s.SetJoy(joy.First(t => t != s.State.Joy));
            DupeOutfitInfo outfit = s.OutfitChoices().LastOrDefault(o => o.Id != null && o.Id != s.State.Outfit);
            if (outfit != null) s.SetOutfit(outfit.Id);
            r.Check(s.Rename(newName), "rename to " + newName);
        }

        private static void Edit(Report r)
        {
            List<CharacterContainer> cards = Cards();
            if (!r.Require(cards.Count >= 3 && UnityEngine.Object.FindObjectOfType<MinionSelectScreen>() != null, "colony-start screen with 3 cards")) return;
            var lines = new List<string>();
            // card 0: standard, everything changed
            IDupeSession s0 = DupeCustomiser.Open(cards[0]);
            if (!r.Require(s0 != null, "editing allowed at colony start")) return;
            for (int i = 0; i < 20 && s0.Bionic; i++) s0.RerollDuplicant();
            EditStandard(r, s0, "Testbert", true);
            s0.Commit();
            lines.Add(Record(r, cards[0], s0.State, "edited"));
            // card 1: Bionic
            if (Game.IsDlcActiveForCurrentSave(DlcManager.DLC3_ID))
            {
                List<Tag> saved = cards[1].permittedModels;
                cards[1].permittedModels = new List<Tag> { GameTags.Minions.Models.Bionic };
                IDupeSession s1 = DupeCustomiser.Open(cards[1]);
                for (int i = 0; i < 20 && !s1.Bionic; i++) s1.RerollDuplicant();
                cards[1].permittedModels = saved;
                if (r.Require(s1.Bionic, "card 1 rolled a Bionic"))
                {
                    EditBionic(r, s1, "Robobert");
                    s1.Commit();
                    lines.Add(Record(r, cards[1], s1.State, "edited"));
                }
            }
            else
            {
                IDupeSession s1 = DupeCustomiser.Open(cards[1]);
                for (int i = 0; i < 20 && s1.Bionic; i++) s1.RerollDuplicant();
                EditStandard(r, s1, "Fourbert", false);
                s1.Commit();
                lines.Add(Record(r, cards[1], s1.State, "edited"));
            }
            // card 2: untouched
            r.Check(!DupeCustomiser.IsEdited(cards[2].stats), "card 2 untouched");
            lines.Add(Record(r, cards[2], null, "untouched"));
            File.WriteAllLines(File_, lines.ToArray());
            r.Info("recorded " + lines.Count + " Duplicants in " + File_);
        }

        private static IEnumerator Pod(Report r, int index)
        {
            ImmigrantScreen screen = ImmigrantScreen.instance;
            if (!r.Require(screen != null && screen.isActiveAndEnabled, "pod screen open")) yield break;
            List<CharacterContainer> cards = Cards();
            if (!r.Require(index < cards.Count, "pod card " + index, cards.Count + " Duplicant cards")) yield break;
            CharacterContainer card = cards[index];
            IDupeSession s = DupeCustomiser.Open(card);
            if (!r.Require(s != null, "editing allowed at the pod")) yield break;
            if (s.Bionic) EditBionic(r, s, "Podbot"); else EditStandard(r, s, "Podbert", false);
            s.Commit();
            yield return Kit.Frames(2);
            string line = Record(r, card, s.State, "pod");
            var all = File.Exists(File_) ? File.ReadAllLines(File_).ToList() : new List<string>();
            all.Add(line);
            File.WriteAllLines(File_, all.ToArray());
            int before = Components.LiveMinionIdentities.Count;
            screen.AddDeliverable(card.stats);
            screen.OnProceed();
            yield return Kit.Frames(10);
            r.Equal(before + 1, Components.LiveMinionIdentities.Count, "printed: one Duplicant more");
        }

        /// <summary>What the card shows now, as one line; also checks the card's stats agree with the editor's state.</summary>
        private static string Record(Report r, CharacterContainer card, DupeState d, string kind)
        {
            MinionStartingStats st = card.stats;
            string model = st.personality.model.ToString();
            List<string> traits = st.Traits.Skip(1).Select(t => t.Id).ToList();
            var apt = st.skillAptitudes.Where(p => p.Value > 0).Select(p => p.Key.Id).OrderBy(x => x).ToList();
            var levels = DUPLICANTSTATS.ALL_ATTRIBUTES.Select(id => id + "=" + (st.StartingLevels.TryGetValue(id, out int v) ? v : 0)).ToList();
            string outfit = st.overrideOutfitID ?? "";
            if (d != null)
            {
                r.Check(traits.SequenceEqual(d.Traits.Select(t => t.Id)), st.Name + ": card traits = editor traits", string.Join(",", traits.ToArray()));
                r.Check(new HashSet<string>(apt).SetEquals(d.Interests.Select(i => i.Id)), st.Name + ": card interests = editor interests", string.Join(",", apt.ToArray()));
                var wrong = new List<string>();
                for (int a = 0; a < DupeCatalog.AttributeCount; a++)
                {
                    if (!DupeRules.HasAttribute(d, a)) continue;
                    string id = DUPLICANTSTATS.ALL_ATTRIBUTES[a];
                    int v = st.StartingLevels.TryGetValue(id, out int x) ? x : 0;
                    if (v != DupeRules.Level(d, a)) wrong.Add(id + " " + v + "≠" + DupeRules.Level(d, a));
                }
                r.Check(wrong.Count == 0, st.Name + ": card levels = editor levels", string.Join(", ", wrong.ToArray()));
                r.Equal(d.Stress?.Id, st.stressTrait?.Id, st.Name + ": stress");
                r.Equal(d.Joy?.Id, st.joyTrait?.Id, st.Name + ": joy");
                r.Equal(d.Name, st.Name, st.Name + ": name");
                if (d.Outfit != null) r.Equal(d.Outfit, st.overrideOutfitID, st.Name + ": outfit on the card");
                // The card text the player reads names every trait and the reactions.
                string shown = string.Join("\n", card.GetComponentsInChildren<LocText>(true).Where(t => t.isActiveAndEnabled).Select(t => t.text).ToArray());
                string plain = STRINGS.UI.StripLinkFormatting(shown);
                var missing = d.Traits.Select(t => t.Name).Where(n => plain.IndexOf(n, StringComparison.Ordinal) < 0).ToList();
                r.Check(missing.Count == 0, st.Name + ": the card names every trait", string.Join(", ", missing.ToArray()));
            }
            return string.Join("|", new[] { kind, st.Name, model, string.Join(",", traits.ToArray()), st.stressTrait?.Id ?? "", st.joyTrait?.Id ?? "",
                string.Join(",", apt.ToArray()), string.Join(",", levels.ToArray()), outfit });
        }

        // ------------------------------------------------------------------------------------------------ verify

        private static void Verify(Report r)
        {
            if (!r.Require(File.Exists(File_), "recorded Duplicants", File_)) return;
            foreach (string line in File.ReadAllLines(File_))
            {
                string[] f = line.Split('|');
                string kind = f[0], name = f[1];
                MinionIdentity m = Components.LiveMinionIdentities.Items.FirstOrDefault(x => x != null && x.GetProperName() == name);
                if (!r.Check(m != null, kind + " " + name + ": alive")) continue;
                GameObject go = m.gameObject;
                string baseTrait = BaseMinionConfig.GetMinionBaseTraitIDForModel(m.model);
                List<string> got = go.GetComponent<Traits>().GetTraitIds().Where(t => t != baseTrait).ToList();
                var want = new List<string>(f[3].Length > 0 ? f[3].Split(',') : new string[0]);
                if (f[4].Length > 0) want.Add(f[4]);
                if (f[5].Length > 0) want.Add(f[5]);
                r.Check(go.GetComponent<Traits>().HasTrait(baseTrait), name + ": the model's base trait applied (not saved by the game, so not listed)");
                r.Check(got.OrderBy(x => x).SequenceEqual(want.OrderBy(x => x)), name + ": traits incl. stress/joy exactly as shown",
                    "want " + string.Join(",", want.ToArray()) + " got " + string.Join(",", got.ToArray()));
                MinionResume resume = go.GetComponent<MinionResume>();
                var gotApt = new HashSet<string>(resume.AptitudeBySkillGroup.Where(p => p.Value > 0).Select(p => Db.Get().SkillGroups.TryGet(p.Key)?.Id));
                var wantApt = new HashSet<string>(f[6].Length > 0 ? f[6].Split(',') : new string[0]);
                r.Check(gotApt.SetEquals(wantApt), name + ": interests", "want " + f[6] + " got " + string.Join(",", gotApt.ToArray()));
                AttributeLevels levels = go.GetComponent<AttributeLevels>();
                var wrong = new List<string>();
                foreach (string kv in f[7].Split(','))
                {
                    string[] p = kv.Split('=');
                    int level = levels.GetLevel(Db.Get().Attributes.Get(p[0]));
                    if (level != int.Parse(p[1])) wrong.Add(p[0] + " " + level + "≠" + p[1]);
                }
                r.Check(wrong.Count == 0, name + ": attribute levels", string.Join(", ", wrong.ToArray()));
                foreach (string t in want.Where(t => t.StartsWith("GrantSkill_", StringComparison.Ordinal)))
                {
                    string skill = t.Substring("GrantSkill_".Length);
                    r.Check(resume.HasBeenGrantedSkill(skill), name + ": skill " + skill + " granted (mastered)");
                }
                if (f[8].Length > 0)
                {
                    Option<ClothingOutfitTarget> outfit = ClothingOutfitTarget.TryFromTemplateId(f[8]);
                    string[] items = go.GetComponent<WearableAccessorizer>().GetClothingItemsIds(ClothingOutfitUtility.OutfitType.Clothing);
                    r.Check(outfit.IsSome() && new HashSet<string>(outfit.Unwrap().ReadItems()).SetEquals(items), name + ": outfit " + f[8] + " worn",
                        string.Join(",", items ?? new string[0]));
                }
                r.Info(kind + " " + name + " (" + f[2] + ") checked");
            }
        }

        // ------------------------------------------------------------------------------------------------ care packages

        private static IEnumerator CarePackage(Report r)
        {
            ImmigrantScreen screen = ImmigrantScreen.instance;
            if (!r.Require(screen != null && screen.isActiveAndEnabled, "pod screen open")) yield break;
            CarePackageContainer card = screen.containers.OfType<CarePackageContainer>().FirstOrDefault(c => c != null && c.isActiveAndEnabled);
            if (!r.Require(card != null, "a care package on offer")) yield break;
            List<DupeCarePackage> eligible = DupeCustomiser.EligibleCarePackages();
            var game = new HashSet<string>(Immigration.Instance.carePackages.Where(c => c.requirement == null || c.requirement()).Select(c => c.id + "|" + c.facadeID));
            r.Check(game.SetEquals(eligible.Select(c => c.Info.id + "|" + c.Info.facadeID)), "chooser list = the game's eligible set at cycle " + GameClock.Instance.GetCycle() + " (" + eligible.Count + ")");
            // A countable package other than the current one: an item (not an element) with quantity >= 1.
            DupeCarePackage pick = eligible.FirstOrDefault(p => p.Info != card.info && ElementLoader.GetElement(p.Info.id.ToTag()) == null && Assets.TryGetPrefab(p.Info.id)?.GetComponent<Pickupable>() != null)
                ?? eligible.First(p => p.Info != card.info);
            r.Check(DupeCustomiser.ReplaceCarePackage(card, pick), "replaced with " + pick.Info.id + " " + pick.Quantity);
            yield return Kit.Frames(3);
            r.Check(card.info.id == pick.Info.id && Math.Abs(card.info.quantity - pick.Info.quantity) < 0.001f, "the card shows the chosen package", card.info.id + " x" + card.info.quantity);
            Telepad pad = Components.Telepads[0];
            int padWorld = pad.GetMyWorldId();
            Tag tag = pick.Info.id.ToTag();
            float before = Amount(tag, padWorld);
            screen.AddDeliverable(card.info);
            screen.OnProceed();
            yield return Kit.Frames(5);
            global::CarePackage box = UnityEngine.Object.FindObjectsOfType<global::CarePackage>().FirstOrDefault(b => b.info != null && b.info.id == pick.Info.id);
            r.Check(box != null && Math.Abs(box.info.quantity - pick.Info.quantity) < 0.001f, "the pod delivered that package with the game's quantity", box?.info?.quantity.ToString());
            bool wasPaused = Kit.Paused;
            Kit.Unpause();
            bool[] ok = { false };
            yield return Kit.Until(() => Amount(tag, padWorld) - before >= pick.Info.quantity - 0.001f, 40f, ok);
            if (wasPaused) Kit.Pause();
            r.Check(ok[0], "its contents arrived (" + pick.Info.quantity + ")", "delta " + (Amount(tag, padWorld) - before));
        }

        /// <summary>Units of an item (stack units) or kg of an element on a world.</summary>
        private static float Amount(Tag tag, int world)
        {
            float sum = 0f;
            foreach (KPrefabID p in UnityEngine.Object.FindObjectsOfType<KPrefabID>())
            {
                if (p == null || p.PrefabTag != tag || p.gameObject.GetMyWorldId() != world) continue;
                PrimaryElement pe = p.GetComponent<PrimaryElement>();
                Pickupable pk = p.GetComponent<Pickupable>();
                if (ElementLoader.GetElement(tag) != null) sum += pe != null ? pe.Mass : 0f;
                else sum += pe != null && pk != null ? pe.Units : 1f;
            }
            return sum;
        }

        private static void CarePackageOff(Report r)
        {
            ImmigrantScreen screen = ImmigrantScreen.instance;
            if (!r.Require(screen != null && screen.isActiveAndEnabled, "pod screen open")) return;
            foreach (CarePackageContainer card in screen.containers.OfType<CarePackageContainer>().Where(c => c != null && c.isActiveAndEnabled))
            {
                var decor = card.GetComponent<GravitasToolkit.Features.DupeGeneration.Ui.DupeCarePackageDecor>();
                r.Check(decor == null || decor.Button == null || !decor.Button.gameObject.activeInHierarchy, card.info.id + ": no chooser");
                DupeCarePackage other = DupeCustomiser.EligibleCarePackages().FirstOrDefault(p => p.Info != card.info);
                CarePackageInfo kept = card.info;
                r.Check(other == null || !DupeCustomiser.ReplaceCarePackage(card, other), card.info.id + ": Replace refused");
                r.Check(card.info == kept, "card unchanged");
            }
        }
    }
}
