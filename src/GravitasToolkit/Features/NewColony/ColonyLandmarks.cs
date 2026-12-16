using System;
using System.Collections.Generic;
using ObjectCloner;
using ProcGen;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features.NewColony
{
    using World = ProcGen.World;

    /// <summary>
    /// Landmarks: set-pieces that sit on a particular asteroid (Temporal Tear Opener, the far end of the
    /// teleporter pair, the Gravitas gift shop, Experiment 52B). They belong to the cluster's slots: an
    /// asteroid with AsteroidSetup.Landmarks == null carries what its slot carried in the cluster's own
    /// layout (nothing for added asteroids), whatever world now occupies the slot. At generation the
    /// world copy's own landmark rules are stripped or added so it carries exactly that list. The home end
    /// of the teleporter always stays on the starting asteroid and exists exactly when a far end exists.
    /// </summary>
    internal static class ColonyLandmarks
    {
        public const string TearOpener = "TearOpener";
        public const string Teleporter = "Teleporter";
        public const string GiftShop = "GiftShop";
        public const string SapTree = "SapTree";

        public static readonly string[] All = { TearOpener, Teleporter, GiftShop, SapTree };

        private const string TearMarker = "temporal_tear_opener";
        private const string GiftShopMarker = "poi_gift_shop";
        private const string SapTreeMarker = "sap_tree_room";
        private const string WarpSenderMarker = "poi/warp/sender";
        private const string WarpReceiverMarker = "poi/warp/receiver";
        private const string WarpTeleporterMarker = "poi/warp/teleporter";
        private const string WarpBaseMarker = "warpworld";
        private const string DefaultWarpBase = "expansion1::bases/warpworldBase";
        private const string DefaultSapTreeBase = "expansion1::poi/sap_tree_room";

        public static List<LandmarkInfo> Infos()
        {
            return new List<LandmarkInfo>
            {
                new LandmarkInfo { Id = TearOpener, Name = ColonyText.LandmarkTearOpener, Description = ColonyText.LandmarkTearOpenerInfo, Icon = "temporal_tear_opener_kanim" },
                new LandmarkInfo { Id = Teleporter, Name = ColonyText.LandmarkTeleporter, Description = ColonyText.LandmarkTeleporterInfo, Icon = "warp_portal_sender_kanim", Single = true },
                new LandmarkInfo { Id = GiftShop, Name = ColonyText.LandmarkGiftShop, Description = ColonyText.LandmarkGiftShopInfo, Icon = "" },
                new LandmarkInfo { Id = SapTree, Name = ColonyText.LandmarkSapTree, Description = ColonyText.LandmarkSapTreeInfo, Icon = "gravitas_sap_tree_kanim" },
            };
        }

        private static bool Has(List<World.TemplateSpawnRules> rules, string marker)
        {
            if (rules == null)
            {
                return false;
            }
            foreach (World.TemplateSpawnRules rule in rules)
            {
                if (RuleHas(rule, marker))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool RuleHas(World.TemplateSpawnRules rule, string marker)
        {
            if (rule?.names == null)
            {
                return false;
            }
            foreach (string name in rule.names)
            {
                if (name != null && name.IndexOf(marker, StringComparison.Ordinal) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool BaseHas(World world, string marker) =>
            world?.startingBaseTemplate != null && world.startingBaseTemplate.IndexOf(marker, StringComparison.Ordinal) >= 0;

        /// <summary>The world is a teleporter's far end: it lands Duplicants on a warp base.</summary>
        public static bool IsTeleporterWorld(World world) => BaseHas(world, WarpBaseMarker);

        /// <summary>Landmarks a world places by its own rules (the far end of a teleporter only on warp worlds).</summary>
        public static List<string> OwnLandmarks(World world)
        {
            return Landmarks(world?.worldTemplateRules, world);
        }

        private static List<string> Landmarks(List<World.TemplateSpawnRules> rules, World world)
        {
            List<string> result = new List<string>();
            if (Has(rules, TearMarker))
            {
                result.Add(TearOpener);
            }
            if (IsTeleporterWorld(world))
            {
                result.Add(Teleporter);
            }
            if (Has(rules, GiftShopMarker))
            {
                result.Add(GiftShop);
            }
            if (Has(rules, SapTreeMarker) || BaseHas(world, SapTreeMarker))
            {
                result.Add(SapTree);
            }
            return result;
        }

        /// <summary>What a slot of the cluster's own (remixed) layout carries: its world's landmarks plus those its applied remix adds.</summary>
        public static List<string> SlotLandmarks(WorldPlacement placement)
        {
            List<string> result = OwnLandmarks(ColonyCatalog.WorldData(placement?.world));
            if (placement?.worldMixing != null && placement.worldMixing.mixingWasApplied)
            {
                foreach (string id in Landmarks(placement.worldMixing.additionalWorldTemplateRules, null))
                {
                    if (!result.Contains(id))
                    {
                        result.Add(id);
                    }
                }
            }
            return result;
        }

        /// <summary>The landmarks an asteroid of the setup will carry.</summary>
        public static List<string> Effective(ColonySetup setup, int index)
        {
            AsteroidSetup asteroid = setup.Asteroids[index];
            if (asteroid.Landmarks != null)
            {
                return new List<string>(asteroid.Landmarks);
            }
            if (asteroid.Source < 0)
            {
                return new List<string>();
            }
            List<WorldPlacement> slots = ColonyStarmap.BasePlacements(setup);
            List<string> own = asteroid.Source < slots.Count ? SlotLandmarks(slots[asteroid.Source]) : new List<string>();
            if (asteroid.IsStart)
            {
                own.Remove(Teleporter);
            }
            return own;
        }

        /// <summary>What the asteroid's world places by itself in its slot (its rules, plus its slot's remix when it is the remixed world).</summary>
        public static List<string> Native(ColonySetup setup, int index)
        {
            AsteroidSetup asteroid = setup.Asteroids[index];
            List<WorldPlacement> slots = ColonyStarmap.BasePlacements(setup);
            List<string> result = asteroid.Source >= 0 && asteroid.Source < slots.Count && slots[asteroid.Source].world == asteroid.World
                ? SlotLandmarks(slots[asteroid.Source])
                : OwnLandmarks(ColonyCatalog.WorldData(asteroid.World));
            if (asteroid.IsStart)
            {
                result.Remove(Teleporter);
            }
            return result;
        }

        public static string Unavailable(ColonySetup setup, int index, string id)
        {
            if (index < 0 || index >= setup.Asteroids.Count)
            {
                return ColonyText.Missing;
            }
            AsteroidSetup asteroid = setup.Asteroids[index];
            World world = ColonyCatalog.WorldData(asteroid.World);
            if (world == null)
            {
                return ColonyText.Missing;
            }
            switch (id)
            {
                case TearOpener:
                case GiftShop:
                    if (!ColonyCatalog.SpacedOut)
                    {
                        return ColonyText.NeedsSpacedOut;
                    }
                    return SourceRule(id == TearOpener ? TearMarker : GiftShopMarker) == null ? (string)ColonyText.LandmarkNoSource : null;
                case Teleporter:
                    if (!ColonyCatalog.SpacedOut)
                    {
                        return ColonyText.NeedsSpacedOut;
                    }
                    if (asteroid.IsStart)
                    {
                        return ColonyText.TeleporterNotOnStart;
                    }
                    if (string.IsNullOrEmpty(world.startSubworldName))
                    {
                        return ColonyText.TeleporterNeedsLanding;
                    }
                    return SourceRule(WarpSenderMarker) == null ? (string)ColonyText.LandmarkNoSource : null;
                case SapTree:
                    if (!ColonyCatalog.SpacedOut)
                    {
                        return ColonyText.NeedsSpacedOut;
                    }
                    if (SourceRule(SapTreeMarker) != null || BaseHas(world, SapTreeMarker))
                    {
                        return null;
                    }
                    return !asteroid.IsStart && !string.IsNullOrEmpty(world.startSubworldName) ? null : (string)ColonyText.SapTreeNeedsLanding;
                default:
                    return ColonyText.Missing;
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Set-pieces handled as story rows (Geothermal Heat Pump, Demolior, Minnow)
        // ------------------------------------------------------------------------------------------------

        public static bool WorldHasGeothermal(World world) => Has(world?.worldTemplateRules, ColonyCatalog.GeothermalTemplateMarker);

        public static bool WorldHasDemolior(World world) => world?.seasons != null && world.seasons.Contains(ColonyCatalog.SeasonLargeImpactor);

        /// <summary>The Aquatic asteroids place Minnow's three sites.</summary>
        public static bool WorldHasMinnow(World world) => Has(world?.worldTemplateRules, ColonyCatalog.MinnowTemplateMarker);

        public static bool SetupHasGeothermal(ColonySetup setup) => AnyAsteroid(setup, WorldHasGeothermal);

        public static bool SetupHasMinnow(ColonySetup setup) => AnyAsteroid(setup, WorldHasMinnow);

        public static bool SetupHasDemolior(ColonySetup setup)
        {
            ClusterLayout layout = ColonyCatalog.Layout(setup.ClusterId);
            return (layout?.clusterTags != null && layout.clusterTags.Contains(ColonyCatalog.DemoliorImperativeTag)) || AnyAsteroid(setup, WorldHasDemolior);
        }

        private static bool AnyAsteroid(ColonySetup setup, Func<World, bool> test)
        {
            foreach (AsteroidSetup asteroid in setup.Asteroids)
            {
                if (test(ColonyCatalog.WorldData(asteroid.World)))
                {
                    return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------------------------------------
        // Generation: on the generation's own world copies
        // ------------------------------------------------------------------------------------------------

        private static readonly Dictionary<string, World.TemplateSpawnRules> sourceRules = new Dictionary<string, World.TemplateSpawnRules>();

        /// <summary>A shipped rule placing a template with this marker (worlds first, then remix rules), to copy filters and priority from.</summary>
        private static World.TemplateSpawnRules SourceRule(string marker)
        {
            if (sourceRules.TryGetValue(marker, out World.TemplateSpawnRules cached))
            {
                return cached;
            }
            World.TemplateSpawnRules found = null;
            foreach (World world in SettingsCache.worlds.worldCache.Values)
            {
                found = world?.worldTemplateRules?.Find(r => RuleHas(r, marker) && (marker != WarpSenderMarker || !RuleHas(r, WarpTeleporterMarker)));
                if (found != null)
                {
                    break;
                }
            }
            if (found == null)
            {
                foreach (ClusterLayout layout in SettingsCache.clusterLayouts.clusterCache.Values)
                {
                    foreach (WorldPlacement placement in layout.worldPlacements)
                    {
                        found = placement?.worldMixing?.additionalWorldTemplateRules?.Find(r => RuleHas(r, marker));
                        if (found != null)
                        {
                            break;
                        }
                    }
                    if (found != null)
                    {
                        break;
                    }
                }
            }
            sourceRules[marker] = found;
            return found;
        }

        /// <summary>The home end's rules as a start world places them (sender, receiver and teleporter at the start).</summary>
        private static List<World.TemplateSpawnRules> HomeRules()
        {
            foreach (World world in SettingsCache.worlds.worldCache.Values)
            {
                if (world?.worldTemplateRules == null || !Has(world.worldTemplateRules, WarpTeleporterMarker))
                {
                    continue;
                }
                List<World.TemplateSpawnRules> rules = world.worldTemplateRules.FindAll(r => RuleHas(r, WarpSenderMarker) || RuleHas(r, WarpReceiverMarker) || RuleHas(r, WarpTeleporterMarker));
                // Full-size start worlds use the full-size templates; prefer them over the mini ones.
                if (!rules.Exists(r => RuleHas(r, "_mini")))
                {
                    return rules;
                }
            }
            return new List<World.TemplateSpawnRules>();
        }

        private static string WarpBase()
        {
            foreach (World world in SettingsCache.worlds.worldCache.Values)
            {
                if (BaseHas(world, WarpBaseMarker))
                {
                    return world.startingBaseTemplate;
                }
            }
            return DefaultWarpBase;
        }

        private static int Strip(World world, params string[] markers)
        {
            return world.worldTemplateRules.RemoveAll(r =>
            {
                foreach (string marker in markers)
                {
                    if (RuleHas(r, marker))
                    {
                        return true;
                    }
                }
                return false;
            });
        }

        /// <summary>
        /// Adds a copy of the shipped rule. With <paramref name="tryOnly"/> a Guarantee rule becomes its Try
        /// form: a landmark moved to an asteroid without room is left out instead of failing the generation.
        /// </summary>
        private static void AddCopy(World world, string marker, bool tryOnly)
        {
            World.TemplateSpawnRules source = SourceRule(marker);
            if (source == null)
            {
                return;
            }
            World.TemplateSpawnRules copy = SerializingCloner.Copy(source);
            if (tryOnly)
            {
                switch (copy.listRule)
                {
                    case World.TemplateSpawnRules.ListRule.GuaranteeOne:
                        copy.listRule = World.TemplateSpawnRules.ListRule.TryOne;
                        break;
                    case World.TemplateSpawnRules.ListRule.GuaranteeSome:
                    case World.TemplateSpawnRules.ListRule.GuaranteeSomeTryMore:
                        copy.listRule = World.TemplateSpawnRules.ListRule.TrySome;
                        break;
                    case World.TemplateSpawnRules.ListRule.GuaranteeRange:
                        copy.listRule = World.TemplateSpawnRules.ListRule.TryRange;
                        break;
                    case World.TemplateSpawnRules.ListRule.GuaranteeAll:
                        copy.listRule = World.TemplateSpawnRules.ListRule.TryAll;
                        break;
                }
            }
            world.worldTemplateRules.Add(copy);
        }

        /// <summary>Makes each world copy carry exactly its setup's landmarks; the home end follows the far ends.</summary>
        public static void Apply(ProcGenGame.Cluster cluster, ColonySetup setup)
        {
            bool anyFarEnd = false;
            for (int i = 0; i < cluster.worlds.Count && i < setup.Asteroids.Count; i++)
            {
                World world = cluster.worlds[i]?.Settings?.world;
                if (world == null)
                {
                    continue;
                }
                AsteroidSetup asteroid = setup.Asteroids[i];
                List<string> wanted = Effective(setup, i);
                List<string> has = Landmarks(world.worldTemplateRules, world);
                if (asteroid.IsStart)
                {
                    has.Remove(Teleporter);
                    wanted.Remove(Teleporter);
                }
                else if (ColonyCatalog.IsStartWorld(world.filePath) && !BaseHas(world, WarpBaseMarker) && !BaseHas(world, SapTreeMarker))
                {
                    // A start world used as an outer asteroid: no second Printing Pod.
                    world.startingBaseTemplate = null;
                    Strip(world, WarpSenderMarker, WarpReceiverMarker, WarpTeleporterMarker);
                    Log.Info("NewColony: " + world.filePath + " (#" + i + ") placed as an outer asteroid: its start base and home teleporter are left out.");
                }
                foreach (string id in has)
                {
                    if (wanted.Contains(id))
                    {
                        continue;
                    }
                    switch (id)
                    {
                        case TearOpener:
                            Strip(world, TearMarker);
                            break;
                        case GiftShop:
                            Strip(world, GiftShopMarker);
                            break;
                        case SapTree:
                            Strip(world, SapTreeMarker);
                            if (BaseHas(world, SapTreeMarker))
                            {
                                world.startingBaseTemplate = null;
                            }
                            break;
                        case Teleporter:
                            Strip(world, WarpSenderMarker, WarpReceiverMarker);
                            world.startingBaseTemplate = null;
                            break;
                    }
                    Log.Info("NewColony: landmark " + id + " left out of " + world.filePath + " (#" + i + ").");
                }
                foreach (string id in wanted)
                {
                    if (has.Contains(id))
                    {
                        if (id == Teleporter)
                        {
                            anyFarEnd = true;
                        }
                        continue;
                    }
                    switch (id)
                    {
                        case TearOpener:
                            AddCopy(world, TearMarker, true);
                            break;
                        case GiftShop:
                            AddCopy(world, GiftShopMarker, true);
                            break;
                        case SapTree:
                            if (SourceRule(SapTreeMarker) != null)
                            {
                                AddCopy(world, SapTreeMarker, true);
                            }
                            else if (string.IsNullOrEmpty(world.startingBaseTemplate) && !string.IsNullOrEmpty(world.startSubworldName))
                            {
                                world.startingBaseTemplate = DefaultSapTreeBase;
                            }
                            break;
                        case Teleporter:
                            if (string.IsNullOrEmpty(world.startSubworldName))
                            {
                                Log.Warn("NewColony: " + world.filePath + " has no landing site for the teleporter; not added.");
                                continue;
                            }
                            Strip(world, WarpSenderMarker, WarpReceiverMarker, WarpTeleporterMarker);
                            AddCopy(world, WarpSenderMarker, false);
                            if (SourceRule(WarpSenderMarker) != null && !RuleHas(SourceRule(WarpSenderMarker), WarpReceiverMarker))
                            {
                                AddCopy(world, WarpReceiverMarker, false);
                            }
                            world.startingBaseTemplate = WarpBase();
                            anyFarEnd = true;
                            break;
                    }
                    Log.Info("NewColony: landmark " + id + " added to " + world.filePath + " (#" + i + ").");
                }
            }
            ApplyHomeEnd(cluster, setup, anyFarEnd);
        }

        private static void ApplyHomeEnd(ProcGenGame.Cluster cluster, ColonySetup setup, bool anyFarEnd)
        {
            int start = setup.StartIndex;
            World world = start >= 0 && start < cluster.worlds.Count ? cluster.worlds[start]?.Settings?.world : null;
            if (world == null)
            {
                return;
            }
            bool hasHome = Has(world.worldTemplateRules, WarpTeleporterMarker);
            if (anyFarEnd && !hasHome)
            {
                foreach (World.TemplateSpawnRules rule in HomeRules())
                {
                    world.worldTemplateRules.Add(SerializingCloner.Copy(rule));
                }
                Log.Info("NewColony: teleporter home end added to the starting asteroid " + world.filePath + ".");
            }
            else if (!anyFarEnd && hasHome)
            {
                // A portal with no receiver on another world has no target (WarpPortal.GetTargetWorldID -1).
                Strip(world, WarpSenderMarker, WarpReceiverMarker, WarpTeleporterMarker);
                Log.Info("NewColony: no teleporter far end in the cluster: the home end is left out of " + world.filePath + ".");
            }
        }
    }
}
