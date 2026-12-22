using GravitasToolkit.Core;
using GravitasToolkit.Features.DupeLife.Social;
using UnityEngine;

namespace GravitasToolkit.Features.DupeLife
{
    /// <summary>
    /// Dupe Life's parts as they apply now. A part runs while the feature is active and the part's option was on when the
    /// game started (its patches, prefabs and registrations are made then) and still is: turned off in game it stops at
    /// once, turned on it waits for a restart.
    /// </summary>
    internal static class LifeOptions
    {
        public const int MinYearCycles = 10;
        public const int MaxYearCycles = 500;

        private static Core.Options atLoad;

        /// <summary>The sub-options as they were when the feature installed its patches.</summary>
        internal static Core.Options AtLoad => atLoad ?? (atLoad = new Core.Options());

        internal static void Capture(Core.Options options)
        {
            atLoad = new Core.Options
            {
                DupeLifeSocial = options.DupeLifeSocial,
                DupeLifeLifeTab = options.DupeLifeLifeTab,
                DupeLifeColonyLife = options.DupeLifeColonyLife,
                DupeLifeSharedBed = options.DupeLifeSharedBed,
                DupeLifeAffinity = options.DupeLifeAffinity,
                DupeLifeFulfilment = options.DupeLifeFulfilment,
                DupeLifeSocialNeed = options.DupeLifeSocialNeed,
                DupeLifePartnerBedroom = options.DupeLifePartnerBedroom,
                DupeLifeParties = options.DupeLifeParties,
                DupeLifeGameTable = options.DupeLifeGameTable,
            };
        }

        private static bool On => DupeLifeFeature.Instance != null && DupeLifeFeature.Instance.Active;

        private static Core.Options Now => Core.Options.Instance;

        /// <summary>Ties and moments (the social ledger and its hooks).</summary>
        public static bool Social => On && AtLoad.DupeLifeSocial && Now.DupeLifeSocial;

        public static bool LifeTab => On && AtLoad.DupeLifeLifeTab && Now.DupeLifeLifeTab;

        public static bool ColonyLife => On && AtLoad.DupeLifeColonyLife && Now.DupeLifeColonyLife;

        public static bool SharedBed => On && AtLoad.DupeLifeSharedBed && Now.DupeLifeSharedBed;

        public static bool Affinity => On && AtLoad.DupeLifeAffinity && Now.DupeLifeAffinity;

        public static bool Fulfilment => On && AtLoad.DupeLifeFulfilment && Now.DupeLifeFulfilment;

        public static bool SocialNeed => On && AtLoad.DupeLifeSocialNeed && Now.DupeLifeSocialNeed;

        public static bool PartnerBedroom => On && AtLoad.DupeLifePartnerBedroom && Now.DupeLifePartnerBedroom;

        public static bool Parties => On && AtLoad.DupeLifeParties && Now.DupeLifeParties;

        public static bool GameTable => On && AtLoad.DupeLifeGameTable && Now.DupeLifeGameTable;

        /// <summary>The bonds at which ties form and end, by "How easily ties form". Read when used.</summary>
        public static TieLevels TieLevels =>
            Now.DupeLifeTiePace == TiePace.Slow ? Tuning.SlowTies : Now.DupeLifeTiePace == TiePace.Fast ? Tuning.FastTies : Tuning.NormalTies;

        /// <summary>Pairs may become partners; the partners there are stay either way.</summary>
        public static bool NewPartners => Now.DupeLifePartners;

        /// <summary>Multiplies the chances of an argument and of a sore loser; 0: no new rivals either.</summary>
        public static float ConflictFactor
        {
            get
            {
                switch (Now.DupeLifeConflicts)
                {
                    case TieConflicts.None: return 0f;
                    case TieConflicts.Rare: return 0.5f;
                    case TieConflicts.Frequent: return 2f;
                    default: return 1f;
                }
            }
        }

        /// <summary>Points of the Social need lost at each cycle's end.</summary>
        public static float SocialDrainPerDay => Now.DupeLifeSocialDrain;

        /// <summary>Cycles in a year: a Duplicant's print day comes round once a year. Read when used.</summary>
        public static int YearCycles => Mathf.Clamp(Now.DupeLifeYearCycles, MinYearCycles, MaxYearCycles);
    }
}
