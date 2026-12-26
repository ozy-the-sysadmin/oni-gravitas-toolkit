using System;
using System.Collections.Generic;
using System.Text;
using Database;
using HarmonyLib;
using Klei.AI;
using GravitasToolkit.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// A per-Duplicant queue of skills to learn once skill points allow.
    ///
    /// In the Skills screen, a click on a skill the selected Duplicant cannot learn right now (no free point, a
    /// prerequisite missing) adds it to their queue, preceded by any prerequisites that are neither learned nor
    /// queued; a click on a queued skill removes it and the queued skills that need it. A skill that can be learned
    /// now keeps the game's click (learn it at once), so no click that does something in the game changes; the game
    /// does nothing on the others. Shift+click queues or removes whatever the skill (no Shift on a Steam Deck: the
    /// plain click is enough there). Debug instant-build mode keeps the game's click. Queued skills carry a numbered
    /// badge on their icon, and the Duplicant's row a badge with the queue length.
    ///
    /// Spending happens in <c>MinionResume.OnSkillPointGained</c> (a prefix, so the vanilla "earned a
    /// skill point" notification, shown only when exactly one point is unspent, is not raised for a point
    /// the queue used), after a queue edit, when the option is switched on, on the first game tick
    /// after a Duplicant spawns, and on the game tick after a skill reset (which frees points without
    /// passing through OnSkillPointGained). Each time, the first queued skill the Duplicant can learn is
    /// learned, until points run out or nothing queued can be learned.
    ///
    /// With "wait for morale" on (the default), the first learnable skill is learned only if QualityOfLife, plus 1
    /// with aptitude, is at least QualityOfLifeExpectation plus the skill's morale cost (the Skills screen's stress
    /// warning, <c>MinionResume.BelowMoraleExpectation</c>) plus the option's spare morale to keep; otherwise
    /// spending stops there, so the queue keeps its order and never causes stress. The waiting skill's tooltip
    /// and the Duplicant's row tooltip say so. A change of either attribute (its <c>OnDirty</c>) of a waiting
    /// Duplicant with points tries again on the next game tick. A notification names what was learned; when several
    /// Duplicants learn at once (switching the option on, loading a save made while it was off) a single
    /// combined notification lists them all.
    ///
    /// The queue is a <see cref="SkillQueueList"/> on every Duplicant (both models) and on stored
    /// Duplicants, added only while the option is on; switching the option off in game stops spending and hides
    /// the UI but keeps the queues until the colony is reloaded.
    /// Bionic Duplicants use the same skill points for their own tree; a skill is only queueable for the
    /// model it belongs to.
    /// </summary>
    [FeatureInfo(FeatureCategory.Duplicants, "sprite:codexIconSkills", Tags = FeatureTags.SavedWithColony, IdeaBy = "Sgt_Imalas", IdeaMod = "Skill Queue")]
    internal sealed class SkillQueue : Feature
    {
        private static LocString LearnedOneTitle = "{0} learned {1}";
        private static LocString LearnedManyTitle = "{0} learned {1} queued skills";
        private static LocString LearnedTooltip = "{0} spent skill points on queued skills:{1}";
        private static LocString LearnedBatchTitle = "{0} Duplicants learned queued skills";
        private static LocString LearnedBatchTooltip = "Skill points were spent on queued skills:";
        private const string BatchDuplicantLine = "\n\n<b>{0}</b>{1}";
        private static LocString QueuedTooltip = "<b>Skill queue:</b> {0} of {1}. {2} learns it as soon as a skill point is free.";
        private static LocString RemoveHintTooltip = "Click to remove it, with any queued skills that need it.";
        private static LocString ShiftRemoveHintTooltip = "Shift+click to remove it, with any queued skills that need it.";
        private static LocString QueuedStoredTooltip = "<b>Skill queue:</b> {0} of {1}. The queue cannot be changed while {2} is away.";
        private static LocString AddHintTooltip = "Click to add this skill, and any prerequisites it is missing, to {0}'s skill queue.";
        private static LocString RowTooltip = "<b>Skill queue:</b>{0}";
        private static LocString WaitingTooltip = "Waiting for morale: learning it now would raise {0}'s morale need above their morale.";
        private static LocString WaitingSpareTooltip = "Waiting for morale: learning it now would leave {0} less than {1} morale above their need.";
        private static LocString RowWaitingTooltip = "Waiting for morale before learning {0}.";
        private const string ListLine = "\n    • ";

        private const string BadgeName = "GravitasToolkitSkillQueueBadge";
        private const float BadgeSize = 22f;
        private const float BadgeFontSize = 14f;

        private static SkillQueue instance;

        // Scratch collections; every use is on the main thread and finishes before returning.
        private static readonly List<string> learnedScratch = new List<string>();
        private static readonly List<string> enqueueScratch = new List<string>();
        private static readonly List<string> rebuildScratch = new List<string>();
        private static readonly HashSet<string> visitScratch = new HashSet<string>();
        private static readonly HashSet<string> removeScratch = new HashSet<string>();
        private static readonly StringBuilder text = new StringBuilder();

        private sealed class BatchEntry
        {
            public MinionIdentity identity;
            public string title;
            public string skills;
        }

        /// <summary>Skills learned on one game tick by the deferred path (after a load, a restore or a reset), notified together.</summary>
        private static readonly List<BatchEntry> batch = new List<BatchEntry>();

        /// <summary>The scheduler that will flush <see cref="batch"/>; null when no flush is pending.</summary>
        private static GameScheduler batchScheduler;

        // Grouped notifications (same title) share the tooltip of the first one: show every member's text.
        private static readonly Func<List<Notification>, object, string> LearnedTooltipFunc = CombinedTooltip;

        private static readonly Action<object> FlushBatchAction = FlushBatch;

        private static readonly Action<object> SpendNextTickAction = SpendNextTick;

        public SkillQueue()
        {
            instance = this;
        }

        public override string Id => "SkillQueue";

        public override string[] ConflictingMods => new[] { "SkillingQueue" };

        public override bool IsWanted(Options options) => options.SkillQueue;

        private static bool WaitForMorale => Options.Instance != null && Options.Instance.SkillQueueWaitForMorale;

        /// <summary>Morale above the need that learning a queued skill must leave.</summary>
        private static int SpareMorale => Options.Instance.SkillQueueSpareMorale;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(BaseMinionConfig), nameof(BaseMinionConfig.BaseMinion)),
                nameof(AddQueue_Postfix), "BaseMinionConfig.BaseMinion");
            Postfix(AccessTools.Method(typeof(StoredMinionConfig), nameof(StoredMinionConfig.CreatePrefab)),
                nameof(AddQueue_Postfix), "StoredMinionConfig.CreatePrefab");
            Prefix(AccessTools.Method(typeof(MinionResume), nameof(MinionResume.OnSkillPointGained)),
                nameof(OnSkillPointGained_Prefix), "MinionResume.OnSkillPointGained");
            Postfix(AccessTools.Method(typeof(MinionResume), nameof(MinionResume.ResetSkillLevels)),
                nameof(ResetSkillLevels_Postfix), "MinionResume.ResetSkillLevels");
            Prefix(AccessTools.Method(typeof(SkillWidget), nameof(SkillWidget.OnPointerClick)),
                nameof(OnPointerClick_Prefix), "SkillWidget.OnPointerClick");
            Postfix(AccessTools.Method(typeof(MinionResume), nameof(MinionResume.MasterSkill), new[] { typeof(string) }),
                nameof(MasterSkill_Postfix), "MinionResume.MasterSkill");
            Prefix(AccessTools.Method(typeof(SkillWidget), nameof(SkillWidget.OnPointerDown)),
                nameof(OnPointerDown_Prefix), "SkillWidget.OnPointerDown");
            Postfix(AccessTools.Method(typeof(SkillWidget), nameof(SkillWidget.Refresh)),
                nameof(SkillWidget_Refresh_Postfix), "SkillWidget.Refresh");
            Postfix(AccessTools.Method(typeof(SkillMinionWidget), nameof(SkillMinionWidget.Refresh)),
                nameof(SkillMinionWidget_Refresh_Postfix), "SkillMinionWidget.Refresh");
        }

        protected override void OnActiveChanged()
        {
            if (Active)
            {
                PrefabComponents.Attach(queuePrefabs, AddQueue);
            }
            if (Game.Instance == null)
            {
                return;
            }
            if (Active)
            {
                SpendAll();
            }
            RefreshSkillsScreen();
        }

        public override void OnOptionsChanged()
        {
            // Waiting turned off or less spare morale to keep: what waited for morale is learned now.
            if (Active && Game.Instance != null)
            {
                SpendAll();
                RefreshSkillsScreen();
            }
        }

        /// <summary>Spends every Duplicant's points; several may learn at once: one combined notification, not one each.</summary>
        private static void SpendAll()
        {
            foreach (MinionResume resume in Components.MinionResumes.Items)
            {
                SkillQueueList list = resume != null ? resume.GetComponent<SkillQueueList>() : null;
                if (list != null && Spend(resume, list) > 0)
                {
                    AddToBatch(resume.GetIdentity, learnedScratch);
                }
            }
            learnedScratch.Clear();
            FlushBatch(null);
        }

        // ---- Spending points --------------------------------------------------------------------

        /// <summary>
        /// Spends on a game tick after something changed outside the queue: a Duplicant spawned (a load, or a
        /// return from minion storage), a skill reset, a change of morale or its expectation. On a load every
        /// Duplicant with points and a queue arrives here on the same tick, so what they learn is collected and
        /// notified once, on the following tick.
        /// </summary>
        internal static void SpendDeferred(SkillQueueList list)
        {
            try
            {
                if (list != null)
                {
                    list.spendPending = false;
                }
                if (instance == null || !instance.Active || list == null)
                {
                    return;
                }
                MinionResume resume = list.GetComponent<MinionResume>();
                if (resume != null && Spend(resume, list) > 0)
                {
                    if (batchScheduler != GameScheduler.Instance)
                    {
                        // Nothing pending, or left over from a colony that was unloaded before it was shown.
                        batch.Clear();
                        batchScheduler = GameScheduler.Instance;
                        // Entries scheduled from inside a scheduler callback run on the next tick, after the
                        // other Duplicants' after-spawn callbacks of this tick.
                        batchScheduler.ScheduleNextGameTick("GravitasToolkit.SkillQueue.Notify", FlushBatchAction);
                    }
                    AddToBatch(resume.GetIdentity, learnedScratch);
                    learnedScratch.Clear();
                    RefreshSkillsScreen();
                }
            }
            catch (Exception e)
            {
                batch.Clear();
                Log.WarnOnce("SkillQueue.SpendDeferred", e);
            }
        }

        private static void SpendNextTick(object data)
        {
            SpendDeferred(data as SkillQueueList);
        }

        /// <summary>
        /// Called by <see cref="SkillQueueList"/> when the Duplicant's morale or morale expectation changed: a
        /// skill waiting for morale may now be learnable. Spent on the next game tick, once whatever changed the
        /// attribute has finished.
        /// </summary>
        internal static void OnMoraleChanged(SkillQueueList list)
        {
            try
            {
                if (instance == null || !instance.Active || !WaitForMorale || list.spendPending || GameScheduler.Instance == null)
                {
                    return;
                }
                MinionResume resume = list.GetComponent<MinionResume>();
                if (resume != null && resume.AvailableSkillpoints > 0)
                {
                    list.spendPending = true;
                    GameScheduler.Instance.ScheduleNextGameTick("GravitasToolkit.SkillQueue.Morale", SpendNextTickAction, list);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SkillQueue.OnMoraleChanged", e);
            }
        }

        /// <summary>
        /// Learns queued skills, first learnable first, while points last. Returns how many were learned; their
        /// ids are left in <see cref="learnedScratch"/> for the caller (which clears it).
        /// </summary>
        private static int Spend(MinionResume resume, SkillQueueList list)
        {
            learnedScratch.Clear();
            List<string> ids = list.SkillIds;
            if (ids.Count == 0 || resume.GetIdentity == null || resume.HasTag(GameTags.Dead))
            {
                return 0;
            }
            Prune(resume, ids);
            RestorePrerequisites(resume, ids);
            while (ids.Count > 0 && resume.AvailableSkillpoints > 0)
            {
                int next = NextLearnable(resume, ids);
                if (next < 0 || WaitForMorale && IsShortOfMorale(resume, ids[next]))
                {
                    break;
                }
                string id = ids[next];
                ids.RemoveAt(next);
                resume.MasterSkill(id);
                learnedScratch.Add(id);
            }
            return learnedScratch.Count;
        }

        /// <summary>Index of the first queued skill the Duplicant could learn now, morale aside; -1 when none.</summary>
        private static int NextLearnable(MinionResume resume, List<string> ids)
        {
            for (int i = 0; i < ids.Count; i++)
            {
                if (!resume.HasMasteredSkill(ids[i]) && resume.CanMasterSkill(resume.GetSkillMasteryConditions(ids[i])))
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>
        /// True when learning the skill would leave less than <see cref="SpareMorale"/> above the morale need: at 0, the
        /// Skills screen's stress warning (BelowMoraleExpectation, which counts an interest as 1 morale and has no margin).
        /// </summary>
        private static bool IsShortOfMorale(MinionResume resume, string skillId)
        {
            AttributeInstance morale = Db.Get().Attributes.QualityOfLife.Lookup(resume);
            AttributeInstance need = Db.Get().Attributes.QualityOfLifeExpectation.Lookup(resume);
            if (morale == null || need == null)
            {
                return false;
            }
            Skill skill = Db.Get().Skills.Get(skillId);
            float interest = resume.AptitudeBySkillGroup.TryGetValue(skill.skillGroup, out float aptitude) && aptitude > 0f ? 1f : 0f;
            return need.GetTotalValue() + skill.GetMoraleExpectation() + SpareMorale > morale.GetTotalValue() + interest;
        }

        /// <summary>The queued skill a Duplicant with a free point is waiting on for morale; null when it is not waiting.</summary>
        private static string WaitingForMorale(MinionResume resume, List<string> ids)
        {
            if (!WaitForMorale || resume.AvailableSkillpoints < 1)
            {
                return null;
            }
            int next = NextLearnable(resume, ids);
            return next >= 0 && IsShortOfMorale(resume, ids[next]) ? ids[next] : null;
        }

        // ---- For the PC interface's Skills window ------------------------------------------------

        /// <summary>The skills a Duplicant has queued, first to learn first; null without a queue (the option is off).</summary>
        internal static List<string> Queued(GameObject who)
        {
            return instance.Active && who.TryGetComponent(out SkillQueueList list) && who.TryGetComponent(out MinionResume resume)
                ? list.SkillIds.FindAll(id => !resume.HasMasteredSkill(id) && Db.Get().Skills.TryGet(id) != null) : null;
        }

        /// <summary>Number of entries, -1 without a queue.</summary>
        internal static int QueueLength(GameObject who) => instance.Active && who.TryGetComponent(out SkillQueueList list) ? list.SkillIds.Count : -1;

        /// <summary>Puts a queue back as it was; learns nothing.</summary>
        internal static void SetQueue(GameObject who, List<string> ids)
        {
            if (ids != null && instance.Active && who.TryGetComponent(out SkillQueueList list))
            {
                list.SkillIds.Clear();
                list.SkillIds.AddRange(ids);
            }
        }

        /// <summary>The queued skill that waits for morale; null when none does.</summary>
        internal static string Waiting(MinionResume resume) => instance.Active && resume.TryGetComponent(out SkillQueueList list) ? WaitingForMorale(resume, list.SkillIds) : null;

        internal static string WaitingText(MinionResume resume)
        {
            string name = resume.GetProperName();
            return SpareMorale > 0 ? string.Format(WaitingSpareTooltip, name, SpareMorale) : string.Format(WaitingTooltip, name);
        }

        /// <summary>Drops entries that are learned (by a click, a booster, a debug tool) or no longer valid for this Duplicant.</summary>
        private static void Prune(MinionResume resume, List<string> ids)
        {
            Tag model = resume.GetIdentity.model;
            for (int i = ids.Count - 1; i >= 0; i--)
            {
                Skill skill = Db.Get().Skills.TryGet(ids[i]);
                if (skill == null || resume.HasMasteredSkill(skill.Id) || !IsValidFor(skill, model))
                {
                    ids.RemoveAt(i);
                }
            }
        }

        /// <summary>
        /// Puts back, ahead of the skills that need them, prerequisites that are neither learned nor queued. A skill
        /// reset unlearns the prerequisites the queue had already spent points on (and Prune dropped), which would
        /// otherwise leave the rest of the queue unlearnable.
        /// </summary>
        private static void RestorePrerequisites(MinionResume resume, List<string> ids)
        {
            bool missing = false;
            for (int i = 0; i < ids.Count && !missing; i++)
            {
                Skill skill = Db.Get().Skills.TryGet(ids[i]);
                if (skill == null)
                {
                    continue;
                }
                foreach (string prior in skill.priorSkills)
                {
                    if (!resume.HasMasteredSkill(prior) && !ids.Contains(prior))
                    {
                        missing = true;
                        break;
                    }
                }
            }
            if (!missing)
            {
                return;
            }
            rebuildScratch.Clear();
            Tag model = resume.GetIdentity.model;
            foreach (string id in ids)
            {
                Skill skill = Db.Get().Skills.TryGet(id);
                enqueueScratch.Clear();
                visitScratch.Clear();
                if (skill != null && Collect(resume, model, rebuildScratch, skill))
                {
                    rebuildScratch.AddRange(enqueueScratch);
                }
                else if (!rebuildScratch.Contains(id))
                {
                    rebuildScratch.Add(id);
                }
            }
            enqueueScratch.Clear();
            visitScratch.Clear();
            ids.Clear();
            ids.AddRange(rebuildScratch);
            rebuildScratch.Clear();
        }

        private static bool IsValidFor(Skill skill, Tag model)
        {
            return !skill.deprecated
                && Game.IsCorrectDlcActiveForCurrentSave(skill)
                && (string.IsNullOrEmpty(skill.requiredDuplicantModel) || skill.requiredDuplicantModel == model.Name);
        }

        /// <summary>The bulleted list of skill names.</summary>
        private static string SkillList(List<string> learned)
        {
            text.Length = 0;
            foreach (string id in learned)
            {
                text.Append(ListLine).Append(Db.Get().Skills.Get(id).Name);
            }
            string result = text.ToString();
            text.Length = 0;
            return result;
        }

        private static void AddToBatch(MinionIdentity identity, List<string> learned)
        {
            if (identity == null || learned.Count == 0)
            {
                return;
            }
            batch.Add(new BatchEntry { identity = identity, title = TitleFor(identity, learned), skills = SkillList(learned) });
        }

        private static string TitleFor(MinionIdentity identity, List<string> learned)
        {
            return learned.Count == 1
                ? string.Format(LearnedOneTitle, identity.GetProperName(), Db.Get().Skills.Get(learned[0]).Name)
                : string.Format(LearnedManyTitle, identity.GetProperName(), learned.Count);
        }

        /// <summary>One notification for what the batch learned: the usual one for a single Duplicant, else a combined one.</summary>
        private static void FlushBatch(object _)
        {
            try
            {
                for (int i = batch.Count - 1; i >= 0; i--)
                {
                    if (batch[i].identity == null)
                    {
                        batch.RemoveAt(i);
                    }
                }
                if (batch.Count == 1)
                {
                    BatchEntry only = batch[0];
                    Post(only.identity, only.identity.GetComponent<Notifier>(), only.title,
                        string.Format(LearnedTooltip, only.identity.GetProperName(), only.skills));
                }
                else if (batch.Count > 1)
                {
                    text.Length = 0;
                    text.Append(LearnedBatchTooltip);
                    foreach (BatchEntry entry in batch)
                    {
                        text.AppendFormat(BatchDuplicantLine, entry.identity.GetProperName(), entry.skills);
                    }
                    string tooltip = text.ToString();
                    text.Length = 0;
                    // Posted by the first Duplicant, whom a click opens the Skills screen on.
                    Post(batch[0].identity, batch[0].identity.GetComponent<Notifier>(),
                        string.Format(LearnedBatchTitle, batch.Count), tooltip);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SkillQueue.Notify", e);
            }
            batch.Clear();
            batchScheduler = null;
        }

        /// <summary>Notification for what one Duplicant learned at a skill-point gain.</summary>
        private static void Notify(MinionResume resume, List<string> learned)
        {
            MinionIdentity identity = resume.GetIdentity;
            if (identity == null || learned.Count == 0)
            {
                return;
            }
            Post(identity, resume.GetComponent<Notifier>(), TitleFor(identity, learned),
                string.Format(LearnedTooltip, identity.GetProperName(), SkillList(learned)));
        }

        /// <summary>
        /// Same kind of notification as the vanilla "earned a skill point": it lights the Skills button and opens
        /// the screen on <paramref name="identity"/>.
        /// </summary>
        private static void Post(MinionIdentity identity, Notifier notifier, string title, string tooltip)
        {
            if (identity == null || notifier == null)
            {
                return;
            }
            notifier.Add(new ManagementMenuNotification(
                global::Action.ManageSkills,
                NotificationValence.Good,
                identity.GetSoleOwner().gameObject.GetInstanceID().ToString(),
                title,
                NotificationType.Good,
                LearnedTooltipFunc,
                tooltip,
                expires: true,
                delay: 0f,
                custom_click_callback: data =>
                {
                    if (ManagementMenu.Instance != null && identity != null)
                    {
                        ManagementMenu.Instance.OpenSkills(identity);
                    }
                }));
        }

        /// <summary>
        /// NotificationScreen groups notifications by title and asks the first one of the group for the tooltip,
        /// passing the whole group (the alert bar passes null). Each of ours carries its own text, so join them.
        /// </summary>
        private static string CombinedTooltip(List<Notification> group, object data)
        {
            if (group == null || group.Count <= 1)
            {
                return data as string;
            }
            text.Length = 0;
            foreach (Notification notification in group)
            {
                if (notification?.tooltipData is string part)
                {
                    if (text.Length > 0)
                    {
                        text.Append("\n\n");
                    }
                    text.Append(part);
                }
            }
            string result = text.Length > 0 ? text.ToString() : data as string;
            text.Length = 0;
            return result;
        }

        private static void RefreshSkillsScreen()
        {
            SkillsScreen screen = ManagementMenu.Instance != null ? ManagementMenu.Instance.skillsScreen : null;
            if (screen != null)
            {
                // Picked up by SkillsScreen.Update while the screen is shown; OnShow refreshes it anyway.
                screen.dirty = true;
            }
        }

        // ---- Editing the queue ------------------------------------------------------------------

        /// <summary>Adds a skill and the prerequisites it is missing (prerequisites first). False when it cannot be queued.</summary>
        private static bool TryEnqueue(MinionResume resume, List<string> ids, Skill skill)
        {
            if (resume.HasMasteredSkill(skill.Id))
            {
                return false;
            }
            enqueueScratch.Clear();
            visitScratch.Clear();
            bool ok = Collect(resume, resume.GetIdentity.model, ids, skill);
            if (ok)
            {
                ids.AddRange(enqueueScratch);
            }
            enqueueScratch.Clear();
            visitScratch.Clear();
            return ok;
        }

        private static bool Collect(MinionResume resume, Tag model, List<string> ids, Skill skill)
        {
            if (!visitScratch.Add(skill.Id) || resume.HasMasteredSkill(skill.Id) || ids.Contains(skill.Id))
            {
                return true;
            }
            if (!IsValidFor(skill, model) || !resume.IsAbleToLearnSkill(skill.Id))
            {
                return false;
            }
            foreach (string priorId in skill.priorSkills)
            {
                Skill prior = Db.Get().Skills.TryGet(priorId);
                if (prior == null || !Collect(resume, model, ids, prior))
                {
                    return false;
                }
            }
            enqueueScratch.Add(skill.Id);
            return true;
        }

        /// <summary>Removes a skill and, transitively, every queued skill that requires it.</summary>
        private static void RemoveWithDependents(List<string> ids, string skillId)
        {
            removeScratch.Clear();
            removeScratch.Add(skillId);
            bool grew = true;
            while (grew)
            {
                grew = false;
                foreach (string id in ids)
                {
                    if (removeScratch.Contains(id))
                    {
                        continue;
                    }
                    Skill skill = Db.Get().Skills.TryGet(id);
                    if (skill != null && RequiresAny(skill))
                    {
                        removeScratch.Add(id);
                        grew = true;
                    }
                }
            }
            for (int i = ids.Count - 1; i >= 0; i--)
            {
                if (removeScratch.Contains(ids[i]))
                {
                    ids.RemoveAt(i);
                }
            }
            removeScratch.Clear();
        }

        private static bool RequiresAny(Skill skill)
        {
            foreach (string prior in skill.priorSkills)
            {
                if (removeScratch.Contains(prior))
                {
                    return true;
                }
            }
            return false;
        }

        private static void Toggle(SkillWidget widget)
        {
            bool changed = false;
            SkillsScreen screen = widget.skillsScreen;
            screen.GetMinionIdentity(screen.CurrentlySelectedMinion, out MinionIdentity identity, out _);
            MinionResume resume = identity != null ? identity.GetComponent<MinionResume>() : null;
            SkillQueueList list = identity != null ? identity.GetComponent<SkillQueueList>() : null;
            Skill skill = Db.Get().Skills.TryGet(widget.skillID);
            if (resume != null && list != null && skill != null && !resume.HasTag(GameTags.Dead))
            {
                List<string> ids = list.SkillIds;
                Prune(resume, ids);
                if (ids.Contains(skill.Id))
                {
                    RemoveWithDependents(ids, skill.Id);
                    changed = true;
                }
                else
                {
                    changed = TryEnqueue(resume, ids, skill);
                }
                if (changed)
                {
                    // The player is looking at the screen: anything learnable now is learned without a notification.
                    Spend(resume, list);
                    learnedScratch.Clear();
                    screen.RefreshAll();
                }
            }
            KFMOD.PlayUISound(GlobalAssets.GetSound(changed ? "HUD_Click" : "Negative"));
        }

        /// <summary>
        /// A left click that edits the queue: Shift+click always; a plain click on a skill the Duplicant cannot learn now
        /// (the game's click does nothing there). A plain click on a skill learnable now, or in debug instant-build mode,
        /// is the game's.
        /// </summary>
        private static bool IsQueueClick(SkillWidget widget, PointerEventData eventData)
        {
            if (!instance.Active || eventData == null || eventData.button != PointerEventData.InputButton.Left)
            {
                return false;
            }
            if (KeyInput.ShiftHeld())
            {
                return true;
            }
            if (DebugHandler.InstantBuildMode)
            {
                return false;
            }
            MinionResume resume = LiveResume(widget);
            return resume != null && !resume.HasMasteredSkill(widget.skillID) && !CanLearnNow(resume, widget.skillID);
        }

        /// <summary>The resume of the Duplicant the Skills screen shows, when it is live and has a queue; null otherwise.</summary>
        private static MinionResume LiveResume(SkillWidget widget)
        {
            SkillsScreen screen = widget.skillsScreen;
            if (screen == null || Db.Get().Skills.TryGet(widget.skillID) == null)
            {
                return null;
            }
            screen.GetMinionIdentity(screen.CurrentlySelectedMinion, out MinionIdentity identity, out _);
            MinionResume resume = identity != null ? identity.GetComponent<MinionResume>() : null;
            return resume != null && identity.GetComponent<SkillQueueList>() != null && !resume.HasTag(GameTags.Dead) ? resume : null;
        }

        /// <summary>The game's own test for its click: a free point, the prerequisites learned, no trait forbidding it.</summary>
        private static bool CanLearnNow(MinionResume resume, string skillId)
        {
            return resume.CanMasterSkill(resume.GetSkillMasteryConditions(skillId));
        }

        // ---- Patches ----------------------------------------------------------------------------

        /// <summary>The Duplicant and stored-Duplicant prefabs, recorded as they are made.</summary>
        private static readonly List<Tag> queuePrefabs = new List<Tag>();

        private static void AddQueue(GameObject go)
        {
            go.AddOrGet<SkillQueueList>();
        }

        private static void AddQueue_Postfix(GameObject __result)
        {
            try
            {
                // Off, only Duplicants loaded with a queue get one back (kept, unused). Turned on later,
                // OnActiveChanged adds it to these prefabs and their live objects.
                KPrefabID id = __result != null ? __result.GetComponent<KPrefabID>() : null;
                if (id != null && !queuePrefabs.Contains(id.PrefabTag))
                {
                    queuePrefabs.Add(id.PrefabTag);
                }
                if (__result != null)
                {
                    PrefabComponents.AddOrKeep<SkillQueueList>(__result, instance.Active);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SkillQueue.AddQueue", e);
            }
        }

        private static void OnSkillPointGained_Prefix(MinionResume __instance)
        {
            try
            {
                if (!instance.Active)
                {
                    return;
                }
                SkillQueueList list = __instance.GetComponent<SkillQueueList>();
                if (list == null || list.SkillIds.Count == 0 || Spend(__instance, list) == 0)
                {
                    return;
                }
                Notify(__instance, learnedScratch);
                learnedScratch.Clear();
                // The original now posts "earned a skill point" if exactly one point is left. An older one
                // may still be up from before; drop it so the player does not see the same message twice.
                if (__instance.AvailableSkillpoints == 1 && __instance.lastSkillNotification != null)
                {
                    __instance.GetComponent<Notifier>().Remove(__instance.lastSkillNotification);
                    __instance.lastSkillNotification = null;
                }
                RefreshSkillsScreen();
            }
            catch (Exception e)
            {
                Log.WarnOnce("SkillQueue.OnSkillPointGained", e);
            }
        }

        // A skill reset (the skill-reset station) frees points through UnmasterSkill only, which never reaches
        // OnSkillPointGained: spend them on the next game tick, once the reset and its station work are done.
        private static void ResetSkillLevels_Postfix(MinionResume __instance)
        {
            try
            {
                if (!instance.Active || __instance == null || GameScheduler.Instance == null)
                {
                    return;
                }
                SkillQueueList list = __instance.GetComponent<SkillQueueList>();
                if (list != null && list.SkillIds.Count > 0)
                {
                    GameScheduler.Instance.ScheduleNextGameTick("GravitasToolkit.SkillQueue.Reset", SpendNextTickAction, list);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SkillQueue.ResetSkillLevels", e);
            }
        }

        /// <summary>A skill learned by any path (the game's click on a queued skill, a book) leaves the queue at once.</summary>
        private static void MasterSkill_Postfix(MinionResume __instance, string skillId)
        {
            try
            {
                if (instance.Active && __instance.TryGetComponent(out SkillQueueList list))
                {
                    list.SkillIds.Remove(skillId);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SkillQueue.MasterSkill", e);
            }
        }

        private static bool OnPointerClick_Prefix(SkillWidget __instance, PointerEventData eventData)
        {
            try
            {
                if (!IsQueueClick(__instance, eventData))
                {
                    return true;
                }
                Toggle(__instance);
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("SkillQueue.OnPointerClick", e);
                return true;
            }
        }

        // The vanilla press plays "Negative" for a skill that cannot be learned now; the click plays the queue's own sound instead.
        private static bool OnPointerDown_Prefix(SkillWidget __instance, PointerEventData eventData)
        {
            try
            {
                return !IsQueueClick(__instance, eventData);
            }
            catch (Exception e)
            {
                Log.WarnOnce("SkillQueue.OnPointerDown", e);
                return true;
            }
        }

        private static void SkillWidget_Refresh_Postfix(SkillWidget __instance, string skillID)
        {
            try
            {
                if (__instance.skillID != skillID || __instance.hatImage == null)
                {
                    // Refresh returned early (unknown skill).
                    return;
                }
                int position = 0;
                int count = 0;
                MinionResume resume = null;
                StoredMinionIdentity stored = null;
                SkillQueueList list = instance.Active
                    ? GetQueue(__instance.skillsScreen, __instance.skillsScreen.CurrentlySelectedMinion, out resume, out stored)
                    : null;
                if (list != null)
                {
                    foreach (string id in list.SkillIds)
                    {
                        if (!IsMastered(resume, stored, id))
                        {
                            count++;
                            if (id == skillID)
                            {
                                position = count;
                            }
                        }
                    }
                }
                SetBadge(__instance.hatImage.transform, new Vector2(1f, 0f), position);
                if (list == null || __instance.tooltip == null)
                {
                    return;
                }
                string name = resume != null ? resume.GetIdentity.GetProperName() : stored.GetProperName();
                string line = null;
                if (position > 0)
                {
                    line = string.Format(resume != null ? QueuedTooltip : QueuedStoredTooltip, position, count, name);
                    if (resume != null && WaitingForMorale(resume, list.SkillIds) == skillID)
                    {
                        line += "\n" + WaitingText(resume);
                    }
                    if (resume != null)
                    {
                        // Learnable now (waiting for morale): the plain click learns it, as in the game.
                        line += "\n" + (CanLearnNow(resume, skillID) ? ShiftRemoveHintTooltip : RemoveHintTooltip);
                    }
                }
                else if (resume != null && !resume.HasMasteredSkill(skillID) && resume.IsAbleToLearnSkill(skillID)
                    && !CanLearnNow(resume, skillID))
                {
                    line = string.Format(AddHintTooltip, name);
                }
                if (line != null)
                {
                    __instance.tooltip.AddMultiStringTooltip("\n" + line, PluginAssets.Instance.defaultTextStyleSetting);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SkillQueue.SkillWidget.Refresh", e);
            }
        }

        private static void SkillMinionWidget_Refresh_Postfix(SkillMinionWidget __instance)
        {
            try
            {
                if (__instance.assignableIdentity.IsNullOrDestroyed() || __instance.portrait == null)
                {
                    return;
                }
                MinionResume resume = null;
                StoredMinionIdentity stored = null;
                SkillQueueList list = instance.Active
                    ? GetQueue(__instance.skillsScreen, __instance.assignableIdentity, out resume, out stored)
                    : null;
                int count = 0;
                text.Length = 0;
                if (list != null)
                {
                    foreach (string id in list.SkillIds)
                    {
                        if (!IsMastered(resume, stored, id))
                        {
                            Skill skill = Db.Get().Skills.TryGet(id);
                            if (skill != null)
                            {
                                count++;
                                text.Append(ListLine).Append(skill.Name);
                            }
                        }
                    }
                }
                SetBadge(__instance.portrait.transform, new Vector2(1f, 1f), count);
                ToolTip tooltip = count > 0 ? __instance.GetComponent<ToolTip>() : null;
                if (tooltip != null)
                {
                    // SkillMinionWidget.Refresh has just rebuilt this tooltip, so the line is not added twice.
                    string waiting = resume != null ? WaitingForMorale(resume, list.SkillIds) : null;
                    if (waiting != null)
                    {
                        text.Append('\n').AppendFormat(RowWaitingTooltip, Db.Get().Skills.Get(waiting).Name);
                    }
                    tooltip.AddMultiStringTooltip("\n" + string.Format(RowTooltip, text.ToString()), PluginAssets.Instance.defaultTextStyleSetting);
                }
                text.Length = 0;
            }
            catch (Exception e)
            {
                Log.WarnOnce("SkillQueue.SkillMinionWidget.Refresh", e);
            }
        }

        // ---- UI helpers -------------------------------------------------------------------------

        /// <summary>The queue of a Skills screen entry, live or stored; null when there is none.</summary>
        private static SkillQueueList GetQueue(SkillsScreen screen, IAssignableIdentity who, out MinionResume resume, out StoredMinionIdentity stored)
        {
            resume = null;
            stored = null;
            if (screen == null || who == null || who.IsNull())
            {
                return null;
            }
            screen.GetMinionIdentity(who, out MinionIdentity identity, out stored);
            if (identity != null)
            {
                resume = identity.GetComponent<MinionResume>();
                stored = null;
                return resume != null ? identity.GetComponent<SkillQueueList>() : null;
            }
            return stored != null ? stored.GetComponent<SkillQueueList>() : null;
        }

        private static bool IsMastered(MinionResume resume, StoredMinionIdentity stored, string skillId)
        {
            return resume != null ? resume.HasMasteredSkill(skillId) : stored != null && stored.HasMasteredSkill(skillId);
        }

        /// <summary>Shows a small numbered badge in one corner of <paramref name="parent"/>, or hides it when number is 0.</summary>
        private static void SetBadge(Transform parent, Vector2 corner, int number)
        {
            QueueBadge.Set(parent, BadgeName, number, corner, corner, BadgeSize, BadgeFontSize);
        }
    }
}
