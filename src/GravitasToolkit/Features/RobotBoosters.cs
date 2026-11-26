using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using HarmonyLib;
using Klei.AI;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Bionic Booster Pack: the game's robots take one Bionic booster each.
    ///
    /// How the game uses boosters (U60): a booster is a loose item (BionicUpgradeComponentConfig, tag
    /// BionicUpgrade) that a Bionic Duplicant installs in one of its slots; the booster's state machine
    /// (BionicUpgrade_SkilledWorker) adds attribute modifiers to the Duplicant and extra skill perks to its
    /// MinionResume for as long as it is installed. Boosters cost no power in U60 (every one is created with
    /// a wattage of 0). Robots have no MinionResume, so a skill perk check (ChorePreconditions.HasSkillPerk)
    /// always fails for them: a Rover cannot dig Very Firm material or build conveyor rails.
    ///
    /// This feature gives the Rover, the Biobot and the Flydo a booster choice in their Config tab, listing
    /// only boosters that change what that robot does. A Duplicant (or a Flydo) brings the chosen booster on
    /// a Store Equipment errand into a small hidden storage on the robot; while it is there the robot gets
    /// the booster's attribute bonuses where the robot has that attribute, and the booster's perks that robot
    /// errands check (digging hardness, conveyor and advanced power construction). Unchecking the booster,
    /// or choosing another, drops it beside the robot; so does the robot's death.
    ///
    /// The installed booster lives in a storage of our own, because the robot's carry storage is emptied
    /// whenever the robot starts an errand (RobotAi.OnBeginChore) and on load (dropOnLoad). For the save
    /// file, though, it is moved into that carry storage while the save body is written (SaveLoader.PrepSaveFile
    /// to Game.Save): loaded with this mod
    /// it is taken back at once; loaded without it, the game drops it beside the robot instead of losing it
    /// with our storage's unknown data.
    /// </summary>
    [FeatureInfo(FeatureCategory.Robots, "sprite:skillbadge_bionic_booster1|sprite:bionicUpgradeSlot", Tags = FeatureTags.ChangesBalance | FeatureTags.SavedWithColony, Dlc = FeatureDlc.BionicBooster, Summary = "Rovers, Biobots and Flydos take one Bionic booster each, chosen in their Config tab.")]
    internal sealed class RobotBoosters : Feature
    {
        // Player-visible text: translatable (Core/StringTables.cs, documentation/translations.md).
        internal static LocString ScreenTitle = "Booster";
        internal static LocString ScreenHeader = "Choose a Bionic booster for this robot. A Duplicant brings it from storage and installs it. Uncheck it, or choose another, to have it dropped beside the robot.";
        internal static LocString ScreenNone = "No booster installed.";
        internal static LocString ScreenInstalled = "Installed: {0}";
        internal static LocString ScreenAwaiting = "Waiting for a Duplicant to bring {0}.";
        internal static LocString RowLabel = "{0} ({1} available)";
        internal static LocString RowEffectHeader = "Effect on this robot:";
        internal static LocString RowBatteryLine = "Battery drain: +{0}%";
        internal static LocString StatusInstalledName = "Booster: {Booster}";
        internal static LocString StatusInstalledTooltip = "This robot has {Booster} installed\n\n{Effects}";
        internal static LocString StatusAwaitingName = "Awaiting Booster";
        internal static LocString StatusAwaitingTooltip = "A Duplicant will bring {Booster} on a Store Equipment errand and install it";
        internal static LocString NotSelfDescription = "Not the robot receiving the booster";

        internal const string StorageTagName = "GravitasToolkit_RobotBooster";

        /// <summary>storageID of the storage added to each robot; the robot's own carry storage stays first, for GetComponent.</summary>
        internal static readonly Tag BoosterStorageId = new Tag(StorageTagName);

        internal static readonly List<RobotBoosterSlot> Live = new List<RobotBoosterSlot>();

        private static RobotBoosters instance;

        // Booster prefab ids (BionicUpgradeComponentConfig constants).
        private const string Dig1 = "Booster_Dig1";
        private const string Dig2 = "Booster_Dig2";
        private const string Construct1 = "Booster_Construct1";
        private const string Op2 = "Booster_Op2";
        private const string Carry1 = "Booster_Carry1";
        private const string Suits1 = "Booster_Suits1";

        /// <summary>Boosters offered to Rovers and Biobots, in list order.</summary>
        private static readonly string[] RoverBoosters = { Dig1, Dig2, Construct1, Op2, Carry1, Suits1 };

        /// <summary>The Flydo has no attribute but its carrying capacity.</summary>
        private static readonly string[] FlydoBoosters = { Carry1 };

        private static Dictionary<Tag, BoosterEffect> effects;

        /// <summary>
        /// Skill perks granted to robots, by KPrefabID.InstanceID. Replaced as a whole on every change and
        /// never modified once published, because the perk check runs on the chore system's worker threads.
        /// </summary>
        private static volatile Dictionary<int, HashedString[]> grantedPerks = new Dictionary<int, HashedString[]>();

        public RobotBoosters()
        {
            instance = this;
        }

        public override string Id => "RobotBoosters";

        public override bool IsWanted(Options options) => options.RobotBoosters;

        internal static bool IsActive => instance != null && instance.Active;

        /// <summary>Boosters exist only with the Bionic Booster Pack active in this colony.</summary>
        internal static bool ContentAvailable => Game.Instance != null
            && Game.IsDlcActiveForCurrentSave(DlcManager.DLC3_ID)
            && BionicUpgradeComponentConfig.UpgradesData.Count != 0;

        internal static float BatteryDrainFraction => Mathf.Clamp(Options.Instance.RobotBoostersBatteryDrain, 0, 100) / 100f;

        protected override void InstallPatches()
        {
            // Spawned objects are destroyed without OnCleanUp when the colony is left.
            ForgetOnSceneLoad(() => { Live.Clear(); savedSlots.Clear(); });
            // The save hook first: it must run whenever robots carry boosters, whatever else fails.
            // The first and last calls of SaveLoader.Save(BinaryWriter), not that method itself: McCore's held and compiled
            // autosaves write the body with their own copy of it, which calls these two but not the original, and stand
            // down for any other mod's patch on the original.
            Prefix(AccessTools.Method(typeof(SaveLoader), nameof(SaveLoader.PrepSaveFile), Type.EmptyTypes),
                nameof(Save_Prefix), "SaveLoader.PrepSaveFile");
            Finalizer(AccessTools.Method(typeof(Game), nameof(Game.Save), new[] { typeof(BinaryWriter) }),
                nameof(Save_Finalizer), "Game.Save(BinaryWriter)");
            Postfix(AccessTools.Constructor(typeof(ChorePreconditions)),
                nameof(ChorePreconditions_Postfix), "ChorePreconditions()");
            Postfix(AccessTools.Method(typeof(ScoutRoverConfig), nameof(ScoutRoverConfig.CreatePrefab)),
                nameof(CreatePrefab_Postfix), "ScoutRoverConfig.CreatePrefab");
            Postfix(AccessTools.Method(typeof(MorbRoverConfig), nameof(MorbRoverConfig.CreatePrefab)),
                nameof(CreatePrefab_Postfix), "MorbRoverConfig.CreatePrefab");
            Postfix(AccessTools.Method(typeof(FetchDroneConfig), nameof(FetchDroneConfig.CreatePrefab)),
                nameof(CreatePrefab_Postfix), "FetchDroneConfig.CreatePrefab");
            Postfix(AccessTools.Method(typeof(DetailsScreen), nameof(DetailsScreen.OnPrefabInit)),
                nameof(DetailsScreen_OnPrefabInit_Postfix), "DetailsScreen.OnPrefabInit");
            Postfix(AccessTools.Method(typeof(Constructable), nameof(Constructable.OnPrefabInit)),
                nameof(Constructable_OnPrefabInit_Postfix), "Constructable.OnPrefabInit");
            if (ChorePreconditions._instance != null)
            {
                WrapPerkCheck(ChorePreconditions._instance);
            }
        }

        protected override void OnActiveChanged()
        {
            RefreshAll();
            RobotBoosterSideScreen.RefreshDetails();
        }

        public override void OnOptionsChanged()
        {
            RefreshAll();
        }

        private static void RefreshAll()
        {
            for (int i = Live.Count - 1; i >= 0; i--)
            {
                try
                {
                    Live[i].Refresh();
                }
                catch (Exception e)
                {
                    Log.WarnOnce("RobotBoosters.Refresh", e);
                }
            }
        }

        // ---- Robots and their boosters ------------------------------------------------------------

        /// <summary>
        /// Installed only when the option is on at start-up (turning it on needs a restart): saves match a robot's
        /// storages by their order, which a storage added to live robots later would break. The storage is
        /// added after the robot's own storages, so GetComponent&lt;Storage&gt; (carrying, RobotAi's DropAll)
        /// and the Flydo's lookups by storageID still find theirs.
        /// </summary>
        private static void CreatePrefab_Postfix(GameObject __result)
        {
            try
            {
                if (__result == null)
                {
                    return;
                }
                Storage storage = __result.AddComponent<Storage>();
                storage.storageID = BoosterStorageId;
                storage.capacityKg = 100f;
                storage.showInUI = false;
                storage.allowItemRemoval = false;
                storage.SetDefaultStoredItemModifiers(new List<Storage.StoredItemModifier>
                {
                    Storage.StoredItemModifier.Hide,
                    Storage.StoredItemModifier.Insulate,
                    Storage.StoredItemModifier.Seal,
                    Storage.StoredItemModifier.Preserve,
                });
                __result.AddOrGet<RobotBoosterSlot>();
            }
            catch (Exception e)
            {
                Log.WarnOnce("RobotBoosters.CreatePrefab", e);
            }
        }

        /// <summary>The boosters that do something for this kind of robot, in list order; empty for any other object.</summary>
        internal static string[] BoostersFor(Tag robot)
        {
            if (robot == ScoutRoverConfig.ID || robot == MorbRoverConfig.ID)
            {
                return RoverBoosters;
            }
            if (robot == FetchDroneConfig.ID)
            {
                return FlydoBoosters;
            }
            return Array.Empty<string>();
        }

        internal static bool IsOffered(Tag robot, Tag booster)
        {
            string[] list = BoostersFor(robot);
            for (int i = 0; i < list.Length; i++)
            {
                if (booster.Name == list[i])
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>What a booster does for a robot, or null when the booster does not exist in this game.</summary>
        internal static BoosterEffect GetEffect(Tag booster)
        {
            if (effects == null)
            {
                effects = BuildEffects();
            }
            effects.TryGetValue(booster, out BoosterEffect effect);
            return effect;
        }

        /// <summary>
        /// The booster's own bonuses, as BionicUpgradeComponentConfig.CreatePrefabs gives them to a Bionic
        /// Duplicant, restricted to what a robot has. Strength is not a robot attribute: the Strength
        /// Booster's +5 Strength is given as the 200 kg of carrying capacity it means for a Duplicant
        /// (CarryAmountFromStrength, 40 kg a point), on top of its +400 kg perk (IncreasedCarryBionics).
        /// Perks come from the booster's own data, kept to those a robot's errands check; the Extreme Digging
        /// Booster also gets the Digging Booster's Very Firm perk, because a robot has only one slot.
        /// </summary>
        private static Dictionary<Tag, BoosterEffect> BuildEffects()
        {
            Database.Attributes a = Db.Get().Attributes;
            Database.SkillPerks p = Db.Get().SkillPerks;
            var robotPerks = new HashSet<HashedString>
            {
                p.CanDigVeryFirm.IdHash,
                p.CanDigNearlyImpenetrable.IdHash,
                p.CanDigSuperDuperHard.IdHash,
                p.CanDigRadioactiveMaterials.IdHash,
                p.ConveyorBuild.IdHash,
                p.CanBuildAdvancedPower.IdHash,
            };
            var result = new Dictionary<Tag, BoosterEffect>();
            Add(result, robotPerks, Dig1, null, a.Digging.Id, 5f, a.Athletics.Id, 2f);
            Add(result, robotPerks, Dig2, p.CanDigVeryFirm.Id, a.Digging.Id, 5f, a.Athletics.Id, 2f);
            Add(result, robotPerks, Construct1, null, a.Construction.Id, 5f, a.Athletics.Id, 2f);
            Add(result, robotPerks, Op2, null, a.Construction.Id, 5f, a.Athletics.Id, 2f);
            Add(result, robotPerks, Carry1, null, a.CarryAmount.Id, 600f, a.Athletics.Id, 2f);
            Add(result, robotPerks, Suits1, null, a.Athletics.Id, 5f, null, 0f);
            return result;
        }

        private static void Add(Dictionary<Tag, BoosterEffect> table, HashSet<HashedString> robotPerks, string id, string extraPerk,
            string attribute1, float value1, string attribute2, float value2)
        {
            Tag tag = new Tag(id);
            GameObject prefab = Assets.TryGetPrefab(tag);
            if (prefab == null || !BionicUpgradeComponentConfig.UpgradesData.TryGetValue(tag, out BionicUpgradeComponentConfig.BionicUpgradeData data))
            {
                return;
            }
            string name = tag.ProperNameStripLink();
            var modifiers = new List<AttributeModifier> { new AttributeModifier(attribute1, value1, name) };
            if (attribute2 != null)
            {
                modifiers.Add(new AttributeModifier(attribute2, value2, name));
            }
            var perks = new List<string>();
            if (extraPerk != null)
            {
                perks.Add(extraPerk);
            }
            if (data.skillPerks != null)
            {
                foreach (string perk in data.skillPerks)
                {
                    if (robotPerks.Contains(new HashedString(perk)) && !perks.Contains(perk))
                    {
                        perks.Add(perk);
                    }
                }
            }
            table[tag] = new BoosterEffect(tag, name, prefab.GetComponent<PrimaryElement>().Mass, modifiers.ToArray(), perks.ToArray());
        }

        // ---- Skill perks for robots ---------------------------------------------------------------

        private static void ChorePreconditions_Postfix(ChorePreconditions __instance)
        {
            try
            {
                WrapPerkCheck(__instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("RobotBoosters.Preconditions", e);
            }
        }

        /// <summary>
        /// Chores copy the precondition (a struct) when they add it, so the check is replaced on the shared
        /// instance as soon as it is made, before any chore exists. The instance is made again for each game.
        /// </summary>
        private static void WrapPerkCheck(ChorePreconditions preconditions)
        {
            Chore.PreconditionFn original = preconditions.HasSkillPerk.fn;
            if (original == null || original.Target is PerkCheck)
            {
                return;
            }
            preconditions.HasSkillPerk.fn = new PerkCheck(original).Check;
        }

        /// <summary>The game's check, then, for a worker without a résumé (a robot), the perks its booster grants.</summary>
        private sealed class PerkCheck
        {
            private readonly Chore.PreconditionFn original;

            public PerkCheck(Chore.PreconditionFn original)
            {
                this.original = original;
            }

            // Runs on worker threads (canExecuteOnAnyThread): no Unity calls, no logging, no locks.
            public bool Check(ref Chore.Precondition.Context context, object data)
            {
                if (original(ref context, data))
                {
                    return true;
                }
                ChoreConsumerState state = context.consumerState;
                if (state == null || !ReferenceEquals(state.resume, null) || ReferenceEquals(state.prefabid, null))
                {
                    return false;
                }
                Dictionary<int, HashedString[]> granted = grantedPerks;
                if (granted.Count == 0 || !granted.TryGetValue(state.prefabid.InstanceID, out HashedString[] perks))
                {
                    return false;
                }
                HashedString wanted;
                if (data is Database.SkillPerk perk)
                {
                    wanted = perk.IdHash;
                }
                else if (data is HashedString hash)
                {
                    wanted = hash;
                }
                else if (data is string id)
                {
                    wanted = new HashedString(id);
                }
                else
                {
                    return false;
                }
                for (int i = 0; i < perks.Length; i++)
                {
                    if (perks[i] == wanted)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        /// <summary>
        /// The game keeps robots off every construction site of a building above tech tier 2 (Constructable sets
        /// requireMinionToWork, so the build chore gets an IsMinion precondition), which would make the conveyor
        /// and advanced power perks useless to a robot. For a site that requires one of those perks the perk check
        /// alone decides: a boosted robot may build it, any other robot still may not. Sites placed while the
        /// feature is off keep the game's rule.
        /// </summary>
        private static void Constructable_OnPrefabInit_Postfix(Constructable __instance)
        {
            try
            {
                if (!IsActive || !__instance.requireMinionToWork || string.IsNullOrEmpty(__instance.requiredSkillPerk))
                {
                    return;
                }
                Database.SkillPerks p = Db.Get().SkillPerks;
                if (__instance.requiredSkillPerk == p.ConveyorBuild.Id || __instance.requiredSkillPerk == p.CanBuildAdvancedPower.Id)
                {
                    __instance.requireMinionToWork = false;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RobotBoosters.Constructable", e);
            }
        }

        /// <summary>Main thread only. Publishes a new table, so threads reading the old one are not disturbed.</summary>
        internal static void SetPerks(int instanceId, HashedString[] perks)
        {
            Dictionary<int, HashedString[]> current = grantedPerks;
            bool has = current.TryGetValue(instanceId, out HashedString[] old);
            if ((perks == null || perks.Length == 0) ? !has : (has && old == perks))
            {
                return;
            }
            var next = new Dictionary<int, HashedString[]>(current);
            if (perks == null || perks.Length == 0)
            {
                next.Remove(instanceId);
            }
            else
            {
                next[instanceId] = perks;
            }
            grantedPerks = next;
        }

        // ---- Saving -------------------------------------------------------------------------------

        private static readonly List<RobotBoosterSlot> savedSlots = new List<RobotBoosterSlot>();

        private static void Save_Prefix()
        {
            // A save that ended before Game.Save (it threw, or McCore fell back to the game's path) left its move in place.
            Save_Finalizer();
            for (int i = 0; i < Live.Count; i++)
            {
                try
                {
                    if (Live[i].MoveToCarryStorageForSave())
                    {
                        savedSlots.Add(Live[i]);
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("RobotBoosters.SavePrefix", e);
                }
            }
        }

        private static void Save_Finalizer()
        {
            for (int i = 0; i < savedSlots.Count; i++)
            {
                try
                {
                    savedSlots[i].MoveBackAfterSave();
                }
                catch (Exception e)
                {
                    Log.WarnOnce("RobotBoosters.SaveFinalizer", e);
                }
            }
            savedSlots.Clear();
        }

        // ---- Side screen --------------------------------------------------------------------------

        private static void DetailsScreen_OnPrefabInit_Postfix(DetailsScreen __instance)
        {
            try
            {
                RobotBoosterSideScreen.AddTo(__instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("RobotBoosters.DetailsScreen", e);
            }
        }
    }

    /// <summary>What one booster does for a robot.</summary>
    internal sealed class BoosterEffect
    {
        public readonly Tag Id;
        public readonly string Name;
        public readonly float Mass;
        public readonly AttributeModifier[] Modifiers;
        public readonly string[] PerkIds;
        public readonly HashedString[] Perks;

        public BoosterEffect(Tag id, string name, float mass, AttributeModifier[] modifiers, string[] perkIds)
        {
            Id = id;
            Name = name;
            Mass = mass;
            Modifiers = modifiers;
            PerkIds = perkIds;
            Perks = new HashedString[perkIds.Length];
            for (int i = 0; i < perkIds.Length; i++)
            {
                Perks[i] = new HashedString(perkIds[i]);
            }
        }

        /// <summary>The bonuses that apply to <paramref name="robot"/>, one per line, in the game's booster wording.</summary>
        public string Describe(GameObject robot)
        {
            var text = new StringBuilder();
            Klei.AI.Attributes attributes = robot != null ? robot.GetAttributes() : null;
            foreach (AttributeModifier modifier in Modifiers)
            {
                if (attributes != null && attributes.Get(modifier.AttributeId) == null)
                {
                    continue;
                }
                if (text.Length != 0)
                {
                    text.Append('\n');
                }
                text.Append(modifier.GetName()).Append(": ").Append(modifier.GetFormattedString());
            }
            // Only Rovers and Biobots are offered boosters with perks, and both dig and build.
            foreach (string perk in PerkIds)
            {
                if (text.Length != 0)
                {
                    text.Append('\n');
                }
                text.Append(Database.SkillPerk.GetDescription(perk));
            }
            float drain = RobotBoosters.BatteryDrainFraction;
            if (drain > 0f)
            {
                text.Append('\n').AppendFormat(RobotBoosters.RowBatteryLine, Mathf.RoundToInt(drain * 100f));
            }
            return text.ToString();
        }
    }
}
