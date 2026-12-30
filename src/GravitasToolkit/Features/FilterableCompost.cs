using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Lets the player choose kinds of items (seeds, egg shells, flowers, foods...) that are marked for
    /// compost automatically whenever a stack of them appears loose on the floor.
    ///
    /// How the game composts: an item that can be composted has a Compostable component and a twin
    /// prefab "Compost&lt;id&gt;" carrying the Compostable tag, which is what the Compost building
    /// requests. The Compost button converts a stack into its twin with EntitySplitter.Split; Cancel
    /// Compost converts it back. Polluted Dirt and Rot Piles carry the Compostable tag themselves: every Compost takes them.
    /// The base game has no automatic marking.
    ///
    /// This feature:
    ///  - keeps the chosen kinds (original prefab ids) per colony, on the SaveGame object;
    ///  - offers the choice on a compostable item (an Auto-Compost button) and as a checklist on the
    ///    Compost building's side screen;
    ///  - watches Compostable.OnSpawn (a new stack) and Compostable.OnStore (a stack dropped from a
    ///    storage or a Duplicant), and one frame later converts a chosen, unmarked stack that is still
    ///    loose, as the Compost button would. Stacks loaded from the save, stacks the player has just
    ///    cancelled, mutant seeds and stacks marked for moving are left alone.
    ///  - lets the player untick Polluted Dirt and Rot Piles, which every Compost then refuses (ManualDeliveryKG.ForbiddenTags,
    ///    nothing the game saves or uses on a Compost).
    /// Turning the option off stops the marking and the refusing; marked stacks stay marked and the choice is kept.
    /// </summary>
    [FeatureInfo(FeatureCategory.Storage, "building:Compost", Tags = FeatureTags.SavedWithColony, IdeaBy = "Sanchozz", IdeaMod = "Filterable Auto-Compost")]
    internal sealed class FilterableCompost : Feature
    {
        private const string ButtonIcon = "action_compost";
        private const float ButtonSortOrder = 1.5f;

        private static LocString AutoText = "Auto-Compost";
        private static LocString AutoTooltip = "Mark every stack of {0} for compost as soon as it is found lying on the floor, from now on. Stacks lying on the floor now are marked too.\n\nThe list is on the Compost building.";
        private static LocString StopText = "Stop Auto-Compost";
        private static LocString StopTooltip = "Stop marking {0} for compost automatically. Stacks already marked stay marked.";
        internal static LocString ListTitle = "Auto-Compost";
        internal static LocString ListHeader = "Checked items are marked for compost whenever they are found lying on the floor. Unchecked, Polluted Dirt and Rot Piles are not brought to any Compost.";
        internal static LocString ListHeaderShort = "Compost when found on the floor";
        internal static LocString ListEmpty = "No compostable items discovered yet";

        private static FilterableCompost instance;

        /// <summary>Stacks to look at once the frame that produced them is over (field initialisation, placement).</summary>
        private readonly List<Compostable> pending = new List<Compostable>();
        private readonly List<int> pendingFrame = new List<int>();
        private readonly HashSet<Compostable> pendingSet = new HashSet<Compostable>();

        /// <summary>Instance ids of stacks being loaded from the save: their OnSpawn is not a new stack.</summary>
        private readonly HashSet<int> loading = new HashSet<int>();

        /// <summary>Instance ids of stacks the player converted back with Cancel Compost, this session.</summary>
        private readonly HashSet<int> exempt = new HashSet<int>();

        private readonly List<Pickupable> scratch = new List<Pickupable>();
        private List<Tag> kinds;
        private List<Tag> always;

        /// <summary>True while Compostable.OnToggleCompost runs, so the stack it makes can be exempted.</summary>
        private bool playerToggling;

        public FilterableCompost()
        {
            instance = this;
        }

        public override string Id => "FilterableCompost";

        public override string[] ConflictingMods => new[] { "Sanchozz.ONIMods.AutoComposter" };

        public override bool IsWanted(Options options) => options.FilterableCompost;

        protected override void InstallPatches()
        {
            PrefabComponents.KeepOnSaveGame<FilterableCompostData>();
            Postfix(AccessTools.Method(typeof(SaveGame), nameof(SaveGame.OnPrefabInit)),
                nameof(SaveGame_OnPrefabInit_Postfix), "SaveGame.OnPrefabInit");
            Postfix(AccessTools.Method(typeof(Compostable), nameof(Compostable.OnSpawn)),
                nameof(Compostable_OnSpawn_Postfix), "Compostable.OnSpawn");
            Postfix(AccessTools.Method(typeof(Compostable), nameof(Compostable.OnDeserializedMethod)),
                nameof(Compostable_OnDeserialized_Postfix), "Compostable.OnDeserializedMethod");
            Postfix(AccessTools.Method(typeof(Compostable), nameof(Compostable.OnStore)),
                nameof(Compostable_OnStore_Postfix), "Compostable.OnStore");
            Prefix(AccessTools.Method(typeof(Compostable), nameof(Compostable.OnToggleCompost)),
                nameof(OnToggleCompost_Prefix), "Compostable.OnToggleCompost");
            Finalizer(AccessTools.Method(typeof(Compostable), nameof(Compostable.OnToggleCompost)),
                nameof(OnToggleCompost_Finalizer), "Compostable.OnToggleCompost");
            Postfix(AccessTools.Method(typeof(EntitySplitter), nameof(EntitySplitter.Split)),
                nameof(Split_Postfix), "EntitySplitter.Split");
            Postfix(AccessTools.Method(typeof(Compostable), nameof(Compostable.OnRefreshUserMenu)),
                nameof(OnRefreshUserMenu_Postfix), "Compostable.OnRefreshUserMenu");
            Postfix(AccessTools.Method(typeof(DetailsScreen), nameof(DetailsScreen.OnPrefabInit)),
                nameof(DetailsScreen_OnPrefabInit_Postfix), "DetailsScreen.OnPrefabInit");
            Postfix(AccessTools.Method(typeof(Compost), nameof(Compost.OnSpawn)),
                nameof(Compost_OnSpawn_Postfix), "Compost.OnSpawn");
            Ticker.Update += OnFrame;
        }

        // ---- The colony's choice ----------------------------------------------------------------

        internal static bool IsChosen(Tag kind)
        {
            FilterableCompostData data = FilterableCompostData.Instance;
            return data != null && (AlwaysComposted().Contains(kind) ? !data.Refuses(kind) : data.Contains(kind));
        }

        /// <summary>In the list once discovered, or when the player ticked it.</summary>
        internal static bool IsListed(Tag kind)
        {
            return DiscoveredResources.Instance != null && DiscoveredResources.Instance.IsDiscovered(kind)
                || FilterableCompostData.Instance != null && FilterableCompostData.Instance.Contains(kind);
        }

        internal static void ToggleKind(Tag kind)
        {
            FilterableCompostData data = FilterableCompostData.Instance;
            if (data == null)
            {
                return;
            }
            if (AlwaysComposted().Contains(kind))
            {
                data.SetRefused(kind, !data.Refuses(kind));
                instance.RefuseEverywhere();
                return;
            }
            bool on = !data.Contains(kind);
            data.Set(kind, on);
            if (on && instance.Active)
            {
                instance.MarkExisting(kind);
            }
        }

        /// <summary>Called when a colony's data object is created: forget the previous colony's stacks.</summary>
        internal static void OnColonyStarting()
        {
            if (instance == null)
            {
                return;
            }
            instance.pending.Clear();
            instance.pendingFrame.Clear();
            instance.pendingSet.Clear();
            instance.loading.Clear();
            instance.exempt.Clear();
        }

        /// <summary>The original (unmarked) prefab id of every compostable kind, sorted by name. Built once.</summary>
        internal static List<Tag> CompostableKinds()
        {
            if (instance.kinds == null)
            {
                var found = new List<Tag>();
                foreach (KPrefabID prefab in Assets.Prefabs)
                {
                    if (prefab == null)
                    {
                        continue;
                    }
                    Compostable compostable = prefab.GetComponent<Compostable>();
                    if (compostable != null && !compostable.isMarkedForCompost && compostable.compostPrefab != null)
                    {
                        found.Add(prefab.PrefabTag);
                    }
                }
                found.Sort((a, b) => string.Compare(a.ProperNameStripLink(), b.ProperNameStripLink(), StringComparison.CurrentCultureIgnoreCase));
                instance.kinds = found;
            }
            return instance.kinds;
        }

        // ---- Refusing ---------------------------------------------------------------------------

        private static readonly Tag[] None = Array.Empty<Tag>();

        /// <summary>Walks all buildings once, on a player's click or a toggle only.</summary>
        private void RefuseEverywhere()
        {
            foreach (BuildingComplete building in Components.BuildingCompletes.Items)
            {
                if (building != null && building.TryGetComponent(out Compost compost))
                {
                    Refuse(compost);
                }
            }
        }

        /// <summary>Setting the tags cancels a delivery on its way, so only when they change.</summary>
        private void Refuse(Compost compost)
        {
            FilterableCompostData data = FilterableCompostData.Instance;
            Tag[] refused = Active && data != null ? data.Refused.ToArray() : None;
            if (compost.TryGetComponent(out ManualDeliveryKG delivery) && !refused.SequenceEqual(delivery.ForbiddenTags ?? None))
            {
                delivery.ForbiddenTags = refused.Length > 0 ? refused : null;
            }
        }

        private static void Compost_OnSpawn_Postfix(Compost __instance)
        {
            try
            {
                if (instance.Active)
                {
                    instance.Refuse(__instance);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("FilterableCompost.Compost", e);
            }
        }

        /// <summary>What every Compost takes unasked (Polluted Dirt, Rot Piles): it carries the tag itself and is no marked twin.</summary>
        internal static List<Tag> AlwaysComposted()
        {
            return instance.always ?? (instance.always = Assets.GetPrefabsWithTag(GameTags.Compostable)
                .Where(prefab => !(prefab.TryGetComponent(out Compostable twin) && twin.originalPrefab != null && twin.originalPrefab != prefab))
                .Select(prefab => prefab.PrefabID()).OrderBy(tag => tag.ProperNameStripLink()).ToList());
        }

        internal static bool ShowsList(GameObject target)
        {
            return instance != null && instance.Active && target != null
                && FilterableCompostData.Instance != null && target.GetComponent<Compost>() != null;
        }

        /// <summary>The kind a stack belongs to: its own prefab id, or for a marked stack its unmarked twin's.</summary>
        private static Tag KindOf(Compostable compostable)
        {
            GameObject original = compostable.isMarkedForCompost ? compostable.originalPrefab : compostable.gameObject;
            KPrefabID id = original != null ? original.GetComponent<KPrefabID>() : null;
            return id != null ? id.PrefabTag : Tag.Invalid;
        }

        // ---- Marking ----------------------------------------------------------------------------

        /// <summary>Cheap test on the event path: queue a stack that may need marking.</summary>
        private void Consider(Compostable compostable)
        {
            if (!Active || compostable == null || compostable.isMarkedForCompost)
            {
                return;
            }
            FilterableCompostData data = FilterableCompostData.Instance;
            if (data == null || data.Count == 0 || pendingSet.Contains(compostable))
            {
                return;
            }
            KPrefabID id = compostable.GetComponent<KPrefabID>();
            if (id == null || !data.Contains(id.PrefabTag) || exempt.Contains(compostable.GetInstanceID()))
            {
                return;
            }
            pending.Add(compostable);
            pendingFrame.Add(Time.frameCount);
            pendingSet.Add(compostable);
        }

        private void OnFrame()
        {
            if (pending.Count == 0)
            {
                return;
            }
            int now = Time.frameCount;
            int done = 0;
            while (done < pending.Count && pendingFrame[done] < now)
            {
                Compostable compostable = pending[done];
                done++;
                if (compostable == null)
                {
                    continue;
                }
                pendingSet.Remove(compostable);
                if (Active && IsChosen(KindOf(compostable)) && !exempt.Contains(compostable.GetInstanceID()))
                {
                    TryMark(compostable);
                }
            }
            if (done > 0)
            {
                pending.RemoveRange(0, done);
                pendingFrame.RemoveRange(0, done);
                if (pending.Count == 0)
                {
                    // Destroyed entries were skipped above and may still be keys here.
                    pendingSet.Clear();
                }
            }
        }

        /// <summary>Converts a loose, unmarked stack into its compost twin, as the Compost button does (without selecting it).</summary>
        private static Pickupable TryMark(Compostable compostable)
        {
            if (compostable.isMarkedForCompost || compostable.compostPrefab == null)
            {
                return null;
            }
            Pickupable pickupable = compostable.GetComponent<Pickupable>();
            if (pickupable == null || pickupable.storage != null || pickupable.TotalAmount <= 0f)
            {
                return null;
            }
            KPrefabID id = compostable.GetComponent<KPrefabID>();
            if (id == null || id.HasTag(GameTags.Stored) || id.HasTag(GameTags.MarkedForMove))
            {
                return null;
            }
            // A mutant seed is worth more than its compost; the player can still mark it by hand.
            MutantPlant mutant = compostable.GetComponent<MutantPlant>();
            if (mutant != null && !mutant.IsOriginal)
            {
                return null;
            }
            return EntitySplitter.Split(pickupable, pickupable.TotalAmount, compostable.compostPrefab);
        }

        /// <summary>
        /// Marks the loose stacks that already exist, on every world: of one kind, or of every chosen kind when
        /// kind is invalid. Walks all pickupables once, on a player's click or a toggle only. (A world's
        /// inventory is not enough: it lists only stacks a Duplicant can reach, and most loose stacks of a
        /// large colony are not in it.)
        /// </summary>
        private void MarkExisting(Tag kind)
        {
            FilterableCompostData data = FilterableCompostData.Instance;
            if (data == null)
            {
                return;
            }
            scratch.Clear();
            foreach (Pickupable pickupable in Components.Pickupables.Items)
            {
                if (pickupable != null && pickupable.storage == null)
                {
                    Tag id = pickupable.KPrefabID != null ? pickupable.KPrefabID.PrefabTag : Tag.Invalid;
                    if (kind.IsValid ? id == kind : data.Contains(id))
                    {
                        scratch.Add(pickupable);
                    }
                }
            }
            // Converting a stack edits the list of pickupables, so it is walked from a copy.
            foreach (Pickupable pickupable in scratch)
            {
                if (pickupable != null)
                {
                    Compostable compostable = pickupable.GetComponent<Compostable>();
                    if (compostable != null && !exempt.Contains(compostable.GetInstanceID()))
                    {
                        TryMark(compostable);
                    }
                }
            }
            scratch.Clear();
        }

        protected override void OnActiveChanged()
        {
            if (!Active)
            {
                pending.Clear();
                pendingFrame.Clear();
                pendingSet.Clear();
                RefuseEverywhere();
                return;
            }
            if (SaveGame.Instance != null)
            {
                SaveGame.Instance.gameObject.AddOrGet<FilterableCompostData>();
            }
            RefuseEverywhere();
            // Stacks that appeared while the option was off.
            FilterableCompostData data = FilterableCompostData.Instance;
            if (data != null && data.Count != 0 && Game.Instance != null)
            {
                MarkExisting(Tag.Invalid);
            }
        }

        // ---- Patches ----------------------------------------------------------------------------

        private static void SaveGame_OnPrefabInit_Postfix(SaveGame __instance)
        {
            try
            {
                // Only while the option is on; off, a colony keeps it only if its save has it (KeepOnSaveGame).
                if (instance.Active)
                {
                    __instance.gameObject.AddOrGet<FilterableCompostData>();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("FilterableCompost.SaveGame", e);
            }
        }

        private static void Compostable_OnDeserialized_Postfix(Compostable __instance)
        {
            try
            {
                if (instance.Active && !__instance.isMarkedForCompost)
                {
                    instance.loading.Add(__instance.GetInstanceID());
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("FilterableCompost.OnDeserialized", e);
            }
        }

        private static void Compostable_OnSpawn_Postfix(Compostable __instance)
        {
            try
            {
                if (instance.loading.Count != 0 && instance.loading.Remove(__instance.GetInstanceID()))
                {
                    return;
                }
                instance.Consider(__instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("FilterableCompost.OnSpawn", e);
            }
        }

        // Raised when a stack is stored and when it is dropped back into the world.
        private static void Compostable_OnStore_Postfix(Compostable __instance)
        {
            try
            {
                instance.Consider(__instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("FilterableCompost.OnStore", e);
            }
        }

        private static void OnToggleCompost_Prefix(Compostable __instance)
        {
            instance.playerToggling = __instance != null && __instance.isMarkedForCompost;
        }

        private static Exception OnToggleCompost_Finalizer(Exception __exception)
        {
            instance.playerToggling = false;
            return __exception;
        }

        // The stack made by Cancel Compost must not be marked again straight away.
        private static void Split_Postfix(Pickupable __result)
        {
            if (!instance.playerToggling)
            {
                return;
            }
            try
            {
                if (__result != null)
                {
                    Compostable compostable = __result.GetComponent<Compostable>();
                    if (compostable != null)
                    {
                        instance.exempt.Add(compostable.GetInstanceID());
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("FilterableCompost.Split", e);
            }
        }

        private static void OnRefreshUserMenu_Postfix(Compostable __instance)
        {
            try
            {
                if (instance.Active && __instance != null && FilterableCompostData.Instance != null && Game.Instance != null)
                {
                    instance.AddButton(__instance);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("FilterableCompost.UserMenu", e);
            }
        }

        private void AddButton(Compostable compostable)
        {
            Tag kind = KindOf(compostable);
            if (!kind.IsValid)
            {
                return;
            }
            bool chosen = IsChosen(kind);
            string name = kind.ProperNameStripLink();
            GameObject go = compostable.gameObject;
            Game.Instance.userMenu.AddButton(go, new KIconButtonMenu.ButtonInfo(
                ButtonIcon,
                chosen ? StopText : AutoText,
                () => OnButton(kind, go),
                tooltipText: string.Format(chosen ? StopTooltip : AutoTooltip, name)), ButtonSortOrder);
        }

        private static void OnButton(Tag kind, GameObject selected)
        {
            try
            {
                // Convert the selected stack first, so the selection can follow it to its compost twin.
                Compostable compostable = selected != null ? selected.GetComponent<Compostable>() : null;
                bool turningOn = !IsChosen(kind);
                Pickupable converted = compostable != null && turningOn && instance.Active ? TryMark(compostable) : null;
                ToggleKind(kind);
                if (converted != null && SelectTool.Instance != null)
                {
                    // Keep the player on the stack, as the Compost button does.
                    SelectTool.Instance.SelectNextFrame(converted.GetComponent<KSelectable>(), skipSound: true);
                }
                else if (selected != null && Game.Instance != null)
                {
                    Game.Instance.userMenu.Refresh(selected);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("FilterableCompost.Button", e);
            }
        }

        private static void DetailsScreen_OnPrefabInit_Postfix(DetailsScreen __instance)
        {
            try
            {
                FilterableCompostSideScreen.AddTo(__instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("FilterableCompost.DetailsScreen", e);
            }
        }
    }
}
