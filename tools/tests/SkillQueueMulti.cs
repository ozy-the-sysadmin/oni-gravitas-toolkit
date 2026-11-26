// SkillQueue: two Duplicants reset on the same tick -> one combined notification; option off -> no spending,
// option on -> spending with one combined notification. arg: "reset" | "toggle" | "persist:<name>" (leave queue+0 points)
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Database;

namespace ToolkitTests
{
    public static class SkillQueueMulti
    {
        static readonly string[] Chain = { "Mining1", "Mining2", "Mining3", "Mining4" };

        static List<string> Q(MinionIdentity m) => m.GetComponent<GravitasToolkit.Features.SkillQueueList>().SkillIds;

        static void Prep(MinionIdentity m)
        {
            var r = m.GetComponent<MinionResume>();
            foreach (string s in Chain) if (r.HasMasteredSkill(s)) r.UnmasterSkill(s);
            r.ForceSetSkillPoints(r.SkillsMastered - (r.GrantedSkillIDs != null ? r.GrantedSkillIDs.Count : 0));
            Q(m).Clear();
            Q(m).AddRange(Chain);
        }

        static List<Notification> Notifs() => NotificationManager.Instance.pendingNotifications.Concat(NotificationManager.Instance.notifications).Where(n => n != null && n.titleText != null && n.titleText.Contains("learned")).ToList();

        static void SetOpt(bool on)
        {
            GravitasToolkit.Core.Options.Instance.SkillQueue = on;
            GravitasToolkit.Core.FeatureRegistry.ApplyOptions();
        }

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("SkillQueueMulti " + arg, output);
            var a = Kit.Dupes().First(m => m.GetProperName() == "Mae");
            var b = Kit.Dupes().First(m => m.GetProperName() == "Meep");
            if (arg.StartsWith("persist"))
            {
                string n = arg.Substring(8);
                var d = Kit.Dupes().First(m => m.GetProperName() == n);
                Prep(d);
                r.Info(n + " queue=" + string.Join(",", Q(d).ToArray()) + " pts=" + d.GetComponent<MinionResume>().AvailableSkillpoints);
                r.Summary();
                yield break;
            }
            Prep(a);
            Prep(b);
            var before = Notifs();
            Kit.Unpause();
            if (arg == "reset")
            {
                a.GetComponent<MinionResume>().ResetSkillLevels();
                b.GetComponent<MinionResume>().ResetSkillLevels();
            }
            else
            {
                SetOpt(false);
                yield return Kit.Frames(2);
                foreach (var d in new[] { a, b })
                {
                    var res = d.GetComponent<MinionResume>();
                    res.AddExperience(MinionResume.CalculateNextExperienceBar(res.TotalSkillPointsGained) - res.TotalExperienceGained + 1f);
                }
                yield return Kit.GameSeconds(1f, 10f);
                r.Check(!a.GetComponent<MinionResume>().HasMasteredSkill("Mining1") && Q(a).Count == 4, "option off: point not spent, queue kept");
                SetOpt(true);
            }
            yield return Kit.GameSeconds(1.5f, 20f);
            Kit.Pause();
            var added = Notifs().Except(before).ToList();
            foreach (var n in added) r.Info("notif: " + n.titleText + " || " + (n.ToolTip != null ? n.ToolTip(new List<Notification> { n }, n.tooltipData) : ""));
            r.Check(a.GetComponent<MinionResume>().HasMasteredSkill("Mining1") && b.GetComponent<MinionResume>().HasMasteredSkill("Mining1"), "both learned");
            r.Equal(1, added.Count, "one combined notification");
            r.Summary();
        }
    }
}
