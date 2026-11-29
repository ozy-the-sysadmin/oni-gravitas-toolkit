// GravitasToolkit HairstyleContent: Dupery-format content mods (hairstyles, custom Duplicants) without Dupery.
// Checks, in a loaded colony:
//  1. the feature state, and what it loaded from enabled content mods (none is fine: the rest still runs);
//  2. every loaded hairstyle has its hat version, and every content personality builds body data with its hair;
//  3. the save repair leaves every live Duplicant of the colony untouched (their parts all resolve);
//  4. the save repair, run on a copy of a Duplicant's accessories with the hair removed and a dangling reference
//     added, puts back a hair (and the matching hat hair) and drops the dangling reference;
//  5. a personality id that does not exist is replaced by a base-game personality of the same model.
// Nothing in the colony is changed: the repair runs on copies.
// Run:  <toolbox>\harness\oniprobe.ps1 test tools\tests\HairstyleContentTest.cs
using System.Collections.Generic;
using GravitasToolkit.Features;

namespace OniTests
{
    public static class HairstyleContentTest
    {
        public static string Run(string arg)
        {
            var output = new System.Text.StringBuilder();
            Report r = new Report("HairstyleContent", output);
            GravitasToolkit.Core.Feature feature = Kit.Feature("HairstyleContent");
            if (!r.Require(feature != null && !feature.Broken, "feature registered and not broken",
                feature == null ? "not registered" : "broken=" + feature.Broken))
            {
                return r.Summary();
            }
            r.Info("wanted=" + feature.Wanted + " active=" + feature.Active + " conflict=" + feature.ConflictWith);
            if (feature.ConflictWith != null)
            {
                r.Info("Dupery is enabled: nothing else to check");
                return r.Summary();
            }

            Database.AccessorySlots slots = Db.Get().AccessorySlots;
            r.Info(HairstyleContentLoader.Packs.Count + " content mod(s), " + HairstyleContentLoader.Hairstyles.Count + " hairstyle(s)");
            foreach (ContentPack pack in HairstyleContentLoader.Packs)
            {
                r.Info("  '" + pack.Title + "': " + pack.HairstyleCount + " hairstyle(s), " + pack.PersonalityCount + " personality(ies)");
            }
            foreach (Accessory hair in HairstyleContentLoader.Hairstyles)
            {
                r.Check(slots.HatHair.Lookup("hat_" + hair.Id) != null, "hairstyle " + hair.Id + " has its hat version");
                r.Check(Db.Get().GetResource<Accessory>(hair.Guid) == hair, "hairstyle " + hair.Id + " resolves by guid (save loading)");
            }
            foreach (Personality p in Db.Get().Personalities.resources)
            {
                if (!HairstyleContentLoader.IsContentPersonality(p))
                {
                    continue;
                }
                KCompBuilder.BodyData body = MinionStartingStats.CreateBodyData(p);
                Accessory hair = slots.Hair.Lookup(body.hair);
                r.Check(hair != null, "personality " + p.Id + " has a hair", HashCache.Get().Get(body.hair));
                r.Check(slots.HeadShape.Lookup(body.headShape) != null && slots.Eyes.Lookup(body.eyes) != null
                    && slots.Mouth.Lookup(body.mouth) != null, "personality " + p.Id + " has head, eyes and mouth");
                r.Info(p.Id + ": '" + p.Name + "' model=" + p.model + " disabled=" + p.Disabled + " starting=" + p.startingMinion);
            }

            // 3. Intact Duplicants are left alone.
            List<MinionIdentity> dupes = Kit.Dupes();
            if (!r.Require(dupes.Count > 0, "the colony has Duplicants"))
            {
                return r.Summary();
            }
            int changed = 0;
            foreach (MinionIdentity dupe in dupes)
            {
                var copy = new List<ResourceRef<Accessory>>(dupe.GetComponent<Accessorizer>().GetAccessories());
                if (HairstyleContentRepair.RepairAccessories(copy, Db.Get().Personalities.TryGet(dupe.personalityResourceId), false, dupe.name))
                {
                    changed++;
                    r.Info("repair would change " + dupe.name);
                }
            }
            r.Equal(0, changed, "Duplicants the repair would change");

            // 4. Missing hair and a dangling reference are repaired.
            MinionIdentity sample = dupes[0];
            Personality personality = Db.Get().Personalities.TryGet(sample.personalityResourceId);
            var broken = new List<ResourceRef<Accessory>>(sample.GetComponent<Accessorizer>().GetAccessories());
            broken.RemoveAll(a => a.Get() != null && (a.Get().slot == slots.Hair || a.Get().slot == slots.HatHair));
            broken.Add(new ResourceRef<Accessory>());
            bool repaired = HairstyleContentRepair.RepairAccessories(broken, personality, false, sample.name);
            r.Check(repaired, "repair acted on a Duplicant without hair");
            Accessory newHair = broken.Find(a => a.Get() != null && a.Get().slot == slots.Hair)?.Get();
            r.Check(newHair != null, "a hair was put back", newHair?.Id);
            Accessory newHat = broken.Find(a => a.Get() != null && a.Get().slot == slots.HatHair)?.Get();
            r.Check(newHair != null && newHat != null && newHat.Id == "hat_" + newHair.Id, "the hat hair matches", newHat?.Id);
            r.Check(!broken.Exists(a => a.Get() == null), "dangling references dropped");

            // 5. A personality that does not exist.
            Personality fallback = HairstyleContentRepair.RepairPersonality(new HashedString("TKTEST_NO_SUCH_DUPE"), "TKTEST_NO_SUCH_DUPE",
                sample.model, out bool replaced);
            r.Check(replaced && fallback != null, "a missing personality is replaced", fallback?.Id);
            r.Check(fallback != null && fallback.model == sample.model, "the replacement has the same model", fallback?.model.ToString());
            r.Check(fallback != null && !HairstyleContentLoader.IsContentPersonality(fallback), "the replacement is a base-game personality");
            Personality same = HairstyleContentRepair.RepairPersonality(sample.personalityResourceId, sample.nameStringKey, sample.model, out bool replacedExisting);
            r.Check(!replacedExisting && same == personality, "an existing personality is kept");
            return r.Summary();
        }
    }
}
