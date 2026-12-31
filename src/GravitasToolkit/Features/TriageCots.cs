using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using HarmonyLib;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// A Triage Cot's Severity Requirement says who goes there by themselves, not who may. The game gives a free cot only
    /// to a Duplicant under 33 % health (and under the requirement), and locks out everyone over the requirement. Here anyone
    /// under it gets a free cot, the worst hurt first, and anyone hurt or sick can be given one by hand; the game itself
    /// keeps a patient until full health. A Duplicant whose cot the player takes back is not sent again before full health.
    /// </summary>
    [FeatureInfo(FeatureCategory.Duplicants, "building:MedicalCot")]
    internal sealed class TriageCots : Feature
    {
        private const float Interval = 1f;

        internal static LocString RowText = "{0} · {1}";
        internal static LocString SliderTooltip = "Duplicants under <b>{0}%</b> health come here by themselves\n\nAnyone else who is hurt or sick can be assigned by hand and stays until they are at 100%";

        private static readonly List<Health> hurt = new List<Health>();

        /// <summary>Sent away by the player: not sent back before full health.</summary>
        private static readonly HashSet<Health> released = new HashSet<Health>();
        private static readonly Comparison<Health> worstFirst = (a, b) => a.percent().CompareTo(b.percent());
        private static readonly System.Action tick = Tick;

        private static TriageCots instance;
        private static AssignableSideScreen shown;
        private static float next;

        public TriageCots()
        {
            instance = this;
        }

        public override string Id => "TriageCots";

        public override bool IsWanted(Options options) => options.TriageCots;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(Clinic), nameof(Clinic.CanManuallyAssignTo)), nameof(CanManuallyAssignTo_Postfix), "Clinic.CanManuallyAssignTo");
            Postfix(AccessTools.Method(typeof(Clinic), nameof(Clinic.CanAutoAssignTo)), nameof(CanAutoAssignTo_Postfix), "Clinic.CanAutoAssignTo");
            Postfix(AccessTools.Method(typeof(Clinic), "ISliderControl.GetSliderTooltip"), nameof(GetSliderTooltip_Postfix), "Clinic.GetSliderTooltip");
            Prefix(AccessTools.Method(typeof(AssignableSideScreen), nameof(AssignableSideScreen.ChangeAssignment)), nameof(ChangeAssignment_Prefix), "AssignableSideScreen.ChangeAssignment");
            Postfix(AccessTools.Method(typeof(AssignableSideScreenRow), nameof(AssignableSideScreenRow.Refresh)), nameof(RowRefresh_Postfix), "AssignableSideScreenRow.Refresh");
            ForgetOnSceneLoad(() =>
            {
                hurt.Clear();
                released.Clear();
                shown = null;
                next = 0f;
            });
        }

        protected override void OnActiveChanged()
        {
            Ticker.Update -= tick;
            if (Active)
            {
                Ticker.Update += tick;
            }
            released.Clear();
        }

        internal static Health HealthOf(IAssignableIdentity who)
        {
            return who is MinionAssignablesProxy proxy && proxy.target is MinionIdentity live && live != null ? live.GetComponent<Health>() : null;
        }

        /// <summary>The player takes <paramref name="item"/> back from the one who has it.</summary>
        internal static void TakenBack(Assignable item)
        {
            if (instance.Active && item.TryGetComponent(out Clinic _) && HealthOf(item.assignee) is Health patient)
            {
                released.Add(patient);
            }
        }

        private static bool Sick(Health who) => who.GetComponent<MinionModifiers>().sicknesses.Count > 0;

        private static void Tick()
        {
            if (Time.time < next && Time.time > next - Interval || Game.Instance == null || Components.Clinics.Count == 0)
            {
                return;
            }
            next = Time.time + Interval;
            try
            {
                released.RemoveWhere(who => who == null || who.percent() >= 1f);
                float highest = 0f;
                foreach (Clinic cot in Components.Clinics.Items)
                {
                    Assignable place = cot.assignable;
                    if (place.assignee == null)
                    {
                        highest = Mathf.Max(highest, cot.MedicalAttentionMinimum);
                    }
                    else if (cot.worker == null && HealthOf(place.assignee) is Health patient && patient.percent() >= 1f && !Sick(patient))
                    {
                        // Healed elsewhere.
                        place.Unassign();
                    }
                    else if (HealthOf(place.assignee) is Health hurtOne)
                    {
                        Wound(hurtOne);
                    }
                }
                if (highest > 0f)
                {
                    SendHurt(highest);
                }
                if (shown != null && shown.isActiveAndEnabled && shown.targetAssignable != null && shown.targetAssignable.TryGetComponent(out Clinic _))
                {
                    // The health in the list.
                    shown.OnAssigneeChanged();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("TriageCots.Tick", e);
            }
        }

        /// <summary>
        /// The game wants a patient in bed once their health changes while they are already hurt: not after a single hit, nor
        /// after a load. One with a cot would then never go.
        /// </summary>
        private static void Wound(Health who)
        {
            WoundMonitor.Instance wounds = who.GetSMI<WoundMonitor.Instance>();
            if (wounds != null && who.State != Health.HealthState.Perfect && !who.IsDefeated() && wounds.IsInsideState(wounds.sm.healthy))
            {
                wounds.GoTo(wounds.sm.wounded);
            }
        }

        private static void SendHurt(float below)
        {
            hurt.Clear();
            foreach (MinionIdentity who in Components.LiveMinionIdentities.Items)
            {
                Health health = who.GetComponent<Health>();
                // Someone at 0 waits for a rescuer, who finds the cot.
                if (health.hitPoints > 0f && health.percent() < below)
                {
                    hurt.Add(health);
                }
            }
            hurt.Sort(worstFirst);
            AssignableSlot slot = Db.Get().AssignableSlots.Clinic;
            foreach (Health who in hurt)
            {
                Ownables owner = who.GetComponent<MinionIdentity>().GetSoleOwner();
                if (owner != null && owner.GetSlot(slot)?.assignable == null)
                {
                    owner.AutoAssignSlot(slot);
                }
            }
            hurt.Clear();
        }

        private static void CanManuallyAssignTo_Postfix(MinionAssignablesProxy worker, ref bool __result)
        {
            try
            {
                if (instance.Active && !__result && HealthOf(worker) is Health who)
                {
                    __result = who.percent() < 1f || Sick(who);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("TriageCots.CanManuallyAssignTo", e);
            }
        }

        /// <summary>The requirement the game checks for every assignment holds for the automatic one only.</summary>
        private static void CanAutoAssignTo_Postfix(Clinic __instance, MinionAssignablesProxy worker, ref bool __result)
        {
            try
            {
                if (instance.Active && __result && HealthOf(worker) is Health who)
                {
                    __result = __instance.IsHealthBelowThreshold(who.gameObject) && (who.hitPoints <= 0f || !released.Contains(who));
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("TriageCots.CanAutoAssignTo", e);
            }
        }

        private static void GetSliderTooltip_Postfix(Clinic __instance, ref string __result)
        {
            if (instance.Active)
            {
                __result = string.Format(SliderTooltip, __instance.sicknessSliderValue);
            }
        }

        private static void ChangeAssignment_Prefix(AssignableSideScreen __instance, IAssignableIdentity new_identity)
        {
            try
            {
                if (new_identity == null)
                {
                    TakenBack(__instance.targetAssignable);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("TriageCots.ChangeAssignment", e);
            }
        }

        private static void RowRefresh_Postfix(AssignableSideScreenRow __instance)
        {
            try
            {
                if (instance.Active && __instance.sideScreen.targetAssignable.TryGetComponent(out Clinic _) && HealthOf(__instance.targetIdentity) is Health who)
                {
                    shown = __instance.sideScreen;
                    __instance.assignmentText.text = __instance.currentState == AssignableSideScreenRow.AssignableState.Unassigned
                        ? Percent(who) : string.Format(RowText, Percent(who), __instance.assignmentText.text);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("TriageCots.RowRefresh", e);
            }
        }

        /// <summary>Rounded down, so that only full health reads 100 %.</summary>
        internal static string Percent(Health who) => GameUtil.GetFormattedPercent(Mathf.Floor(who.percent() * 100f));
    }
}
