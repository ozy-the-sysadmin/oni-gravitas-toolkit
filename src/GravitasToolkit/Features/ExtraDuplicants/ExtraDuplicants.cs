using System;
using System.IO;
using HarmonyLib;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// 32 new Duplicant personalities, each with its own new hairstyle, shipped with this mod: the personalities in
    /// duplicants\extra_duplicants.json (the format of <see cref="HairstyleContentPersonalities"/>), the hair in the
    /// mod's anims gt_hair (the game's hair layer: hair_gt_* and hat_hair_gt_*) and gt_hairlayer (the second hair layer,
    /// <see cref="HairLayer"/>). Art pipeline and layering rules: documentation/extra-duplicants.md.
    ///
    /// The content is registered at every start, whether or not the option is on, so a colony whose Duplicants use it
    /// loads with them unchanged; the option only decides whether the Printing Pod, the new-colony screen and the
    /// Duplicant browser offer them (their Disabled flag), which changes without a restart.
    /// It does not depend on <see cref="HairstyleContent"/> and works while Dupery is enabled (Dupery reads only
    /// files named "*personalities.json").
    /// </summary>
    [FeatureInfo(FeatureCategory.Duplicants, "sprite:dreamIcon_Abe|sprite:codexIconDupes|sprite:ui_duplicant_minion_selection",
        Tags = FeatureTags.SavedWithColony, Summary = "32 new Duplicants, each with a new hairstyle.")]
    internal sealed class ExtraDuplicants : Feature
    {
        private const string PersonalitiesFile = "extra_duplicants.json";
        private const string PersonalitiesFolder = "duplicants";

        private static ExtraDuplicants instance;

        public ExtraDuplicants()
        {
            instance = this;
        }

        public override string Id => "ExtraDuplicants";

        public override bool IsWanted(Options options) => options.ExtraDuplicants;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(Db), nameof(Db.Initialize)),
                nameof(Db_Initialize_Postfix), "Db.Initialize");
            Postfix(AccessTools.Method(typeof(MinionStartingStats), nameof(MinionStartingStats.CreateBodyData), new[] { typeof(Personality) }),
                nameof(CreateBodyData_Postfix), "MinionStartingStats.CreateBodyData");
            Postfix(AccessTools.Method(typeof(Accessorizer), nameof(Accessorizer.AddAccessory)),
                nameof(Accessorizer_AddAccessory_Postfix), "Accessorizer.AddAccessory");
            // Save safety (ExtraDuplicantIdentity): stand-ins in the file, the real identity back right after.
            Postfix(AccessTools.Method(typeof(MinionConfig), nameof(MinionConfig.CreatePrefab)),
                nameof(CreatePrefab_Postfix), "MinionConfig.CreatePrefab");
            Postfix(AccessTools.Method(typeof(StoredMinionConfig), nameof(StoredMinionConfig.CreatePrefab)),
                nameof(CreatePrefab_Postfix), "StoredMinionConfig.CreatePrefab");
            BracketSave(ExtraDuplicantSaves.BeforeSave, ExtraDuplicantSaves.AfterSave);
        }

        protected override void OnActiveChanged()
        {
            HairstyleContentLoader.SetBuiltInOffered(Active);
        }

        private static void Db_Initialize_Postfix()
        {
            try
            {
                if (instance == null || instance.Broken)
                {
                    return;
                }
                string root = Path.GetDirectoryName(typeof(ExtraDuplicants).Assembly.Location);
                string file = Path.Combine(root, PersonalitiesFolder, PersonalitiesFile);
                if (!File.Exists(file))
                {
                    Log.Warn("Extra Duplicants: " + file + " is missing, no Duplicants added");
                    return;
                }
                HairstyleContentLoader.LoadBuiltIn("Gravitas Toolkit", root, file);
                HairstyleContentLoader.SetBuiltInOffered(instance.Active);
            }
            catch (Exception e)
            {
                Log.WarnOnce("ExtraDuplicants.Load", e);
            }
        }

        /// <summary>Only Duplicants saved with a real identity get the component back when loading.</summary>
        private static void CreatePrefab_Postfix(UnityEngine.GameObject __result)
        {
            try
            {
                PrefabComponents.KeepIfSaved<ExtraDuplicantIdentity>(__result);
            }
            catch (Exception e)
            {
                Log.WarnOnce("ExtraDuplicants.Prefab", e);
            }
        }

        /// <summary>A personality names its hair by id; the game builds body data from numbers only.</summary>
        private static void CreateBodyData_Postfix(Personality p, ref KCompBuilder.BodyData __result)
        {
            try
            {
                if (p != null && HairstyleContentLoader.TryGetHairOverride(p, out HashedString hair))
                {
                    __result.hair = hair;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ExtraDuplicants.BodyData", e);
            }
        }

        /// <summary>
        /// Duplicants wearing one of our hairstyles get the second hair layer, whether or not the option is on (turning
        /// it off stops offering new ones; ones in a colony keep their look). On the hair accessory itself: a printed
        /// Duplicant gets its accessories after it spawned (MinionStartingStats.Deliver), a loaded one while loading.
        /// </summary>
        private static void Accessorizer_AddAccessory_Postfix(Accessorizer __instance, Accessory accessory)
        {
            try
            {
                if (accessory?.slot == Db.Get().AccessorySlots.Hair)
                {
                    HairLayer.Update(__instance, accessory);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ExtraDuplicants.HairLayer", e);
            }
        }
    }
}
