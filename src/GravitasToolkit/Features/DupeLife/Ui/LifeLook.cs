using System.Collections.Generic;
using System.Text;
using GravitasToolkit.Features.DupeLife.Life;
using GravitasToolkit.Features.DupeLife.Places;
using GravitasToolkit.Features.DupeLife.Social;
using Klei.AI;
using UnityEngine;

namespace GravitasToolkit.Features.DupeLife.Ui
{
    /// <summary>What the Life tab, the colony screen and the perk window say about a Duplicant: words, names and tooltips.</summary>
    internal static class LifeLook
    {
        public static string TrackDesc(LifeTrack t)
        {
            switch (t)
            {
                case LifeTrack.Craft: return LifeText.TrackCraftDesc;
                case LifeTrack.Comfort: return LifeText.TrackComfortDesc;
                case LifeTrack.Company: return LifeText.TrackCompanyDesc;
                case LifeTrack.Discovery: return LifeText.TrackDiscoveryDesc;
                case LifeTrack.Care: return LifeText.TrackCareDesc;
                case LifeTrack.Expression: return LifeText.TrackExpressionDesc;
                default: return "";
            }
        }

        public static Color TrackColour(LifeTrack t) => LifeTracks.Valid(t) ? UiBits.TrackColours[(int)t] : UiBits.Dim;

        public static string TrackTooltip(LifeTrack t) =>
            string.Format(LifeText.TrackTooltip, LifeTracks.Name(t), TrackDesc(t)) + "\n" + LifeText.TrackDecayTooltip;

        /// <summary>A track's value at the start and end of the record's log, and the days between (0 when the log is empty).</summary>
        public static int Trend(LifeRecord r, LifeTrack t, out float first, out float last)
        {
            IReadOnlyList<float> log = r.TrackLog;
            int days = log.Count / LifeTracks.Count;
            first = last = r.TrackValue(t);
            if (days == 0 || !LifeTracks.Valid(t))
            {
                return 0;
            }
            first = log[(int)t];
            last = r.TrackValue(t);
            return days;
        }

        public static string TrendTooltip(LifeRecord r, LifeTrack t)
        {
            int days = Trend(r, t, out float first, out float last);
            int a = Mathf.RoundToInt(first), b = Mathf.RoundToInt(last);
            if (b > a)
            {
                return string.Format(LifeText.TrendRising, a, b, days);
            }
            return b < a ? string.Format(LifeText.TrendFalling, a, b, days) : string.Format(LifeText.TrendSteady, b, days);
        }

        /// <summary>One word for how the Duplicant feels now, from morale against expectation and stress. Display only.</summary>
        public static string Mood(MinionIdentity m)
        {
            AmountInstance stress = Db.Get().Amounts.Stress.Lookup(m);
            if (stress != null && stress.value >= 60f)
            {
                return LifeText.MoodStressed;
            }
            if (stress != null && stress.value >= 30f)
            {
                return LifeText.MoodTense;
            }
            Attributes attributes = m.GetAttributes();
            AttributeInstance have = attributes.Get(Db.Get().Attributes.QualityOfLife);
            AttributeInstance want = attributes.Get(Db.Get().Attributes.QualityOfLifeExpectation);
            if (have == null || want == null)
            {
                return LifeText.MoodContent;
            }
            float excess = have.GetTotalValue() - want.GetTotalValue();
            return excess >= 4f ? LifeText.MoodCheerful : excess >= 0f ? LifeText.MoodContent : LifeText.MoodGlum;
        }

        /// <summary>"today", "yesterday" or "N cycles ago" for a time in cycles.</summary>
        public static string When(float at)
        {
            int ago = SocialLedger.Cycle - Mathf.FloorToInt(at);
            return ago <= 0 ? LifeText.WhenToday : ago == 1 ? (string)LifeText.WhenYesterday : string.Format(LifeText.WhenCyclesAgo, ago);
        }

        public static string PrefabName(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return "";
            }
            GameObject prefab = Assets.TryGetPrefab(id);
            return prefab != null ? STRINGS.UI.StripLinkFormatting(prefab.GetProperName()) : id;
        }

        public static string EffectName(string id)
        {
            Effect effect = string.IsNullOrEmpty(id) ? null : Db.Get().effects.TryGet(id);
            return effect != null ? effect.Name : id ?? "";
        }

