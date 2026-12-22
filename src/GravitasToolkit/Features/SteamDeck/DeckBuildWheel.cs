using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using GravitasToolkit.Features.SteamDeck.Hud;
using UnityEngine;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// Y hold (or a tap with a tool or a building in hand): the game's build categories, every one in its place (locked
    /// ones greyed, so nothing moves after research); a category opens its ring of up to eight buildings (seven and More
    /// when it has more). Y searches by name on Steam's keyboard (nothing typed: the last eight buildings). L1 / R1 step the
    /// construction priority. With a tool or a building in hand the centre is the last building (placing: the one before),
    /// taken with A. A pick puts the building in hand as the build menu does.
    /// </summary>
    internal sealed class BuildWheel : WheelMode
    {
        private const float CategoryRadius = 222f;
        private const float SearchRadius = 170f;
        private const int RingMax = 8;
        private const int TopPriority = 10;
        private const int DefaultPriority = 5;

        private enum Ring
        {
            Categories,
            Category,
            Search,
        }

        private readonly BuildingDef centre;
        private Ring ring;
        private int entryIndex;
        private int page;
        private readonly List<BuildingDef> shown = new List<BuildingDef>();
        private readonly List<BuildingDef> results = new List<BuildingDef>();
        private string query = string.Empty;
        private Ring searchFrom;
        private int searchFromHot;

        /// <summary>Test entry: the text Steam's keyboard would give.</summary>
        internal static string KeyboardOverride { get; set; }

        public BuildWheel(global::Action opener, bool tapped)
            : base(opener, "Build", tapped)
        {
            centre = CentreBuilding();
            ring = Ring.Categories;
            GoTo(0, -1);
        }

        /// <summary>Placing: the building before the one in hand; a tool in hand: the last building; else none.</summary>
        private static BuildingDef CentreBuilding()
        {
            if (DeckHud.BuildingInHand)
            {
                return DeckWheels.LastShown(DeckHud.DefInHand);
            }
            return DeckHud.ToolInHand != null ? DeckWheels.LastShown() : null;
        }

        protected override bool HasCentre => centre != null && ring == Ring.Categories;


        protected override void Centre()
        {
            Take(centre);
        }

        private static List<PlanScreen.ToggleEntry> Entries => PlanScreen.Instance.toggleEntries;

        protected override void Fill(int level, int hot)
        {
            switch (ring)
            {
                case Ring.Categories:
                    Show(Categories(), CategoryRadius, hot == -2 ? entryIndex : hot);
                    break;
                case Ring.Category:
                    Show(CategoryPage(), 0f, hot);
                    break;
                default:
                    Show(SearchResults(), SearchRadius, hot);
                    break;
            }
        }

        private List<WheelItem> Categories()
        {
            PlanScreen plan = PlanScreen.Instance;
            List<WheelItem> items = new List<WheelItem>();
            for (int i = 0; i < Entries.Count; i++)
            {
                PlanScreen.ToggleEntry entry = Entries[i];
                int count = 0;
                foreach (BuildingDef def in DeckWheels.Buildings(entry))
                {
                    if (DeckWheels.Shown(def))
                    {
                        count++;
                    }
                }
                bool locked = plan.CategoryInteractive.TryGetValue(entry.toggleInfo, out bool interactive) && !interactive;
                items.Add(new WheelItem
                {
                    Icon = PlanScreen.IconNameMap.TryGetValue(entry.planCategory, out string icon) ? Assets.GetSprite(icon) : null,
                    Name = UiText.Plain(entry.toggleInfo.text),
                    Locked = locked || count == 0,
                    Id = i,
                });
            }
            return items;
        }

        /// <summary>The category's buildings on this page: up to eight, or seven and More when more follow.</summary>
        private List<WheelItem> CategoryPage()
        {
            int start = page * (RingMax - 1);
            int left = shown.Count - start;
            bool more = left > RingMax;
            int take = more ? RingMax - 1 : left;
            List<WheelItem> items = new List<WheelItem>();
            for (int i = 0; i < take; i++)
            {
                items.Add(BuildingItem(shown[start + i]));
            }
            if (more)
            {
                items.Add(new WheelItem
                {
                    Icon = Assets.GetSprite("arrow_forward"),
                    Name = DeckText.MORE,
                    Sub = string.Format(DeckText.MORE_COUNT, left - take),
                    Id = "more",
                });
            }
            return items;
        }

        private WheelItem BuildingItem(BuildingDef def)
        {
            PlanScreen.RequirementsState state = Game.Instance.SandboxModeActive || DebugHandler.InstantBuildMode
                ? PlanScreen.RequirementsState.Complete
                : PlanScreen.Instance.GetBuildableState(def);
            return new WheelItem
            {
                Icon = DeckWheels.BuildingSprite(def),
                Name = UiText.Plain(def.Name),
                Sub = StateText(def, state),
                Locked = state == PlanScreen.RequirementsState.Tech,
                Dimmed = state != PlanScreen.RequirementsState.Complete && state != PlanScreen.RequirementsState.Tech,
                Id = def,
                Choose = () => Take(def),
            };
        }

        private static string StateText(BuildingDef def, PlanScreen.RequirementsState state)
        {
            switch (state)
            {
                case PlanScreen.RequirementsState.Tech:
                    Tech tech = Db.Get().Techs.TryGetTechForTechItem(def.PrefabID);
                    return tech != null ? string.Format(STRINGS.UI.PRODUCTINFO_REQUIRESRESEARCHDESC, tech.Name) : (string)DeckText.NEEDS_RESEARCH;
                case PlanScreen.RequirementsState.Materials:
                    return DeckText.NO_MATERIALS;
                case PlanScreen.RequirementsState.UniquePerWorld:
                case PlanScreen.RequirementsState.TelepadBuilt:
                    return UiText.Plain(STRINGS.UI.PRODUCTINFO_UNIQUE_PER_WORLD);
                case PlanScreen.RequirementsState.RocketInteriorOnly:
                    return STRINGS.UI.PRODUCTINFO_ROCKET_INTERIOR;
                case PlanScreen.RequirementsState.RocketInteriorForbidden:
                    return STRINGS.UI.PRODUCTINFO_ROCKET_NOT_INTERIOR;
                default:
                    return null;
            }
        }

        protected override bool Enter(WheelItem item)
        {
            if (item.Id is int index && ring == Ring.Categories)
            {
                entryIndex = index;
                shown.Clear();
                foreach (BuildingDef def in DeckWheels.Buildings(Entries[index]))
                {
                    if (DeckWheels.Shown(def))
                    {
                        shown.Add(def);
                    }
                }
                page = 0;
                ring = Ring.Category;
                GoTo(1, 0);
                return true;
            }
            if (item.Id is string more && more == "more")
            {
                page++;
                GoTo(1, 0);
                return true;
            }
            return false;
        }

        protected override bool StepBack()
        {
            switch (ring)
            {
                case Ring.Search:
                    ring = searchFrom;
                    GoTo(ring == Ring.Categories ? 0 : 1, searchFromHot);
                    return true;
                case Ring.Category when page > 0:
                    page--;
                    GoTo(1, RingMax - 1);
                    return true;
                case Ring.Category:
                    ring = Ring.Categories;
                    GoTo(0, -2);
                    return true;
                default:
                    return false;
            }
        }

        // ---- Search ----

        protected override void OnY(WheelItem aimed)
        {
            if (ring != Ring.Search)
            {
                searchFrom = ring;
                searchFromHot = View.Hot;
                query = string.Empty;
                ring = Ring.Search;
                GoTo(2, -1);
            }
            Ask();
        }

        private void Ask()
        {
            if (KeyboardOverride != null)
            {
                Typed(KeyboardOverride);
                return;
            }
            DeckKeyboard.Ask(DeckText.SEARCH_TYPE, query, Typed);
        }

        private void Typed(string text)
        {
            if (DeckInput.Mode != this || ring != Ring.Search)
            {
                return;
            }
            query = (text ?? string.Empty).Trim();
            GoTo(2, 0);
        }

        /// <summary>Up to eight buildings whose name holds the query (the start of the name first, then a word's start), researched or not; nothing typed: the last eight.</summary>
        private List<WheelItem> SearchResults()
        {
            results.Clear();
            if (query.Length == 0)
            {
                foreach (BuildingDef def in DeckWheels.Recent)
                {
                    if (DeckWheels.Shown(def))
                    {
                        results.Add(def);
                    }
                }
            }
            else
            {
                List<KeyValuePair<int, BuildingDef>> ranked = new List<KeyValuePair<int, BuildingDef>>();
                HashSet<BuildingDef> seen = new HashSet<BuildingDef>();
                foreach (PlanScreen.ToggleEntry entry in Entries)
                {
                    foreach (BuildingDef def in DeckWheels.Buildings(entry))
                    {
                        if (!seen.Add(def) || !def.ShouldShowInBuildMenu() || !def.IsAvailable()
                            || PlanScreen.Instance.GetBuildableState(def) == PlanScreen.RequirementsState.Invalid)
                        {
                            continue;
                        }
                        string name = UiText.Plain(def.Name);
                        int at = name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase);
                        if (at < 0)
                        {
                            continue;
                        }
                        int rank = at == 0 ? 0 : name[at - 1] == ' ' ? 1 : 2;
                        ranked.Add(new KeyValuePair<int, BuildingDef>(rank * 1000 + name.Length, def));
                    }
                }
                ranked.Sort((a, b) => a.Key.CompareTo(b.Key));
                foreach (KeyValuePair<int, BuildingDef> pair in ranked)
                {
                    results.Add(pair.Value);
                }
            }
            if (results.Count > RingMax)
            {
                results.RemoveRange(RingMax, results.Count - RingMax);
            }
            List<WheelItem> items = new List<WheelItem>(results.Count);
            foreach (BuildingDef def in results)
            {
                items.Add(BuildingItem(def));
            }
            return items;
        }

        // ---- The hub ----

        protected override WheelHub Hub(WheelItem aimed)
        {
            WheelHub hub = new WheelHub
            {
                Tap = PriorityText(),
                TapKeys = new[] { global::Action.ZoomOut, global::Action.ZoomIn },
            };
            global::Action[] searchKey = { global::Action.BuildingCancel };
            switch (ring)
            {
                case Ring.Categories:
                    hub.Crumb = DeckText.HOLD_BUILD;
                    break;
                case Ring.Category:
                    string category = UiText.Plain(Entries[entryIndex].toggleInfo.text);
                    hub.Crumb = string.Format(DeckText.CRUMB, (string)DeckText.HOLD_BUILD, category);
                    if (page > 0)
                    {
                        hub.Crumb = string.Format(DeckText.CRUMB, hub.Crumb, (string)DeckText.MORE);
                    }
                    break;
                default:
                    hub.Crumb = query.Length == 0 ? (string)DeckText.RECENT : "\"" + query + "\"";
                    break;
            }
            if (aimed == null)
            {
                if (ring == Ring.Search)
                {
                    hub.Big = query.Length == 0 ? (string)DeckText.LAST_EIGHT : results.Count == 0 ? (string)DeckText.NO_MATCH : string.Empty;
                    hub.Sub = DeckText.SEARCH;
                    hub.SubKeys = searchKey;
                    return hub;
                }
                if (HasCentre)
                {
                    hub.Icon = DeckWheels.BuildingSprite(centre);
                    hub.Big = UiText.Plain(centre.Name);
                    return hub;
                }
                hub.Big = DeckText.PICK_CATEGORY;
                hub.Sub = DeckText.SEARCH;
                hub.SubKeys = searchKey;
                return hub;
            }
            hub.Big = aimed.Name;
            if (ring == Ring.Search)
            {
                hub.Sub = string.Format(DeckText.RESULT_OF, View.Hot + 1, results.Count);
                if (!string.IsNullOrEmpty(aimed.Sub))
                {
                    hub.Sub = aimed.Sub;
                }
                return hub;
            }
            hub.Sub = aimed.Locked && ring == Ring.Categories ? (string)DeckText.NEEDS_RESEARCH : aimed.Sub;
            return hub;
        }

        // ---- Construction priority ----

        private static PriorityScreen PriorityScreen
        {
            get
            {
                ProductInfoScreen info = PlanScreen.Instance.ProductInfoScreen;
                return info != null && info.materialSelectionPanel != null ? info.materialSelectionPanel.PriorityScreen : null;
            }
        }

        /// <summary>The build menu's priority: 1 to 9, or 10 for Top Priority.</summary>
        private static int Priority()
        {
            PriorityScreen screen = PriorityScreen;
            if (screen == null)
            {
                return DefaultPriority;
            }
            PrioritySetting setting = screen.GetLastSelectedPriority();
            if (setting.priority_class == PriorityScreen.PriorityClass.topPriority)
            {
                return TopPriority;
            }
            return setting.priority_class == PriorityScreen.PriorityClass.basic && setting.priority_value >= 1 ? setting.priority_value : DefaultPriority;
        }

        private static string PriorityText()
        {
            int value = Priority();
            return value == TopPriority ? (string)DeckText.TOP_PRIORITY : string.Format(DeckText.PRIORITY, value);
        }

        protected override void Alt(bool up)
        {
            PriorityScreen screen = PriorityScreen;
            int value = Priority() + (up ? 1 : -1);
            if (screen == null || value < 1 || value > TopPriority)
            {
                AtEnd();
                return;
            }
            screen.SetScreenPriority(value == TopPriority
                ? new PrioritySetting(PriorityScreen.PriorityClass.topPriority, 1)
                : new PrioritySetting(PriorityScreen.PriorityClass.basic, value), play_sound: true);
            if (value == 1 || value == TopPriority)
            {
                AtEnd();
            }
        }

        /// <summary>The overlays button's tap: the overlay swap; the wheel stays.</summary>
        protected override bool OtherButton(global::Action action, bool down)
        {
            if (action != DeckInput.OverlayButton)
            {
                return false;
            }
            if (down)
            {
                DeckOverlays.Tap();
                RefreshHub();
            }
            return true;
        }

        /// <summary>Puts the building in hand as the build menu does (the same one again: nothing changes).</summary>
        internal static void Take(BuildingDef def)
        {
            if (def == null || def == DeckHud.DefInHand)
            {
                return;
            }
            if (SelectTool.Instance != null && SelectTool.Instance.selected != null)
            {
                SelectTool.Instance.Select(null, true);
            }
            PlanScreen.Instance.CopyBuildingOrder(def, null);
            RefuseUnplaceable();
        }

        /// <summary>
        /// The game handed out its missing-resources tool (the building lacks materials and nothing lets it be planned
        /// anyway): it places nothing, so it is taken back at once, with the refusal sound.
        /// </summary>
        internal static void RefuseUnplaceable()
        {
            if (PlayerController.Instance != null && PlayerController.Instance.ActiveTool is PrebuildTool)
            {
                PlanScreen.Instance.CloseRecipe();
                SelectTool.Instance.Activate();
                DeckWheels.PlaySound("Negative");
            }
        }
    }
}
