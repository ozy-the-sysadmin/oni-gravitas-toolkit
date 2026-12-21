using System;
using System.Reflection;
using GravitasToolkit.Core;
using GravitasToolkit.Features.DupeLife.Events;
using GravitasToolkit.Features.DupeLife.Life;
using GravitasToolkit.Features.DupeLife.Places;
using GravitasToolkit.Features.DupeLife.Social;
using GravitasToolkit.Features.DupeLife.Ui;
using HarmonyLib;

namespace GravitasToolkit.Features.DupeLife
{
    /// <summary>
    /// Dupe Life: Duplicants with ties (friends, partners, rivals), needs, likes, Fulfilment, a Life tab, a Colony life
    /// screen with planned events, a shared Comfy Bed and a Game Table. Nothing in it changes morale. Design:
    /// documentation/dupe-life.md. Its parts follow their sub-options (<see cref="LifeOptions"/>): each part's patches are
    /// applied at start-up only if its option is on then, and each patch body does nothing unless that part runs now.
    ///
    /// Off at load (the on/off option needs a restart), only <see cref="KeepWhileOff"/> runs: the saved components are
    /// declared optional (kept, inert, where a save has them; nothing added to a colony that never used it) and the
    /// standalone mod's class names are read as ours (<see cref="SaveAliases"/>). The Game Table, the party cake and the
    /// shared bed's second side are prefabs the game finds by itself: the table is always registered, hidden while off,
    /// so tables in a save stay; the cake only while Parties is on at load (a saved cake is dropped otherwise, as without
    /// the mod); none of the three while the standalone mod is enabled (same prefab ids).
    /// </summary>
    [FeatureInfo(FeatureCategory.Duplicants, "building:LuxuryBed|sprite:icon_category_furniture",
        Tags = FeatureTags.AddsBuildings | FeatureTags.ChangesBalance | FeatureTags.SavedWithColony | FeatureTags.AddsContent,
        Summary = "Duplicants make friends, partners and rivals, have needs and likes, and follow two Fulfilment tracks; the colony plans parties and dinners.", Stage = FeatureStage.Alpha)]
    internal sealed class DupeLifeFeature : Feature
    {
        internal static DupeLifeFeature Instance { get; private set; }

        public DupeLifeFeature()
        {
            Instance = this;
        }

        public override string Id => "DupeLife";

        /// <summary>The standalone Dupe Life mod, which this feature replaces.</summary>
        public override string[] ConflictingMods => new[] { "DupeLife" };

        public override bool IsWanted(Options options) => options.DupeLife;

        /// <summary>The standalone Dupe Life mod is enabled: our prefabs and registrations stay out of the game (same ids).</summary>
        internal static bool StandaloneEnabled => Instance != null && Instance.ConflictWith != null;

        /// <summary>A patch for one part of Dupe Life: a missing target leaves that part off, the rest runs.</summary>
        internal static bool Patch(MethodBase target, string what, Type owner, string prefix = null, string postfix = null, string transpiler = null)
        {
            return Instance != null && Instance.PatchPartOn(owner, target, what, prefix, postfix, transpiler);
        }

        protected override void InstallPatches()
        {
            Options options = Options.Instance;
            LifeOptions.Capture(options);
            Options at = LifeOptions.AtLoad;
            KeepWhileOff();
            if (at.DupeLifeGameTable)
            {
                GameTable.Install();
            }
            CakeArt.Install();
            if (at.DupeLifeParties && at.DupeLifeSocial)
            {
                EventHooks.Install();
            }
            if ((at.DupeLifeSocial && at.DupeLifePartnerBedroom) || at.DupeLifeFulfilment || at.DupeLifeGameTable)
            {
                Patch(AccessTools.Method(typeof(Db), nameof(Db.Initialize)), "Db.Initialize", typeof(DupeLifeFeature), postfix: nameof(Db_Initialize_Postfix));
            }
            if (at.DupeLifeFulfilment || at.DupeLifeSocialNeed)
            {
                LifeHooks.Install();
            }
            if (at.DupeLifeFulfilment)
            {
                LifePerks.Install();
            }
            if (at.DupeLifeSharedBed)
            {
                SharedBed.Install();
            }
            if (at.DupeLifeSocial)
            {
                Hooks.Install();
                Competition.Install();
                if (at.DupeLifePartnerBedroom)
                {
                    PartnerBedroom.Install();
                }
                if (at.DupeLifeAffinity)
                {
                    Affinity.Install();
                }
            }
            if (at.DupeLifeLifeTab)
            {
                DupeTabs.Install();
            }
            if (at.DupeLifeColonyLife && (at.DupeLifeSocial || at.DupeLifeFulfilment || at.DupeLifeSocialNeed))
            {
                ColonyLifeMenu.Install();
            }
            Log.Info(string.Format("Dupe Life parts: social {0}, Life tab {1}, colony life {2}, parties {3}, game table {4}, shared bed {5}, affinity {6}, fulfilment {7}, social need {8}, partner bedroom {9}",
                at.DupeLifeSocial, at.DupeLifeLifeTab, at.DupeLifeColonyLife, at.DupeLifeParties, at.DupeLifeGameTable, at.DupeLifeSharedBed,
                at.DupeLifeAffinity, at.DupeLifeFulfilment, at.DupeLifeSocialNeed, at.DupeLifePartnerBedroom));
        }

        /// <summary>
        /// Whatever the option: the prefab and SaveGame hooks, which add the saved components while a part runs and
        /// otherwise only keep them where a save has them, and the standalone mod's class names.
        /// </summary>
        protected override void KeepWhileOff()
        {
            SaveAliases.Install();
            SharedBed.InstallPrefab();
            Hooks.InstallLedger();
            LifeHooks.InstallPrefab();
            EventHooks.InstallPrefab();
            ForgetOnSceneLoad(ForgetColony);
        }

        /// <summary>Leaving a colony destroys its objects without OnCleanUp: the lists of live objects are emptied here.</summary>
        private static void ForgetColony()
        {
            LifeRecord.ForgetColony();
            LifeHooks.ForgetColony();
            DupeLifeCake.ForgetColony();
            Affinity.ForgetColony();
            Competition.ForgetColony();
            Hooks.ForgetColony();
        }

        protected override void OnActiveChanged() => ShowParts();

        public override void OnOptionsChanged() => ShowParts();

        /// <summary>The build menu entry and the Colony life button follow their parts when an option changes in game.</summary>
        private static void ShowParts()
        {
            GameTable.ShowInBuildMenu();
            ColonyLifeMenu.ShowButton();
        }

        private static void Db_Initialize_Postfix()
        {
            try
            {
                if (LifeOptions.GameTable)
                {
                    GameTable.Register(Db.Get());
                }
                if (LifeOptions.Social && LifeOptions.PartnerBedroom)
                {
                    PartnerBedroom.Wrap();
                }
                if (LifeOptions.Fulfilment)
                {
                    LifePerks.Register();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeLife.Effects", e);
            }
        }
    }
}
