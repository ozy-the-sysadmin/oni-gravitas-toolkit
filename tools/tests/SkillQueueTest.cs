// SkillQueue in-game test. arg:
//   "" (default)  queue logic through the real SkillWidget pointer handlers with a virtual Shift held:
//                 Shift+click queues skill + missing prereqs, Shift+click removes, plain click unchanged,
//                 skill point gain learns the first learnable, reset spends on the queue, notifications.
//   "open:<name>" open the Skills screen on that Duplicant (for screenshots); "open" picks the test Duplicant.
//   "queue:<name>" leave a 3-deep queue on that Duplicant (for screenshots / save+reload).
//   "show:<name>" print that Duplicant's queue and points.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Database;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ToolkitTests
{
    public static class SkillQueueTest
    {
        static MinionIdentity Pick(string name)
        {
            var dupes = Kit.Dupes().Where(m => m.model == GameTags.Minions.Models.Standard).ToList();
            if (!string.IsNullOrEmpty(name))
            {
                return dupes.FirstOrDefault(m => m.GetProperName() == name);
            }
            // Fewest skills mastered: most room for a queue.
            return dupes.OrderBy(m => m.GetComponent<MinionResume>().SkillsMastered).FirstOrDefault();
        }

        // A skill with at least two unlearned prerequisites in a chain (tier >= 2), learnable by this Duplicant.
        static Skill Target(MinionResume r, int minMissing)
        {
            Tag model = r.GetIdentity.model;
            foreach (Skill s in Db.Get().Skills.resources.OrderByDescending(s => s.tier))
            {
                if (s.deprecated || r.HasMasteredSkill(s.Id) || !Game.IsCorrectDlcActiveForCurrentSave(s)) continue;
                if (!string.IsNullOrEmpty(s.requiredDuplicantModel) && s.requiredDuplicantModel != model.Name) continue;
                if (!r.IsAbleToLearnSkill(s.Id)) continue;
                int missing = Missing(r, s, new HashSet<string>());
                if (missing - 1 >= minMissing && missing - 1 <= 3) return s;
            }
            return null;
        }

        static int Missing(MinionResume r, Skill s, HashSet<string> seen)
        {
            if (!seen.Add(s.Id) || r.HasMasteredSkill(s.Id)) return 0;
            int n = 1;
            foreach (string p in s.priorSkills) n += Missing(r, Db.Get().Skills.Get(p), seen);
            return n;
        }

        static List<string> Queue(MinionIdentity m) => m.GetComponent<GravitasToolkit.Features.SkillQueueList>().SkillIds;

        static IEnumerator Click(SkillWidget w, bool shift)
        {
            if (shift) ToolkitProbe.VirtualInput.KeyDown(KeyCode.LeftShift);
            yield return Kit.Frames(3);
            var ped = new PointerEventData(UnityEngine.EventSystems.EventSystem.current) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(w.gameObject, ped, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(w.gameObject, ped, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(w.gameObject, ped, ExecuteEvents.pointerClickHandler);
            if (shift) ToolkitProbe.VirtualInput.KeyUp(KeyCode.LeftShift);
            yield return Kit.Frames(3);
        }

        static string Names(IEnumerable<string> ids) => string.Join(", ", ids.Select(i => Db.Get().Skills.Get(i).Name).ToArray());

        static void GainPoint(MinionResume r)
        {
            float next = MinionResume.CalculateNextExperienceBar(r.TotalSkillPointsGained);
            r.AddExperience(next - r.TotalExperienceGained + 1f);
        }

        static List<string> SkillNotifs()
        {
            var ns = NotificationManager.Instance.pendingNotifications.Concat(NotificationManager.Instance.notifications);
            return ns.Where(n => n != null && n.titleText != null && (n.titleText.Contains(" learned ") || n.titleText.Contains("skill point")))
                .Select(n => n.titleText).ToList();
        }

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            arg = arg ?? "";
            string name = arg.Contains(":") ? arg.Substring(arg.IndexOf(':') + 1) : null;
            MinionIdentity dupe = Pick(name);
            var r = new Report("SkillQueue " + arg, output);
            if (!r.Require(dupe != null, "dupe found", name)) { r.Summary(); yield break; }
            MinionResume res = dupe.GetComponent<MinionResume>();
            r.Info("dupe " + dupe.GetProperName() + " mastered=" + res.SkillsMastered + " points=" + res.AvailableSkillpoints +
                   " queue=[" + Names(Queue(dupe)) + "]");
            if (arg.StartsWith("show")) { r.Summary(); yield break; }

            ManagementMenu.Instance.OpenSkills(dupe);
            yield return Kit.Frames(10);
            SkillsScreen screen = ManagementMenu.Instance.skillsScreen;
            if (arg.StartsWith("open")) { r.Check(screen.isActiveAndEnabled, "screen open"); r.Summary(); yield break; }

            var list = Queue(dupe);
            if (arg.StartsWith("queue"))
            {
                res.ForceSetSkillPoints(res.SkillsMastered - (res.GrantedSkillIDs != null ? res.GrantedSkillIDs.Count : 0));
                list.Clear();
                Skill t = Target(res, 2);
                yield return Click(screen.GetSkillWidget(t.Id), true);
                r.Info("queued: [" + Names(list) + "] points=" + res.AvailableSkillpoints);
                r.Check(list.Count >= 3, "3-deep queue left");
                r.Summary();
                yield break;
            }

            var feat = Kit.Feature("SkillQueue");
            if (!r.Require(feat != null && feat.Active, "feature active")) { r.Summary(); yield break; }
            list.Clear();

            // Spend free points with vanilla clicks... simpler: use MasterSkill on anything learnable, unrelated.
            Skill target = Target(res, 2);
            if (!r.Require(target != null, "target skill with >=2 missing prereqs")) { r.Summary(); yield break; }
            // No free points: total = mastered - granted.
            res.ForceSetSkillPoints(res.SkillsMastered - (res.GrantedSkillIDs != null ? res.GrantedSkillIDs.Count : 0));
            r.Info("target " + target.Name + " (" + target.Id + ") points now " + res.AvailableSkillpoints);
            screen.RefreshAll();
            yield return Kit.Frames(5);
            SkillWidget w = screen.GetSkillWidget(target.Id);

            // 1. plain click on a skill whose prereqs are missing: vanilla, nothing queued, nothing learned.
            bool instant = DebugHandler.InstantBuildMode;
            r.Info("instant build mode=" + instant);
            int masteredBefore = res.SkillsMastered;
            yield return Click(w, false);
            r.Check(list.Count == 0, "plain click does not queue", "queue=[" + Names(list) + "]");
            if (!instant) r.Equal(masteredBefore, res.SkillsMastered, "plain click learns nothing (prereqs missing)");

            // 2. shift-click queues target + missing prereqs, prerequisites first.
            yield return Click(w, true);
            r.Info("after shift-click: [" + Names(list) + "]");
            r.Check(list.Count >= 3 && list.Last() == target.Id, "shift-click queues skill with missing prereqs", Names(list));
            bool order = true;
            for (int i = 0; i < list.Count; i++)
                foreach (string p in Db.Get().Skills.Get(list[i]).priorSkills)
                    if (list.IndexOf(p) > i) order = false;
            r.Check(order, "prereqs come first");
            r.Equal(masteredBefore, res.SkillsMastered, "no points => nothing learned yet");

            // Badge on the queued widgets.
            yield return Kit.Frames(3);
            Transform badge = w.hatImage.transform.Find("GravitasToolkitSkillQueueBadge");
            r.Check(badge != null && badge.gameObject.activeSelf, "badge shown on target", badge == null ? "none" : Kit.Texts(badge.gameObject).FirstOrDefault());

            // 3. shift-click a queued prerequisite removes it and its dependents.
            string first = list[0];
            int before = list.Count;
            yield return Click(screen.GetSkillWidget(first), true);
            r.Check(!list.Contains(first) && !list.Contains(target.Id), "shift-click on queued prereq removes it and dependents", "[" + Names(list) + "] was " + before);
            list.Clear();
            yield return Click(w, true);
            r.Check(list.Count >= 3, "re-queued", Names(list));
            // Shift-click target removes only target.
            yield return Click(w, true);
            r.Check(!list.Contains(target.Id) && list.Count >= 2, "shift-click on queued target removes only it", Names(list));
            yield return Click(w, true);
            List<string> queued = list.ToList();

            // 4. skill point gained => first learnable queued skill learned, notification.
            ManagementMenu.Instance.CloseAll();
            yield return Kit.Frames(3);
            var notifsBefore = SkillNotifs();
            GainPoint(res);
            yield return Kit.Frames(5);
            r.Check(res.HasMasteredSkill(queued[0]) && !list.Contains(queued[0]), "point gain learns first queued", "learned " + res.HasMasteredSkill(queued[0]) + " queue=[" + Names(list) + "] points=" + res.AvailableSkillpoints);
            r.Equal(0, res.AvailableSkillpoints, "point spent");
            var notifs = SkillNotifs().Except(notifsBefore).ToList();
            r.Info("notifications: " + string.Join(" | ", notifs.ToArray()));
            r.Check(notifs.Any(n => n.Contains(dupe.GetProperName() + " learned")), "learned notification posted");
            r.Check(!notifs.Any(n => n.Contains("skill point")), "no 'earned a skill point' notification for a spent point");

            // 5. reset (Skill Scrubber path) => points spent on the queue next tick.
            int masteredNow = res.SkillsMastered;
            // After the reset the whole chain (queued, learned [0] included) must be affordable: a young Duplicant has
            // too few points (session 1: 1 point for a 4-skill target). The points are gained with the queue set aside,
            // so none is spent here, and the reset path below is what learns the target.
            List<string> keep = list.ToList();
            list.Clear();
            int granted = res.GrantedSkillIDs != null ? res.GrantedSkillIDs.Count : 0;
            for (int guard = 0; res.TotalSkillPointsGained - granted < queued.Count && guard < 20; guard++)
            {
                GainPoint(res);
            }
            list.AddRange(keep);
            r.Info("points gained for the reset: total=" + res.TotalSkillPointsGained + " needed=" + queued.Count);
            Kit.Unpause();
            res.ResetSkillLevels();
            r.Info("after reset: mastered=" + res.SkillsMastered + " points=" + res.AvailableSkillpoints);
            yield return Kit.GameSeconds(1f, 20f);
            yield return Kit.Frames(5);
            r.Info("after tick: mastered=" + res.SkillsMastered + " points=" + res.AvailableSkillpoints + " queue=[" + Names(list) + "]");
            r.Check(list.Count == 0 || res.AvailableSkillpoints == 0, "reset points spent on queue (queue empty or no points left)");
            r.Check(res.HasMasteredSkill(target.Id), "target learned after reset");
            var notifs2 = SkillNotifs().Except(notifsBefore).Except(notifs).ToList();
            r.Info("notifications after reset: " + string.Join(" | ", notifs2.ToArray()));
            Kit.Pause();
            r.Summary();
        }

        static bool IsPrereqOf(Skill target, string id)
        {
            if (target.Id == id) return true;
            foreach (string p in target.priorSkills)
                if (IsPrereqOf(Db.Get().Skills.Get(p), id)) return true;
            return false;
        }
    }
}