        /// <summary>A pastime by the building it is done at ("Arcade Cabinet"), from its recreation effect's id; the
        /// effect's name when the building is unknown.</summary>
        public static string PastimeName(string effectId)
        {
            BuildingDef def = null;
            if (effectId != null && !pastimeDefs.TryGetValue(effectId, out def))
            {
                def = LifeHooks.PastimeBuildings.TryGetValue(effectId, out string building) ? Assets.GetBuildingDef(building) : null;
                pastimeDefs[effectId] = def;
            }
            return def != null ? STRINGS.UI.StripLinkFormatting(def.Name) : EffectName(effectId);
        }

        /// <summary>Building of each pastime effect asked about (Assets.GetBuildingDef scans every building).</summary>
        private static readonly Dictionary<string, BuildingDef> pastimeDefs = new Dictionary<string, BuildingDef>();

        public static string SkillGroupName(string id)
        {
            Database.SkillGroup group = Db.Get().SkillGroups.TryGet(id);
            return group != null ? group.Name : id;
        }

        public static string LevelName(LifeTrack t, int levelIndex) => LifeTracks.Name(t) + " " + LifeRecord.Milestones[levelIndex];

        /// <summary>The tooltip of a perk chosen at a track's level: when, what it does, and when it is held.</summary>
        public static string PerkTooltip(LifeRecord r, LifeTrack t, int levelIndex)
        {
            string id = r.ChosenPerk(t, levelIndex);
            LifePerks.Perk perk = LifePerks.Find(id);
            if (perk == null)
            {
                return "";
            }
            int level = LifeRecord.Milestones[levelIndex];
            int cycle = 0;
            foreach (LifeTraitRecord earned in r.EarnedPerks)
            {
                if (earned.Id == id)
                {
                    cycle = earned.Cycle + 1;
                }
            }
            StringBuilder sb = new StringBuilder();
            sb.Append(string.Format(LifeText.PerkHeldTooltip, LifeTracks.Name(t), level, cycle, STRINGS.UI.FormatAsPositiveModifier(perk.Effect())));
            sb.Append("\n\n");
            if (!r.Follows(t))
            {
                sb.Append(string.Format(LifeText.PerkDroppedTooltip, LifeTracks.Name(t)));
            }
            else if (r.HoldsPerk(t, levelIndex))
            {
                sb.Append(string.Format(LifeText.PerkKeepTooltip, level - (int)LifeRecord.PerkMargin, LifeTracks.Name(t)));
            }
            else
            {
                sb.Append(string.Format(LifeText.PerkLostTooltip, LifeTracks.Name(t), level));
            }
            return sb.ToString();
        }

        /// <summary>Why a card was drawn, from the Duplicant's record.</summary>
        public static string CardReason(LifeCard card, string name)
        {
            switch (card.Kind)
            {
                case LifeCardKind.Work:
                    return string.Format(card.Times == 1 ? LifeText.PerkReasonWorkOne : LifeText.PerkReasonWork, SkillGroupName(card.Subject), card.Times);
                case LifeCardKind.Event:
                    if (int.TryParse(card.Subject, out int e))
                    {
                        return string.Format(card.Times == 1 ? LifeText.PerkReasonEventOne : LifeText.PerkReasonEvent, LifeEvents.Describe((LifeEvent)e), card.Times);
                    }
                    break;
            }
            return string.Format(LifeText.PerkReasonOther, name);
        }

        // ---- Ties ----

        public static string TieName(Tie tie)
        {
            switch (tie)
            {
                case Tie.Partner: return LifeText.TiePartner;
                case Tie.BestFriend: return LifeText.TieBestFriend;
                case Tie.Friend: return LifeText.TieFriend;
                case Tie.Rival: return LifeText.TieRival;
                default: return "";
            }
        }

        public static string TagText(Tie tie)
        {
            switch (tie)
            {
                case Tie.Partner: return LifeText.TagPartner;
                case Tie.BestFriend: return LifeText.TagBestFriend;
                case Tie.Friend: return LifeText.TagFriend;
                case Tie.Rival: return LifeText.TagRival;
                default: return "";
            }
        }

        public static int TieOrder(Tie tie) => tie == Tie.Partner ? 0 : tie == Tie.BestFriend ? 1 : tie == Tie.Friend ? 2 : tie == Tie.Rival ? 3 : 4;

        /// <summary>The bond as "+52", coloured like the game's good and bad values.</summary>
        public static string SignedBond(float bond, Tie tie)
        {
            int v = Mathf.RoundToInt(bond);
            string text = (v > 0 ? "+" : "") + v;
            if (tie == Tie.Rival || v < 0)
            {
                return STRINGS.UI.FormatAsNegativeModifier(text);
            }
            return v > 0 ? STRINGS.UI.FormatAsPositiveModifier(text) : text;
        }

