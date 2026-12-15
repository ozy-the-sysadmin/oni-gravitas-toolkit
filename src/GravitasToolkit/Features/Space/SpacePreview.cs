using System.Collections.Generic;
using GravitasToolkit.Core;
using GravitasToolkit.Features.NewColony;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// What space will place on a New colony setup's starmap, for New colony to draw: the derelicts and cryo pods, the
    /// anomalies, the vault, the ark and the wormholes, rolled as the colony will roll them (same map, same seed, same
    /// order, same switches). The colony keeps the setup's map (<see cref="SpaceColonyData"/>), so these are the hexes it
    /// gets. Contents are rolled in the colony.
    /// </summary>
    internal static class SpacePreview
    {
        internal struct Mark
        {
            public HexPos Hex;
            public string Name;
            public string Kanim;
            public string Anim;
        }

        public static List<Mark> For(ColonySetup setup)
        {
            var marks = new List<Mark>();
            if (!SpaceSun.InSetup(setup))
            {
                return marks;
            }
            try
            {
                SpaceMap map = SpaceMap.FromSetup(setup);
                if (map == null)
                {
                    return marks;
                }
                List<DiscoveryRecord> records = new List<DiscoveryRecord>();
                if (SpaceDiscoveries.IsActive)
                {
                    DiscoveryAmount amount = Options.Instance.SpaceDiscoveriesAmount;
                    records = DiscoveryPlacement.Roll(map, setup.Seed, amount);
                    if (SpaceDiscoveries.AnomaliesOn)
                    {
                        SpaceAnomalies.Roll(map, records, setup.Seed, amount);
                    }
                    if (SpaceDiscoveries.VaultOn)
                    {
                        SpaceStations.RollVault(map, records, setup.Seed);
                    }
                    if (SpaceArk.IsActive)
                    {
                        AxialI? ark = SpaceArk.PickHex(map, records, new System.Random(unchecked(setup.Seed * 6151 + 911)));
                        if (ark != null)
                        {
                            records.Add(new DiscoveryRecord { Kind = SpaceArk.Kind, R = ark.Value.r, Q = ark.Value.q, Tier = 3 });
                        }
                    }
                }
                foreach (DiscoveryRecord record in records)
                {
                    marks.Add(new Mark
                    {
                        Hex = new HexPos(record.R, record.Q),
                        Name = SpaceDiscoveries.MarkerName(record.Kind, DiscoveryState.Identified, record.Look),
                        Kanim = record.Kind == DiscoveryKind.Anomaly ? "gt_anomaly_kanim" : SpaceDiscoveries.MarkerKanim,
                        Anim = record.Kind == DiscoveryKind.Anomaly ? "anomaly" : record.Kind == SpaceArk.Kind ? "seed_vault" : SpaceDiscoveries.MarkerPicture(record.Kind, record.Look),
                    });
                }
                if (Wormholes.IsActive && setup.Space.Wormholes > 0)
                {
                    var entries = new List<AxialI>();
                    var exits = new List<AxialI>();
                    WormholeData.Roll(map, records, setup.Seed, setup.Space.Wormholes, entries, exits);
                    for (int i = 0; i < entries.Count; i++)
                    {
                        marks.Add(new Mark { Hex = new HexPos(entries[i].r, entries[i].q), Name = WormholeText.WormholeName, Kanim = WormholeMarker.Art, Anim = "wormhole" });
                        marks.Add(new Mark { Hex = new HexPos(exits[i].r, exits[i].q), Name = WormholeText.WhiteHoleName, Kanim = WormholeMarker.Art, Anim = "white_hole" });
                    }
                }
            }
            catch (System.Exception e)
            {
                Log.WarnOnce("SpacePreview", e);
            }
            return marks;
        }

        /// <summary>The marker's picture, as the starmap draws it.</summary>
        public static Sprite Sprite(Mark mark)
        {
            KAnimFile file = Assets.GetAnim(mark.Kanim);
            return file != null ? Def.GetUISpriteFromMultiObjectAnim(file, mark.Anim) : null;
        }
    }
}
