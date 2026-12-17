using System;
using System.Collections.Generic;
using HarmonyLib;
using Klei;
using ObjectCloner;
using ProcGen;
using Feature = GravitasToolkit.Core.Feature;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Offers ten base-game biomes as biome remixes, like the DLCs' own (Ice Caves, Wetlands...): Tundra, Forest,
    /// Jungle, Marsh, Ocean and Oil, and with Spaced Out Radioactive, Moo, Swamp and Wasteland. Each is Disabled, Try
    /// or Guarantee in the game's mixing screen and in New colony; a world's subworld mixing slots then take it.
    ///
    /// The game reads remixes from worldgen/subworldMixing/*.yaml files (SettingsCache.LoadSubworldMixingSettings),
    /// one folder per content (base, then each enabled DLC), and makes a setting for every one that came from a mod
    /// (CustomGameSettings.OnPrefabInit, isModded). This feature adds its entries to the same cache in code right after
    /// a content folder is read, so nothing exists while the option is off: the remix subworld is a copy of the game's
    /// own subworld for that biome, tagged Mixing, with no border override (the game warns about one in a remix), under
    /// a name of its own; the remix entry names it, with the biome's own name, description and icon. Spaced Out's are
    /// added after the expansion1 folder, which the game reads only with Spaced Out on, and require it.
    ///
    /// Only worldgen uses them: a colony keeps the cells, and its saved mixing levels name ids that a game without the
    /// feature ignores (as for any mod's remix). Settings load once at start, so turning it on or off needs a restart.
    /// </summary>
    [FeatureInfo(FeatureCategory.WorldGeneration, "sprite:biomeIconJungle|sprite:codexIconBiome", Tags = FeatureTags.AddsContent,
        Summary = "Ten base-game biomes become biome remixes, like the DLCs' own.", IdeaBy = "Sgt_Imalas", IdeaMod = "Biome Remix Pack")]
    internal sealed class BiomeRemixes : Feature
    {
        /// <summary>A remix: the id's last part, the game's subworld it copies, the biome's strings key and icon, mixing tags.</summary>
        private sealed class Remix
        {
            public string Name;
            public string Source;
            public string Strings;
            public string Icon;
            public string[] Tags;

            public Remix(string name, string source, string strings, string icon, params string[] tags)
            {
                Name = name;
                Source = source;
                Strings = strings;
                Icon = icon;
                Tags = tags;
            }
        }

        private static readonly Remix[] BaseRemixes =
        {
            new Remix("Tundra", "subworlds/frozen/Frozen", "FROZEN", "biomeIconFrozen", "Cold"),
            new Remix("Forest", "subworlds/forest/Forest", "FOREST", "biomeIconForest"),
            new Remix("Jungle", "subworlds/jungle/Jungle", "JUNGLE", "biomeIconJungle", "Warm"),
            new Remix("Marsh", "subworlds/marsh/HotMarsh", "MARSH", "biomeIconMarsh", "Warm"),
            new Remix("Ocean", "subworlds/ocean/Ocean", "OCEAN", "biomeIconOcean"),
            new Remix("Oil", "subworlds/oil/OilPockets", "OIL", "biomeIconOil", "Warm"),
        };

        private static readonly Remix[] SpacedOutRemixes =
        {
            new Remix("Radioactive", "expansion1::subworlds/radioactive/Radioactive", "RADIOACTIVE", "biomeIconRadioactive", "Cold"),
            new Remix("Moo", "expansion1::subworlds/moo/MooCaverns", "MOO", "biomeIconMoo", "Cold", "Subsurface"),
            new Remix("Swampy", "expansion1::subworlds/swamp/Swamp", "SWAMP", "biomeIconSwamp"),
            new Remix("Wasteland", "expansion1::subworlds/wasteland/WastelandBeetle", "WASTELAND", "biomeIconWasteland"),
        };

        /// <summary>Prefix of every remix id and remix subworld name this feature adds.</summary>
        internal const string IdPrefix = "GravitasToolkit";

        private static BiomeRemixes instance;

        public BiomeRemixes()
        {
            instance = this;
        }

        public override string Id => "BiomeRemixes";

        public override bool IsWanted(Options options) => options.BiomeRemixes;

        /// <summary>The Workshop mod "Biome Remix Pack" offers the same biomes from its own files.</summary>
        public override string[] ConflictingMods => new[] { "CGM_MixingPack" };

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(SettingsCache), "LoadFiles", new[] { typeof(string), typeof(string), typeof(List<YamlIO.Error>) }),
                nameof(LoadFiles_Postfix), "SettingsCache.LoadFiles(string, string, List<YamlIO.Error>)");
        }

        /// <summary>The remix id the game and New colony know a remix by, scoped like the game's own files.</summary>
        internal static string RemixId(string scope, string name) => scope + "subworldMixing/" + IdPrefix + name;

        /// <summary>After a content folder's worldgen files are read (the game may do it on a worker thread).</summary>
        private static void LoadFiles_Postfix(string addPrefix, List<YamlIO.Error> errors)
        {
            try
            {
                if (instance == null || !instance.Active)
                {
                    return;
                }
                if (addPrefix == "")
                {
                    AddAll(BaseRemixes, "", null, errors);
                }
                else if (addPrefix == SettingsCache.GetScope(DlcManager.EXPANSION1_ID))
                {
                    AddAll(SpacedOutRemixes, addPrefix, new[] { DlcManager.EXPANSION1_ID }, errors);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("BiomeRemixes.LoadFiles", e);
            }
        }

        private static void AddAll(Remix[] remixes, string scope, string[] requiredDlcs, List<YamlIO.Error> errors)
        {
            foreach (Remix remix in remixes)
            {
                string id = RemixId(scope, remix.Name);
                if (!SettingsCache.subworldMixingSettings.ContainsKey(id))
                {
                    try
                    {
                        Add(remix, id, requiredDlcs, errors);
                    }
                    catch (Exception e)
                    {
                        // A missing or changed game subworld: that one biome is not offered.
                        Log.WarnOnce("BiomeRemixes." + remix.Name, e);
                    }
                }
            }
        }

        private static void Add(Remix remix, string id, string[] requiredDlcs, List<YamlIO.Error> errors)
        {
            SubWorld source = SettingsCache.LoadSubworld(new WeightedSubworldName { name = remix.Source }, errors);
            SubWorld copy = SerializingCloner.Copy(source);
            int slash = remix.Source.LastIndexOf('/');
            copy.name = remix.Source.Substring(0, slash + 1) + IdPrefix + remix.Name + "Mix";
            copy.borderOverride = null;
            copy.pdWeight = 1f;
            copy.tags = copy.tags != null ? new List<string>(copy.tags) : new List<string>();
            if (!copy.tags.Contains(WorldGenTags.Mixing.Name))
            {
                copy.tags.Add(WorldGenTags.Mixing.Name);
            }
            SettingsCache.subworlds[copy.name] = copy;

            SubworldMixingSettings settings = new SubworldMixingSettings
            {
                name = "STRINGS.SUBWORLDS." + remix.Strings + ".NAME",
                description = "STRINGS.SUBWORLDS." + remix.Strings + ".DESC",
                icon = remix.Icon,
                // The default constructor's maxCount (no limit): the game caps it with the world's mixing slot.
                subworld = new WeightedSubworldName { name = copy.name },
                requiredDlcIds = requiredDlcs,
                isModded = true,
            };
            settings.mixingTags.AddRange(remix.Tags);
            SettingsCache.subworldMixingSettings[id] = settings;
        }
    }
}
