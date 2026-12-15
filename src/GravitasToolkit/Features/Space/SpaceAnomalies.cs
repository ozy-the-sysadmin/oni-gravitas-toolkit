using System;
using System.Collections.Generic;
using System.Text;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// Anomalies to study (option "Space discoveries: anomalies") and the events of anomalies and of the vault.
    /// - Placed once per colony on free hexes, Few / Normal / Many = 2 / 3 / 4 on a radius-12 starmap (scaled by area),
    ///   spread over the three distance tiers.
    /// - Requirement: a rocket carrying a research module parked there 3 / 5 / 8 cycles by tier, over any number of visits
    ///   (the time counts with or without crew; a crewed stop opens the event). The anomaly's panel shows the progress.
    /// - Reward, rolled: tier 1 a lost Gravitas record or a colony bonus; tiers 2-3 also a schematic
    ///   (SpaceSchematicRewards). Anything that cannot be given (all records read, every bonus owned, traits off, no
    ///   schematic) becomes data banks in the hex.
    /// - The vault (SpaceStations): 10 data banks in the rocket's modules and a Duplicant aboard with Researching III; it
    ///   gives a record, a colony bonus, 500 kg Niobium and 200 kg Fullerene.
    /// </summary>
    internal static class SpaceAnomalies
    {
        private static readonly int[] BaseCount = { 2, 3, 4 };
        private const int ReferenceRings = 12;
        public static readonly float[] StudyCycles = { 3f, 5f, 8f };
        private const string AnomalyArt = "warpworldreveal_kanim";
        private const string VaultArt = "printerceptordiscovered_kanim";

        public static void Place(SpaceDiscoveriesData data, int seed, DiscoveryAmount amount)
        {
            SpaceMap map = SpaceMap.Live();
            if (map == null)
            {
                return;
            }
            data.anomaliesPlaced = true;
            int placed = Roll(map, data.Records, seed, amount);
            Log.Info("Space discoveries: " + placed + " anomalies placed");
        }

        /// <summary>Adds this map's anomalies to <paramref name="records"/>, away from those there; returns how many.</summary>
        public static int Roll(SpaceMap map, List<DiscoveryRecord> records, int seed, DiscoveryAmount amount)
        {
            List<AxialI> taken = records.ConvertAll(r => r.Hex);
            List<AxialI> free = DiscoveryPlacement.FreeHexes(map, taken);
            if (free.Count == 0)
            {
                return 0;
            }
            System.Random random = new System.Random(unchecked(seed * 6271 + 15485863));
            float scale = (float)map.Rings * map.Rings / (ReferenceRings * ReferenceRings);
            int total = Mathf.Clamp(Mathf.RoundToInt(BaseCount[(int)amount] * scale), 1, free.Count);
            // The far tiers first: two anomalies are tiers 2 and 3.
            int[] perTier = { total / 3, total / 3, total / 3 };
            for (int i = 0; i < total % 3; i++)
            {
                perTier[2 - i]++;
            }
            int placed = 0;
            for (int tier = 1; tier <= 3; tier++)
            {
                int from = free.Count * (tier - 1) / 3;
                int to = free.Count * tier / 3;
                for (int n = 0; n < perTier[tier - 1]; n++)
                {
                    AxialI? hex = DiscoveryPlacement.Pick(free, from, to, taken, map, random);
                    if (hex == null)
                    {
                        break;
                    }
                    taken.Add(hex.Value);
                    DiscoveryRecord record = new DiscoveryRecord
                    {
                        Id = NextId(records),
                        Kind = DiscoveryKind.Anomaly,
                        R = hex.Value.r,
                        Q = hex.Value.q,
                        Tier = tier,
                        ReqKind = RequirementKind.Study,
                        ReqAmount = StudyCycles[tier - 1],
                    };
                    int roll = random.Next(100);
                    if (tier == 1)
                    {
                        record.Extra = roll < 50 ? ExtraReward.Lore : ExtraReward.Bonus;
                    }
                    else
                    {
                        record.Extra = roll < 50 ? ExtraReward.Schematic : roll < 75 ? ExtraReward.Lore : ExtraReward.Bonus;
                    }
                    records.Add(record);
                    placed++;
                }
            }
            return placed;
        }

        internal static int NextId(List<DiscoveryRecord> records)
        {
            int id = 0;
            foreach (DiscoveryRecord record in records)
            {
                id = System.Math.Max(id, record.Id);
            }
            return id + 1;
        }

        /// <summary>The line under an anomaly's name on its panel: what it may give and how far the study is.</summary>
        public static string Progress(DiscoveryRecord record) =>
            string.Format(SpaceDiscoveriesText.StudiedFormat, Mathf.Min(record.ParkedSeconds / DiscoveryEvents.SecondsPerCycle, record.ReqAmount), record.ReqAmount);

        private static string RewardLine(DiscoveryRecord record)
        {
            if (record.Kind == DiscoveryKind.Vault)
            {
                return SpaceDiscoveriesText.VaultContents;
            }
            switch (record.Extra)
            {
                case ExtraReward.Schematic: return SpaceDiscoveriesText.AnomalySchematic;
                case ExtraReward.Lore: return SpaceDiscoveriesText.AnomalyLore;
                default: return SpaceDiscoveriesText.AnomalyBonus;
            }
        }

        public static void Show(DiscoveryRecord record, Clustercraft craft)
        {
            List<MinionIdentity> crew = new List<MinionIdentity>();
            SpaceCrew.Get(craft, crew);
            DiscoveryEvents.Status status = DiscoveryEvents.Check(record, craft, crew);
            bool vault = record.Kind == DiscoveryKind.Vault;
            StringBuilder text = new StringBuilder();
            text.Append(vault ? (string)SpaceDiscoveriesText.VaultFlavour : SpaceDiscoveriesText.AnomalyFlavour);
            text.Append(' ').Append(RewardLine(record));
            text.Append('\n').Append(status.Line);
            if (!status.Met)
            {
                text.Append('\n').Append(SpaceDiscoveriesText.LeaveHint);
            }
            EventInfoData data = new EventInfoData(DiscoveryEvents.Title(record), text.ToString(), vault ? VaultArt : AnomalyArt);
            data.location = craft.Name;
            data.minions = Shown(crew);
            EventInfoData.Option option = data.AddOption(vault ? (string)SpaceDiscoveriesText.OpenVault : SpaceDiscoveriesText.RecordFindings);
            option.allowed = status.Met;
            option.tooltip = status.Met ? null : status.Missing;
            foreach (RewardItem item in record.Items)
            {
                option.AddPositiveIcon(DiscoveryRewards.Icon(item.Tag), DiscoveryRewards.Describe(item));
            }
            if (record.Extra == ExtraReward.Schematic && !vault)
            {
                DiscoveryRewards.AddExtraIcons(record, option);
            }
            option.callback = () =>
            {
                try
                {
                    Claim(record, craft);
                }
                catch (Exception e)
                {
                    Log.WarnOnce("SpaceDiscoveries.ClaimAnomaly", e);
                }
            };
            data.AddDefaultConsiderLaterOption();
            EventInfoScreen.ShowPopup(data);
        }

        /// <summary>The Duplicants drawn in the event picture (the machines of warpworldreveal are on their layers).</summary>
        private static GameObject[] Shown(List<MinionIdentity> crew)
        {
            GameObject[] shown = new GameObject[Mathf.Min(crew.Count, 2)];
            for (int i = 0; i < shown.Length; i++)
            {
                shown[i] = crew[i].gameObject;
            }
            return shown;
        }

        private static void Claim(DiscoveryRecord record, Clustercraft craft)
        {
            SpaceDiscoveriesData data = SpaceDiscoveriesData.Instance;
            if (data == null || craft == null || record.State == DiscoveryState.Claimed || craft.Location != record.Hex)
            {
                return;
            }
            List<MinionIdentity> crew = new List<MinionIdentity>();
            SpaceCrew.Get(craft, crew);
            if (!DiscoveryEvents.Check(record, craft, crew).Met)
            {
                return;
            }
            if (record.ReqKind == RequirementKind.Bring)
            {
                DiscoveryEvents.Consume(craft, new Tag(record.ReqTag), record.ReqAmount);
            }
            bool vault = record.Kind == DiscoveryKind.Vault;
            List<string> lines = new List<string>();
            List<RewardItem> left = new List<RewardItem>(record.Items);
            string lore = null;
            if (record.Extra == ExtraReward.Schematic && !vault)
            {
                string name = SpaceSchematicRewards.TryGrant(record);
                if (name != null)
                {
                    lines.Add(string.Format(SpaceDiscoveriesText.SchematicFoundFormat, name));
                }
                else
                {
                    left.Add(new RewardItem { Tag = DatabankHelper.ID, Amount = SpaceSchematicRewards.DatabanksInstead });
                }
            }
            if (vault || record.Extra == ExtraReward.Lore)
            {
                lore = DiscoveryRewards.UnlockLore();
                if (lore != null)
                {
                    lines.Add(SpaceDiscoveriesText.LoreFound);
                }
                else
                {
                    left.Add(new RewardItem { Tag = DatabankHelper.ID, Amount = DiscoveryRewards.DatabanksInstead });
                }
            }
            if (vault || record.Extra == ExtraReward.Bonus)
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
            }
            if (left.Count > 0)
            {
                DiscoveryRewards.LeaveInHex(record.Hex, left);
                lines.Insert(0, string.Format(SpaceDiscoveriesText.ItemsLeftFormat, DiscoveryRewards.Describe(left)));
            }
            SpaceDiscoveries.MarkClaimed(record);

            EventInfoData result = new EventInfoData(vault ? (string)SpaceDiscoveriesText.VaultOpenedTitle : SpaceDiscoveriesText.AnomalyStudiedTitle,
                string.Join("\n\n", lines), vault ? VaultArt : AnomalyArt);
            result.location = craft.Name;
            result.minions = Shown(crew);
            if (lore != null)
            {
                string id = lore;
                result.AddOption(SpaceDiscoveriesText.ReadLore).callback = () => ManagementMenu.Instance?.OpenCodexToLockId(id);
            }
            result.AddDefaultOption();
            EventInfoScreen.ShowPopup(result);
        }
    }
}
