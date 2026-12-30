using System;
using System.IO;
using HarmonyLib;
using UnityEngine;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// 36 new Duplicant personalities, each with its own new hairstyle, shipped with this mod: the personalities in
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
        Tags = FeatureTags.SavedWithColony | FeatureTags.AddsContent, Summary = "Adds 36 new Duplicants, each with their own hairstyle, name and personality.", Stage = FeatureStage.Beta)]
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
            Postfix(AccessTools.Method(typeof(EventInfoScreen), "CreateAnimLayer"),
                nameof(CreateAnimLayer_Postfix), "EventInfoScreen.CreateAnimLayer");
            Postfix(AccessTools.Method(typeof(UIDupeSymbolOverride), nameof(UIDupeSymbolOverride.Apply)),
                nameof(UIDupeSymbolOverride_Apply_Postfix), "UIDupeSymbolOverride.Apply");
            Postfix(AccessTools.Method(typeof(CrewPortrait), nameof(CrewPortrait.SetPortraitData)),
                nameof(SetPortraitData_Postfix), "CrewPortrait.SetPortraitData");
            // Save safety (Core/ModPersonalitySaves): stand-ins in the file, the real identity back right after.
            Postfix(AccessTools.Method(typeof(MinionConfig), nameof(MinionConfig.CreatePrefab)),
                nameof(CreatePrefab_Postfix), "MinionConfig.CreatePrefab");
            Postfix(AccessTools.Method(typeof(StoredMinionConfig), nameof(StoredMinionConfig.CreatePrefab)),
                nameof(CreatePrefab_Postfix), "StoredMinionConfig.CreatePrefab");
            BracketSave(ModPersonalitySaves.BeforeSave, ModPersonalitySaves.AfterSave);
            Prefix(AccessTools.Method(typeof(UIDupeRandomizer), nameof(UIDupeRandomizer.GetNewBody)),
                nameof(GetNewBody_Prefix), "UIDupeRandomizer.GetNewBody");
            Finalizer(AccessTools.Method(typeof(UIDupeRandomizer), nameof(UIDupeRandomizer.GetNewBody)),
                nameof(GetNewBody_Finalizer), "UIDupeRandomizer.GetNewBody");
            Postfix(AccessTools.Method(typeof(Database.Personalities), nameof(Database.Personalities.GetRandom), new[] { typeof(bool), typeof(bool) }),
                nameof(GetRandom_Postfix), "Personalities.GetRandom");
            Prefix(AccessTools.Method(typeof(MinionIdentity), "OnSpawn"), nameof(MinionIdentity_OnSpawn_Prefix), "MinionIdentity.OnSpawn");
            Prefix(AccessTools.Constructor(typeof(KAnimBatchGroup), new[] { typeof(HashedString) }),
                nameof(KAnimBatchGroup_Prefix), "KAnimBatchGroup.ctor");
        }

        /// <summary>The group's constructor sends its anim data to the graphics card: the last moment to add to it.</summary>
        private static void KAnimBatchGroup_Prefix(HashedString id)
        {
            try
            {
                HairBackOrder.AddTo(KAnimBatchManager.Instance().GetBatchGroupData(id));
            }
            catch (Exception e)
            {
                Log.WarnOnce("ExtraDuplicants.HairBackOrder", e);
            }
        }

        /// <summary>
        /// Face 5 is Jorge's: his beard is painted into its head, mouth and cheek pictures (seen from behind, chewing,
        /// climbing). None of ours wears it, but a colony saved while some did keeps those parts: they are swapped for the
        /// Duplicant's own before MinionIdentity.OnSpawn picks the cheeks by the mouth. Whether or not the option is on: it
        /// is how these Duplicants look.
        /// </summary>
        private const string BeardedFace = "_005";

        private static void MinionIdentity_OnSpawn_Prefix(MinionIdentity __instance)
        {
            try
            {
                Personality personality = Db.Get().Personalities.TryGet(__instance.personalityResourceId);
                if (personality == null || personality.mouth == 5 || !HairstyleContentLoader.IsBuiltIn(personality) || !__instance.TryGetComponent(out Accessorizer accessorizer))
                {
                    return;
                }
                Database.AccessorySlots slots = Db.Get().AccessorySlots;
                if (accessorizer.GetAccessory(slots.Mouth)?.Id.EndsWith(BeardedFace, StringComparison.Ordinal) != true)
                {
                    return;
                }
                KCompBuilder.BodyData body = MinionStartingStats.CreateBodyData(personality);
                Swap(accessorizer, slots.HeadShape, body.headShape);
                Swap(accessorizer, slots.Mouth, body.mouth);
                Swap(accessorizer, slots.ArmLowerSkin, body.armLowerSkin);
                Swap(accessorizer, slots.ArmUpperSkin, body.armUpperSkin);
                Swap(accessorizer, slots.LegSkin, body.legSkin);
            }
            catch (Exception e)
            {
                Log.WarnOnce("ExtraDuplicants.Face", e);
            }
        }

        private static void Swap(Accessorizer accessorizer, AccessorySlot slot, HashedString wanted)
        {
            Accessory old = accessorizer.GetAccessory(slot), own = slot.Lookup(wanted);
            if (old != null && own != null && old != own && old.Id.EndsWith(BeardedFace, StringComparison.Ordinal))
            {
                accessorizer.RemoveAccessory(old);
                accessorizer.AddAccessory(own);
            }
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

        /// <summary>
        /// The Duplicants of the main menu and the item-drop screen (UIDupeRandomizer) are UI anims with symbol overrides
        /// only: they cannot carry the second hair layer, so ours would show half a hairstyle in the front view. They
        /// pick another personality there.
        /// </summary>
        private static bool pickingForUi;

        private static void GetNewBody_Prefix()
        {
            pickingForUi = true;
        }

        private static void GetNewBody_Finalizer()
        {
            pickingForUi = false;
        }

        private static void GetRandom_Postfix(Database.Personalities __instance, bool onlyEnabledMinions, bool onlyStartingMinions,
            ref Personality __result)
        {
            try
            {
                if (!pickingForUi || __result == null || !HairstyleContentLoader.IsBuiltIn(__result))
                {
                    return;
                }
                var others = __instance.GetAll(onlyEnabledMinions, onlyStartingMinions);
                others.RemoveAll(HairstyleContentLoader.IsBuiltIn);
                if (others.Count > 0)
                {
                    __result = others[UnityEngine.Random.Range(0, others.Count)];
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ExtraDuplicants.UiDupe", e);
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
        /// <summary>
        /// Event popups (EventInfoScreen: the teleporter, Gravitas buildings) dress their Duplicant from a new AccessorySlots
        /// built from the game's own anims, which lacks our hairstyles: the anim kept its default hair. The hairstyle the
        /// Duplicant wears goes on here, with its copies (always-hair, hat hair) and the second layer.
        /// </summary>
        private static void UIDupeSymbolOverride_Apply_Postfix(UIDupeSymbolOverride __instance, MinionIdentity minionIdentity)
        {
            try
            {
                Database.AccessorySlots slots = Db.Get().AccessorySlots;
                Accessory hair = minionIdentity != null ? minionIdentity.GetComponent<Accessorizer>()?.GetAccessory(slots.Hair) : null;
                if (hair == null || !hair.Id.StartsWith(HairLayer.HairPrefix, StringComparison.Ordinal)
                    || !__instance.TryGetComponent(out SymbolOverrideController overrides) || !__instance.TryGetComponent(out KBatchedAnimController anim))
                {
                    return;
                }
                overrides.TryRemoveSymbolOverride(slots.Hair.targetSymbolId);
                overrides.AddSymbolOverride(slots.Hair.targetSymbolId, hair.symbol);
                overrides.AddSymbolOverride(HairAlways, hair.symbol, 1);
                anim.SetSymbolVisiblity(slots.Hair.targetSymbolId, true);
                Accessory hatHair = slots.HatHair.Lookup("hat_" + hair.Id);
                if (hatHair != null)
                {
                    overrides.TryRemoveSymbolOverride(slots.HatHair.targetSymbolId);
                    overrides.AddSymbolOverride(slots.HatHair.targetSymbolId, hatHair.symbol);
                }
                HairLayer.UpdatePortrait(anim, hair, true);
            }
            catch (Exception e)
            {
                Log.WarnOnce("ExtraDuplicants.HairLayer.Event", e);
            }
        }

        private static readonly HashedString HairAlways = "snapto_hair_always";

        /// <summary>An event popup that copies its Duplicant's symbol overrides (not through UIDupeSymbolOverride): the second layer.</summary>
        private static void CreateAnimLayer_Postfix(GameObject __result, GameObject minion)
        {
            try
            {
                if (minion != null && __result != null && __result.GetComponent<HairLayer>() == null && __result.TryGetComponent(out KBatchedAnimController anim))
                {
                    HairLayer.UpdatePortrait(anim, minion.GetComponent<Accessorizer>()?.GetAccessory(Db.Get().AccessorySlots.Hair), true);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ExtraDuplicants.HairLayer.EventCopy", e);
            }
        }

        private static void SetPortraitData_Postfix(IAssignableIdentity identityObject, KBatchedAnimController controller)
        {
            try
            {
                AccessorySlot slot = Db.Get().AccessorySlots.Hair;
                // The skills screen and assignment lists pass the Duplicant's assignables proxy.
                if (identityObject is MinionAssignablesProxy proxy)
                {
                    identityObject = proxy.target;
                }
                Accessory hair = identityObject is MinionIdentity live ? live.GetComponent<Accessorizer>()?.GetAccessory(slot)
                    : identityObject is StoredMinionIdentity stored ? stored.GetAccessory(slot) : null;
                HairLayer.UpdatePortrait(controller, hair);
            }
            catch (Exception e)
            {
                Log.WarnOnce("ExtraDuplicants.HairLayer.Portrait", e);
            }
        }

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