        /// <summary>The cycle (as shown, from 1) the pair's current tie was logged, or 0 when the log no longer has it.</summary>
        public static int TieSince(PairData p, string nameA, string nameB)
        {
            SocialLedger ledger = SocialLedger.Instance;
            if (ledger == null)
            {
                return 0;
            }
            LogKind kind = p.Tie == Tie.Partner ? LogKind.BecamePartners : p.Tie == Tie.BestFriend ? LogKind.BecameBestFriends
                : p.Tie == Tie.Rival ? LogKind.BecameRivals : LogKind.BecameFriends;
            IReadOnlyList<LogEntry> log = ledger.Log;
            for (int i = log.Count - 1; i >= 0; i--)
            {
                LogEntry e = log[i];
                if (e.Kind == kind && ((e.NameA == nameA && e.NameB == nameB) || (e.NameA == nameB && e.NameB == nameA)))
                {
                    return e.Cycle + 1;
                }
            }
            return 0;
        }

        /// <summary>The memories of a pair, strongest now first.</summary>
        public static List<MemoryData> Memories(PairData p)
        {
            float now = SocialLedger.Now;
            List<MemoryData> memories = new List<MemoryData>(p.Memories);
            memories.Sort((x, y) => Mathf.Abs(y.Current(now)).CompareTo(Mathf.Abs(x.Current(now))));
            return memories;
        }

        public static string MemoryText(MemoryData m, MinionIdentity self, MinionIdentity other, Dictionary<int, MinionIdentity> live)
        {
            string actor = m.Actor != 0 && live.TryGetValue(m.Actor, out MinionIdentity a) ? a.GetProperName() : self.GetProperName();
            string second = actor == self.GetProperName() ? other.GetProperName() : self.GetProperName();
            return Moments.Describe(m.Kind, actor, second);
        }

        public static string PairTooltip(PairData p, MinionIdentity self, MinionIdentity other, Dictionary<int, MinionIdentity> live)
        {
            float now = SocialLedger.Now;
            StringBuilder sb = new StringBuilder();
            sb.Append("<b>").Append(self.GetProperName()).Append(" · ").Append(other.GetProperName()).Append("</b>\n");
            sb.Append(string.Format(LifeText.TooltipBond, SignedBond(p.Bond, p.Tie), SignedBond(p.Mood, Tie.None)));
            if (p.Tie != Tie.None)
            {
                int since = TieSince(p, self.GetProperName(), other.GetProperName());
                if (since > 0)
                {
                    sb.Append('\n').Append(string.Format(LifeText.TieSince, TieName(p.Tie), since));
                }
            }
            if (!float.IsNaN(p.Compatibility))
            {
                sb.Append('\n').Append(string.Format(LifeText.TooltipCompat, UiBits.Signed(p.Compatibility * 100f)));
            }
            sb.Append("\n\n").Append(LifeText.TooltipMemories);
            List<MemoryData> memories = Memories(p);
            if (memories.Count == 0)
            {
                sb.Append('\n').Append(LifeText.TooltipNoMemories);
            }
            foreach (MemoryData m in memories)
            {
                sb.Append('\n').Append(string.Format(LifeText.TooltipMemory, MemoryText(m, self, other, live), SignedBond(m.Current(now), Tie.None)));
            }
            return sb.ToString();
        }

        /// <summary>The Duplicant who shares the Comfy Bed with <paramref name="m"/>, or null.</summary>
        public static MinionIdentity BedPartner(MinionIdentity m)
        {
            Ownables ownables = m.GetSoleOwner();
            Assignable bed = ownables != null ? ownables.GetAssignable(Db.Get().AssignableSlots.Bed) : null;
            if (bed == null)
            {
                return null;
            }
            IAssignableIdentity other = null;
            if (bed.TryGetComponent(out SharedBedSide side) && side.Bed != null)
            {
                other = side.Bed.GetComponent<Ownable>()?.assignee;
            }
            else if (bed.TryGetComponent(out SharedBed shared) && shared.IsShared)
            {
                other = shared.SideB.assignee;
            }
            return Identity(other);
        }

        /// <summary>The live Duplicant behind an assignee (a Duplicant's assignables proxy), or null.</summary>
        public static MinionIdentity Identity(IAssignableIdentity who)
        {
            if (who is MinionAssignablesProxy proxy)
            {
                return proxy.target as MinionIdentity;
            }
            return who as MinionIdentity;
        }
    }
}
