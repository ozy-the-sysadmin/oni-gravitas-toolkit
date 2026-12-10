using System;
using System.Collections.Generic;
using Database;
using HarmonyLib;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Every base-game skin (building facades, clothing, atmo and jet suit looks, artworks, joy responses, monument parts)
    /// can be chosen as if the account owned it. The pickers, the outfit designer, new Duplicants' outfits and artists'
    /// choice of artwork all ask PermitResource.IsUnlocked, which the feature answers true for a base-game permit. A
    /// permit belongs to a DLC or cosmetic pack when PermitResource.GetDlcIdFrom names one (its display DLC, else its
    /// last required DLC), or when it is the facade of a building or artwork whose BuildingDef requires a DLC; such a
    /// permit keeps the game's own answer. "Coming soon" skins (PermitRarity.UniversalLocked) stay locked too. The
    /// Supply Closet's owned counts, printing and recycling read PermitItems.GetOwnedCount, left untouched, so the
    /// account's real inventory and the weekly drops go on as before. Off, the game asks the account again; skins
    /// already applied stay, as the game never takes one back. Nothing is saved.
    /// </summary>
    [FeatureInfo(FeatureCategory.Interface, "building:ClothingFabricator|sprite:icon_category_misc",
        Summary = "Every base-game building and Duplicant skin can be used without owning it. DLC skins, your Supply Closet and drops are unchanged.",
        IdeaBy = "nuzkito", IdeaMod = "Unlock All Blueprints")]
    internal sealed class AllSkins : Feature
    {
        private static AllSkins instance;

        /// <summary>Permit id to "is base game"; the permit database is fixed once loaded.</summary>
        private static readonly Dictionary<string, bool> baseGame = new Dictionary<string, bool>();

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
                if (!__result && instance.Active && __instance.Rarity != PermitRarity.UniversalLocked
                    && IsBaseGame(__instance))
                {
                    __result = true;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("AllSkins.IsUnlocked", e);
            }
        }

        /// <summary>True when neither the permit nor the building it dresses belongs to a DLC or cosmetic pack.</summary>
        internal static bool IsBaseGame(PermitResource permit)
        {
            if (baseGame.TryGetValue(permit.Id, out bool known))
            {
                return known;
            }
            bool result = DlcManager.IsVanillaId(permit.GetDlcIdFrom());
            if (result)
            {
                string prefabId = permit is BuildingFacadeResource facade ? facade.PrefabID
                    : permit is ArtableStage stage ? stage.prefabId : null;
                BuildingDef def = prefabId == null ? null : Assets.GetBuildingDef(prefabId);
                if (def != null)
                {
                    result = DlcManager.IsVanillaId(DlcManager.GetMostSignificantDlc(def));
                }
            }
            baseGame[permit.Id] = result;
            return result;
        }
    }
}
