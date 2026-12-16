using System.Collections.Generic;
using System.Text;
using ProcGen;
using UnityEngine;

namespace GravitasToolkit.Features.NewColony.Ui
{
    /// <summary>
    /// An asteroid's biomes in a sentence, read from its world file: its size, the biome of the start, the biomes around
    /// it, and the Magma Biome at the bottom ("A large starting asteroid with a Sandstone Biome start. The starting area is
    /// surrounded by Marsh, Jungle and Tundra Biomes, with the Magma Biome at the bottom."). Space and rocket interiors are
    /// left out, and so are the biomes the game's mixing may add. Zone lists are cached per world; text is made when shown.
    /// </summary>
    internal static class NcBiomes
    {
        private sealed class Zones
        {
            public SubWorld.ZoneType? Start;
            public readonly List<SubWorld.ZoneType> Around = new List<SubWorld.ZoneType>();
            public bool Magma;
        }

        private static readonly Dictionary<string, Zones> cache = new Dictionary<string, Zones>();

        /// <summary>The sentence for this world at this size (percent of its own sides), or null if its file is unknown.</summary>
        public static string Summary(string worldPath, bool starting, int sizePercent)
        {
            ProcGen.World world = worldPath != null ? ColonyCatalog.WorldData(worldPath) : null;
            if (world == null)
            {
                return null;
            }
            Zones zones = ZonesOf(worldPath, world);
            float side = Mathf.Max(1, sizePercent) / 100f;
            float area = world.worldsize.x * world.worldsize.y * side * side;
            string size = area >= 70000f ? NcText.BiomeSizeLarge : area >= 25000f ? NcText.BiomeSizeMedium : area >= 12000f ? NcText.BiomeSizeSmall : (string)NcText.BiomeSizeTiny;
            var text = new StringBuilder();
            if (starting && zones.Start != null)
            {
                text.Append(string.Format(NcText.BiomesStartFormat, size, Name(zones.Start.Value)));
                if (zones.Around.Count > 0)
                {
                    text.Append(' ').Append(string.Format(zones.Magma ? NcText.BiomesAroundMagmaFormat : NcText.BiomesAroundFormat, List(zones.Around), Name(SubWorld.ZoneType.MagmaCore)));
                }
                else if (zones.Magma)
                {
                    text.Append(' ').Append(string.Format(NcText.BiomesMagmaFormat, Name(SubWorld.ZoneType.MagmaCore)));
                }
                return text.ToString();
            }
            var all = new List<SubWorld.ZoneType>();
            if (zones.Start != null)
            {
                all.Add(zones.Start.Value);
            }
            all.AddRange(zones.Around);
            if (all.Count == 0)
            {
                return string.Format(NcText.BiomesNoneFormat, size);
            }
            return string.Format(zones.Magma ? NcText.BiomesWorldMagmaFormat : NcText.BiomesWorldFormat, size, List(all), Name(SubWorld.ZoneType.MagmaCore));
        }

        private static Zones ZonesOf(string path, ProcGen.World world)
        {
            if (cache.TryGetValue(path, out Zones zones))
            {
                return zones;
            }
            zones = new Zones();
            SubWorld start = string.IsNullOrEmpty(world.startSubworldName) ? null : SettingsCache.TryGetCachedSubWorld(world.startSubworldName);
            if (start != null && Named(start.zoneType))
            {
                zones.Start = start.zoneType;
            }
            if (world.subworldFiles != null)
            {
                foreach (WeightedSubworldName file in world.subworldFiles)
                {
                    SubWorld sub = SettingsCache.TryGetCachedSubWorld(string.IsNullOrEmpty(file.overrideName) ? file.name : file.overrideName);
                    if (sub == null || !Named(sub.zoneType))
                    {
                        continue;
                    }
                    if (sub.zoneType == SubWorld.ZoneType.MagmaCore)
                    {
                        zones.Magma = true;
                    }
                    else if (sub.zoneType != zones.Start && !zones.Around.Contains(sub.zoneType))
                    {
                        zones.Around.Add(sub.zoneType);
                    }
                }
            }
            cache[path] = zones;
            return zones;
        }

