using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// A Duplicant whose skill tree the player has looked at no longer counts in the notices about unspent skill points,
    /// until they have more free points than when it was looked at.
    ///
    /// <see cref="SkillPointsSeen"/> holds the free points last seen, written each frame the Skills screen shows the
    /// Duplicant (from its Update, not when a Duplicant is selected: opened with an alert waiting, the screen selects
    /// the last Duplicant shown and moves on to the alert's within the same frame). Spending points lowers it, so
    /// the next point earned is news again.
    ///
    /// The notices: the "Skill Points Available" status on the Printing Pod (<see cref="RoleStation"/>) and the icon in
    /// its side screen, which count points earned minus skills learned, for which a transpiler makes a quiet Duplicant's
    /// difference 0; the "earned a skill point" alert on the Skills button (<see cref="MinionResume"/>), also read by the
    /// Steam Deck interface; and the PC interface's Skills badge, which asks <see cref="IsQuiet"/>.
    /// The game raises its alert at exactly one free point, counting on the alert of the first point still being there
    /// for the next; once ours has taken that one away, a further point raises it again.
    /// </summary>
    [FeatureInfo(FeatureCategory.Duplicants, "sprite:OverviewUI_jobs_icon|sprite:status_item_jobs")]
    internal sealed class QuietSkillPoints : Feature
    {
        private static QuietSkillPoints instance;

        /// <summary>The Duplicant and stored-Duplicant prefabs, recorded as they are made.</summary>
        private static readonly List<Tag> prefabs = new List<Tag>();

        public QuietSkillPoints()
        {
            instance = this;
        }

        public override string Id => "QuietSkillPoints";

        public override bool IsWanted(Options options) => options.QuietSkillPoints;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(BaseMinionConfig), nameof(BaseMinionConfig.BaseMinion)),
                nameof(AddSeen_Postfix), "BaseMinionConfig.BaseMinion");
            Postfix(AccessTools.Method(typeof(StoredMinionConfig), nameof(StoredMinionConfig.CreatePrefab)),
                nameof(AddSeen_Postfix), "StoredMinionConfig.CreatePrefab");
            Postfix(AccessTools.Method(typeof(SkillsScreen), nameof(SkillsScreen.Update)),
                nameof(SkillsScreen_Update_Postfix), "SkillsScreen.Update");
            Postfix(AccessTools.Method(typeof(MinionResume), nameof(MinionResume.MasterSkill), new[] { typeof(string) }),
                nameof(MasterSkill_Postfix), "MinionResume.MasterSkill");
            Transpiler(AccessTools.Method(typeof(RoleStation), nameof(RoleStation.UpdateSkillPointAvailableStatusItem)),
                nameof(PointsGained_Transpiler), "RoleStation.UpdateSkillPointAvailableStatusItem");
            Transpiler(AccessTools.Method(typeof(TelepadSideScreen), nameof(TelepadSideScreen.UpdateSkills)),
                nameof(PointsGained_Transpiler), "TelepadSideScreen.UpdateSkills");
            Transpiler(AccessTools.Method(typeof(MinionResume), nameof(MinionResume.ShowNewSkillPointNotification)),
                nameof(ShowNotification_Transpiler), "MinionResume.ShowNewSkillPointNotification");
        }

        protected override void OnActiveChanged()
        {
            if (Active)
            {
                PrefabComponents.Attach(prefabs, AddSeen);
            }
            if (Game.Instance == null)
            {
                return;
            }
            foreach (MinionResume resume in Components.MinionResumes.Items)
            {
                if (resume == null || !resume.isSpawned || resume.HasTag(GameTags.Dead))
                {
                    continue;
                }
                if (IsQuiet(resume))
                {
                    RemoveAlert(resume);
                }
                else if (resume.lastSkillNotification == null)
                {
                    resume.ShowNewSkillPointNotification();
                }
            }
            RefreshPods();
        }

        /// <summary>The player has seen every free skill point of this Duplicant.</summary>
        internal static bool IsQuiet(MinionResume resume)
        {
            return instance.Active && resume.TryGetComponent(out SkillPointsSeen seen) && resume.AvailableSkillpoints <= seen.Points;
        }

        /// <summary>Whether new points are told apart from those the player has seen.</summary>
        internal static bool On => instance.Active;

        /// <summary>The free points the player has not seen: all of them while the option is off.</summary>
        internal static int NewPoints(MinionResume resume)
        {
            int seen = instance.Active && resume.TryGetComponent(out SkillPointsSeen last) ? last.Points : 0;
            return Math.Max(0, resume.AvailableSkillpoints - seen);
        }

        /// <summary>The player looks at this Duplicant's skill tree.</summary>
        internal static void Look(MinionResume resume)
        {
            if (!instance.Active || !resume.TryGetComponent(out SkillPointsSeen seen) || seen.Points == resume.AvailableSkillpoints)
            {
                return;
            }
            seen.Points = resume.AvailableSkillpoints;
            RemoveAlert(resume);
            RefreshPods();
        }

        private static void RemoveAlert(MinionResume resume)
        {
            if (resume.lastSkillNotification != null)
            {
                Game.Instance.GetComponent<Notifier>().Remove(resume.lastSkillNotification);
                resume.lastSkillNotification = null;
            }
        }

        private static void RefreshPods()
        {
            foreach (RoleStation station in Components.RoleStations.Items)
            {
                station.UpdateSkillPointAvailableStatusItem();
            }
        }

        // ---- Patches ----------------------------------------------------------------------------

        private static void AddSeen(GameObject go)
        {
            go.AddOrGet<SkillPointsSeen>();
        }

        private static void AddSeen_Postfix(GameObject __result)
        {
            try
            {
                if (__result == null)
                {
                    return;
                }
                if (__result.TryGetComponent(out KPrefabID id) && !prefabs.Contains(id.PrefabTag))
                {
                    prefabs.Add(id.PrefabTag);
                }
                PrefabComponents.AddOrKeep<SkillPointsSeen>(__result, instance.Active);
            }
            catch (Exception e)
            {
                Log.WarnOnce("QuietSkillPoints.AddSeen", e);
            }
        }

        private static void SkillsScreen_Update_Postfix(SkillsScreen __instance)
        {
            if (!instance.Active)
            {
                return;
            }
            try
            {
                IAssignableIdentity shown = __instance.CurrentlySelectedMinion;
                GameObject go = shown is MinionAssignablesProxy proxy ? proxy.GetTargetGameObject() : (shown as KMonoBehaviour)?.gameObject;
                if (go != null && go.TryGetComponent(out MinionResume resume))
                {
                    Look(resume);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("QuietSkillPoints.SkillsScreen", e);
            }
        }

        // Points can be spent with the screen closed (the skill queue).
        private static void MasterSkill_Postfix(MinionResume __instance)
        {
            if (!instance.Active)
            {
                return;
            }
            try
            {
                if (__instance.TryGetComponent(out SkillPointsSeen seen))
                {
                    seen.Points = Math.Min(seen.Points, __instance.AvailableSkillpoints);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("QuietSkillPoints.MasterSkill", e);
            }
        }

        private static IEnumerable<CodeInstruction> PointsGained_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return ReplaceGetter(instructions, nameof(MinionResume.TotalSkillPointsGained), nameof(PointsGained));
        }

        private static IEnumerable<CodeInstruction> ShowNotification_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return ReplaceGetter(instructions, nameof(MinionResume.AvailableSkillpoints), nameof(PointsForAlert));
        }

        /// <summary>The method with its one read of a <see cref="MinionResume"/> property made by our method instead.</summary>
        private static IEnumerable<CodeInstruction> ReplaceGetter(IEnumerable<CodeInstruction> instructions, string property, string replacement)
        {
            MethodInfo getter = AccessTools.PropertyGetter(typeof(MinionResume), property);
            int replaced = 0;
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.Calls(getter))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.Method(typeof(QuietSkillPoints), replacement);
                    replaced++;
                }
                yield return instruction;
            }
            if (replaced != 1)
            {
                throw new InvalidOperationException("expected one read of " + property + ", found " + replaced);
            }
        }

        /// <summary>Points earned, from which the caller takes the skills learned: a quiet Duplicant has none left.</summary>
        private static int PointsGained(MinionResume resume)
        {
            try
            {
                return IsQuiet(resume) ? resume.SkillsMastered : resume.TotalSkillPointsGained;
            }
            catch (Exception e)
            {
                Log.WarnOnce("QuietSkillPoints.PointsGained", e);
                return resume.TotalSkillPointsGained;
            }
        }

        /// <summary>Free points, of which the caller raises its alert at exactly 1.</summary>
        private static int PointsForAlert(MinionResume resume)
        {
            int free = resume.AvailableSkillpoints;
            try
            {
                if (IsQuiet(resume))
                {
                    return 0;
                }
                bool seenBefore = instance.Active && resume.TryGetComponent(out SkillPointsSeen seen) && seen.Points > 0;
                return seenBefore && resume.lastSkillNotification == null ? 1 : free;
            }
            catch (Exception e)
            {
                Log.WarnOnce("QuietSkillPoints.PointsForAlert", e);
                return free;
            }
        }
    }
}
