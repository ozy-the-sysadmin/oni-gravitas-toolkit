using System;
using Database;
using HarmonyLib;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Every skin (building facades, clothing, atmo and jet suit looks, artworks, joy responses, monument parts) can be
    /// chosen as if the account owned it. The pickers, the outfit designer, new Duplicants' outfits and artists' choice
    /// of artwork all ask PermitResource.IsUnlocked, which the feature answers true. The Supply Closet's owned counts,
    /// printing and recycling read PermitItems.GetOwnedCount, left untouched, so the account's real inventory and the
    /// weekly drops go on as before. Skins of a DLC or cosmetic pack the player does not own never reach the game's
    /// database (BlueprintCollection drops them at load), and "coming soon" skins (PermitRarity.UniversalLocked) stay
    /// locked. Off, the game asks the account again; skins already applied stay, as the game never takes one back.
    /// Nothing is saved.
    /// </summary>
    [FeatureInfo(FeatureCategory.Interface, "building:ClothingFabricator|sprite:icon_category_misc",
        Summary = "Every building and Duplicant skin can be used without owning it. Your Supply Closet and drops are unchanged.",
        IdeaBy = "nuzkito", IdeaMod = "Unlock All Blueprints")]
    internal sealed class AllSkins : Feature
    {
        private static AllSkins instance;

        public AllSkins()
        {
            instance = this;
        }

        public override string Id => "AllSkins";

        public override string[] ConflictingMods => new[] { "unlock-all-blueprints" };

        public override bool IsWanted(Options options) => options.AllSkins;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(PermitResource), nameof(PermitResource.IsUnlocked)),
                nameof(IsUnlocked_Postfix), "PermitResource.IsUnlocked");
        }

        private static void IsUnlocked_Postfix(PermitResource __instance, ref bool __result)
        {
            try
            {
                if (!__result && instance.Active && __instance.Rarity != PermitRarity.UniversalLocked)
                {
                    __result = true;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("AllSkins.IsUnlocked", e);
            }
        }
    }
}
