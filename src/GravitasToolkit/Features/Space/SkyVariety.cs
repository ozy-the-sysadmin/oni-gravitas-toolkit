using System;
using System.Collections.Generic;
using GravitasToolkit.Features.NewColony;
using ProcGen;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// The Space sheet's sky variety, for a colony with a sun (documentation/space.md):
    /// - Vanilla: the cluster's own points of interest;
    /// - Varied: also, at low odds, vanilla fields this cluster's tables never place (Interstellar Ocean, the packs'
    ///   fields when the pack is in the colony), and now and then one small slow field;
    /// - Wild: the four small slow fields, a gas anomaly for each gas (up to two) that no asteroid's biomes hold, and the
    ///   mixed fields (Stellar Ash only around a blue-white star).
    /// Extra fields are seeded objects like the game's (removable, pinnable), each type once, with a fixed source number
    /// so a removal sticks; each goes into its own band of distance from the sun. Then the outer-ring rule: if the last
    /// two rings hold no rare field, the rarest one not pinned moves there. Pure functions of the setup and its seed.
    /// </summary>
    internal static class SkyVariety
    {
        public const int Vanilla = 0;
        public const int Varied = 1;
        public const int Wild = 2;

        /// <summary>Source numbers of the extra fields: this plus the type's place in <see cref="Catalogue"/>.</summary>
        public const int ExtraSource = 1000000;

        private const float VariedChance = 0.3f;
        private const float VariedSlowChance = 0.5f;
        private const int MaxGasAnomalies = 2;

        /// <summary>Vanilla fields Varied may add, with the band (area share) they go in.</summary>
        private static readonly string[] VanillaExtras =
        {
            "HarvestableSpacePOI_InterstellarOcean",
            "HarvestableSpacePOI_DLC2CeresField",
            "HarvestableSpacePOI_DLC4PrehistoricMixingField",
            "HarvestableSpacePOI_DLC5AquaticMixingField",
            "HarvestableSpacePOI_DLC4ImpactorDebrisField1",
        };

        /// <summary>Rarest first: a field from this list in the last two rings satisfies the outer-ring rule.</summary>
        private static readonly string[] Rare =
        {
            "HarvestableSpacePOI_GildedAsteroidField",
            "HarvestableSpacePOI_RadioactiveAsteroidField",
            "HarvestableSpacePOI_RadioactiveGasCloud",
            SpaceFieldsConfig.PrefabPrefix + SpaceFieldsConfig.Abyssalite,
            SpaceFieldsConfig.PrefabPrefix + SpaceFieldsConfig.NickelIron,
            SpaceFieldsConfig.PrefabPrefix + SpaceFieldsConfig.Fossil,
        };

        private static List<string> catalogue;

        /// <summary>Every extra type in a fixed order: ours, then the vanilla ones.</summary>
        private static List<string> Catalogue
        {
            get
            {
                if (catalogue == null)
                {
                    catalogue = new List<string>();
                    foreach (SpaceFieldsConfig.Field entry in SpaceFieldsConfig.Fields)
                    {
                        catalogue.Add(entry.PrefabId);
                    }
                    catalogue.AddRange(VanillaExtras);
                }
                return catalogue;
            }
        }

        /// <summary>The Space sheet offers the sky variety row.</summary>
        public static bool Offered => SpaceFields.IsActive && SpaceSun.Offered;

        /// <summary>The setup has a star and a sky variety beyond Vanilla, and the feature is on.</summary>
        public static bool InSetup(ColonySetup setup) => SpaceFields.IsActive && SpaceSun.InSetup(setup) && setup.Space.SkyVariety > Vanilla;

        public static string Label(int variety)
        {
            switch (variety)
            {
                case Varied: return SpaceFieldsText.VarietyVaried;
                case Wild: return SpaceFieldsText.VarietyWild;
                default: return SpaceFieldsText.VarietyVanilla;
            }
        }

        /// <summary>Wild colonies may add our fields by hand too (New colony's point of interest picker).</summary>
        public static void AddPoiTypes(ColonySetup setup, HashSet<string> ids)
        {
            if (setup == null || !InSetup(setup) || setup.Space.SkyVariety < Wild)
            {
                return;
            }
            foreach (SpaceFieldsConfig.Field entry in SpaceFieldsConfig.Fields)
            {
                if (entry.Kind != SpaceFieldsConfig.Kind.Comet)
                {
                    ids.Add(entry.PrefabId);
                }
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Extra fields and the outer-ring rule (after SpaceRules.Place, before ColonyStarmap.Resolve)
        // ------------------------------------------------------------------------------------------------

        public static void Apply(ColonySetup setup, ColonyStarmap.Prediction prediction)
        {
            if (!InSetup(setup))
            {
                return;
            }
            int radius = setup.Radius;
            int variety = setup.Space.SkyVariety;
            Random random = new Random(unchecked(setup.Seed * 4243 + radius * 97 + variety * 13 + 5));
            Dictionary<int, PoiSetup> pinned = new Dictionary<int, PoiSetup>();
            HashSet<HexPos> taken = new HashSet<HexPos>();
            List<HexPos> worlds = new List<HexPos>();
            HashSet<string> present = new HashSet<string>();
            for (int i = 0; i < setup.Asteroids.Count; i++)
            {
                HexPos? hex = setup.Asteroids[i].Pinned ? setup.Asteroids[i].Hex : i < prediction.Asteroids.Count ? prediction.Asteroids[i] : null;
                if (hex != null)
                {
                    taken.Add(hex.Value);
                    worlds.Add(hex.Value);
                }
            }
            foreach (PoiSetup poi in setup.Pois)
            {
                if (poi.Pinned)
                {
                    taken.Add(poi.Hex);
                    if (poi.Source >= 0)
                    {
                        pinned[poi.Source] = poi;
                    }
                }
                // Only what the player made (the seed's own come from the prediction below): the extras and seeded points
                // left from the last refresh would make the result depend on it, so a reloaded code would differ.
                bool players = poi.Source < 0 || (poi.Source < ExtraSource && (poi.Pinned || poi.TypeChosen || poi.CapacityKg != null || poi.RefillCycles != null));
                if (poi.Type != null && players)
                {
                    present.Add(poi.Type);
                }
            }
            foreach (ColonyStarmap.PredictedPoi poi in prediction.Pois)
            {
                if (!setup.RemovedPois.Contains(poi.Source))
                {
                    taken.Add(poi.Hex);
                    present.Add(poi.Type);
                }
            }

            foreach (string type in Extras(setup, variety, present, random))
            {
                int source = ExtraSource + Catalogue.IndexOf(type);
                if (setup.RemovedPois.Contains(source))
                {
                    continue;
                }
                if (pinned.TryGetValue(source, out PoiSetup own))
                {
                    prediction.Pois.Add(new ColonyStarmap.PredictedPoi { Source = source, Type = type, Hex = own.Hex });
                    continue;
                }
                Band(type, out float lo, out float hi);
                HexPos? hex = Spot(radius, taken, worlds, random, h => InBand(h, radius, lo, hi)) ?? Spot(radius, taken, worlds, random, null);
                if (hex == null)
                {
                    continue;
                }
                taken.Add(hex.Value);
                prediction.Pois.Add(new ColonyStarmap.PredictedPoi { Source = source, Type = type, Hex = hex.Value });
            }

            OuterRing(setup, prediction, pinned, taken, worlds, random);
        }

        /// <summary>The extra types this setup gets, in catalogue order.</summary>
        private static List<string> Extras(ColonySetup setup, int variety, HashSet<string> present, Random random)
        {
            List<string> result = new List<string>();
            if (variety == Varied)
            {
                HashSet<string> dlcs = ColonyCatalog.ColonyDlcs(setup);
                foreach (string id in VanillaExtras)
                {
                    bool roll = random.NextDouble() < VariedChance;
                    if (roll && !present.Contains(id) && Available(id, dlcs))
                    {
                        result.Add(id);
                    }
                }
                if (random.NextDouble() < VariedSlowChance)
                {
                    List<SpaceFieldsConfig.Field> slow = Of(SpaceFieldsConfig.Kind.Slow);
                    result.Add(slow[random.Next(slow.Count)].PrefabId);
                }
                return result;
            }
            foreach (SpaceFieldsConfig.Field field in Of(SpaceFieldsConfig.Kind.Slow))
            {
                result.Add(field.PrefabId);
            }
            HashSet<SimHashes> gases = Gases(setup);
            List<SpaceFieldsConfig.Field> lacking = Of(SpaceFieldsConfig.Kind.Gas).FindAll(f => !gases.Contains(f.Gas));
            for (int i = 0; i < MaxGasAnomalies && lacking.Count > 0; i++)
            {
                int pick = random.Next(lacking.Count);
                result.Add(lacking[pick].PrefabId);
                lacking.RemoveAt(pick);
            }
            foreach (SpaceFieldsConfig.Field field in Of(SpaceFieldsConfig.Kind.Mixed))
            {
                if (field.Type != SpaceFieldsConfig.StellarAsh || setup.Space.Star == StarClass.Blue)
                {
                    result.Add(field.PrefabId);
                }
            }
            return result;
        }

        private static List<SpaceFieldsConfig.Field> Of(SpaceFieldsConfig.Kind kind) =>
            new List<SpaceFieldsConfig.Field>(Array.FindAll(SpaceFieldsConfig.Fields, f => f.Kind == kind));

        /// <summary>The prefab exists and every pack it needs is in the colony.</summary>
        private static bool Available(string prefabId, HashSet<string> dlcs)
        {
            UnityEngine.GameObject prefab = Assets.TryGetPrefab(prefabId);
            KPrefabID id = prefab != null ? prefab.GetComponent<KPrefabID>() : null;
            if (id == null)
            {
                return false;
            }
            if (id.requiredDlcIds != null)
            {
                foreach (string dlc in id.requiredDlcIds)
                {
                    if (dlc != DlcManager.EXPANSION1_ID && !dlcs.Contains(dlc))
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        private static void Band(string prefabId, out float lo, out float hi)
        {
            SpaceFieldsConfig.Field field = SpaceFieldsConfig.FindPrefab(prefabId);
            lo = field != null ? field.BandMin : 0.3f;
            hi = field != null ? field.BandMax : 1f;
        }

        private static bool InBand(HexPos hex, int radius, float lo, float hi)
        {
            float u = SpaceRules.AreaShare(hex, radius);
            return u >= lo && u <= hi;
        }

        /// <summary>A free hex two rings or more from every asteroid (the game's own rule for points of interest).</summary>
        private static HexPos? Spot(int radius, HashSet<HexPos> taken, List<HexPos> worlds, Random random, Func<HexPos, bool> allow)
        {
            List<HexPos> spots = SpaceRules.Spots(1, radius, taken, random, hex =>
            {
                foreach (HexPos world in worlds)
                {
                    if (world.DistanceTo(hex) <= 2)
                    {
                        return false;
                    }
                }
                return allow == null || allow(hex);
            });
            return spots.Count > 0 ? spots[0] : (HexPos?)null;
        }

        private static bool Outer(HexPos hex, int radius) => hex.Ring >= radius - 2;

        private static int Rarity(string type)
        {
            int index = Array.IndexOf(Rare, type);
            return index < 0 ? int.MaxValue : index;
        }

        private static void OuterRing(ColonySetup setup, ColonyStarmap.Prediction prediction, Dictionary<int, PoiSetup> pinned, HashSet<HexPos> taken,
            List<HexPos> worlds, Random random)
        {
            int radius = setup.Radius;
            ColonyStarmap.PredictedPoi best = null;
            foreach (PoiSetup poi in setup.Pois)
            {
                if (poi.Pinned && poi.Source < 0 && Rarity(poi.Type) != int.MaxValue && Outer(poi.Hex, radius))
                {
                    return;
                }
            }
            foreach (ColonyStarmap.PredictedPoi poi in prediction.Pois)
            {
                if (setup.RemovedPois.Contains(poi.Source) || Rarity(poi.Type) == int.MaxValue)
                {
                    continue;
                }
                bool isPinned = pinned.TryGetValue(poi.Source, out PoiSetup own);
                if (Outer(isPinned ? own.Hex : poi.Hex, radius))
                {
                    return;
                }
                if (!isPinned && (best == null || Rarity(poi.Type) < Rarity(best.Type)))
                {
                    best = poi;
                }
            }
            if (best == null)
            {
                return;
            }
            taken.Remove(best.Hex);
            HexPos? hex = Spot(radius, taken, worlds, random, h => Outer(h, radius));
            if (hex != null)
            {
                best.Hex = hex.Value;
            }
            taken.Add(best.Hex);
        }

        /// <summary>For the warning: rare fields exist but none is in the last two rings (pins kept them away).</summary>
        public static bool OuterRingEmpty(ColonySetup setup)
        {
            if (!InSetup(setup))
            {
                return false;
            }
            bool any = false;
            foreach (PoiSetup poi in setup.Pois)
            {
                if (Rarity(poi.Type) == int.MaxValue)
                {
                    continue;
                }
                if (Outer(poi.Hex, setup.Radius))
                {
                    return false;
                }
                any = true;
            }
            return any;
        }

        // ------------------------------------------------------------------------------------------------
        // Gases the asteroids' biomes hold (from the worldgen files: subworlds, then their biomes' element bands)
        // ------------------------------------------------------------------------------------------------

        private static readonly Dictionary<string, HashSet<SimHashes>> gasesByWorld = new Dictionary<string, HashSet<SimHashes>>();

        private static HashSet<SimHashes> Gases(ColonySetup setup)
        {
            HashSet<SimHashes> result = new HashSet<SimHashes>();
            foreach (AsteroidSetup asteroid in setup.Asteroids)
            {
                result.UnionWith(WorldGases(asteroid.World));
            }
            return result;
        }

        private static HashSet<SimHashes> WorldGases(string path)
        {
            if (path == null)
            {
                return new HashSet<SimHashes>();
            }
            if (gasesByWorld.TryGetValue(path, out HashSet<SimHashes> cached))
            {
                return cached;
            }
            HashSet<SimHashes> gases = new HashSet<SimHashes>();
            ProcGen.World world = ColonyCatalog.WorldData(path);
            if (world?.subworldFiles != null)
            {
                Dictionary<string, ElementBandConfiguration> bands = SettingsCache.biomes.BiomeBackgroundElementBandConfigurations;
                foreach (WeightedSubworldName name in world.subworldFiles)
                {
                    SubWorld subworld = SettingsCache.TryGetCachedSubWorld(name.name);
                    if (subworld?.biomes == null)
                    {
                        continue;
                    }
                    foreach (WeightedBiome biome in subworld.biomes)
                    {
                        if (biome?.name == null || !bands.TryGetValue(biome.name, out ElementBandConfiguration config))
                        {
                            continue;
                        }
                        foreach (ElementGradient band in config)
                        {
                            if (band?.content != null && Enum.TryParse(band.content, out SimHashes element))
                            {
                                gases.Add(element);
                            }
                        }
                    }
                }
            }
            gasesByWorld[path] = gases;
            return gases;
        }
    }
}
