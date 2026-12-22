using System;
using System.Collections.Generic;
using HarmonyLib;
using Klei.AI;
using GravitasToolkit.Core;
using TUNING;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Bionic Duplicants can be Destructive or Vomiters under stress, not only Stunners, and get one of two standard
    /// Overjoyed responses besides their own two. Kept to two of each so Bionics still feel unlike standard Duplicants.
    ///
    /// The game takes a new Duplicant's stress and Overjoyed reactions from its personality (MinionStartingStats.GenerateTraits);
    /// every Bionic personality says Stunner, and Rainmaker or Flash Mobber. With the option on, a newly rolled Bionic gets
    /// one of each list below at random; "which reactions change" (BionicStressReactionsWhich) can leave either to the
    /// game. Reactions are traits, saved with the Duplicant, so Duplicants already in a colony
    /// never change. A Bionic that has Banshee or Ugly Crier keeps it, and it still works (Banshee needs nothing; Ugly
    /// Crier's tears stay gunk below).
    ///
    /// The reactions run on a Bionic body unchanged: their chores need no calories, bladder or breath, and Klei already gave
    /// vomiting a Bionic animation.
    ///
    /// What comes out is gunk from the Duplicant's own gunk tank (80 kg, filled by the oil it burns, emptied at a Gunk
    /// Extractor), not water made from nothing: a Bionic standing in water takes water damage, and making gunk from
    /// nothing would be a gunk source. The amounts are the game's (0.9 kg spread over a vomit, 0.04 kg/s of tears), each
    /// moved from the tank to the floor with the tank's germs, as the Gunk Extractor gets them. With the tank empty the
    /// Duplicant still heaves or sobs, but nothing comes out. Every Bionic vomit follows this rule (stress, radiation
    /// sickness, Astronaut training): only where the gunk comes from changes, not the chore or its rads removal.
    ///
    /// Off, Bionic vomit is the game's again (gunk made from nothing), but tears stay gunk from the tank: only Duplicants
    /// this option made are Bionic Ugly Criers, they keep the trait, and water tears would damage them.
    /// </summary>
    [FeatureInfo(FeatureCategory.Duplicants, "sprite:ui_duplicant_bionicminion_selection", Tags = FeatureTags.ChangesBalance | FeatureTags.AddsContent, Dlc = FeatureDlc.BionicBooster, Stage = FeatureStage.Beta)]
    internal sealed class BionicStressReactions : Feature
    {
        /// <summary>Stunner (the game's own), Destructive (a machine breaking down) and Vomiter (leaking gunk, with Klei's Bionic animation).</summary>
        private static readonly string[] BionicReactionIds = { "StressShocker", "Aggressive", "StressVomiter" };

        /// <summary>
        /// Rainmaker and Flash Mobber (the Bionics' own), plus two standard responses that suit a machine: Super Productive
        /// (Klei already gives Rainmaker its loco animations) and Sparkle Streaker. Balloon Artist, Yodeler and Sticker
        /// Bomber are left to standard Duplicants, so the two kinds still feel different.
        /// </summary>
        private static readonly string[] BionicJoyIds = { "DataRainer", "RoboDancer", "SuperProductive", "SparkleStreaker" };

        private static BionicStressReactions instance;
        private static List<Trait> stressPool;
        private static List<Trait> joyPool;
        private static byte gunkGermIdx = byte.MaxValue;

        public BionicStressReactions()
        {
            instance = this;
        }

        public override string Id => "BionicStressReactions";

        public override bool IsWanted(Options options) => options.BionicStressReactions;

        private static bool ChangesStress => Options.Instance.BionicStressReactionsWhich != BionicReactionChoice.OverjoyedOnly;

        private static bool ChangesJoy => Options.Instance.BionicStressReactionsWhich != BionicReactionChoice.StressOnly;

        /// <summary>
        /// For the Duplicant customiser: the stress reactions a Duplicant of this model may have while the option is on,
        /// or null when the game's own choice (from the personalities) applies.
        /// </summary>
        public static IReadOnlyList<Trait> StressReactionsFor(Tag model) => ChangesStress ? Allowed(model, ref stressPool, BionicReactionIds) : null;

        /// <summary>For the Duplicant customiser: the Overjoyed responses allowed for this model, or null (see above).</summary>
        public static IReadOnlyList<Trait> JoyResponsesFor(Tag model) => ChangesJoy ? Allowed(model, ref joyPool, BionicJoyIds) : null;

        /// <summary>For the Duplicant customiser: gives a not yet printed Duplicant one of the stress reactions allowed above.</summary>
        public static bool TrySetStressReaction(MinionStartingStats stats, string traitId)
        {
            Trait trait = Find(stats?.personality == null ? null : StressReactionsFor(stats.personality.model), traitId);
            if (trait != null)
            {
                stats.stressTrait = trait;
            }
            return trait != null;
        }

        /// <summary>For the Duplicant customiser: gives a not yet printed Duplicant one of the Overjoyed responses allowed above.</summary>
        public static bool TrySetJoyResponse(MinionStartingStats stats, string traitId)
        {
            Trait trait = Find(stats?.personality == null ? null : JoyResponsesFor(stats.personality.model), traitId);
            if (trait != null)
            {
                stats.joyTrait = trait;
            }
            return trait != null;
        }

        private static IReadOnlyList<Trait> Allowed(Tag model, ref List<Trait> pool, string[] ids)
        {
            return instance != null && instance.Active && model == GameTags.Minions.Models.Bionic ? Pool(ref pool, ids) : null;
        }

        private static Trait Find(IReadOnlyList<Trait> allowed, string traitId)
        {
            if (allowed != null)
            {
                foreach (Trait trait in allowed)
                {
                    if (trait.Id == traitId)
                    {
                        return trait;
                    }
                }
            }
            return null;
        }

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(MinionStartingStats), nameof(MinionStartingStats.GenerateTraits)),
                nameof(GenerateTraits_Postfix), "MinionStartingStats.GenerateTraits");
            Prefix(AccessTools.Method(typeof(VomitChore.StatesInstance), nameof(VomitChore.StatesInstance.SpawnVomitLiquid)),
                nameof(SpawnVomitLiquid_Prefix), "VomitChore.StatesInstance.SpawnVomitLiquid");
            Prefix(AccessTools.Method(typeof(UglyCryChore.StatesInstance), nameof(UglyCryChore.StatesInstance.ProduceTears)),
                nameof(ProduceTears_Prefix), "UglyCryChore.StatesInstance.ProduceTears");
        }

        private static List<Trait> Pool(ref List<Trait> pool, string[] ids)
        {
            if (pool == null)
            {
                pool = new List<Trait>();
                foreach (string id in ids)
                {
                    Trait trait = Db.Get().traits.TryGet(id);
                    if (trait != null)
                    {
                        pool.Add(trait);
                    }
                }
            }
            return pool;
        }

        /// <summary>True while the gunk rule applies: whenever the patches are in, whatever the toggle (see the class notes).</summary>
        private static bool GunkRuleOn => instance != null && instance.Installed && !instance.Broken && instance.ConflictWith == null;

        // Runs at the end of every new Duplicant roll (cards, Printing Pod, care packages), before the card shows it.
        private static void GenerateTraits_Postfix(MinionStartingStats __instance)
        {
            try
            {
                if (!instance.Active || __instance.personality == null || __instance.personality.model != GameTags.Minions.Models.Bionic)
                {
                    return;
                }
                List<Trait> stress = Pool(ref stressPool, BionicReactionIds);
                if (ChangesStress && stress.Count > 1)
                {
                    __instance.stressTrait = stress[UnityEngine.Random.Range(0, stress.Count)];
                }
                List<Trait> joy = Pool(ref joyPool, BionicJoyIds);
                if (ChangesJoy && joy.Count > 1)
                {
                    __instance.joyTrait = joy[UnityEngine.Random.Range(0, joy.Count)];
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("BionicStressReactions.GenerateTraits", e);
            }
        }

        // Called every frame of the vomit loop; the game spreads 0.9 kg over the loop's length.
        private static bool SpawnVomitLiquid_Prefix(VomitChore.StatesInstance __instance, float dt)
        {
            // Off, the game's own Bionic vomit (gunk made from nothing) applies.
            if (!instance.Active)
            {
                return true;
            }
            try
            {
                GameObject vomiter = __instance.sm.vomiter.Get(__instance);
                GunkMonitor.Instance tank = TankOf(vomiter);
                if (tank == null)
                {
                    return true;
                }
                KAnim.Anim anim = __instance.GetComponent<KBatchedAnimController>().CurrentAnim;
                if (!(dt > 0f) || anim == null || !(anim.totalTime > 0f))
                {
                    return false;
                }
                // Same cell as the game: in front of the Duplicant, or its own cell when that is blocked.
                int cell = vomiter.GetComponent<Facing>().GetFrontCell();
                if (!VomitChore.StatesInstance.CanEmitLiquid(cell))
                {
                    cell = Grid.PosToCell(vomiter);
                }
                Expel(vomiter, tank, STRESS.VOMIT_AMOUNT * dt / anim.totalTime, cell, __instance.bodyTemperature.value, CellEventLogger.Instance.Vomit);
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("BionicStressReactions.Vomit", e);
                return true;
            }
        }

        // Called every frame of the crying loop (18 s).
        private static bool ProduceTears_Prefix(UglyCryChore.StatesInstance __instance, float dt)
        {
            if (!GunkRuleOn)
            {
                return true;
            }
            try
            {
                GameObject crier = __instance.sm.crier.Get(__instance);
                GunkMonitor.Instance tank = TankOf(crier);
                if (tank == null)
                {
                    return true;
                }
                if (!(dt > 0f))
                {
                    return false;
                }
                // Collected as the game does, so the sim gets one message per few hundred grams, not one per frame.
                __instance.pendingTearsMass += STRESS.TEARS_RATE * dt;
                if (__instance.pendingTearsMass >= UglyCryChore.StatesInstance.TEARS_MASS_EMISSION_THRESHOLD)
                {
                    Expel(crier, tank, __instance.pendingTearsMass, Grid.PosToCell(crier), __instance.bodyTemperature.value, CellEventLogger.Instance.Tears);
                    __instance.pendingTearsMass = 0f;
                }
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("BionicStressReactions.Tears", e);
                return true;
            }
        }

        private static GunkMonitor.Instance TankOf(GameObject go)
        {
            return go != null && go.HasTag(GameTags.Minions.Models.Bionic) ? go.GetSMI<GunkMonitor.Instance>() : null;
        }

        /// <summary>Moves up to <paramref name="mass"/> kg from the tank to the cell (or the worn suit), as GunkMonitor.ExpellGunk does.</summary>
        private static void Expel(GameObject who, GunkMonitor.Instance tank, float mass, int cell, float temperature, CellAddRemoveSubstanceEvent cellEvent)
        {
            float taken = Mathf.Min(mass, tank.CurrentGunkMass);
            if (!(taken > 0f))
            {
                return;
            }
            if (gunkGermIdx == byte.MaxValue)
            {
                gunkGermIdx = Db.Get().Diseases.GetIndex(DUPLICANTSTATS.BIONICS.Secretions.PEE_DISEASE);
            }
            int germs = (int)(DUPLICANTSTATS.BIONICS.Secretions.DISEASE_PER_PEE * taken / GunkMonitor.GUNK_CAPACITY);
            SuitEquipper equipper = who.GetComponent<SuitEquipper>();
            Equippable suit = equipper != null ? equipper.IsWearingAirtightSuit() : null;
            if (suit != null)
            {
                suit.GetComponent<Storage>().AddLiquid(GunkMonitor.GunkElement, taken, temperature, gunkGermIdx, germs);
            }
            else
            {
                SimMessages.AddRemoveSubstance(cell, GunkMonitor.GunkElement, cellEvent, taken, temperature, gunkGermIdx, germs);
            }
            tank.SetGunkMassValue(Mathf.Max(0f, tank.CurrentGunkMass - taken));
        }
    }
}
