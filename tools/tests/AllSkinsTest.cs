// GravitasToolkit AllSkins: a skin the account does not own reads as unlocked while the option is on and locked while it
// is off, live; owned counts (Supply Closet) never change; "coming soon" skins stay locked; an outfit of unowned clothes
// no longer counts as locked; the building skin picker offers unowned skins.
// Run:  <toolbox>\harness\oniprobe.ps1 test tools\tests\AllSkinsTest.cs        ("on" leaves the option on)
using System.Collections;
using System.Linq;
using System.Text;
using Database;
using static OniTests.TestLab;

namespace OniTests
{
    public static class AllSkinsTest
    {
        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("AllSkins", output);
            GravitasToolkit.Core.Feature feature = Kit.Feature("AllSkins");
            if (!r.Require(feature != null && !feature.Broken, "feature registered and installed", feature == null ? "not registered" : "broken"))
            {
                r.Summary();
                yield break;
            }
            bool wasOn = GravitasToolkit.Core.Options.Instance.AllSkins;
            var permits = Db.Get().Permits.resources;
            PermitResource unowned = permits.FirstOrDefault(p => p is ClothingItemResource && p.Rarity >= PermitRarity.Common && PermitItems.GetOwnedCount(p) == 0);
            PermitResource unownedFacade = permits.FirstOrDefault(p => p is BuildingFacadeResource && p.Rarity >= PermitRarity.Common && PermitItems.GetOwnedCount(p) == 0);
            PermitResource universal = permits.FirstOrDefault(p => p.Rarity == PermitRarity.Universal);
            PermitResource comingSoon = permits.FirstOrDefault(p => p.Rarity == PermitRarity.UniversalLocked && PermitItems.GetOwnedCount(p) == 0);
            output.AppendLine("permits " + permits.Count + ", unowned clothing " + unowned?.Id + ", unowned facade " + unownedFacade?.Id
                + ", universal " + universal?.Id + ", coming soon " + (comingSoon?.Id ?? "none"));
            if (!r.Require(unowned != null && unownedFacade != null, "an unowned clothing item and building skin exist", "none found"))
            {
                r.Summary();
                yield break;
            }
            string[] outfit = { unowned.Id };

            SetOpt("AllSkins=False", output);
            r.Check(!feature.Active, "off: inactive", "");
            r.Check(!unowned.IsUnlocked(), "off: unowned clothing locked", "");
            r.Check(!unownedFacade.IsUnlocked(), "off: unowned building skin locked", "");
            r.Check(universal.IsUnlocked(), "off: universal skin unlocked", "");
            r.Check(ClothingOutfitTarget.DoesContainLockedItems(outfit), "off: outfit with it counts as locked", "");

            SetOpt("AllSkins=True", output);
            r.Check(feature.Active, "on: active", "");
            r.Check(unowned.IsUnlocked(), "on: unowned clothing unlocked", "");
            r.Check(unownedFacade.IsUnlocked(), "on: unowned building skin unlocked", "");
            r.Check(universal.IsUnlocked(), "on: universal skin unlocked", "");
            r.Equal(0, PermitItems.GetOwnedCount(unowned), "on: owned count unchanged");
            r.Check(!PermitItems.IsPermitUnlocked(unowned), "on: account ownership unchanged", "");
            r.Check(!ClothingOutfitTarget.DoesContainLockedItems(outfit), "on: outfit with it is usable", "");
            if (comingSoon != null)
                r.Check(!comingSoon.IsUnlocked(), "on: coming-soon skin stays locked", comingSoon.Id);

            SetOpt("AllSkins=False", output);
            r.Check(!unowned.IsUnlocked(), "off again: unowned clothing locked", "");
            r.Check(!unownedFacade.IsUnlocked(), "off again: unowned building skin locked", "");

            SetOpt("AllSkins=" + (wasOn || (arg ?? "").Contains("on") ? "True" : "False"), output);
            yield return null;
            r.Summary();
        }
    }
}
