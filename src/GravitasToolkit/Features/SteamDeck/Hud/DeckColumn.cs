using System.Collections.Generic;
using GravitasToolkit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.SteamDeck.Hud
{
    /// <summary>
    /// The column on the right: the asteroid in view (its name, a dot when a diagnostic warns), its diagnostics other than
    /// the two the bar shows (Food, Max Stress), at most four, and five of its pinned resources, the one running out
    /// soonest first, then "+n more" (R5 opens the colony panel). Only the name while a building is in hand; gone while
    /// something is selected, a screen or the colony panel is open. Read once a second, ranked at most every 30 s.
    /// </summary>
    internal static class DeckColumn
    {
        private const float Right = 6f;
        private const float Top = 46f;
        private const float Width = 250f;
        private const float Gap = 8f;
        private const int MaxDiagnostics = 4;
        private const int MaxPins = 5;
        private const float PinRow = 25f;
        private const float RankSeconds = 30f;

        private static RectTransform layer;
        private static CanvasGroup group;
        private static RectTransform chip, diagPlate, pinPlate;
        private static Image worldIcon, warnDot;
        private static LocText worldName;
        private static readonly DiagCell[] cells = new DiagCell[MaxDiagnostics];
        private static readonly PinRowView[] pins = new PinRowView[MaxPins];
        private static LocText moreText;
        private static RectTransform moreRow;
        private static GlyphBadge moreBadge;

        private static float nextRefresh, nextRank;
        private static int shownWorld = -1;
        private static bool shownShrunk, shownHidden;
        private static readonly List<Tag> ranked = new List<Tag>();
        private static readonly List<ColonyDiagnostic> diagnostics = new List<ColonyDiagnostic>();
        private static readonly Dictionary<Tag, ResourceTracker> trackers = new Dictionary<Tag, ResourceTracker>();

        private sealed class DiagCell
        {
            public RectTransform Rect;
            public Image Icon, Dot;
            public LocText Value, Name;
        }

        private sealed class PinRowView
        {
            public RectTransform Rect;
            public Image Icon;
            public LocText Name, Amount, Unit, Runway;
        }

        internal static void Build(RectTransform root)
        {
            layer = DeckLook.BoxRight(root, "Column", Right, Top, Width, 600f);
            group = layer.gameObject.AddComponent<CanvasGroup>();
            Button open = layer.gameObject.AddComponent<Button>();
            UiKit.Image(layer, new Color(0f, 0f, 0f, 0f), null, false);
            open.transition = Selectable.Transition.None;
            open.navigation = new Navigation { mode = Navigation.Mode.None };
            open.onClick.AddListener(() => DeckColonyPanel.Open());

            chip = DeckLook.Box(layer, "Asteroid", 0f, 0f, Width, 44f);
            DeckLook.Plate(chip, DeckLook.ColumnPlate, true);
            worldIcon = UiKit.Image(DeckLook.Box(chip, "Icon", 10f, 10f, 24f, 24f), Color.white);
            worldIcon.preserveAspect = true;
            worldName = DeckLook.Text(DeckLook.Box(chip, "Name", 41f, 11f, Width - 70f, 22f), "", true, 17, Color.white, true);
            worldName.overflowMode = TextOverflowModes.Ellipsis;
            warnDot = UiKit.Image(DeckLook.Box(chip, "Warn", Width - 19f, 17.5f, 9f, 9f), DeckLook.Amber, UiGlyphs.Dot);

            diagPlate = DeckLook.Box(layer, "Diagnostics", 0f, 52f, Width, 92f);
            DeckLook.Plate(diagPlate, DeckLook.ColumnPlate, true);
            for (int i = 0; i < MaxDiagnostics; i++)
            {
                DiagCell cell = cells[i] = new DiagCell { Rect = DeckLook.Box(diagPlate, "Cell" + i, 0f, 0f, 111f, 38f) };
                cell.Icon = UiKit.Image(DeckLook.Box(cell.Rect, "Icon", 0f, 9f, 20f, 20f), new Color(1f, 1f, 1f, 0.9f));
                cell.Icon.preserveAspect = true;
                cell.Dot = UiKit.Image(DeckLook.Box(cell.Rect, "Dot", 15f, 6f, 8f, 8f), DeckLook.Amber, UiGlyphs.Dot);
                cell.Value = DeckLook.Text(DeckLook.Box(cell.Rect, "Value", 27f, 2f, 200f, 18f), "", false, 15, Color.white, true);
                cell.Name = DeckLook.Text(DeckLook.Box(cell.Rect, "Name", 27f, 19f, 200f, 17f), "", false, 12, DeckLook.Grey);
                cell.Name.overflowMode = TextOverflowModes.Ellipsis;
            }

            pinPlate = DeckLook.Box(layer, "Pins", 0f, 150f, Width, 180f);
            DeckLook.Plate(pinPlate, DeckLook.ColumnPlate, true);
            for (int i = 0; i < MaxPins; i++)
            {
                PinRowView row = pins[i] = new PinRowView { Rect = DeckLook.Box(pinPlate, "Pin" + i, 10f, 4f + PinRow * i, Width - 20f, PinRow) };
                row.Icon = UiKit.Image(DeckLook.Box(row.Rect, "Icon", 0f, 3.5f, 18f, 18f), Color.white);
                row.Icon.preserveAspect = true;
                row.Name = DeckLook.Text(DeckLook.Box(row.Rect, "Name", 24f, 4f, 96f, 17f), "", false, 12, DeckLook.Grey3);
                row.Name.overflowMode = TextOverflowModes.Ellipsis;
                row.Amount = DeckLook.Text(DeckLook.Box(row.Rect, "Amount", 110f, 2f, 52f, 20f), "", false, 15, Color.white, true, TextAlignmentOptions.Right);
                row.Unit = DeckLook.Text(DeckLook.Box(row.Rect, "Unit", 166f, 5f, 16f, 16f), "", false, 12, DeckLook.Grey);
                row.Runway = DeckLook.Text(DeckLook.Box(row.Rect, "Runway", 182f, 4f, 48f, 17f), "", false, 13, DeckLook.Grey, false, TextAlignmentOptions.Right);
            }
            moreRow = DeckLook.Box(pinPlate, "More", 0f, 0f, Width, 44f);
            UiKit.Image(DeckLook.Box(moreRow, "Rule", 0f, 0f, Width, 1f), new Color(1f, 1f, 1f, 0.08f));
            moreText = DeckLook.Text(DeckLook.Box(moreRow, "Text", 10f, 11f, 180f, 22f), "", true, 15, DeckLook.Grey, true);
            moreBadge = DeckLook.Badge(moreRow, global::Action.ManageDiagnostics, Width - 24f, 22f, true);

            nextRefresh = nextRank = 0f;
            shownWorld = -1;
            shownHidden = false;
            shownShrunk = false;
        }

        // ---- Each frame ----

        public static void Tick()
        {
            if (layer == null)
            {
                return;
            }
            bool hidden = DeckHud.Selected || DeckHud.ScreenOpen || DeckColonyPanel.IsOpen || DeckAlerts.IsOpen;
            if (hidden != shownHidden)
            {
                shownHidden = hidden;
                group.alpha = hidden ? 0f : 1f;
                group.blocksRaycasts = !hidden;
            }
            if (hidden)
            {
                return;
            }
            bool shrunk = DeckHud.BuildingInHand;
            int world = ClusterManager.Instance != null ? ClusterManager.Instance.activeWorldId : -1;
            float now = Time.unscaledTime;
            if (shrunk != shownShrunk || world != shownWorld)
            {
                shownShrunk = shrunk;
                if (world != shownWorld)
                {
                    shownWorld = world;
                    trackers.Clear();
                    nextRank = 0f;
                }
                nextRefresh = 0f;
            }
            if (now < nextRefresh)
            {
                return;
            }
            nextRefresh = now + 1f;
            WorldContainer container = ClusterManager.Instance != null ? ClusterManager.Instance.GetWorld(world) : null;
            if (container == null)
            {
                return;
            }
            RefreshChip(container);
            diagPlate.gameObject.SetActive(!shrunk);
            pinPlate.gameObject.SetActive(!shrunk);
            if (shrunk)
            {
                return;
            }
            float y = 52f;
            if (RefreshDiagnostics(container))
            {
                diagPlate.anchoredPosition = new Vector2(0f, -y);
                y += diagPlate.sizeDelta.y + Gap;
            }
            pinPlate.anchoredPosition = new Vector2(0f, -y);
            RefreshPins(container, now);
            moreBadge.gameObject.SetActive(!DeckHud.BuildingInHand && DeckHud.ToolInHand == null);
        }

        private static void RefreshChip(WorldContainer world)
        {
            ClusterGridEntity entity = world.GetComponent<ClusterGridEntity>();
            worldIcon.sprite = entity != null ? entity.GetUISprite() : null;
            UiKit.SetText(worldName, world.GetProperName());
            ColonyDiagnosticUtility utility = ColonyDiagnosticUtility.Instance;
            bool inhabited = Components.LiveMinionIdentities.GetWorldItems(world.id).Count > 0;
            bool warns = false;
            if (utility != null && utility.worldDiagnostics.TryGetValue(world.id, out List<ColonyDiagnostic> list))
            {
                foreach (ColonyDiagnostic d in list)
                {
                    if ((inhabited || !ForDuplicants(d)) && Visible(utility, world.id, d) && Warns(d))
                    {
                        warns = true;
                        break;
                    }
                }
            }
            warnDot.enabled = warns;
        }

        /// <summary>The game shows it now (Always, or Alert only while it alerts), and it has not been muted.</summary>
        internal static bool Visible(ColonyDiagnosticUtility utility, int world, ColonyDiagnostic d)
        {
            if (utility.IsDiagnosticTutorialDisabled(d.id) || !utility.diagnosticDisplaySettings.TryGetValue(world, out Dictionary<string, ColonyDiagnosticUtility.DisplaySetting> settings)
                || !settings.TryGetValue(d.id, out ColonyDiagnosticUtility.DisplaySetting setting))
            {
                return false;
            }
            return setting == ColonyDiagnosticUtility.DisplaySetting.Always
                || setting == ColonyDiagnosticUtility.DisplaySetting.AlertOnly && Warns(d);
        }

        internal static bool Warns(ColonyDiagnostic d) => d.LatestResult.opinion < ColonyDiagnostic.DiagnosticResult.Opinion.Normal
            && d.LatestResult.opinion != ColonyDiagnostic.DiagnosticResult.Opinion.Unset;

        /// <summary>The diagnostic's name without the game's link markup (our labels draw rich text as written).</summary>
        internal static string Name(ColonyDiagnostic d) => UiText.Plain(d.name);

        /// <summary>A diagnostic or criterion message as plain text, without the game's leading indent and bullet.</summary>
        internal static string Message(string message) => UiText.Plain(message).Trim().TrimStart('•').Trim();

        /// <summary>Only meaningful with Duplicants on the asteroid.</summary>
        internal static bool ForDuplicants(ColonyDiagnostic d) => d is BreathabilityDiagnostic || d is FoodDiagnostic || d is StressDiagnostic || d is FarmDiagnostic;

        /// <summary>
        /// The value the game's diagnostics panel shows for <paramref name="d"/>, read from that panel's row (it keeps
        /// updating while shrunk), or empty when the row is not there (another asteroid).
        /// </summary>
        internal static string Value(ColonyDiagnostic d)
        {
            ColonyDiagnosticScreen screen = ColonyDiagnosticScreen.Instance;
            if (screen != null)
            {
                foreach (ColonyDiagnosticScreen.DiagnosticRow row in screen.diagnosticRows)
                {
                    if (row.diagnostic == d && row.valueLabel != null)
                    {
                        return UiText.Plain(row.valueLabel.text);
                    }
                }
            }
            return string.Empty;
        }

        private static bool RefreshDiagnostics(WorldContainer world)
        {
            ColonyDiagnosticUtility utility = ColonyDiagnosticUtility.Instance;
            diagnostics.Clear();
            bool inhabited = Components.LiveMinionIdentities.GetWorldItems(world.id).Count > 0;
            if (utility != null && utility.worldDiagnostics.TryGetValue(world.id, out List<ColonyDiagnostic> list))
            {
                foreach (ColonyDiagnostic d in list)
                {
                    if (d is FoodDiagnostic || d is StressDiagnostic || !inhabited && ForDuplicants(d) || !Visible(utility, world.id, d))
                    {
                        continue;
                    }
                    diagnostics.Add(d);
                    if (diagnostics.Count == MaxDiagnostics)
                    {
                        break;
                    }
                }
            }
            if (diagnostics.Count == 0)
            {
                diagPlate.gameObject.SetActive(false);
                return false;
            }
            // Two columns; a warning with a message takes a whole row.
            float x = 0f, y = 6f;
            for (int i = 0; i < MaxDiagnostics; i++)
            {
                DiagCell cell = cells[i];
                if (i >= diagnostics.Count)
                {
                    cell.Rect.gameObject.SetActive(false);
                    continue;
                }
                ColonyDiagnostic d = diagnostics[i];
                bool warn = Warns(d);
                string message = warn ? d.LatestResult.Message : null;
                bool wide = !string.IsNullOrEmpty(message);
                if (wide && x > 0f)
                {
                    x = 0f;
                    y += 40f;
                }
                cell.Rect.gameObject.SetActive(true);
                cell.Rect.anchoredPosition = new Vector2(10f + x, -y);
                cell.Rect.sizeDelta = new Vector2(wide ? Width - 20f : 111f, 38f);
                cell.Icon.sprite = !string.IsNullOrEmpty(d.icon) ? Assets.GetSprite(d.icon) : null;
                cell.Dot.enabled = warn;
                UiKit.SetText(cell.Value, Value(d));
                cell.Value.fontSize = wide ? 12 : 15;
                cell.Value.color = wide ? DeckLook.Grey3 : Color.white;
                UiKit.SetText(cell.Name, wide ? Message(message) : Name(d));
                cell.Name.color = wide ? DeckLook.Soft : DeckLook.Grey;
                ((RectTransform)cell.Name.transform.parent).sizeDelta = new Vector2(cell.Rect.sizeDelta.x - 27f, 17f);
                if (wide || x > 0f)
                {
                    x = 0f;
                    y += 40f;
                }
                else
                {
                    x = 120f;
                }
            }
            if (x > 0f)
            {
                y += 40f;
            }
            diagPlate.sizeDelta = new Vector2(Width, y + 4f);
            diagPlate.gameObject.SetActive(true);
            return true;
        }

        // ---- Pins ----

        private static ResourceTracker Tracker(int world, Tag tag)
        {
            if (!trackers.TryGetValue(tag, out ResourceTracker tracker))
            {
                tracker = TrackerTool.Instance != null ? TrackerTool.Instance.GetResourceStatistic(world, tag) : null;
                trackers[tag] = tracker;
            }
            return tracker;
        }

        /// <summary>Change over the last cycle (negative: falling), or 0 without history.</summary>
        internal static float PerCycle(int world, Tag tag)
        {
            ResourceTracker tracker = Tracker(world, tag);
            return tracker != null ? tracker.GetDelta(600f) : 0f;
        }

        private static void Rank(WorldInventory inventory, int world)
        {
            ranked.Clear();
            ranked.AddRange(inventory.pinnedResources);
            // Stable: equal keys keep the order pinned.
            List<KeyValuePair<float, Tag>> keyed = new List<KeyValuePair<float, Tag>>(ranked.Count);
            for (int i = 0; i < ranked.Count; i++)
            {
                Tag tag = ranked[i];
                float amount = inventory.GetAmount(tag, false);
                float delta = PerCycle(world, tag);
                float key;
                if (amount <= 0f)
                {
                    key = 3e9f;
                }
                else if (delta < 0f)
                {
                    key = amount / -delta;
                }
                else if (delta > 0f)
                {
                    key = 1e9f;
                }
                else
                {
                    key = 2e9f;
                }
                keyed.Add(new KeyValuePair<float, Tag>(key + i * 1e-3f, tag));
            }
            keyed.Sort((a, b) => a.Key.CompareTo(b.Key));
            ranked.Clear();
            foreach (KeyValuePair<float, Tag> pair in keyed)
            {
                ranked.Add(pair.Value);
            }
        }

        private static void RefreshPins(WorldContainer world, float now)
        {
            WorldInventory inventory = world.worldInventory;
            if (inventory == null)
            {
                return;
            }
            if (now >= nextRank || ranked.Count != inventory.pinnedResources.Count || !ranked.TrueForAll(inventory.pinnedResources.Contains))
            {
                nextRank = now + RankSeconds;
                Rank(inventory, world.id);
            }
            int shown = Mathf.Min(MaxPins, ranked.Count);
            for (int i = 0; i < MaxPins; i++)
            {
                PinRowView row = pins[i];
                if (i >= shown)
                {
                    row.Rect.gameObject.SetActive(false);
                    continue;
                }
                row.Rect.gameObject.SetActive(true);
                Tag tag = ranked[i];
                float amount = inventory.GetAmount(tag, false);
                Fill(row, tag, amount, PerCycle(world.id, tag));
            }
            float top = 4f + PinRow * shown;
            moreRow.anchoredPosition = new Vector2(0f, -top);
            UiKit.SetText(moreText, ranked.Count > MaxPins ? string.Format(DeckText.PINS_MORE, ranked.Count - MaxPins) : (string)DeckText.SEE_ALL);
            pinPlate.sizeDelta = new Vector2(Width, top + 44f);
        }

        private static void Fill(PinRowView row, Tag tag, float amount, float delta)
        {
            GameObject prefab = Assets.TryGetPrefab(tag);
            Tuple<Sprite, Color> icon = Def.GetUISprite(tag);
            row.Icon.sprite = icon?.first;
            row.Icon.color = icon != null ? icon.second : Color.white;
            UiKit.SetText(row.Name, tag.ProperNameStripLink());
            Amount(tag, prefab, amount, out string number, out string unit);
            UiKit.SetText(row.Amount, number);
            UiKit.SetText(row.Unit, unit);
            Color zero = new Color(DeckLook.Grey.r, DeckLook.Grey.g, DeckLook.Grey.b, 0.6f);
            row.Amount.color = amount > 0f ? Color.white : zero;
            row.Unit.color = amount > 0f ? DeckLook.Grey : zero;
            if (delta < 0f && amount > 0f)
            {
                float cycles = amount / -delta;
                UiKit.SetText(row.Runway, "▼ " + GameUtil.GetFormattedInt(Mathf.Floor(cycles)) + " " + (string)DeckText.CYCLES_SHORT);
                row.Runway.color = cycles < 5f ? DeckLook.Red : cycles < 20f ? DeckLook.Amber : DeckLook.Grey;
            }
            else
            {
                UiKit.SetText(row.Runway, delta > 0f ? "▲" : string.Empty);
                row.Runway.color = DeckLook.Grey;
            }
        }

        /// <summary>Units for counted items, pounds when the game is set to them, tonnes from 1,000 kg, else kilograms; food in the game's calories.</summary>
        internal static void Amount(Tag tag, GameObject prefab, float amount, out string number, out string unit)
        {
            KPrefabID id = prefab != null ? prefab.GetComponent<KPrefabID>() : null;
            if (HasAny(tag, id, GameTags.DisplayAsCalories))
            {
                number = GameUtil.GetFormattedCaloriesForItem(tag, amount, false);
                unit = string.Empty;
                return;
            }
            if (HasAny(tag, id, GameTags.DisplayAsUnits))
            {
                number = GameUtil.GetFormattedInt(amount);
                unit = DeckText.UNITS_SHORT;
                return;
            }
            if (GameUtil.massUnit == GameUtil.MassUnit.Pounds)
            {
                number = GameUtil.GetFormattedMass(amount, GameUtil.TimeSlice.None, GameUtil.MetricMassFormat.Kilogram, false, "#,0");
                unit = DeckText.POUNDS_SHORT;
            }
            else if (amount >= 1000f)
            {
                number = GameUtil.GetFormattedMass(amount, GameUtil.TimeSlice.None, GameUtil.MetricMassFormat.Tonne, false, "#,0.0");
                unit = DeckText.TONNES_SHORT;
            }
            else
            {
                number = GameUtil.GetFormattedMass(amount, GameUtil.TimeSlice.None, GameUtil.MetricMassFormat.Kilogram, false, "#,0.#");
                unit = DeckText.KG_SHORT;
            }
        }

        private static readonly Dictionary<KeyValuePair<Tag, TagSet>, bool> tagged = new Dictionary<KeyValuePair<Tag, TagSet>, bool>();

        /// <summary>The item, or one of its tags (its category), is in <paramref name="set"/> (cached per item).</summary>
        private static bool HasAny(Tag tag, KPrefabID id, TagSet set)
        {
            KeyValuePair<Tag, TagSet> key = new KeyValuePair<Tag, TagSet>(tag, set);
            if (!tagged.TryGetValue(key, out bool has))
            {
                has = set.Contains(tag);
                if (!has && id != null)
                {
                    foreach (Tag t in set)
                    {
                        if (id.HasTag(t))
                        {
                            has = true;
                            break;
                        }
                    }
                }
                tagged[key] = has;
            }
            return has;
        }

        /// <summary>R5 pressed: its badge swells.</summary>
        public static void Pressed(global::Action action)
        {
            if (moreBadge != null && moreBadge.Action == action)
            {
                moreBadge.Pressed();
            }
        }

        public static void Forget()
        {
            layer = null;
            group = null;
            moreBadge = null;
            ranked.Clear();
            diagnostics.Clear();
            trackers.Clear();
        }
    }
}
