using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Rules = System.Collections.Generic.Dictionary<int, System.Collections.Generic.Dictionary<string, bool>>;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>Who a food permission is for: everyone, a place or a Duplicant.</summary>
    internal struct PcFoodScope
    {
        public PcPlace Place;
        public MinionIdentity Who;

        public bool IsEveryone => Place == null && Who == null;

        public bool Is(PcFoodScope other) => Who == other.Who && Place?.World == other.Place?.World;
    }

    /// <summary>
    /// The rules behind the Consumables window: the most specific wins (Duplicant, then place, then everyone), and the
    /// result is written into each Duplicant's own permissions, which the game reads. In a colony without rules yet they
    /// are read from the permissions its Duplicants have: everyone's is what the game gives new Duplicants, and who
    /// has another one has a rule of their own. So a change to one food leaves every other as it was, for new Duplicants too.
    /// </summary>
    internal static class PcFood
    {
        private const float CheckSeconds = 0.5f;

        private static readonly List<IConsumableUIItem>[] items = { new List<IConsumableUIItem>(), new List<IConsumableUIItem>(), new List<IConsumableUIItem>() };
        private static readonly Dictionary<MinionIdentity, int> lastWorld = new Dictionary<MinionIdentity, int>();
        private static ConsumerManager listening;
        private static float nextCheck;

        // The rules in use: the saved ones, or before the first change those the permissions amount to.
        private static HashSet<string> forbidden = new HashSet<string>();
        private static Rules places = new Rules();
        private static Rules duplicants = new Rules();

        public static bool NewFoods => PcFoodRules.Instance == null || PcFoodRules.Instance.NewFoods;

        // ---- What there is to eat ----

        /// <summary>Foods, medicines or bionic supplies, best last, as the game's table lists them.</summary>
        public static List<IConsumableUIItem> Items(int kind)
        {
            if (items[0].Count == 0)
            {
                FillItems();
            }
            return items[kind];
        }

        private static IEnumerable<IConsumableUIItem> AllItems => Items(0).Concat(Items(1)).Concat(Items(2));

        public static bool Shown(IConsumableUIItem item) => DebugHandler.InstantBuildMode || item.RevealTest();

        private static void FillItems()
        {
            items[0].AddRange(EdiblesManager.GetAllFoodTypes().Where(food => ((IConsumableUIItem)food).Display));
            foreach (GameObject prefab in Assets.GetPrefabsWithTag(GameTags.Medicine))
            {
                if (prefab.TryGetComponent(out MedicinalPillWorkable pill))
                {
                    items[1].Add(pill);
                }
            }
            if (Game.IsDlcActiveForCurrentSave(DlcManager.DLC3_ID))
            {
                foreach (GameObject prefab in Assets.GetPrefabsWithTag(GameTags.ChargedPortableBattery))
                {
                    if (!prefab.HasTag(GameTags.DeprecatedContent) && !GameTags.BionicIncompatibleBatteries.Any(tag => prefab.HasTag(tag))
                        && prefab.TryGetComponent(out Electrobank bank))
                    {
                        items[2].Add(bank);
                    }
                }
                items[2].Add(new SymbolicConsumableItem(ConsumerManager.OXYGEN_TANK_ID, STRINGS.MISC.TAGS.OXYGENCANISTER, 1, 1, true, "ui_sprite_oxygen_canister", AnyBionic));
            }
            foreach (List<IConsumableUIItem> list in items)
            {
                list.Sort((a, b) => a.MajorOrder != b.MajorOrder ? a.MajorOrder.CompareTo(b.MajorOrder) : a.MinorOrder.CompareTo(b.MinorOrder));
            }
        }

        public static bool AnyBionic()
        {
            foreach (MinionIdentity who in Components.LiveMinionIdentities.Items)
            {
                if (who != null && who.HasTag(GameTags.Minions.Models.Bionic))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>What there is of it where the scope lives: kcal of food, units of the rest.</summary>
        public static float Amount(IConsumableUIItem item, PcFoodScope scope)
        {
            if (!scope.IsEveryone)
            {
                return Amount(item, scope.Place.World);
            }
            float all = 0f;
            foreach (WorldContainer world in ClusterManager.Instance.WorldContainers)
            {
                all += world != null ? Amount(item, world.id) : 0f;
            }
            return all;
        }

        private static float Amount(IConsumableUIItem item, int world)
        {
            WorldInventory inventory = ClusterManager.Instance.GetWorld(world).worldInventory;
            return item is EdiblesManager.FoodInfo
                ? WorldResourceAmountTracker<RationTracker>.Get().CountAmountForItemWithID(item.ConsumableId, inventory) / 1000f
                : inventory.GetAmount(item.ConsumableId.ToTag(), false);
        }

        // ---- Rules ----

        private static ConsumableConsumer Of(MinionIdentity who) => who.GetComponent<ConsumableConsumer>();

        private static int Key(MinionIdentity who)
        {
            MinionAssignablesProxy proxy = who.assignableProxy?.Get();
            return proxy != null ? proxy.GetComponent<KPrefabID>().InstanceID : KPrefabID.InvalidInstanceID;
        }

        /// <summary>The Duplicant's body can use it at all (bionics eat no food).</summary>
        public static bool Can(PcFoodScope scope, IConsumableUIItem item) => scope.Who == null || !Of(scope.Who).IsDietRestricted(item.ConsumableId);

        public static PcFoodScope Parent(PcFoodScope scope)
        {
            return scope.Who != null && Has(places, scope.Place.World) ? new PcFoodScope { Place = scope.Place } : default(PcFoodScope);
        }

        private static bool Has(Rules rules, int key) => rules.TryGetValue(key, out Dictionary<string, bool> of) && of.Count > 0;

        public static bool May(PcFoodScope scope, string item)
        {
            if (scope.Who != null && duplicants.TryGetValue(Key(scope.Who), out Dictionary<string, bool> own) && own.TryGetValue(item, out bool may))
            {
                return may;
            }
            if (scope.Place != null && places.TryGetValue(scope.Place.World, out Dictionary<string, bool> here) && here.TryGetValue(item, out may))
            {
                return may;
            }
            return !forbidden.Contains(item);
        }

        /// <summary>The scope has a rule of its own for this item.</summary>
        public static bool Differs(PcFoodScope scope, string item)
        {
            Dictionary<string, bool> own = Own(scope);
            return (own != null && own.ContainsKey(item)) || (item == BasicRadPillConfig.ID && RadPills.HasOwn(scope.Who, World(scope)));
        }

        private static int World(PcFoodScope scope) => scope.Place != null ? scope.Place.World : -1;

        /// <summary>From how many absorbed rads the scope takes a rad pill (<see cref="RadPills"/>); 0 is every cycle.</summary>
        public static int Rads(PcFoodScope scope) => RadPills.From(scope.Who, World(scope));

        /// <summary>The scope may take rad pills, from this many absorbed rads.</summary>
        public static void SetRads(PcFoodScope scope, int from, List<PcPlace> all)
        {
            RadPills.Set(scope.Who, World(scope), from);
            Set(scope, new[] { BasicRadPillConfig.ID }, item => true, all);
        }

        private static Dictionary<string, bool> Own(PcFoodScope scope)
        {
            Dictionary<string, bool> own = null;
            if (scope.Who != null)
            {
                duplicants.TryGetValue(Key(scope.Who), out own);
            }
            else if (scope.Place != null)
            {
                places.TryGetValue(scope.Place.World, out own);
            }
            return own;
        }

        /// <summary>Reads the rules for the window.</summary>
        public static void Read(List<PcPlace> all)
        {
            if (PcFoodRules.Instance != null)
            {
                Use(PcFoodRules.Instance);
                return;
            }
            forbidden = Defaults();
            places = new Rules();
            duplicants = new Rules();
            foreach (IConsumableUIItem item in AllItems)
            {
                foreach (PcPlace place in all)
                {
                    Adopt(place, item.ConsumableId);
                }
            }
        }

        private static void Use(PcFoodRules rules)
        {
            forbidden = Defaults();
            places = rules.Places;
            duplicants = rules.Duplicants;
        }

        private static HashSet<string> Defaults() => new HashSet<string>(ConsumerManager.instance.DefaultForbiddenTagsList.Select(tag => tag.Name));

        /// <summary>A permission that is not what the rules say becomes the Duplicant's own rule.</summary>
        private static void Adopt(PcPlace place, string item)
        {
            foreach (MinionIdentity who in place.Crew)
            {
                ConsumableConsumer consumer = Of(who);
                bool may = !consumer.forbiddenTagSet.Contains(item);
                if (!consumer.IsDietRestricted(item) && May(new PcFoodScope { Place = place, Who = who }, item) != may)
                {
                    Write(duplicants, Key(who), item, may);
                }
            }
        }

        private static void Write(Rules rules, int key, string item, bool may)
        {
            if (!rules.TryGetValue(key, out Dictionary<string, bool> of))
            {
                rules[key] = of = new Dictionary<string, bool>();
            }
            of[item] = may;
        }

        /// <summary>Before the first change: from now on the rules are saved.</summary>
        public static void Keep()
        {
            if (PcFoodRules.Instance == null)
            {
                PcFoodRules saved = SaveGame.Instance.gameObject.AddComponent<PcFoodRules>();
                saved.Places = places;
                saved.Duplicants = duplicants;
                WriteDefaults();
            }
        }

        private static void WriteDefaults()
        {
            List<Tag> list = ConsumerManager.instance.DefaultForbiddenTagsList;
            list.Clear();
            list.AddRange(forbidden.Select(item => new Tag(item)));
        }

        /// <summary>Allows or forbids items for a scope, and gives the Duplicants what the rules now say.</summary>
        public static void Set(PcFoodScope scope, IEnumerable<string> ids, Func<string, bool> may, List<PcPlace> all)
        {
            foreach (string item in ids)
            {
                if (scope.Who != null)
                {
                    Write(duplicants, Key(scope.Who), item, may(item));
                }
                else if (scope.Place != null)
                {
                    Write(places, scope.Place.World, item, may(item));
                }
                else if (may(item))
                {
                    forbidden.Remove(item);
                }
                else
                {
                    forbidden.Add(item);
                }
            }
            Settle(all);
        }

        /// <summary>Drops a scope's own rules for these items.</summary>
        public static void Reset(PcFoodScope scope, IEnumerable<string> ids, List<PcPlace> all)
        {
            Dictionary<string, bool> own = Own(scope);
            foreach (string item in ids)
            {
                own?.Remove(item);
                if (item == BasicRadPillConfig.ID)
                {
                    RadPills.Reset(scope.Who, World(scope));
                }
            }
            Settle(all);
        }

        private static void Settle(List<PcPlace> all)
        {
            Tidy(all);
            WriteDefaults();
            foreach (PcPlace place in all)
            {
                foreach (MinionIdentity who in place.Crew)
                {
                    Apply(place, who);
                }
            }
        }

        /// <summary>A rule that says the same as the one above it is none.</summary>
        private static void Tidy(List<PcPlace> all)
        {
            foreach (Dictionary<string, bool> here in places.Values)
            {
                foreach (string item in here.Keys.Where(item => here[item] == !forbidden.Contains(item)).ToList())
                {
                    here.Remove(item);
                }
            }
            foreach (PcPlace place in all)
            {
                PcFoodScope above = new PcFoodScope { Place = place };
                foreach (MinionIdentity who in place.Crew)
                {
                    if (duplicants.TryGetValue(Key(who), out Dictionary<string, bool> own))
                    {
                        foreach (string item in own.Keys.Where(item => own[item] == May(above, item)).ToList())
                        {
                            own.Remove(item);
                        }
                    }
                }
            }
        }

        private static void Apply(PcPlace place, MinionIdentity who)
        {
            ConsumableConsumer consumer = Of(who);
            PcFoodScope scope = new PcFoodScope { Place = place, Who = who };
            foreach (IConsumableUIItem item in AllItems)
            {
                string id = item.ConsumableId;
                bool may = May(scope, id);
                if (!consumer.IsDietRestricted(id) && consumer.forbiddenTagSet.Contains(id) == may)
                {
                    consumer.SetPermitted(id, may);
                }
            }
        }

        public static void SetNewFoods(bool on) => PcFoodRules.Instance.NewFoods = on;

        public static System.Action Snapshot(List<PcPlace> all)
        {
            HashSet<string> everyone = new HashSet<string>(forbidden);
            Rules here = Copy(places);
            Rules own = Copy(duplicants);
            bool newFoods = NewFoods;
            System.Action radPills = RadPills.Snapshot();
            return () =>
            {
                PcFoodRules saved = PcFoodRules.Instance;
                saved.Places = here;
                saved.Duplicants = own;
                saved.NewFoods = newFoods;
                radPills();
                Use(saved);
                forbidden = everyone;
                Settle(PcPlaces.List(world => true));
            };
        }

        private static Rules Copy(Rules rules) => rules.ToDictionary(of => of.Key, of => new Dictionary<string, bool>(of.Value));

        // ---- While the colony plays ----

        public static void Tick()
        {
            if (Time.unscaledTime < nextCheck)
            {
                return;
            }
            nextCheck = Time.unscaledTime + CheckSeconds;
            if (listening != ConsumerManager.instance)
            {
                listening = ConsumerManager.instance;
                listening.OnDiscover += Discovered;
            }
            if (PcFoodRules.Instance != null)
            {
                // At once: the game gives the number of a rocket taken apart to the next one.
                PcPlaces.Prune(PcFoodRules.Instance.Places);
                Follow();
            }
        }

        /// <summary>Gives the rules to who arrives and who changes place. Permissions changed while this interface was off become rules.</summary>
        private static void Follow()
        {
            bool first = lastWorld.Count == 0;
            List<PcPlace> all = null;
            foreach (MinionIdentity who in Components.LiveMinionIdentities.Items)
            {
                if (who == null || (lastWorld.TryGetValue(who, out int world) && world == who.GetMyWorldId()))
                {
                    continue;
                }
                all = all ?? PcPlaces.List(id => true);
            }
            if (all == null)
            {
                return;
            }
            Use(PcFoodRules.Instance);
            foreach (PcPlace place in all)
            {
                if (first)
                {
                    foreach (IConsumableUIItem item in AllItems)
                    {
                        Adopt(place, item.ConsumableId);
                    }
                }
                foreach (MinionIdentity who in place.Crew)
                {
                    if (!lastWorld.TryGetValue(who, out int world) || world != place.World)
                    {
                        lastWorld[who] = place.World;
                        Apply(place, who);
                    }
                }
            }
            Prune();
        }

        /// <summary>Forgets Duplicants that are gone.</summary>
        private static void Prune()
        {
            HashSet<int> known = new HashSet<int>(Components.MinionAssignablesProxy.Items.Where(p => p != null).Select(p => p.GetComponent<KPrefabID>().InstanceID));
            foreach (int who in duplicants.Keys.Where(who => !known.Contains(who)).ToList())
            {
                duplicants.Remove(who);
            }
            foreach (MinionIdentity who in lastWorld.Keys.Where(who => who == null).ToList())
            {
                lastWorld.Remove(who);
            }
        }

        private static void Discovered(Tag tag)
        {
            try
            {
                if (PcHud.Serves && !NewFoods && Items(0).Any(food => food.ConsumableId == tag.Name))
                {
                    Use(PcFoodRules.Instance);
                    Set(default(PcFoodScope), new[] { tag.Name }, item => false, PcPlaces.List(world => true));
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PcHud.NewFood", e);
            }
        }

        /// <summary>The interface went away: what changes meanwhile is adopted when it comes back.</summary>
        public static void Rest() => lastWorld.Clear();

        public static void Forget()
        {
            Rest();
            listening = null;
            foreach (List<IConsumableUIItem> list in items)
            {
                list.Clear();
            }
            forbidden = new HashSet<string>();
            places = new Rules();
            duplicants = new Rules();
        }
    }
}
