using System;
using System.Collections.Generic;
using Database;
using GravitasToolkit.Core;
using STRINGS;
using UnityEngine;

namespace GravitasToolkit.Features.DupeGeneration
{
    /// <summary>
    /// Care-package choice at the Printing Pod (option, off by default). The list is exactly what the game could roll
    /// right now: Immigration.carePackages (the base or Spaced Out list plus the save's DLC lists, built by
    /// Immigration.ConfigureCarePackages) filtered by each entry's requirement, as Immigration.RandomCarePackage does.
    /// Quantities and facades are the game's; replacing a card's package redoes CarePackageContainer.GenerateCharacter's
    /// steps with the chosen entry.
    /// </summary>
    internal static class DupeCarePackages
    {
        // Player-facing group names, in the chooser's order.
        internal static LocString Food = "Food";
        internal static LocString Seeds = "Seeds";
        internal static LocString Critters = "Critters";
        internal static LocString Eggs = "Eggs";
        internal static LocString Medicine = "Medicine";
        internal static LocString Equipment = "Equipment";
        internal static LocString Items = "Items";
        internal static LocString Boosters = "Boosters";
        internal static LocString Materials = "Materials";

        /// <summary>The group names in the chooser's order, read when the list is built (after any translation).</summary>
        internal static string[] GroupOrder() => new string[] { Food, Seeds, Critters, Eggs, Medicine, Equipment, Items, Boosters, Materials };

        private const string RandomFacade = "SELECTRANDOM";

        internal static List<DupeCarePackage> Eligible()
        {
            var list = new List<DupeCarePackage>();
            Immigration immigration = Immigration.Instance;
            if (immigration == null || immigration.carePackages == null)
            {
                return list;
            }
            var seen = new HashSet<string>();
            foreach (CarePackageInfo info in immigration.carePackages)
            {
                try
                {
                    if (info.requirement != null && !info.requirement())
                    {
                        continue;
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("DupeGeneration.CarePackageRequirement", e);
                    continue;
                }
                if (!seen.Add(info.id + "|" + info.facadeID))
                {
                    continue;
                }
                list.Add(new DupeCarePackage(info, NameOf(info), QuantityOf(info), GroupOf(info)));
            }
            string[] order = GroupOrder();
            list.Sort((a, b) =>
            {
                int g = Array.IndexOf(order, a.Group).CompareTo(Array.IndexOf(order, b.Group));
                return g != 0 ? g : string.Compare(a.Name, b.Name, StringComparison.CurrentCulture);
            });
            return list;
        }

        /// <summary>Puts <paramref name="info"/> on the card, as CarePackageContainer.Reshuffle would with that roll.</summary>
        internal static bool Replace(CarePackageContainer card, CarePackageInfo info)
        {
            if (card == null || info == null || card.carePackageInstanceData == null)
            {
                return false;
            }
            if (card.info == info)
            {
                return true;
            }
            // CarePackageContainer.Reshuffle tests the wrong object for "selected"; the controller holds the instance data.
            if (card.controller != null && card.controller.IsSelected(card.carePackageInstanceData))
            {
                card.DeselectDeliverable();
            }
            card.ClearEntryIcons();
            card.entryIcons.Clear();
            if (card.animController != null)
            {
                UnityEngine.Object.Destroy(card.animController.gameObject);
                card.animController = null;
            }
            card.info = info;
            card.carePackageInstanceData = new CarePackageContainer.CarePackageInstanceData
            {
                info = info,
                facadeID = info.facadeID == RandomFacade ? RandomFacadeFor(info) : info.facadeID,
            };
            card.SetAnimator();
            card.SetInfoText();
            return true;
        }

        private static string RandomFacadeFor(CarePackageInfo info)
        {
            List<EquippableFacadeResource> facades = Db.GetEquippableFacades().resources.FindAll(f => f.DefID == info.id);
            return facades.Count == 0 ? null : facades[UnityEngine.Random.Range(0, facades.Count)].Id;
        }

        /// <summary>The plain name (proper names carry the game's link markup: "&lt;link=\"FIELDRATION\"&gt;Nutrient Bar&lt;/link&gt;").</summary>
        private static string NameOf(CarePackageInfo info)
        {
            GameObject prefab = Assets.TryGetPrefab(info.id);
            string name;
            if (prefab == null)
            {
                Element element = ElementLoader.FindElementByName(info.id);
                name = element != null ? element.substance.name : info.id;
            }
            else
            {
                name = prefab.GetProperName();
            }
            return STRINGS.UI.StripLinkFormatting(name);
        }

        /// <summary>CarePackageContainer.GetSpawnableQuantityOnly ("x 2000 kg", "x 4,000 kcal", "x 3").</summary>
        private static string QuantityOf(CarePackageInfo info)
        {
            if (ElementLoader.GetElement(info.id.ToTag()) != null)
            {
                return string.Format(UI.IMMIGRANTSCREEN.CARE_PACKAGE_ELEMENT_COUNT_ONLY, GameUtil.GetFormattedMass(info.quantity));
            }
            EdiblesManager.FoodInfo food = EdiblesManager.GetFoodInfo(info.id);
            if (food != null && food.CaloriesPerUnit > 0f)
            {
                return string.Format(UI.IMMIGRANTSCREEN.CARE_PACKAGE_ELEMENT_COUNT_ONLY, GameUtil.GetFormattedCaloriesForItem(info.id, info.quantity));
            }
            return string.Format(UI.IMMIGRANTSCREEN.CARE_PACKAGE_ELEMENT_COUNT_ONLY, info.quantity.ToString());
        }

        private static string GroupOf(CarePackageInfo info)
        {
            if (ElementLoader.GetElement(info.id.ToTag()) != null)
            {
                return Materials;
            }
            GameObject prefab = Assets.TryGetPrefab(info.id);
            KPrefabID id = prefab != null ? prefab.GetComponent<KPrefabID>() : null;
            if (id == null)
            {
                return Items;
            }
            if (id.HasTag(GameTags.BionicUpgrade))
            {
                return Boosters;
            }
            if (id.HasTag(GameTags.Egg))
            {
                return Eggs;
            }
            if (id.HasTag(GameTags.Creature))
            {
                return Critters;
            }
            if (id.HasTag(GameTags.Seed) || id.HasTag(GameTags.CropSeed))
            {
                return Seeds;
            }
            if (id.HasTag(GameTags.Medicine) || id.HasTag(GameTags.MedicalSupplies))
            {
                return Medicine;
            }
            if (id.HasTag(GameTags.Edible))
            {
                return Food;
            }
            if (prefab.GetComponent<Equippable>() != null)
            {
                return Equipment;
            }
            return Items;
        }
    }
}
