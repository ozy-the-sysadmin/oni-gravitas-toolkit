using System;
using System.Collections.Generic;
using HarmonyLib;

namespace GravitasToolkit.Features.DupeLife.Events
{
    /// <summary>
    /// Patches for planned events. The planner lives on the SaveGame object (added while Parties is on, kept inert
    /// otherwise). Klei's <c>PartyCake</c> state machine is made saveable (it was never used, so it was never saved: a
    /// cake would start over after a load) and its baking chore goes to the chosen baker.
    /// </summary>
    internal static class EventHooks
    {
        private static Chore.Precondition baker;
        private static bool bakerMade;

        public static void InstallPrefab()
        {
            DupeLifeFeature.Patch(AccessTools.Method(typeof(SaveGame), "OnPrefabInit"), "SaveGame.OnPrefabInit (planner)", typeof(EventHooks),
                postfix: nameof(SaveGame_Postfix));
        }

        public static void Install()
        {
            DupeLifeFeature.Patch(AccessTools.Method(typeof(PartyCake), nameof(PartyCake.InitializeStates)), "PartyCake.InitializeStates",
                typeof(EventHooks), postfix: nameof(InitializeStates_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(PartyCake), "CreateWorkChore"), "PartyCake.CreateWorkChore", typeof(EventHooks),
                postfix: nameof(CreateWorkChore_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(PartyCake), "CreateFetchChore"), "PartyCake.CreateFetchChore", typeof(EventHooks),
                prefix: nameof(CreateFetchChore_Prefix));
        }

        private static void SaveGame_Postfix(SaveGame __instance)
        {
            try
            {
                if (LifePlanner.Running)
                {
                    __instance.gameObject.AddOrGet<LifePlanner>();
                }
                else
                {
                    PrefabComponents.KeepIfSaved<LifePlanner>(__instance.gameObject);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Events.SaveGame", e);
            }
        }

        private static void InitializeStates_Postfix(PartyCake __instance)
        {
            try
            {
                __instance.serializable = StateMachine.SerializeType.Both_DEPRECATED;
            }
            catch (Exception e)
            {
                Log.WarnOnce("Events.PartyCakeStates", e);
            }
        }

        /// <summary>Each tier fetches the cake kind's ingredient (Klei's code always fetches 10 Mush Bars).</summary>
        private static bool CreateFetchChore_Prefix(PartyCake.StatesInstance smi, ref Chore __result)
        {
            try
            {
                if (smi == null || !smi.gameObject.TryGetComponent(out DupeLifeCake cake) || !smi.gameObject.TryGetComponent(out Storage storage))
                {
                    return true;
                }
                CakeVariant kind = cake.Kind;
                __result = new FetchChore(Db.Get().ChoreTypes.FarmFetch, storage, kind.PerTier * kind.MassPerUnit, new HashSet<Tag> { kind.Ingredient },
                    FetchChore.MatchCriteria.MatchID, Tag.Invalid, null, null, true, null, null, null, Operational.State.Functional);
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("Events.CakeFetch", e);
                return true;
            }
        }

        private static void CreateWorkChore_Postfix(PartyCake.StatesInstance smi, Chore __result)
        {
            try
            {
                if (__result == null || smi == null || !smi.gameObject.TryGetComponent(out DupeLifeCake cake))
                {
                    return;
                }
                if (!bakerMade)
                {
                    baker = new Chore.Precondition
                    {
                        id = "DupeLife.Baker",
                        description = LifeText.PreconditionBaker,
                        sortOrder = 90,
                        fn = IsBaker,
                        canExecuteOnAnyThread = false,
                    };
                    bakerMade = true;
                }
                __result.AddPrecondition(baker, cake);
            }
            catch (Exception e)
            {
                Log.WarnOnce("Events.Baker", e);
            }
        }

        /// <summary>Any cook when no baker was chosen, or the chosen one is gone; else only the chosen baker.</summary>
        private static bool IsBaker(ref Chore.Precondition.Context context, object data)
        {
            try
            {
                DupeLifeCake cake = (DupeLifeCake)data;
                PlannedEvent p = LifePlanner.Instance != null && cake != null ? LifePlanner.Instance.Find(cake.PlanId) : null;
                if (p == null || p.Baker == 0)
                {
                    return true;
                }
                int me = Social.SocialLedger.IdOf(context.consumerState.gameObject.transform);
                return me == p.Baker || !LifePlanner.IsLive(p.Baker);
            }
            catch (Exception e)
            {
                Log.WarnOnce("Events.IsBaker", e);
                return true;
            }
        }
    }
}
