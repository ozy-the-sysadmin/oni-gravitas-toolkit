using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using ObjectCloner;
using ProcGen;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features.NewColony
{
    using World = ProcGen.World;
    using Rule = ProcGen.World.TemplateSpawnRules;
    using ListRule = ProcGen.World.TemplateSpawnRules.ListRule;

    /// <summary>
    /// Geysers of an asteroid. All placement is template rules (TemplateSpawning): a Guarantee* rule must place
    /// its count or generation fails; a Try* rule places while there is room. Shown: the asteroid's guarantee
    /// rules (pure geyser rules can be lowered or removed; set-piece rules cannot), its Try rules ("usually"),
    /// and the random geysers (rules of "geysers/generic" only, type decided where it lands). Applied on the
    /// generation's world copy: own rules re-counted, random rules scaled, added geysers as extra TryOne rules,
    /// so an added geyser that finds no room is simply not placed (generation goes on).
    /// </summary>
    internal static class ColonyGeysers
    {
        private const string GeyserFolder = "geysers/";
        private const string GenericGeyser = "generic";

        /// <summary>About one geyser per this many cells is what the shipped asteroids hold; above that "may not fit".</summary>
        private const int CellsPerGeyser = 2500;

        private static readonly Dictionary<string, List<string>> templateGeysers = new Dictionary<string, List<string>>();
        private static Rule genericSource;
        private static bool genericSearched;

        public static void ClearCaches()
        {
            templateGeysers.Clear();
            genericSource = null;
            genericSearched = false;
            genericPrefabs = null;
        }

        // ------------------------------------------------------------------------------------------------
        // Rule reading
        // ------------------------------------------------------------------------------------------------

        /// <summary>"expansion1::geysers/steam" -> "steam"; null when the name is not a geyser template.</summary>
        private static string GeyserType(string name)
        {
            if (name == null)
            {
                return null;
            }
            int scope = name.IndexOf("::", StringComparison.Ordinal);
            string path = scope >= 0 ? name.Substring(scope + 2) : name;
            return path.StartsWith(GeyserFolder, StringComparison.Ordinal) ? OwnGeyserTemplates.TypeIn(path.Substring(GeyserFolder.Length)) : null;
        }

        private static bool IsGeyserRule(Rule rule, out bool generic)
        {
            generic = false;
            if (rule?.names == null || rule.names.Count == 0)
            {
                return false;
            }
            bool allGeneric = true;
            foreach (string name in rule.names)
            {
                string type = GeyserType(name);
                if (type == null)
                {
                    return false;
                }
                allGeneric &= type == GenericGeyser;
            }
            generic = allGeneric;
            return true;
        }

        /// <summary>Geyser prefab ids inside a set-piece template (read from its file once).</summary>
        private static List<string> GeysersInTemplate(string name)
        {
            if (templateGeysers.TryGetValue(name, out List<string> cached))
            {
                return cached;
            }
            List<string> result = new List<string>();
            try
            {
                if (TemplateCache.TemplateExists(name))
                {
                    TemplateContainer template = TemplateCache.LoadTemplateYaml(TemplateCache.RewriteTemplateYaml(name));
                    if (template?.otherEntities != null)
                    {
                        foreach (TemplateClasses.Prefab entity in template.otherEntities)
                        {
                            if (entity?.id != null && entity.id.StartsWith(ColonyCatalog.GeyserPrefix, StringComparison.Ordinal))
                            {
                                result.Add(entity.id);
                            }
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("NewColony.Template." + name, e);
            }
            templateGeysers[name] = result;
            return result;
        }

        /// <summary>How many templates a rule places at most.</summary>
        public static int RuleCount(Rule rule)
        {
            int times = Math.Max(1, rule.times);
            int names = rule.names?.Count ?? 0;
            switch (rule.listRule)
            {
                case ListRule.GuaranteeOne:
                case ListRule.TryOne:
                    return times;
                case ListRule.GuaranteeSome:
                case ListRule.TrySome:
                    return rule.someCount * times;
                case ListRule.GuaranteeSomeTryMore:
                    return (rule.someCount + rule.moreCount) * times;
                case ListRule.GuaranteeRange:
                case ListRule.TryRange:
                    return rule.range.y * times;
                default:
                    return (rule.allowDuplicates ? names : Distinct(rule.names)) * times;
            }
        }

        private static int Distinct(List<string> names) => names == null ? 0 : new HashSet<string>(names).Count;

        /// <summary>Signature that finds a cached rule again in a generation's world copy.</summary>
        private static string Signature(Rule rule)
        {
            StringBuilder text = new StringBuilder(rule.ruleId ?? "").Append('|').Append(rule.listRule).Append('|').Append(rule.times)
                .Append('|').Append(rule.someCount).Append('|').Append(rule.priority);
            if (rule.names != null)
            {
                foreach (string name in rule.names)
                {
                    text.Append('|').Append(name);
                }
            }
            return text.ToString();
        }

        private struct KeyedRule
        {
            public string Key;
            public Rule Rule;
        }

        /// <summary>The asteroid's rules as generation will see them: the world's own (minus those its traits remove) and its traits' rules.</summary>
        private static List<KeyedRule> Rules(World world, List<string> traits)
        {
            List<KeyedRule> result = new List<KeyedRule>();
            if (world?.worldTemplateRules == null)
            {
                return result;
            }
            List<WorldTrait> traitData = new List<WorldTrait>();
            HashSet<string> removed = new HashSet<string>();
            foreach (string id in traits ?? new List<string>())
            {
                WorldTrait trait = SettingsCache.GetCachedWorldTrait(id, assertMissingTrait: false);
                if (trait != null)
                {
                    traitData.Add(trait);
                    removed.UnionWith(trait.removeWorldTemplateRulesById);
                }
            }
            for (int i = 0; i < world.worldTemplateRules.Count; i++)
            {
                Rule rule = world.worldTemplateRules[i];
                if (rule != null && (rule.ruleId == null || !removed.Contains(rule.ruleId)))
                {
                    result.Add(new KeyedRule { Key = "w" + i, Rule = rule });
                }
            }
            foreach (WorldTrait trait in traitData)
            {
                for (int j = 0; j < trait.additionalWorldTemplateRules.Count; j++)
                {
                    result.Add(new KeyedRule { Key = "t" + trait.filePath + "#" + j, Rule = trait.additionalWorldTemplateRules[j] });
                }
            }
            return result;
        }

        // ------------------------------------------------------------------------------------------------
        // Summary for the window
        // ------------------------------------------------------------------------------------------------

        public static GeyserSummary Summary(ColonySetup setup, int index)
        {
            GeyserSummary summary = new GeyserSummary();
            AsteroidSetup asteroid = setup.Asteroids[index];
            World world = ColonyCatalog.WorldData(asteroid.World);
            if (world == null)
            {
                return summary;
            }
            GeyserSetup choice = asteroid.Geysers;
            int total = 0;
            int ownTotal = 0;
            foreach (KeyedRule keyed in Rules(world, asteroid.Traits))
            {
                Rule rule = keyed.Rule;
                int count = RuleCount(rule);
                if (IsGeyserRule(rule, out bool generic))
                {
                    if (generic)
                    {
                        summary.RandomOwn += count;
                        continue;
                    }
                    GeyserRow row = new GeyserRow { Key = keyed.Key, OwnCount = count, Removable = true };
                    row.Count = choice.Own.TryGetValue(keyed.Key, out int chosen) ? chosen : count;
                    foreach (string name in rule.names)
                    {
                        // A template's file name is not always its geyser's type (geysers/volcanohole holds a Volcano).
                        List<string> inside = GeysersInTemplate(name);
                        if (inside.Count == 0)
                        {
                            AddType(row, ColonyCatalog.GeyserPrefix + GeyserType(name));
                        }
                        foreach (string prefab in inside)
                        {
                            AddType(row, prefab);
                        }
                    }
                    (rule.IsGuaranteeRule() ? summary.Guaranteed : summary.Usually).Add(row);
                    total += row.Count;
                    ownTotal += count;
                    continue;
                }
                // A set-piece holding geysers: shown, not removable on its own.
                GeyserRow piece = null;
                foreach (string name in rule.names)
                {
                    foreach (string prefab in GeysersInTemplate(name))
                    {
                        piece = piece ?? new GeyserRow { Key = keyed.Key, Removable = false, Fixed = ColonyText.GeyserInSetPiece };
                        AddType(piece, prefab);
                    }
                }
                if (piece != null)
                {
                    piece.Count = piece.OwnCount = rule.names.Count == 1 ? count * GeysersInTemplate(rule.names[0]).Count : count;
                    (rule.IsGuaranteeRule() ? summary.Guaranteed : summary.Usually).Add(piece);
                    total += piece.Count;
                    ownTotal += piece.Count;
                }
            }
            foreach (KeyValuePair<string, int> added in choice.Added)
            {
                if (added.Value <= 0)
                {
                    continue;
                }
                GeyserRow row = new GeyserRow { Key = added.Key, Count = added.Value, Added = true, Removable = true };
                AddType(row, ColonyCatalog.GeyserPrefix + added.Key);
                summary.Guaranteed.Add(row);
                total += added.Value;
            }
            summary.Random = choice.Random ?? summary.RandomOwn;
            total += summary.Random;
            ownTotal += summary.RandomOwn;
            int mandatory = 0;
            foreach (GeyserRow row in summary.Guaranteed)
            {
                if (row.Added)
                {
                    summary.Forced += row.Count;
                }
                else
                {
                    mandatory += row.Count;
                }
            }
            // A set-piece placed when there is room cannot give its place to a forced geyser: shown with the mandatory ones.
            foreach (GeyserRow row in summary.Usually)
            {
                if (!row.Removable)
                {
                    mandatory += row.Count;
                    continue;
                }
                summary.Capacity += row.Count;
                foreach (string prefab in row.Prefabs)
                {
                    if (!summary.RandomPrefabs.Contains(prefab))
                    {
                        summary.RandomPrefabs.Add(prefab);
                    }
                }
            }
            summary.Capacity += summary.Random;
            if (summary.Random > 0)
            {
                foreach (string prefab in GenericPrefabs())
                {
                    if (!summary.RandomPrefabs.Contains(prefab))
                    {
                        summary.RandomPrefabs.Add(prefab);
                    }
                }
            }
            // Each forced geyser takes a random one's place.
            summary.RandomLeft = Math.Max(0, summary.Capacity - summary.Forced);
            summary.Mandatory = mandatory;
            summary.Total = mandatory + summary.Forced + summary.RandomLeft;
            total -= Math.Min(summary.Forced, summary.Capacity);
            long area = (long)world.worldsize.x * world.worldsize.y * asteroid.SizePercent * asteroid.SizePercent / 10000L;
            summary.MayNotFit = total > ownTotal && total > area / CellsPerGeyser;
            return summary;
        }

        private static void AddType(GeyserRow row, string prefab)
        {
            if (!row.Prefabs.Contains(prefab))
            {
                row.Prefabs.Add(prefab);
                row.Names.Add(ColonyCatalog.GeyserName(prefab));
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Generation: on the generation's own world copy
        // ------------------------------------------------------------------------------------------------

        /// <summary>
        /// Rules in the world copy may be the cached trait objects themselves (MutatedWorldData adds trait rules
        /// by reference): a rule is always replaced by a copy before it is changed.
        /// </summary>
        public static void Apply(World world, World cached, AsteroidSetup asteroid, List<string> traits)
        {
            GeyserSetup choice = asteroid.Geysers;
            if (choice == null || choice.IsEmpty)
            {
                return;
            }
            List<Rule> rules = world.worldTemplateRules;
            float addPriority = AddedPriority(rules);
            HashSet<Rule> claimed = new HashSet<Rule>();
            Dictionary<string, Rule> byKey = new Dictionary<string, Rule>();
            foreach (KeyedRule keyed in Rules(cached, traits))
            {
                string signature = Signature(keyed.Rule);
                Rule match = rules.Find(r => r != null && !claimed.Contains(r) && Signature(r) == signature);
                if (match != null)
                {
                    claimed.Add(match);
                    byKey[keyed.Key] = match;
                }
            }
            // Each forced geyser takes a random one's place: the asteroid's Try rules first, then its random geysers.
            int cut = 0;
            foreach (int n in choice.Added.Values)
            {
                cut += Math.Max(0, n);
            }
            Dictionary<string, int> owns = new Dictionary<string, int>(choice.Own);
            int genericOwn = 0;
            foreach (KeyedRule keyed in Rules(cached, traits))
            {
                if (!IsGeyserRule(keyed.Rule, out bool generic))
                {
                    continue;
                }
                if (generic)
                {
                    genericOwn += RuleCount(keyed.Rule);
                    continue;
                }
                if (keyed.Rule.IsGuaranteeRule() || cut <= 0)
                {
                    continue;
                }
                int current = owns.TryGetValue(keyed.Key, out int chosen) ? chosen : RuleCount(keyed.Rule);
                int take = Math.Min(cut, current);
                owns[keyed.Key] = current - take;
                cut -= take;
            }
            int? randomWanted = choice.Random;
            if (cut > 0)
            {
                randomWanted = Math.Max(0, (randomWanted ?? genericOwn) - cut);
            }
            Rule template = null;
            foreach (KeyValuePair<string, int> own in owns)
            {
                if (!byKey.TryGetValue(own.Key, out Rule rule) || !IsGeyserRule(rule, out bool generic) || generic)
                {
                    continue;
                }
                template = template ?? rule;
                int have = RuleCount(rule);
                int want = Math.Max(0, own.Value);
                if (want == have)
                {
                    continue;
                }
                int at = rules.IndexOf(rule);
                if (want < have)
                {
                    Rule lowered = Lowered(rule, want);
                    if (lowered == null)
                    {
                        rules.RemoveAt(at);
                    }
                    else
                    {
                        rules[at] = lowered;
                    }
                }
                else
                {
                    rules.Add(Extra(rule, rule.names[0], want - have, rule.priority));
                }
                Log.Info("NewColony: " + world.filePath + " geyser rule " + own.Key + ": " + have + " -> " + want + ".");
            }
            List<Rule> random = rules.FindAll(r => IsGeyserRule(r, out bool generic) && generic);
            if (randomWanted != null)
            {
                int have = 0;
                foreach (Rule rule in random)
                {
                    have += RuleCount(rule);
                }
                int want = Math.Max(0, randomWanted.Value);
                for (int k = random.Count - 1; k >= 0 && have > want; k--)
                {
                    Rule rule = random[k];
                    int count = RuleCount(rule);
                    int keep = Math.Max(0, count - (have - want));
                    int at = rules.IndexOf(rule);
                    Rule lowered = Lowered(rule, keep);
                    if (lowered == null)
                    {
                        rules.RemoveAt(at);
                    }
                    else
                    {
                        rules[at] = lowered;
                    }
                    have -= count - keep;
                }
                if (want > have)
                {
                    Rule source = random.Count > 0 ? random[0] : GenericSource();
                    if (source != null)
                    {
                        rules.Add(Extra(source, GeyserFolder + GenericGeyser, want - have, Math.Min(source.priority, 10f)));
                    }
                }
                Log.Info("NewColony: " + world.filePath + " random geysers -> " + want + ".");
            }
            Rule addSource = random.Count > 0 ? random[0] : template ?? GenericSource();
            foreach (KeyValuePair<string, int> added in choice.Added)
            {
                string name = ColonyCatalog.GeyserTemplate(added.Key);
                if (added.Value <= 0 || name == null || addSource == null)
                {
                    continue;
                }
                rules.Add(Extra(addSource, name, added.Value, addPriority));
                Log.Info("NewColony: " + world.filePath + " +" + added.Value + " " + added.Key + " (placed where room allows, priority " + addPriority + ").");
            }
        }

        /// <summary>
        /// The placement priority of the geysers the player adds: after the world's guaranteed set pieces (so an added geyser
        /// never takes a spot one needs), before its geyser pools and random geysers (higher places first).
        /// </summary>
        private static float AddedPriority(List<Rule> rules)
        {
            float pools = 0f;
            float guarantees = float.MaxValue;
            foreach (Rule rule in rules)
            {
                if (rule == null)
                {
                    continue;
                }
                if (IsGuarantee(rule.listRule))
                {
                    guarantees = Math.Min(guarantees, rule.priority);
                }
                else if (IsGeyserRule(rule, out _))
                {
                    pools = Math.Max(pools, rule.priority);
                }
            }
            return pools < guarantees ? Math.Min(pools + 1f, (pools + guarantees) / 2f) : pools;
        }

        private static bool IsGuarantee(ListRule rule) => rule == ListRule.GuaranteeOne || rule == ListRule.GuaranteeAll
            || rule == ListRule.GuaranteeSome || rule == ListRule.GuaranteeSomeTryMore || rule == ListRule.GuaranteeRange;

        /// <summary>A copy of the rule placing <paramref name="count"/> instead (null = remove it).</summary>
        private static Rule Lowered(Rule rule, int count)
        {
            if (count <= 0)
            {
                return null;
            }
            Rule copy = SerializingCloner.Copy(rule);
            switch (copy.listRule)
            {
                case ListRule.GuaranteeOne:
                case ListRule.TryOne:
                    copy.times = count;
                    break;
                case ListRule.GuaranteeSome:
                case ListRule.TrySome:
                case ListRule.GuaranteeSomeTryMore:
                    copy.times = 1;
                    copy.someCount = count;
                    copy.moreCount = 0;
                    break;
                case ListRule.GuaranteeRange:
                case ListRule.TryRange:
                    copy.times = 1;
                    copy.range = new Vector2I(Math.Min(copy.range.x, count), count);
                    break;
                default:
                    copy.times = 1;
                    copy.names = copy.names.GetRange(0, Math.Min(count, copy.names.Count));
                    break;
            }
            return copy;
        }

        /// <summary>One TryOne rule placing <paramref name="count"/> of template <paramref name="name"/>, with the filters of <paramref name="source"/>.</summary>
        private static Rule Extra(Rule source, string name, int count, float priority)
        {
            Rule copy = SerializingCloner.Copy(source);
            copy.ruleId = null;
            copy.names = new List<string> { name };
            copy.listRule = ListRule.TryOne;
            copy.times = count;
            copy.someCount = 0;
            copy.moreCount = 0;
            copy.allowDuplicates = true;
            copy.overridePlacement = Vector2I.minusone;
            copy.priority = priority;
            return copy;
        }

        private static List<string> genericPrefabs;

        /// <summary>
        /// The geysers a random geyser can become (the game's generic geysers: GeyserGenericConfig's configs marked generic),
        /// in the game's order; every geyser type when they cannot be read.
        /// </summary>
        public static List<string> GenericPrefabs()
        {
            if (genericPrefabs != null)
            {
                return genericPrefabs;
            }
            List<string> result = new List<string>();
            try
            {
                MethodInfo method = AccessTools.Method(typeof(GeyserGenericConfig), "GenerateConfigs");
                if (method?.Invoke(new GeyserGenericConfig(), null) is IEnumerable<GeyserGenericConfig.GeyserPrefabParams> configs)
                {
                    foreach (GeyserGenericConfig.GeyserPrefabParams config in configs)
                    {
                        if (config.isGenericGeyser && DlcManager.IsCorrectDlcSubscribed(config.geyserType) && Assets.TryGetPrefab(config.id) != null)
                        {
                            result.Add(config.id);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("NewColony.GenericGeysers", e);
            }
            genericPrefabs = result;
            return result;
        }

        /// <summary>The base game's "GenericGeysers" rule (any world that has one), for its cell filters.</summary>
        private static Rule GenericSource()
        {
            if (genericSearched)
            {
                return genericSource;
            }
            genericSearched = true;
            foreach (World world in SettingsCache.worlds.worldCache.Values)
            {
                Rule found = world?.worldTemplateRules?.Find(r => IsGeyserRule(r, out bool generic) && generic);
                if (found != null)
                {
                    genericSource = found;
                    break;
                }
            }
            return genericSource;
        }
    }
}