        /// <summary>"Marsh, Jungle and Tundra Biomes": the names without their "Biome" word, which goes once at the end.</summary>
        internal static string List(List<SubWorld.ZoneType> zones)
        {
            string suffix = NcText.BiomeWord;
            var names = new List<string>(zones.Count);
            bool shortened = true;
            foreach (SubWorld.ZoneType zone in zones)
            {
                string name = Name(zone);
                names.Add(name);
                shortened &= suffix.Length > 0 && name.EndsWith(suffix, System.StringComparison.Ordinal) && name.Length > suffix.Length;
            }
            if (shortened)
            {
                for (int i = 0; i < names.Count; i++)
                {
                    names[i] = names[i].Substring(0, names[i].Length - suffix.Length);
                }
            }
            string joined = names[0];
            for (int i = 1; i < names.Count; i++)
            {
                joined = string.Format(i == names.Count - 1 ? NcText.ListLastFormat : NcText.ListFormat, joined, names[i]);
            }
            return shortened ? string.Format(names.Count == 1 ? NcText.BiomeOneFormat : NcText.BiomesManyFormat, joined) : joined;
        }

        private static bool Named(SubWorld.ZoneType zone) => Name(zone) != null;

        /// <summary>The game's name for a zone type ("Tundra Biome"), or null for space, rocket interiors and unused zones.</summary>
        private static string Name(SubWorld.ZoneType zone)
        {
            switch (zone)
            {
                case SubWorld.ZoneType.FrozenWastes: return STRINGS.SUBWORLDS.FROZEN.NAME;
                case SubWorld.ZoneType.BoggyMarsh: return STRINGS.SUBWORLDS.MARSH.NAME;
                case SubWorld.ZoneType.Sandstone: return STRINGS.SUBWORLDS.SANDSTONE.NAME;
                case SubWorld.ZoneType.ToxicJungle: return STRINGS.SUBWORLDS.JUNGLE.NAME;
                case SubWorld.ZoneType.MagmaCore: return STRINGS.SUBWORLDS.MAGMA.NAME;
                case SubWorld.ZoneType.OilField: return STRINGS.SUBWORLDS.OIL.NAME;
                case SubWorld.ZoneType.Ocean: return STRINGS.SUBWORLDS.OCEAN.NAME;
                case SubWorld.ZoneType.Rust: return STRINGS.SUBWORLDS.RUST.NAME;
                case SubWorld.ZoneType.Forest: return STRINGS.SUBWORLDS.FOREST.NAME;
                case SubWorld.ZoneType.Radioactive: return STRINGS.SUBWORLDS.RADIOACTIVE.NAME;
                case SubWorld.ZoneType.Swamp: return STRINGS.SUBWORLDS.SWAMP.NAME;
                case SubWorld.ZoneType.Wasteland: return STRINGS.SUBWORLDS.WASTELAND.NAME;
                case SubWorld.ZoneType.Metallic: return STRINGS.SUBWORLDS.METALLIC.NAME;
                case SubWorld.ZoneType.Barren: return STRINGS.SUBWORLDS.BARREN.NAME;
                case SubWorld.ZoneType.Moo: return STRINGS.SUBWORLDS.MOO.NAME;
                case SubWorld.ZoneType.IceCaves: return STRINGS.SUBWORLDS.ICECAVES.NAME;
                case SubWorld.ZoneType.CarrotQuarry: return STRINGS.SUBWORLDS.CARROTQUARRY.NAME;
                case SubWorld.ZoneType.SugarWoods: return STRINGS.SUBWORLDS.SUGARWOODS.NAME;
                case SubWorld.ZoneType.PrehistoricGarden: return STRINGS.SUBWORLDS.GARDEN.NAME;
                case SubWorld.ZoneType.PrehistoricRaptor: return STRINGS.SUBWORLDS.RAPTOR.NAME;
                case SubWorld.ZoneType.PrehistoricWetlands: return STRINGS.SUBWORLDS.WETLANDS.NAME;
                case SubWorld.ZoneType.KelpForest: return STRINGS.SUBWORLDS.KELPFOREST.NAME;
                case SubWorld.ZoneType.Reef: return STRINGS.SUBWORLDS.REEF.NAME;
                case SubWorld.ZoneType.Abyss: return STRINGS.SUBWORLDS.ABYSS.NAME;
                case SubWorld.ZoneType.Beach: return STRINGS.SUBWORLDS.BEACH.NAME;
                default: return null;
            }
        }
    }
}
