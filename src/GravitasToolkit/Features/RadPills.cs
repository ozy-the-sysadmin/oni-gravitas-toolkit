using System;
using System.Collections.Generic;
using System.Linq;
using GravitasToolkit.Core;
using HarmonyLib;
using KSerialization;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Basic Rad Pills can wait until they are needed. The game takes a pill for a daily supplement: a Duplicant who may have
    /// one takes the next as soon as the last wears off, with no rads to clear too. Here a Duplicant can be told to
    /// take one only from a number of absorbed rads. In the game's Consumables table a click on the pill's checkbox goes
    /// through every cycle, when needed (the checkbox's own third look) and never; the PC interface's Consumables window has
    /// the same three choices, also for a whole asteroid. The most specific one wins: Duplicant, place, everyone.
    /// </summary>
    [FeatureInfo(FeatureCategory.Duplicants, "building:BasicRadPill|sprite:icon_category_medical", Tags = FeatureTags.SavedWithColony, Dlc = FeatureDlc.SpacedOut)]
    internal sealed class RadPills : Feature
    {
        /// <summary>Absorbed rads at which radiation sickness starts, before the colony's radiation setting.</summary>
        private const float SicknessRads = 100f;

        /// <summary>The look the game gives a checkbox for "some of it": MultiToggle state 2 of the table's checkbox.</summary>
        private const int ConditionalLook = 2;

        internal static LocString WhenNeededTooltip = "{0} takes a {1} from {2} absorbed rads";
        internal static LocString NewWhenNeededTooltip = "New Duplicants take a {0} from {1} absorbed rads";

        private static RadPills instance;

        public RadPills()
        {
            instance = this;
        }

        public override string Id => "RadPills";

        public override bool IsWanted(Options options) => options.RadPills;

        public static bool On => instance != null && instance.Active;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(MedicinalPillWorkable), nameof(MedicinalPillWorkable.CanBeTakenBy)), nameof(CanBeTakenBy_Postfix), "MedicinalPillWorkable.CanBeTakenBy");
            Prefix(AccessTools.Method(typeof(ConsumablesTableScreen), nameof(ConsumablesTableScreen.on_click_consumable_info)), nameof(Click_Prefix), "ConsumablesTableScreen.on_click_consumable_info");
            Postfix(AccessTools.Method(typeof(ConsumablesTableScreen), nameof(ConsumablesTableScreen.on_load_consumable_info)), nameof(Load_Postfix), "ConsumablesTableScreen.on_load_consumable_info");
            Postfix(AccessTools.Method(typeof(ConsumablesTableScreen), nameof(ConsumablesTableScreen.on_tooltip_consumable_info)), nameof(Tooltip_Postfix), "ConsumablesTableScreen.on_tooltip_consumable_info");
            PrefabComponents.KeepOnSaveGame<RadPillRules>();
        }

        protected override void OnActiveChanged()
        {
            if (ManagementMenu.Instance != null && ManagementMenu.Instance.consumablesScreen is TableScreen table)
            {
                table.MarkRowsDirty();
            }
        }

        // ---- The rules ----

        /// <summary>The colony's radiation setting: what the rads of each stage of radiation sickness are multiplied by.</summary>
        private static float Difficulty
        {
            get
            {
                foreach (MinionIdentity who in Components.LiveMinionIdentities.Items)
                {
                    RadiationMonitor.Instance radiation = who != null ? who.GetSMI<RadiationMonitor.Instance>() : null;
                    if (radiation != null)
                    {
                        return radiation.difficultySettingMod;
                    }
                }
                return 1f;
            }
        }

        /// <summary>Absorbed rads at which radiation sickness starts in this colony.</summary>
        public static int Sickness => Mathf.RoundToInt(SicknessRads * Difficulty);

        /// <summary>What one click changes the number by.</summary>
        public static int Step => Sickness > 1000 ? 500 : 10;

        /// <summary>The number "when needed" starts at: the option's share of what makes a Duplicant sick.</summary>
        public static int Usual => Mathf.Max(Step, Mathf.RoundToInt(Options.Instance.RadPillsFrom / 100f * Sickness / Step) * Step);

        private static int Key(MinionIdentity who)
        {
            MinionAssignablesProxy proxy = who.assignableProxy?.Get();
            return proxy != null ? proxy.GetComponent<KPrefabID>().InstanceID : KPrefabID.InvalidInstanceID;
        }

        /// <summary>From how many absorbed rads a Duplicant, a world's Duplicants (<paramref name="who"/> null) or everyone (world -1) take a pill; 0 is every cycle.</summary>
        public static int From(MinionIdentity who, int world)
        {
            RadPillRules rules = RadPillRules.Instance;
            if (!On || rules == null)
            {
                return 0;
            }
            return who != null && rules.Duplicants.TryGetValue(Key(who), out int from) ? from : rules.Of(world);
        }

        private static int From(MinionIdentity who) => From(who, who.GetMyWorldId());

        public static bool HasOwn(MinionIdentity who, int world)
        {
            RadPillRules rules = RadPillRules.Instance;
            return On && rules != null && (who != null ? rules.Duplicants.ContainsKey(Key(who)) : rules.Places.ContainsKey(world));
        }

        public static void Set(MinionIdentity who, int world, int from)
        {
            if (!On || From(who, world) == from)
            {
                return;
            }
            RadPillRules rules = RadPillRules.Instance ?? SaveGame.Instance.gameObject.AddComponent<RadPillRules>();
            if (who != null)
            {
                rules.Duplicants[Key(who)] = from;
            }
            else if (world >= 0)
            {
                rules.Places[world] = from;
            }
            else
            {
                rules.Everyone = from;
            }
            Tidy(rules);
        }

        /// <summary>Drops the own number of a Duplicant or a world.</summary>
        public static void Reset(MinionIdentity who, int world)
        {
            if (HasOwn(who, world))
            {
                RadPillRules rules = RadPillRules.Instance;
                (who != null ? rules.Duplicants : rules.Places).Remove(who != null ? Key(who) : world);
                Tidy(rules);
            }
        }

        /// <summary>For the game's table, where the row of new Duplicants changes nobody who is there: they keep what they have as their own.</summary>
        private static void SetForNew(int from)
        {
            List<MinionIdentity> all = Components.LiveMinionIdentities.Items.Where(who => who != null).ToList();
            List<int> had = all.Select(who => From(who)).ToList();
            Set(null, -1, from);
            for (int i = 0; i < all.Count; i++)
            {
                Set(all[i], all[i].GetMyWorldId(), had[i]);
            }
        }

        /// <summary>A number that is the one above it is none; Duplicants that are gone are forgotten.</summary>
        private static void Tidy(RadPillRules rules)
        {
            foreach (int world in rules.Places.Keys.Where(world => rules.Places[world] == rules.Everyone).ToList())
            {
                rules.Places.Remove(world);
            }
            HashSet<int> known = new HashSet<int>(Components.MinionAssignablesProxy.Items.Where(proxy => proxy != null).Select(proxy => proxy.GetComponent<KPrefabID>().InstanceID));
            foreach (int gone in rules.Duplicants.Keys.Where(key => !known.Contains(key)).ToList())
            {
                rules.Duplicants.Remove(gone);
            }
            foreach (MinionIdentity who in Components.LiveMinionIdentities.Items)
            {
                if (who != null && rules.Duplicants.TryGetValue(Key(who), out int from) && from == rules.Of(who.GetMyWorldId()))
                {
                    rules.Duplicants.Remove(Key(who));
                }
            }
        }

        /// <summary>Puts the numbers back as they are now.</summary>
        public static System.Action Snapshot()
        {
            RadPillRules now = RadPillRules.Instance;
            int everyone = now != null ? now.Everyone : 0;
            Dictionary<int, int> places = now != null ? new Dictionary<int, int>(now.Places) : new Dictionary<int, int>();
            Dictionary<int, int> duplicants = now != null ? new Dictionary<int, int>(now.Duplicants) : new Dictionary<int, int>();
            return () =>
            {
                RadPillRules rules = RadPillRules.Instance;
                if (rules != null)
                {
                    rules.Everyone = everyone;
                    rules.Places = new Dictionary<int, int>(places);
                    rules.Duplicants = new Dictionary<int, int>(duplicants);
                }
            };
        }

        // ---- The errand ----

        private static void CanBeTakenBy_Postfix(MedicinalPillWorkable __instance, GameObject consumer, ref bool __result)
        {
            try
            {
                if (__result && On && __instance.pill.info.id == BasicRadPillConfig.ID && consumer.TryGetComponent(out MinionIdentity who))
                {
                    int from = From(who);
                    __result = from <= 0 || Db.Get().Amounts.RadiationBalance.Lookup(consumer).value >= from;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RadPills.CanBeTakenBy", e);
            }
        }

        // ---- The game's Consumables table ----

        /// <summary>The cell is the rad pill's, of a Duplicant or (<paramref name="who"/> null) of the row for new ones.</summary>
        private static bool IsCell(ConsumablesTableScreen screen, GameObject widget, out MinionIdentity who, out ConsumableInfoTableColumn column)
        {
            who = null;
            column = null;
            if (!On || !(screen.GetWidgetColumn(widget) is ConsumableInfoTableColumn info) || info.consumable_info.ConsumableId != BasicRadPillConfig.ID)
            {
                return false;
            }
            column = info;
            TableRow row = screen.GetWidgetRow(widget);
            who = row.GetIdentity() as MinionIdentity;
            return row.rowType == TableRow.RowType.Default || (row.rowType == TableRow.RowType.Minion && who != null);
        }

        private static int FromOf(MinionIdentity who) => who != null ? From(who) : From(null, -1);

        /// <summary>Every cycle, then when needed, then never.</summary>
        private static bool Click_Prefix(ConsumablesTableScreen __instance, GameObject widget_go)
        {
            try
            {
                if (!IsCell(__instance, widget_go, out MinionIdentity who, out ConsumableInfoTableColumn column)
                    || __instance.get_value_consumable_info(who, widget_go) != TableScreen.ResultValues.True)
                {
                    return true;
                }
                bool needed = FromOf(who) > 0;
                int next = needed ? 0 : Usual;
                if (who != null)
                {
                    Set(who, who.GetMyWorldId(), next);
                }
                else
                {
                    SetForNew(next);
                }
                if (needed)
                {
                    // The game's own click forbids it.
                    return true;
                }
                column.on_load_action(who, widget_go);
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("RadPills.Click", e);
                return true;
            }
        }

        private static void Load_Postfix(ConsumablesTableScreen __instance, GameObject widget_go)
        {
            try
            {
                if (IsCell(__instance, widget_go, out MinionIdentity who, out ConsumableInfoTableColumn column) && column.isRevealed && FromOf(who) > 0
                    && __instance.get_value_consumable_info(who, widget_go) == TableScreen.ResultValues.True)
                {
                    widget_go.GetComponent<MultiToggle>().ChangeState(ConditionalLook);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RadPills.Load", e);
            }
        }

        private static void Tooltip_Postfix(ConsumablesTableScreen __instance, GameObject widget_go, ToolTip tooltip)
        {
            try
            {
                if (IsCell(__instance, widget_go, out MinionIdentity who, out ConsumableInfoTableColumn column) && FromOf(who) > 0
                    && __instance.get_value_consumable_info(who, widget_go) == TableScreen.ResultValues.True)
                {
                    string pill = column.consumable_info.ConsumableName;
                    tooltip.ClearMultiStringTooltip();
                    tooltip.AddMultiStringTooltip(who != null ? string.Format(WhenNeededTooltip, who.GetProperName(), pill, FromOf(who)) : string.Format(NewWhenNeededTooltip, pill, FromOf(null)), null);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RadPills.Tooltip", e);
            }
        }
    }

    /// <summary>
    /// From how many absorbed rads Duplicants take a Basic Rad Pill, saved with the colony on the SaveGame object. Added at
    /// the first change. Do not rename or move this class: saved data is matched by its full type name.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    internal sealed class RadPillRules : KMonoBehaviour
    {
        public static RadPillRules Instance { get; private set; }

        /// <summary>0 is every cycle, as in the game.</summary>
        [Serialize]
        public int Everyone;

        /// <summary>By world id.</summary>
        [Serialize]
        public Dictionary<int, int> Places = new Dictionary<int, int>();

        /// <summary>By the number of the Duplicant's assignables proxy: it stays theirs in a rocket or a cryo pod.</summary>
        [Serialize]
        public Dictionary<int, int> Duplicants = new Dictionary<int, int>();

        private int worldRemoved = -1;

        public int Of(int world) => Places.TryGetValue(world, out int from) ? from : Everyone;

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Instance = this;
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            // The game gives the number of a rocket taken apart to the next one.
            worldRemoved = ClusterManager.Instance.Subscribe((int)GameHashes.WorldRemoved, data => Places.Remove(((Boxed<int>)data).value));
        }

        protected override void OnCleanUp()
        {
            if (ClusterManager.Instance != null)
            {
                ClusterManager.Instance.Unsubscribe(worldRemoved);
            }
            if (Instance == this)
            {
                Instance = null;
            }
            base.OnCleanUp();
        }
    }
}
