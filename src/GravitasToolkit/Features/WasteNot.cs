using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Less food lost to rot, in two independently switchable parts.
    ///
    /// 1. Eat older food first. A Duplicant's food is chosen by ClosestEdibleSensor through
    ///    FetchManager.FindEdibleFetchTarget, from the per-Duplicant pickup list built by
    ///    FetchManager.UpdatePickups. That list keeps one item per (prefab, tag set, storage priority):
    ///    the closest, then the best quality, then the FRESHEST (the comparers end with
    ///    b.freshness.CompareTo(a.freshness)). FindEdibleFetchTarget then takes the lowest
    ///    PathCost + (5 - quality) * 50, the first one on a tie, and the list is again sorted freshest
    ///    first. So among the stacks of one fridge, which all have the same path cost, the game picks the
    ///    freshest and lets the oldest rot. The "Stale" state only adds a status line and a tag; it has
    ///    no effect on the Duplicant who eats it.
    ///    The feature leaves that choice alone and then looks at the other items in the same place as
    ///    the chosen one (the same storage, or the same floor cell): same distance, same priority. Among
    ///    those of the same food quality that the Duplicant may eat and could pick up, it takes the one
    ///    with the least rot time left. Distance and quality are never traded for age.
    ///    The comparers themselves are not changed because the same per-Duplicant list also serves every
    ///    other fetch errand (storing, cooking), where the freshest-first choice is wanted.
    ///
    /// 2. Minimum freshness on Refrigerators, Ration Boxes and Mini Fridges (FoodFreshnessFilter, a
    ///    slider). Every fetch target is checked by FetchManager.IsFetchablePickup (Duplicants' fetch
    ///    preconditions, the multi-item FetchAreaChore, Auto-Sweepers); the feature rejects rotting food
    ///    under the destination's threshold there. The one path that skips that check is FetchAreaChore
    ///    gathering extra loose items of the same kind nearby; the feature removes those from its list.
    ///    Food already inside is kept; it is not dropped, so it never loops between storages.
    ///    The slider of a newly built storage starts at the value chosen in the options.
    /// </summary>
    [FeatureInfo(FeatureCategory.Storage, "building:Refrigerator", Tags = FeatureTags.SavedWithColony, Title = "Food freshness", Summary = "Duplicants eat the oldest food first, and food storages can refuse food below a chosen freshness.", IdeaBy = "Peter Han", IdeaMod = "Waste Not, Want Not", Stage = FeatureStage.Beta)]
    internal sealed class WasteNot : Feature
    {
        // Player-visible text (STRINGS.GRAVITASTOOLKIT.WASTE_NOT).
        /// <summary>The game looks the slider title up by key: the key <see cref="SliderTitle"/> gets from the string table.</summary>
        internal const string SliderTitleKey = Translations.Root + ".WASTE_NOT.SLIDER_TITLE";
        private static LocString SliderTitle = "Minimum Freshness";
        internal static LocString SliderTooltip = "Food under {0} freshness is not brought here.\n\nFood already inside stays. Food that cannot rot is always accepted.";
        internal static LocString SliderTooltipZero = "All food is brought here, whatever its freshness.\n\nRaise this to keep stale food out.";

        private static WasteNot instance;

        public WasteNot()
        {
            instance = this;
        }

        public override string Id => "WasteNot";

        public override string[] ConflictingMods => new[] { "PeterHan.NoWasteWant" };

        public override bool IsWanted(Options options) => options.WasteNotEatOldest || options.WasteNotFreshness;

        internal static bool EatOldestOn => instance != null && instance.Active && Options.Instance.WasteNotEatOldest;

        internal static bool SliderOn => instance != null && instance.Active && Options.Instance.WasteNotFreshness;

        protected override void InstallPatches()
        {
            // Spawned objects are destroyed without OnCleanUp when the colony is left.
            ForgetOnSceneLoad(FoodFreshnessFilter.ForgetAll);
            Postfix(AccessTools.Method(typeof(FetchManager), nameof(FetchManager.FindEdibleFetchTarget),
                    new[] { typeof(Storage), typeof(HashSet<Tag>), typeof(Tag[]) }),
                nameof(FindEdibleFetchTarget_Postfix), "FetchManager.FindEdibleFetchTarget");

            Postfix(AccessTools.Method(typeof(BuildingConfigManager), nameof(BuildingConfigManager.RegisterBuilding)),
                nameof(RegisterBuilding_Postfix), "BuildingConfigManager.RegisterBuilding");
            Postfix(AccessTools.Method(typeof(BuildingDef), nameof(BuildingDef.Build),
                    new[] { typeof(int), typeof(Orientation), typeof(Storage), typeof(IList<Tag>), typeof(float), typeof(bool), typeof(float) }),
                nameof(Build_Postfix), "BuildingDef.Build");
            Postfix(AccessTools.Method(typeof(FetchManager), nameof(FetchManager.IsFetchablePickup)),
                nameof(IsFetchablePickup_Postfix), "FetchManager.IsFetchablePickup");
            Postfix(AccessTools.Method(typeof(FetchAreaChore.StatesInstance), nameof(FetchAreaChore.StatesInstance.Begin)),
                nameof(FetchAreaBegin_Postfix), "FetchAreaChore.StatesInstance.Begin");
            Postfix(AccessTools.Method(typeof(SingleSliderSideScreen), nameof(SingleSliderSideScreen.SetTarget)),
                nameof(SingleSliderSetTarget_Postfix), "SingleSliderSideScreen.SetTarget");
        }

        // ---- The slider's title ------------------------------------------------------------------

        private const string SliderHeaderName = "GravitasToolkitFreshnessTitle";
        private static GameObject sliderHeaderTemplate;

        /// <summary>
        /// The details panel titles only the first side screen of a tab, and the single-slider screen has no
        /// title of its own; under the food storages' filter and capacity screens the slider would show as a
        /// bare "0 %" bar. It gets the capacity screen's title bar, cloned, while it shows this slider.
        /// </summary>
        private static void SingleSliderSetTarget_Postfix(SingleSliderSideScreen __instance, GameObject new_target)
        {
            try
            {
                bool ours = SliderOn && new_target != null && new_target.GetComponent<FoodFreshnessFilter>() != null;
                if (!ours && sliderHeaderTemplate == null)
                {
                    // No title was ever made: nothing to hide.
                    return;
                }
                Transform header = __instance.transform.Find(SliderHeaderName);
                if (!ours)
                {
                    if (header != null)
                    {
                        header.gameObject.SetActive(false);
                    }
                    return;
                }
                if (header == null)
                {
                    GameObject template = SliderHeaderTemplate();
                    if (template == null)
                    {
                        return;
                    }
                    GameObject copy = Util.KInstantiateUI(template, __instance.gameObject, force_active: true);
                    copy.name = SliderHeaderName;
                    header = copy.transform;
                    header.SetAsFirstSibling();
                    // This screen's layout sizes children to their minimum width; the bar spans the panel.
                    if (copy.TryGetComponent(out UnityEngine.UI.LayoutElement layout))
                    {
                        layout.flexibleWidth = 1f;
                    }
                    LocText label = copy.GetComponentInChildren<LocText>(true);
                    if (label != null)
                    {
                        // Otherwise it would localise itself back to the capacity screen's title when shown.
                        label.key = string.Empty;
                        label.SetText(SliderTitle);
                    }
                }
                header.gameObject.SetActive(true);
            }
            catch (Exception e)
            {
                Log.WarnOnce("WasteNot.SliderTitle", e);
            }
        }

        private static GameObject SliderHeaderTemplate()
        {
            if (sliderHeaderTemplate == null && DetailsScreen.Instance != null && DetailsScreen.Instance.sideScreens != null)
            {
                foreach (DetailsScreen.SideScreenRef entry in DetailsScreen.Instance.sideScreens)
                {
                    if (entry.screenPrefab is CapacityControlSideScreen)
                    {
                        Transform box = entry.screenPrefab.transform.Find("TitleBox");
                        sliderHeaderTemplate = box != null ? box.gameObject : null;
                        break;
                    }
                }
            }
            return sliderHeaderTemplate;
        }

        // ---- Shared ----------------------------------------------------------------------------

        /// <summary>The rot timer of an item that can rot now; false for food that cannot rot or is preserved.</summary>
        private static Rottable.Instance RottingState(Pickupable pickupable)
        {
            Rottable.Instance rot = pickupable.GetSMI<Rottable.Instance>();
            if (rot.IsNullOrStopped())
            {
                return null;
            }
            KPrefabID id = pickupable.KPrefabID;
            if (id.HasTag(GameTags.Preserved) || id.HasTag(GameTags.Dehydrated))
            {
                return null;
            }
            return rot;
        }

        /// <summary>True when the item can rot and its freshness, as the game shows it, is under the percentage.</summary>
        private static bool IsBelow(Pickupable pickupable, float percent)
        {
            Rottable.Instance rot = RottingState(pickupable);
            return rot != null && rot.RotConstitutionPercentage * 100f < percent;
        }

        // ---- 1. Eat older food first ---------------------------------------------------------------

        private static void FindEdibleFetchTarget_Postfix(Storage destination, HashSet<Tag> exclude_tags, Tag[] required_tags, ref Pickupable __result)
        {
            if (__result == null || destination == null || !EatOldestOn)
            {
                return;
            }
            try
            {
                Pickupable older = FindOlder(__result, destination, exclude_tags, required_tags);
                if (older != null)
                {
                    __result = older;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("WasteNot.FindEdibleFetchTarget", e);
            }
        }

        private struct Search
        {
            public Pickupable chosen;
            public Storage eater;
            public int eaterId;
            public HashSet<Tag> exclude;
            public Tag[] required;
            public int quality;
            public float bestRot;
            public Pickupable best;
        }

        /// <summary>The item of the same quality in the same place as the game's choice that rots soonest, or null.</summary>
        private static Pickupable FindOlder(Pickupable chosen, Storage eater, HashSet<Tag> exclude, Tag[] required)
        {
            // Dehydrated meals are eaten through a Food Rehydrator; leave that choice to the game.
            if (chosen.KPrefabID.HasTag(GameTags.Dehydrated))
            {
                return null;
            }
            Edible edible = chosen.GetComponent<Edible>();
            KPrefabID eaterId = eater.GetComponent<KPrefabID>();
            if (edible == null || eaterId == null)
            {
                return null;
            }
            Rottable.Instance rot = RottingState(chosen);
            var search = new Search
            {
                chosen = chosen,
                eater = eater,
                eaterId = eaterId.InstanceID,
                exclude = exclude,
                required = required,
                quality = edible.GetQuality(),
                // Food that cannot rot counts as never rotting, so rotting food of its quality goes first.
                bestRot = rot != null ? rot.RotValue : float.MaxValue,
            };
            Storage storage = chosen.storage;
            if (storage != null)
            {
                List<GameObject> items = storage.items;
                for (int i = 0; i < items.Count; i++)
                {
                    GameObject item = items[i];
                    if (item != null)
                    {
                        Consider(ref search, item.GetComponent<Pickupable>());
                    }
                }
            }
            else if (chosen.objectLayerListItem != null)
            {
                // Loose items on the same cell share its path cost.
                for (ObjectLayerListItem entry = chosen.objectLayerListItem.previousItem; entry != null; entry = entry.previousItem)
                {
                    Consider(ref search, entry.pickupable);
                }
                for (ObjectLayerListItem entry = chosen.objectLayerListItem.nextItem; entry != null; entry = entry.nextItem)
                {
                    Consider(ref search, entry.pickupable);
                }
            }
            return search.best;
        }

        private static void Consider(ref Search search, Pickupable candidate)
        {
            if (candidate == null || candidate == search.chosen || candidate.storage != search.chosen.storage)
            {
                return;
            }
            Rottable.Instance rot = RottingState(candidate);
            if (rot == null || rot.RotValue >= search.bestRot)
            {
                return;
            }
            KPrefabID id = candidate.KPrefabID;
            Edible edible = candidate.GetComponent<Edible>();
            if (edible == null || edible.GetQuality() != search.quality || id.HasTag(GameTags.Dehydrated))
            {
                return;
            }
            // The game's own tests for this Duplicant: allowed foods, reservations, priority, reachability.
            if (!FetchManager.IsFetchablePickup_Exclude(id, candidate.storage, candidate.UnreservedFetchAmount,
                    search.exclude, search.required, search.eater)
                || !candidate.CouldBePickedUpByMinion(search.eaterId)
                || (candidate.fetchable_monitor != null && !candidate.fetchable_monitor.IsFetchable()))
            {
                return;
            }
            search.bestRot = rot.RotValue;
            search.best = candidate;
        }

        // ---- 2. Minimum freshness ------------------------------------------------------------------

        /// <summary>Food storage prefabs, recorded as they are registered.</summary>
        private static readonly List<Tag> foodPrefabs = new List<Tag>();

        private static void AddFilter(GameObject go)
        {
            go.AddOrGet<FoodFreshnessFilter>();
        }

        // The slider goes on food storages only while it is on; off, only storages loaded with a saved setting keep it
        // (hidden, ignored). Turned on later, the slider is added to the prefabs and the storages already built.
        protected override void OnActiveChanged()
        {
            AttachSliders();
        }

        public override void OnOptionsChanged()
        {
            AttachSliders();
        }

        private static void AttachSliders()
        {
            if (SliderOn)
            {
                PrefabComponents.Attach(foodPrefabs, AddFilter);
            }
        }

        private static void RegisterBuilding_Postfix(BuildingConfigManager __instance, IBuildingConfig config)
        {
            try
            {
                if (config == null || !__instance.configTable.TryGetValue(config, out BuildingDef def)
                    || def == null || def.BuildingComplete == null)
                {
                    return;
                }
                GameObject go = def.BuildingComplete;
                // Refrigerator and Mini Fridge (Aquatic Planet Pack) carry Refrigerator; the Ration Box its own class.
                if ((go.GetComponent<Refrigerator>() != null || go.GetComponent<RationBox>() != null)
                    && go.GetComponent<Storage>() != null)
                {
                    foodPrefabs.Add(go.PrefabID());
                    PrefabComponents.KeepIfSaved<FoodFreshnessFilter>(go);
                    if (SliderOn)
                    {
                        AddFilter(go);
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("WasteNot.RegisterBuilding", e);
            }
        }

        // Build makes every new building and no loaded one. Copy Settings arrives later and replaces the value.
        private static void Build_Postfix(GameObject __result)
        {
            try
            {
                float percent = Options.Instance.WasteNotFreshnessStart;
                if (percent > 0f && SliderOn && __result != null && __result.TryGetComponent(out FoodFreshnessFilter filter))
                {
                    filter.SetSliderValue(percent, 0);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("WasteNot.Build", e);
            }
        }

        // Called for every candidate of every fetch errand: return at once unless a storage has a threshold.
        private static void IsFetchablePickup_Postfix(Pickupable pickup, FetchChore chore, ref bool __result)
        {
            if (!__result || FoodFreshnessFilter.LimitedCount == 0 || chore == null)
            {
                return;
            }
            try
            {
                // Not the destination argument: the fetch precondition passes the Duplicant's own storage there.
                if (SliderOn && FoodFreshnessFilter.TryGetMinimum(chore.destination, out float percent) && IsBelow(pickup, percent))
                {
                    __result = false;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("WasteNot.IsFetchablePickup", e);
            }
        }

        // The extra loose items a fetch gathers around its first one are only checked against the errand's
        // tags, not with IsFetchablePickup; drop those under the strictest threshold among the deliveries.
        private static void FetchAreaBegin_Postfix(FetchAreaChore.StatesInstance __instance)
        {
            if (FoodFreshnessFilter.LimitedCount == 0 || !SliderOn)
            {
                return;
            }
            try
            {
                float percent = 0f;
                foreach (FetchAreaChore.StatesInstance.Delivery delivery in __instance.deliveries)
                {
                    if (FoodFreshnessFilter.TryGetMinimum(delivery.destination, out float minimum) && minimum > percent)
                    {
                        percent = minimum;
                    }
                }
                if (percent <= 0f)
                {
                    return;
                }
                List<Pickupable> fetchables = __instance.fetchables;
                // Index 0 is the errand's own target, already checked.
                for (int i = fetchables.Count - 1; i >= 1; i--)
                {
                    Pickupable item = fetchables[i];
                    if (item != null && IsBelow(item, percent))
                    {
                        fetchables.RemoveAt(i);
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("WasteNot.FetchAreaBegin", e);
            }
        }
    }
}
