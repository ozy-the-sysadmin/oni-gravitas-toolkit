using System;
using System.Collections.Generic;
using HarmonyLib;
using KMod;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Loads Duplicant content mods made for the Dupery framework (custom hairstyles and custom personalities)
    /// without Dupery. A content mod is any enabled mod with a <c>personalities.json</c> in its folder; the game
    /// itself already loads its <c>anim</c> folder as mod anims, so this feature only has to register the
    /// <c>hair_*</c> / <c>hat_hair_*</c> symbols of those anims as accessories and the JSON entries as personalities
    /// (<see cref="HairstyleContentLoader"/>), once, when the game builds its database.
    ///
    /// The content is registered whether or not the option is on, so a colony whose Duplicants use it loads with
    /// them unchanged; the option only decides whether the Printing Pod, the new-colony screen and the Duplicant
    /// browser offer the custom personalities (their Disabled flag), which can change without a restart.
    /// A Duplicant whose saved personality or hairstyle no longer exists (content mod removed) is given a base-game
    /// one when the colony loads (<see cref="HairstyleContentRepair"/>) instead of the game's crash.
    /// When Dupery itself is enabled, the whole feature stands down so nothing is registered twice.
    /// </summary>
    [FeatureInfo(FeatureCategory.Duplicants, "sprite:dreamIcon_Abe|sprite:codexIconDupes|sprite:ui_duplicant_minion_selection",
        Summary = "Hairstyle and Duplicant mods made for Dupery work without Dupery.", IdeaBy = "Sgt_Imalas", IdeaMod = "Dupery Fixed", Stage = FeatureStage.Beta)]
    internal sealed class HairstyleContent : Feature
    {
        /// <summary>Default staticIDs (Workshop id + ".Steam") of Dupery, whose mod.yaml sets none, and of its
        /// maintained fork Dupery Fixed (not checked). The title check in <see cref="FindEnabledFramework"/> covers
        /// a set staticID and other copies.</summary>
        private static readonly string[] FrameworkStaticIds = { "2679326313.Steam", "3172734005.Steam" };

        private const string FrameworkTitleWord = "dupery";

        private static HairstyleContent instance;

        public HairstyleContent()
        {
            instance = this;
        }

        public override string Id => "HairstyleContent";

        public override bool IsWanted(Options options) => options.HairstyleContent;

        public override string[] ConflictingMods => FrameworkStaticIds;

        /// <summary>Registration and save repair run unless the framework is there or the feature is broken;
        /// the option itself only controls what new Duplicants can be.</summary>
        internal static bool Usable => instance != null && !instance.Broken && instance.ConflictWith == null;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(Db), nameof(Db.Initialize)),
                nameof(Db_Initialize_Postfix), "Db.Initialize");
            Postfix(AccessTools.Method(typeof(MinionStartingStats), nameof(MinionStartingStats.CreateBodyData), new[] { typeof(Personality) }),
                nameof(CreateBodyData_Postfix), "MinionStartingStats.CreateBodyData");
            Prefix(AccessTools.Method(typeof(Accessorizer), nameof(Accessorizer.OnDeserialized)),
                nameof(Accessorizer_OnDeserialized_Prefix), "Accessorizer.OnDeserialized");
            Postfix(AccessTools.Method(typeof(StoredMinionIdentity), nameof(StoredMinionIdentity.OnDeserializedMethod)),
                nameof(StoredMinionIdentity_OnDeserialized_Postfix), "StoredMinionIdentity.OnDeserializedMethod");
        }

        protected override void OnActiveChanged()
        {
            HairstyleContentLoader.SetOffered(Active);
        }

        private static void Db_Initialize_Postfix()
        {
            try
            {
                if (instance == null || instance.Broken)
                {
                    return;
                }
                string framework = FindEnabledFramework();
                if (framework != null && instance.ConflictWith == null)
                {
                    instance.SetConflict(framework);
                    Log.Info("feature 'HairstyleContent' stands down: mod '" + framework + "' is enabled and loads the content itself");
                }
                if (!Usable)
                {
                    return;
                }
                HairstyleContentLoader.LoadAll();
                HairstyleContentLoader.SetOffered(instance.Active);
            }
            catch (Exception e)
            {
                Log.WarnOnce("HairstyleContent.Load", e);
            }
        }

        /// <summary>
        /// Any enabled mod with code whose title names Dupery (the original, Dupery Fixed, or a re-upload under
        /// another id). Content mods have no code, so their titles, which often mention Dupery, are not matched.
        /// </summary>
        private static string FindEnabledFramework()
        {
            List<Mod> mods = Global.Instance?.modManager?.mods;
            if (mods == null)
            {
                return null;
            }
            foreach (Mod mod in mods)
            {
                if (mod == null || !mod.IsEnabledForActiveDlc() || (mod.available_content & Content.DLL) == 0)
                {
                    continue;
                }
                if (Array.IndexOf(FrameworkStaticIds, mod.staticID) >= 0
                    || (mod.title != null && mod.title.IndexOf(FrameworkTitleWord, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    return mod.staticID ?? mod.title;
                }
            }
            return null;
        }

        /// <summary>A personality can name its hairstyle by id; the game builds body data from numbers only.</summary>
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
                Log.WarnOnce("HairstyleContent.BodyData", e);
            }
        }

        /// <summary>Runs before the game reads the Duplicant's accessories and before anything spawns; the
        /// MinionIdentity of the same object is already deserialized (the game's own method relies on it).</summary>
        private static void Accessorizer_OnDeserialized_Prefix(Accessorizer __instance)
        {
            try
            {
                if (!Usable)
                {
                    return;
                }
                MinionIdentity identity = __instance.GetComponent<MinionIdentity>();
                if (identity == null)
                {
                    return;
                }
                Personality personality = HairstyleContentRepair.RepairPersonality(identity.personalityResourceId,
                    identity.nameStringKey, identity.model, identity.genderStringKey, out bool replaced);
                if (replaced)
                {
                    identity.personalityResourceId = personality.IdHash;
                }
                HairstyleContentRepair.RepairAccessories(__instance.GetAccessories(), personality, replaced, identity.nameStringKey);
            }
            catch (Exception e)
            {
                Log.WarnOnce("HairstyleContent.RepairDuplicant", e);
            }
        }

        /// <summary>Duplicants stored in a pod or a rocket keep their own copy of the same data.</summary>
        private static void StoredMinionIdentity_OnDeserialized_Postfix(StoredMinionIdentity __instance)
        {
            try
            {
                if (!Usable)
                {
                    return;
                }
                Personality personality = HairstyleContentRepair.RepairPersonality(__instance.personalityResourceId,
                    __instance.nameStringKey, __instance.model, __instance.genderStringKey, out bool replaced);
                if (replaced)
                {
                    __instance.personalityResourceId = personality.IdHash;
                }
                HairstyleContentRepair.RepairAccessories(__instance.accessories, personality, replaced, __instance.nameStringKey);
            }
            catch (Exception e)
            {
                Log.WarnOnce("HairstyleContent.RepairStoredDuplicant", e);
            }
        }
    }
}
