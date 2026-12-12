using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// Material rewards go into the hex's inventory, where the game's own cargo bays collect them (as from a point of
    /// interest's stash); without a bay they wait there, saved by the game. Only base-game tags, so the inventory loads
    /// unchanged without the mod.
    /// </summary>
    internal static class DiscoveryRewards
    {
        public const int FlightLogReveals = 2;
        public const float DatabanksInstead = 20f;

        public static void LeaveInHex(AxialI hex, string tag, float amount)
        {
            StarmapHexCellInventory inventory = ClusterGrid.Instance.AddOrGetHexCellInventory(hex);
            Element element = ElementLoader.GetElement(new Tag(tag));
            if (element != null)
            {
                inventory.AddItem(element, amount);
            }
            else
            {
                inventory.AddItem(new Tag(tag), amount, Element.State.Vacuum).RecalculateState();
            }
        }

        public static void LeaveInHex(AxialI hex, List<RewardItem> items)
        {
            foreach (RewardItem item in items)
            {
                LeaveInHex(hex, item.Tag, item.Amount);
            }
        }

        /// <summary>"1,000 kg Steel, 20 Data Banks".</summary>
        public static string Describe(List<RewardItem> items)
        {
            StringBuilder text = new StringBuilder();
            foreach (RewardItem item in items)
            {
                if (text.Length > 0)
                {
                    text.Append(SpaceDiscoveriesText.ItemSeparator);
                }
                text.Append(Describe(item));
            }
            return text.ToString();
        }

        public static string Describe(RewardItem item)
        {
            Tag tag = new Tag(item.Tag);
            if (ElementLoader.GetElement(tag) != null)
            {
                return GameUtil.GetFormattedMass(item.Amount) + " " + tag.ProperName();
            }
            if (item.Tag == DatabankHelper.ID)
            {
                string name = item.Amount == 1f ? DatabankHelper.NAME : DatabankHelper.NAME_PLURAL;
                return string.Format(SpaceDiscoveriesText.CountNameFormat, GameUtil.GetFormattedInt(item.Amount), STRINGS.UI.StripLinkFormatting(name));
            }
            return string.Format(SpaceDiscoveriesText.CountFormat, GameUtil.GetFormattedInt(item.Amount), tag.ProperName());
        }

        public static Sprite Icon(string tag) => Def.GetUISprite(new Tag(tag)).first;

        /// <summary>The game's Gravitas lore collections, in the order a lore reward draws from them.</summary>
        private static readonly string[] LoreCollections = { "journals", "researchnotes", "emails" };

        /// <summary>Unlocks the next locked Gravitas journal, research note or e-mail (the game's own); its id, or null when all are read.</summary>
        public static string UnlockLore()
        {
            Unlocks unlocks = Game.Instance != null ? Game.Instance.unlocks : null;
            if (unlocks == null)
            {
                return null;
            }
            foreach (string collection in LoreCollections)
            {
                string id = unlocks.UnlockNext(collection);
                if (id != null)
                {
                    return id;
                }
            }
            return null;
        }

        /// <summary>Reveals up to two hidden discoveries, farthest from <paramref name="from"/> first. Returns how many.</summary>
        public static int FlightLog(SpaceDiscoveriesData data, AxialI from)
        {
            List<DiscoveryRecord> hidden = data.Records.FindAll(r => r.State == DiscoveryState.Hidden);
            hidden.Sort((a, b) => AxialUtil.GetDistance(b.Hex, from).CompareTo(AxialUtil.GetDistance(a.Hex, from)));
            ClusterFogOfWarManager.Instance fow = SaveGame.Instance.GetSMI<ClusterFogOfWarManager.Instance>();
            int revealed = 0;
            for (int i = 0; i < hidden.Count && revealed < FlightLogReveals; i++)
            {
                fow.RevealLocation(hidden[i].Hex, 0, 1);
                revealed++;
            }
            return revealed;
        }

        // ---- Rewards added by other Space features (schematics) ---------------------------------------

        /// <summary>Adds reward icons to a discovery's event option (its tooltip names the reward).</summary>
        public static event System.Action<DiscoveryRecord, EventInfoData.Option> ExtraIcons;

        /// <summary>A discovery is claimed: add lines to the result and items to leave in the hex.</summary>
        public static event System.Action<DiscoveryRecord, List<string>, List<RewardItem>> ExtraClaim;

        public static void AddExtraIcons(DiscoveryRecord record, EventInfoData.Option option) => ExtraIcons?.Invoke(record, option);

        public static void ClaimExtras(DiscoveryRecord record, List<string> lines, List<RewardItem> left) => ExtraClaim?.Invoke(record, lines, left);
    }
}
