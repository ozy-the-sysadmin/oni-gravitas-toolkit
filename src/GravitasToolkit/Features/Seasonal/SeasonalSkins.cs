using System;
using System.Collections.Generic;
using Database;
using GravitasToolkit.Core;
using HarmonyLib;
using UnityEngine;

namespace GravitasToolkit.Features.Seasonal
{
    /// <summary>
    /// Seasonal skins and artworks (documentation/seasonal-content.md). Christmas: a gingerbread house Comfy Bed, a
    /// striped bauble Ceiling Light, and two Ice Sculpture artworks (a snowman, okay quality; a lumpy snow pile, ugly).
    ///
    /// They are the game's own permits (BuildingFacadeInfo, ArtableInfo), added to the game's blueprint list before the
    /// database reads it, whatever the option, so skins and artworks already in a colony keep their look with the option
    /// off. A permit is available (PermitResource.IsUnlocked) only while the option is on and its season is on: the
    /// skin picker, the artists' choice of artwork, Batch styles and Blueprints all ask it. This postfix runs after the
    /// All skins one (registry order), so All skins does not unlock them off season. Off or off season, the Supply
    /// Closet does not list them. Saved data: only the game's own facade and artwork ids; without the mod a skinned
    /// building shows its default look (the id stays) and an artwork goes back to an unsculpted block.
    /// </summary>
    [FeatureInfo(FeatureCategory.Interface, "building:LuxuryBed",
        Summary = "Christmas skins and artworks in season: a gingerbread bed, a bauble light, snowman ice sculptures.")]
    internal sealed class SeasonalSkins : Feature
    {
        private static LocString BedName = "Gingerbread House";
        private static LocString BedDesc = "A gingerbread house with a comfy red mattress inside.";
        private static LocString LightName = "Bauble Light";
        private static LocString LightDesc = "A striped holiday bauble that glows when lit.";
        private static LocString SnowmanName = "Snowman";
        private static LocString SnowmanDesc = "A cheerful snowman with a scarf, a carrot nose and a small hat.";
        private static LocString SnowPileName = "Snow Pile";
        private static LocString SnowPileDesc = "It was meant to be a snowman.";

        private const string BedId = "GravitasToolkit_XmasBed";
        private const string LightId = "GravitasToolkit_XmasLight";
        private const string SnowmanId = "GravitasToolkit_XmasSnowman";
        private const string SnowPileId = "GravitasToolkit_XmasSnowPile";
        private const string IceSculpture = "IceSculpture";

        /// <summary>Our permit ids, each with a vanilla permit of the same building whose Supply Closet subcategory it joins.</summary>
        private static readonly Dictionary<string, string> Siblings = new Dictionary<string, string>
        {
            { BedId, "LuxuryBed_purple_brainfat" },
            { LightId, "permit_ceilinglight_pip" },
            { SnowmanId, "IceSculpture_Average" },
            { SnowPileId, "IceSculpture_Bad" },
        };

        private static SeasonalSkins instance;
        private static bool added;

        public SeasonalSkins()
        {
            instance = this;
        }

        public override string Id => "SeasonalSkins";

        public override bool IsWanted(Options options) => options.SeasonalSkins;

        protected override void InstallPatches()
        {
            Prefix(AccessTools.Method(typeof(Db), nameof(Db.Initialize)), nameof(Db_Initialize_Prefix), "Db.Initialize");
            Postfix(AccessTools.Method(typeof(PermitResource), nameof(PermitResource.IsUnlocked)),
                nameof(IsUnlocked_Postfix), "PermitResource.IsUnlocked");
            Postfix(AccessTools.Method(typeof(InventoryOrganization), nameof(InventoryOrganization.Initialize)),
                nameof(InventoryOrganization_Initialize_Postfix), "InventoryOrganization.Initialize");
            Postfix(AccessTools.Method(typeof(KleiInventoryScreen), "RefreshGallery"),
                nameof(RefreshGallery_Postfix), "KleiInventoryScreen.RefreshGallery");
        }

        private static bool Offered => instance.Active && Seasons.Christmas;

        /// <summary>Whatever the option: skins and artworks in a save keep their look.</summary>
        private static void Db_Initialize_Prefix()
        {
            try
            {
                if (added)
                {
                    return;
                }
                added = true;
                BlueprintCollection all = global::Blueprints.Get().all;
                all.buildingFacades.Add(new BuildingFacadeInfo(BedId, BedName, BedDesc, PermitRarity.Universal, LuxuryBedConfig.ID, "gt_xmas_bed_kanim"));
                all.buildingFacades.Add(new BuildingFacadeInfo(LightId, LightName, LightDesc, PermitRarity.Universal, CeilingLightConfig.ID, "gt_xmas_light_kanim"));
                all.artables.Add(new ArtableInfo(SnowmanId, SnowmanName, SnowmanDesc, PermitRarity.Universal, "gt_xmas_snowman_kanim", "snowman",
                    10, false, "LookingOkay", IceSculpture));
                all.artables.Add(new ArtableInfo(SnowPileId, SnowPileName, SnowPileDesc, PermitRarity.Universal, "gt_xmas_snowpile_kanim", "snowpile",
                    5, false, "LookingUgly", IceSculpture));
            }
            catch (Exception e)
            {
                Log.WarnOnce("SeasonalSkins.Db", e);
            }
        }

        private static void IsUnlocked_Postfix(PermitResource __instance, ref bool __result)
        {
            try
            {
                if (__result && Siblings.ContainsKey(__instance.Id) && !Offered)
                {
                    __result = false;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SeasonalSkins.IsUnlocked", e);
            }
        }

        /// <summary>Files our permits under their vanilla siblings' subcategory (else the closet shows them in every category).</summary>
        private static void InventoryOrganization_Initialize_Postfix()
        {
            try
            {
                foreach (KeyValuePair<string, string> pair in Siblings)
                {
                    foreach (List<string> ids in InventoryOrganization.subcategoryIdToPermitIdsMap.Values)
                    {
                        if (ids.Contains(pair.Value))
                        {
                            if (!ids.Contains(pair.Key))
                            {
                                ids.Add(pair.Key);
                            }
                            break;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SeasonalSkins.Closet", e);
            }
        }

        private static void RefreshGallery_Postfix(Dictionary<PermitResource, MultiToggle> ___galleryGridButtons)
        {
            try
            {
                if (Offered)
                {
                    return;
                }
                foreach (KeyValuePair<PermitResource, MultiToggle> pair in ___galleryGridButtons)
                {
                    if (Siblings.ContainsKey(pair.Key.Id) && pair.Value.gameObject.activeSelf)
                    {
                        pair.Value.gameObject.SetActive(false);
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SeasonalSkins.Gallery", e);
            }
        }
    }
}
