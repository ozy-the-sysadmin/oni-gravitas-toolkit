using System.Collections.Generic;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// The Gravitas station network and its vault (option "Space discoveries: Gravitas vault"):
    /// - the stations are the game's own Gravitas space stations the cluster already has; their prefabs are never touched.
    ///   The first stop of a crewed rocket at one gives a code fragment, with a short event;
    /// - on a starmap with fewer than three stations, explored derelicts of tier 2 or more give the missing fragments;
    /// - three fragments reveal the vault: a record placed once per colony in the outer third, hidden (no marker, even on
    ///   a revealed hex) until then. Its event and rewards are in <see cref="SpaceAnomalies"/>.
    /// Fragments are kept in SpaceDiscoveriesData; the station hexes are found once per load.
    /// </summary>
    internal static class SpaceStations
    {
        public const int FragmentsNeeded = 3;
        public const float VaultDatabanks = 10f;
        public const string VaultSkill = "Researching3";
        private const string StationPrefix = "ArtifactSpacePOI_GravitasSpaceStation";
        private const string StationArt = "printerceptordiscovered_kanim";

        /// <summary>The hexes of the cluster's Gravitas stations (found on load).</summary>
        private static readonly HashSet<AxialI> stations = new HashSet<AxialI>();
        private static readonly List<MinionIdentity> crew = new List<MinionIdentity>();

        /// <summary>The station hexes were looked up (on the first tick after a load: the game registers its POIs at the hexes after the colony's components spawn).</summary>
        private static bool found;

        public static void Forget()
        {
            stations.Clear();
            found = false;
        }

        /// <summary>Finds the station hexes once per load (a handful of POIs).</summary>
        public static void EnsureFound()
        {
            if (found)
            {
                return;
            }
            found = true;
            stations.Clear();
            ClusterGrid grid = ClusterGrid.Instance;
            if (grid == null)
            {
                return;
            }
            foreach (KeyValuePair<AxialI, List<ClusterGridEntity>> cell in grid.cellContents)
            {
                foreach (ClusterGridEntity entity in cell.Value)
                {
                    if (entity != null && entity.PrefabID().Name.StartsWith(StationPrefix, System.StringComparison.Ordinal))
                    {
                        stations.Add(cell.Key);
                    }
                }
            }
        }

        /// <summary>Places the vault once per colony: a free hex of the outer third, away from the other records and not next to a white hole.</summary>
        public static void PlaceVault(SpaceDiscoveriesData data, int seed)
        {
            SpaceMap map = SpaceMap.Live();
            if (map == null)
            {
                return;
            }
            data.vaultPlaced = true;
            if (RollVault(map, data.Records, seed))
            {
                Log.Info("Space discoveries: vault placed");
            }
        }

        /// <summary>Adds the vault to <paramref name="records"/> on a free hex of the outer third; false if none is left.</summary>
        public static bool RollVault(SpaceMap map, List<DiscoveryRecord> records, int seed)
        {
            List<AxialI> taken = records.ConvertAll(r => r.Hex);
            List<AxialI> free = DiscoveryPlacement.FreeHexes(map, taken);
            free.RemoveAll(h => map.NearExit(h, WormholeData.ClearOfRare));
            System.Random random = new System.Random(unchecked(seed * 3571 + 49979687));
            AxialI? hex = free.Count == 0 ? null : DiscoveryPlacement.Pick(free, free.Count * 2 / 3, free.Count, taken, map, random);
            if (hex == null)
            {
                return false;
            }
            DiscoveryRecord vault = new DiscoveryRecord
            {
                Id = SpaceAnomalies.NextId(records),
                Kind = DiscoveryKind.Vault,
                R = hex.Value.r,
                Q = hex.Value.q,
                Tier = 3,
                ReqKind = RequirementKind.Bring,
                ReqTag = DatabankHelper.ID,
                ReqAmount = VaultDatabanks,
                AlsoSkill = VaultSkill,
            };
            vault.Items.Add(new RewardItem { Tag = SimHashes.Niobium.CreateTag().Name, Amount = 500f });
            vault.Items.Add(new RewardItem { Tag = SimHashes.Fullerene.CreateTag().Name, Amount = 200f });
            records.Add(vault);
            return true;
        }

        /// <summary>Once per second for each rocket in space: a crewed stop at a station not visited yet gives a fragment.</summary>
        public static void CheckStation(SpaceDiscoveriesData data, Clustercraft craft)
        {
            AxialI hex = craft.Location;
            if (!stations.Contains(hex) || !SpaceCrew.IsStopped(craft))
            {
                return;
            }
            string key = "station:" + hex.r + "," + hex.q;
            if (data.fragments.Contains(key))
            {
                return;
            }
            SpaceCrew.Get(craft, crew);
            if (crew.Count == 0)
            {
                return;
            }
            bool last = AddFragment(data, key);
            int found = Mathf.Min(data.fragments.Count, FragmentsNeeded);
            string text = SpaceDiscoveriesText.FragmentFlavour + "\n\n" + (last ? (string)SpaceDiscoveriesText.FragmentLast
                : found == FragmentsNeeded - 1 ? (string)SpaceDiscoveriesText.FragmentOneMore
                : found < FragmentsNeeded ? string.Format(SpaceDiscoveriesText.FragmentMoreFormat, FragmentsNeeded - found) : "");
            EventInfoData popup = new EventInfoData(string.Format(SpaceDiscoveriesText.FragmentTitleFormat, found, FragmentsNeeded), text.TrimEnd(), StationArt)
            {
                location = craft.Name,
                minions = crew.Count > 0 ? new[] { crew[0].gameObject } : null,
            };
            SpaceDiscoveries.AddEventNotice(popup);
        }

        /// <summary>A tier 2+ derelict gives a fragment when the starmap has fewer stations than fragments needed. The result line, or null.</summary>
        public static string FromDerelict(SpaceDiscoveriesData data, DiscoveryRecord record)
        {
            EnsureFound();
            if (!SpaceDiscoveries.VaultOn || record.Tier < 2 || stations.Count >= FragmentsNeeded || data.fragments.Count >= FragmentsNeeded)
            {
                return null;
            }
            bool last = AddFragment(data, "derelict:" + record.Id);
            string line = string.Format(SpaceDiscoveriesText.FragmentFromDerelictFormat, Mathf.Min(data.fragments.Count, FragmentsNeeded), FragmentsNeeded);
            return last ? line + " " + SpaceDiscoveriesText.FragmentLast : line;
        }

        /// <summary>Adds a fragment; true when it is the one that reveals the vault.</summary>
        private static bool AddFragment(SpaceDiscoveriesData data, string key)
        {
            data.fragments.Add(key);
            return data.fragments.Count >= FragmentsNeeded && RevealVault(data, notify: true);
        }

        /// <summary>With three fragments, shows the vault (still hidden) on the starmap. True when it did so now.</summary>
        public static bool RevealVault(SpaceDiscoveriesData data, bool notify)
        {
            if (data.fragments.Count < FragmentsNeeded)
            {
                return false;
            }
            DiscoveryRecord vault = data.Records.Find(r => r.Kind == DiscoveryKind.Vault);
            if (vault == null || vault.State != DiscoveryState.Hidden)
            {
                return false;
            }
            SaveGame.Instance.GetSMI<ClusterFogOfWarManager.Instance>()?.RevealLocation(vault.Hex, 0, 1);
            SpaceDiscoveries.SetState(vault, DiscoveryState.Identified);
            if (notify)
            {
                SpaceDiscoveries.Notice(vault, SpaceDiscoveriesText.VaultNotice, SpaceDiscoveriesText.VaultNoticeTooltip);
            }
            return true;
        }
    }
}
