using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// The event of a discovery, in the game's own story-event window (EventInfoScreen): a few lines of flavour, one line
    /// for the requirement saying plainly what is missing, one button per reward (greyed while the requirement is unmet,
    /// its tooltip naming what is missing) and always "Leave for now". No way to fail: leaving keeps everything, and the
    /// event comes back whenever a crewed rocket stops there again.
    /// </summary>
    internal static class DiscoveryEvents
    {
        public const float SecondsPerCycle = 600f;
        private const int MostTraitChoices = 3;
        private const string DerelictArt = "printerceptordiscovered_kanim";
        private const string CryoArt = "cryofriend_kanim";

        private static readonly List<Storage> storages = new List<Storage>();

        internal struct Status
        {
            public bool Met;
            /// <summary>"Needs: 500 kg of Steel in a cargo bay (aboard: 120 kg)".</summary>
            public string Line;
            /// <summary>What is missing, for the greyed button's tooltip.</summary>
            public string Missing;
        }

        // ------------------------------------------------------------------------------------------------
        // Requirements
        // ------------------------------------------------------------------------------------------------

        public static Status Check(DiscoveryRecord record, Clustercraft craft, List<MinionIdentity> crew)
        {
            if (record.ReqKind == SpaceArk.ParkWithBay)
            {
                return SpaceArk.Check(record, craft);
            }
            Status status = default;
            string need = Need(record);
            string state;
            switch (record.ReqKind)
            {
                case RequirementKind.Bring:
                {
                    Tag tag = new Tag(record.ReqTag);
                    float aboard = MassAboard(craft, tag);
                    status.Met = aboard >= record.ReqAmount - 0.01f;
                    if (ElementLoader.GetElement(tag) != null)
                    {
                        state = string.Format(SpaceDiscoveriesText.AboardFormat, GameUtil.GetFormattedMass(aboard));
                        status.Missing = string.Format(SpaceDiscoveriesText.MissingBringFormat, GameUtil.GetFormattedMass(record.ReqAmount - aboard), tag.ProperName());
                    }
                    else
                    {
                        // Items (data banks): counted, not weighed.
                        state = string.Format(SpaceDiscoveriesText.AboardFormat, GameUtil.GetFormattedInt(Mathf.Floor(aboard)));
                        status.Missing = string.Format(SpaceDiscoveriesText.MissingBringItemsFormat, DiscoveryRewards.Describe(new RewardItem { Tag = record.ReqTag, Amount = Mathf.Ceil(record.ReqAmount - aboard) }));
                    }
                    break;
                }
                case RequirementKind.Park:
                {
                    float cycles = record.ParkedSeconds / SecondsPerCycle;
                    status.Met = cycles >= record.ReqAmount;
                    state = string.Format(SpaceDiscoveriesText.ParkedSoFarFormat, Mathf.Min(cycles, record.ReqAmount));
                    status.Missing = string.Format(SpaceDiscoveriesText.MissingParkFormat, SpaceDiscoveriesText.Cycles(Mathf.Max(0.1f, record.ReqAmount - cycles), "0.0"));
                    break;
                }
                case RequirementKind.Study:
                {
                    float cycles = record.ParkedSeconds / SecondsPerCycle;
                    status.Met = cycles >= record.ReqAmount;
                    state = string.Format(SpaceDiscoveriesText.ParkedSoFarFormat, Mathf.Min(cycles, record.ReqAmount));
                    status.Missing = HasResearchModule(craft)
                        ? string.Format(SpaceDiscoveriesText.MissingParkFormat, SpaceDiscoveriesText.Cycles(Mathf.Max(0.1f, record.ReqAmount - cycles), "0.0"))
                        : string.Format(SpaceDiscoveriesText.MissingStudyFormat, SpaceDiscoveriesText.Cycles(Mathf.Max(0.1f, record.ReqAmount - cycles), "0.0"));
                    break;
                }
                default:
                {
                    string skill = SkillName(record.ReqSkill);
                    status.Met = crew.Exists(m => m != null && Knows(m, record.ReqSkill));
                    state = null;
                    status.Missing = string.Format(SpaceDiscoveriesText.MissingSkillFormat, skill);
                    break;
                }
            }
            string detail = status.Met ? SpaceDiscoveriesText.Met : state;
            status.Line = string.Format(SpaceDiscoveriesText.NeedsFormat, detail == null ? need : need + " (" + detail + ")");
            if (!string.IsNullOrEmpty(record.AlsoSkill))
            {
                string also = SkillName(record.AlsoSkill);
                bool known = crew.Exists(m => m != null && Knows(m, record.AlsoSkill));
                string line = string.Format(SpaceDiscoveriesText.SkillFormat, also);
                status.Line += "\n" + string.Format(SpaceDiscoveriesText.NeedsFormat, known ? line + " (" + SpaceDiscoveriesText.Met + ")" : line);
                if (!known)
                {
                    string missing = string.Format(SpaceDiscoveriesText.MissingSkillFormat, also);
                    status.Missing = status.Met ? missing : status.Missing + "\n" + missing;
                    status.Met = false;
                }
            }
            return status;
        }

        /// <summary>What a record asks for, as its event says it ("a rocket parked here for 3 cycles").</summary>
        public static string Need(DiscoveryRecord record)
        {
            switch (record.ReqKind)
            {
                case SpaceArk.ParkWithBay:
                    return string.Format(SpaceArkText.NeedsFormat, SpaceDiscoveriesText.Cycles(record.ReqAmount));
                case RequirementKind.Bring:
                {
                    Tag tag = new Tag(record.ReqTag);
                    return ElementLoader.GetElement(tag) != null
                        ? string.Format(SpaceDiscoveriesText.BringFormat, GameUtil.GetFormattedMass(record.ReqAmount), tag.ProperName())
                        : string.Format(SpaceDiscoveriesText.BringItemsFormat, DiscoveryRewards.Describe(new RewardItem { Tag = record.ReqTag, Amount = record.ReqAmount }));
                }
                case RequirementKind.Park:
                    return string.Format(SpaceDiscoveriesText.ParkFormat, SpaceDiscoveriesText.Cycles(record.ReqAmount));
                case RequirementKind.Study:
                    return string.Format(SpaceDiscoveriesText.StudyFormat, SpaceDiscoveriesText.Cycles(record.ReqAmount));
                default:
                    return string.Format(SpaceDiscoveriesText.SkillFormat, SkillName(record.ReqSkill));
            }
        }

        /// <summary>The craft carries a research module (for a Study requirement).</summary>
        public static bool HasResearchModule(Clustercraft craft)
        {
            if (craft == null || craft.ModuleInterface == null)
            {
                return false;
            }
            foreach (Ref<RocketModuleCluster> module in craft.ModuleInterface.ClusterModules)
            {
                RocketModuleCluster part = module.Get();
                if (part != null && part.PrefabID() == ResearchModuleTag)
                {
                    return true;
                }
            }
            return false;
        }

        private static readonly Tag ResearchModuleTag = new Tag(ResearchClusterModuleConfig.ID);

        public static string SkillName(string id) => Db.Get().Skills.TryGet(id)?.Name ?? id;

        /// <summary>Learned the skill, or has all its perks (a bionic booster gives the perks).</summary>
        public static bool Knows(MinionIdentity minion, string skillId)
        {
            MinionResume resume = minion.GetComponent<MinionResume>();
            Database.Skill skill = Db.Get().Skills.TryGet(skillId);
            if (resume == null || skill == null)
            {
                return false;
            }
            if (resume.HasMasteredSkill(skillId))
            {
                return true;
            }
            if (skill.perks == null || skill.perks.Count == 0)
            {
                return false;
            }
            foreach (var perk in skill.perks)
            {
                if (!resume.HasPerk(perk))
                {
                    return false;
                }
            }
            return true;
        }

        internal static float MassAboard(Clustercraft craft, Tag tag)
        {
            float mass = 0f;
            foreach (Ref<RocketModuleCluster> module in craft.ModuleInterface.ClusterModules)
            {
                RocketModuleCluster part = module.Get();
                if (part == null)
                {
                    continue;
                }
                storages.Clear();
                part.GetComponents(storages);
                foreach (Storage storage in storages)
                {
                    mass += storage.GetMassAvailable(tag);
                }
            }
            return mass;
        }

        internal static void Consume(Clustercraft craft, Tag tag, float amount)
        {
            foreach (Ref<RocketModuleCluster> module in craft.ModuleInterface.ClusterModules)
            {
                RocketModuleCluster part = module.Get();
                if (part == null || amount <= 0f)
                {
                    continue;
                }
                storages.Clear();
                part.GetComponents(storages);
                foreach (Storage storage in storages)
                {
                    float take = Mathf.Min(amount, storage.GetMassAvailable(tag));
                    if (take > 0f)
                    {
                        storage.ConsumeIgnoringDisease(tag, take);
                        amount -= take;
                    }
                }
            }
        }

        // ------------------------------------------------------------------------------------------------
        // The event
        // ------------------------------------------------------------------------------------------------

        public static string Title(DiscoveryRecord record)
        {
            switch (record.Kind)
            {
                case DiscoveryKind.CryoPod: return SpaceDiscoveriesText.CryoTitle;
                case DiscoveryKind.Anomaly: return SpaceDiscoveriesText.AnomalyTitle;
                case DiscoveryKind.Vault: return SpaceDiscoveriesText.VaultTitle;
                case SpaceArk.Kind: return SpaceArkText.Title;
                default: return SpaceDiscoveries.DerelictName(record.Look);
            }
        }

        public static void Show(DiscoveryRecord record, Clustercraft craft)
        {
            if (record.Kind == DiscoveryKind.Anomaly || record.Kind == DiscoveryKind.Vault)
            {
                SpaceAnomalies.Show(record, craft);
                return;
            }
            List<MinionIdentity> crew = new List<MinionIdentity>();
            SpaceCrew.Get(craft, crew);
            Status status = Check(record, craft, crew);
            bool cryo = record.Kind == DiscoveryKind.CryoPod;
            bool ark = record.Kind == SpaceArk.Kind;
            StringBuilder text = new StringBuilder();
            text.Append(ark ? (string)SpaceArkText.Flavour : cryo ? (string)SpaceDiscoveriesText.CryoFlavour : SpaceDiscoveriesText.DerelictFlavour);
            text.Append("\n\n").Append(status.Line);
            if (ark)
            {
                text.Append('\n').Append(SpaceArk.Contents(record));
            }
            bool traitChoice = !cryo && !ark && record.Extra == ExtraReward.Trait && SpaceTraits.Offered && !string.IsNullOrEmpty(record.TraitId);
            if (traitChoice)
            {
                text.Append('\n').Append(string.Format(SpaceDiscoveriesText.TraitRewardFormat, SpaceTraits.Name(record.TraitId), SpaceTraits.Description(record.TraitId)));
            }
            if (!status.Met)
            {
                text.Append('\n').Append(SpaceDiscoveriesText.LeaveHint);
            }
            EventInfoData data = new EventInfoData(Title(record), text.ToString(), ark ? SpaceArk.Art : cryo ? CryoArt : DerelictArt);
            data.location = craft.Name;
            List<GameObject> shown = new List<GameObject>();
            for (int i = 0; i < crew.Count && i < 2; i++)
            {
                shown.Add(crew[i].gameObject);
            }
            data.minions = shown.ToArray();

            int choices = 0;
            if (traitChoice)
            {
                foreach (MinionIdentity minion in crew)
                {
                    if (choices >= MostTraitChoices || minion == null || SpaceTraits.Has(minion.gameObject, record.TraitId))
                    {
                        continue;
                    }
                    MinionIdentity chosen = minion;
                    EventInfoData.Option option = data.AddOption(string.Format(SpaceDiscoveriesText.GiveTraitFormat, SpaceTraits.Name(record.TraitId), minion.GetProperName()));
                    Finish(option, status, record, craft, chosen);
                    choices++;
                }
            }
            if (choices == 0)
            {
                EventInfoData.Option option = data.AddOption(ark ? (string)SpaceArkText.OpenButton : cryo ? (string)SpaceDiscoveriesText.WakeSleeper : SpaceDiscoveriesText.OpenHatch);
                Finish(option, status, record, craft, null);
            }
            data.AddDefaultConsiderLaterOption();
            EventInfoScreen.ShowPopup(data);
        }

        private static void Finish(EventInfoData.Option option, Status status, DiscoveryRecord record, Clustercraft craft, MinionIdentity chosen)
        {
            option.allowed = status.Met;
            option.tooltip = status.Met ? null : status.Missing;
            if (record.Kind == DiscoveryKind.Derelict || record.Kind == SpaceArk.Kind)
            {
                foreach (RewardItem item in record.Items)
                {
                    option.AddPositiveIcon(DiscoveryRewards.Icon(item.Tag), DiscoveryRewards.Describe(item));
                }
                if (record.Extra == ExtraReward.Recharge)
                {
                    option.AddPositiveIcon(DiscoveryRewards.Icon(GeneShufflerRechargeConfig.ID), new Tag(GeneShufflerRechargeConfig.ID).ProperName());
                }
                DiscoveryRewards.AddExtraIcons(record, option);
            }
            option.callback = () =>
            {
                try
                {
                    Claim(record, craft, chosen);
                }
                catch (Exception e)
                {
                    Log.WarnOnce("SpaceDiscoveries.Claim", e);
                }
            };
        }

        // ------------------------------------------------------------------------------------------------
        // Claiming
        // ------------------------------------------------------------------------------------------------

        private static void Claim(DiscoveryRecord record, Clustercraft craft, MinionIdentity chosen)
        {
            SpaceDiscoveriesData data = SpaceDiscoveriesData.Instance;
            if (data == null || craft == null || record.State == DiscoveryState.Claimed || craft.Location != record.Hex)
            {
                return;
            }
            List<MinionIdentity> crew = new List<MinionIdentity>();
            SpaceCrew.Get(craft, crew);
            if (!Check(record, craft, crew).Met)
            {
                return;
            }
            if (record.ReqKind == RequirementKind.Bring)
            {
                Consume(craft, new Tag(record.ReqTag), record.ReqAmount);
            }
            if (record.Kind == SpaceArk.Kind)
            {
                SpaceArk.Claim(record, craft);
                return;
            }
            if (record.Kind == DiscoveryKind.CryoPod)
            {
                MinionIdentity waker = crew.Find(m => m != null && Knows(m, record.ReqSkill));
                GameObject sleeper = SpaceCryoPod.Wake(record, craft, waker);
                if (sleeper == null)
                {
                    return;
                }
                SpaceDiscoveries.MarkClaimed(record);
                SpaceCryoPod.ShowWoken(waker, sleeper);
                return;
            }

            List<string> lines = new List<string>();
            List<RewardItem> left = new List<RewardItem>(record.Items);
            switch (record.Extra)
            {
                case ExtraReward.Recharge:
                    left.Add(new RewardItem { Tag = GeneShufflerRechargeConfig.ID, Amount = 1f });
                    break;
                case ExtraReward.FlightLog:
                    if (DiscoveryRewards.FlightLog(data, record.Hex) > 0)
                    {
                        lines.Add(SpaceDiscoveriesText.FlightLogFound);
                    }
                    else
                    {
                        lines.Add(SpaceDiscoveriesText.FlightLogEmpty);
                        left.Add(new RewardItem { Tag = DatabankHelper.ID, Amount = DiscoveryRewards.DatabanksInstead });
                    }
                    break;
                case ExtraReward.Trait:
                    if (chosen != null && SpaceTraits.Offered && SpaceTraits.Grant(chosen.gameObject, record.TraitId))
                    {
                        lines.Add(string.Format(SpaceDiscoveriesText.TraitGainedFormat, chosen.GetProperName(), SpaceTraits.Name(record.TraitId)));
                    }
                    else
                    {
                        left.Add(new RewardItem { Tag = DatabankHelper.ID, Amount = DiscoveryRewards.DatabanksInstead });
                    }
                    break;
                case ExtraReward.Bonus:
                {
                    string bonus = SpaceTraits.Offered ? SpaceBonuses.Missing(new System.Random(record.Id * 131 + 17)) : null;
                    if (bonus != null)
                    {
                        SpaceBonuses.Grant(bonus);
                        lines.Add(string.Format(SpaceDiscoveriesText.BonusGainedFormat, SpaceBonuses.Name(bonus), SpaceBonuses.Description(bonus)));
                    }
                    else
                    {
                        left.Add(new RewardItem { Tag = DatabankHelper.ID, Amount = DiscoveryRewards.DatabanksInstead });
                    }
                    break;
                }
            }
            DiscoveryRewards.ClaimExtras(record, lines, left);
            DiscoveryRewards.LeaveInHex(record.Hex, left);
            lines.Insert(0, string.Format(SpaceDiscoveriesText.ItemsLeftFormat, DiscoveryRewards.Describe(left)));
            string fragment = SpaceStations.FromDerelict(data, record);
            if (fragment != null)
            {
                lines.Add(fragment);
            }
            SpaceDiscoveries.MarkClaimed(record);

            EventInfoData result = new EventInfoData(SpaceDiscoveriesText.ExploredTitle, string.Join("\n\n", lines), DerelictArt);
            result.location = craft.Name;
            if (chosen != null)
            {
                result.minions = new[] { chosen.gameObject };
            }
            EventInfoScreen.ShowPopup(result);
        }
    }
}
