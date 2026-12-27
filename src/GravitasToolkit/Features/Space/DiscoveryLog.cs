using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using PeterHan.PLib.Options;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// The discovery log: a panel in the starmap's bottom-left corner (empty in the game: the build menu is hidden there,
    /// and the starmap's details panel opens bottom right). Part of Space discoveries; shown on the starmap only.
    /// Built from the parts of the starmap's own right-hand panels (<see cref="PinnedResourcesPanel"/>: its title bar, fold
    /// arrow and rows), so it looks like them; rows are taller for fingers on the Steam Deck.
    /// - Title: explored / all of the colony's discoveries (all the kinds that are on, the hidden vault included, so the
    ///   goal never moves). Its arrow folds the log to that bar; the choice is kept in <see cref="Options"/>.
    /// - Rows: the nearest unread signal, each identified discovery with what it needs, then "Explored" and "Bonuses and
    ///   traits" counts that open their list in place (one at a time), code fragments and schematics.
    /// - A tap on a discovery's row selects its marker and moves the starmap there.
    /// Rebuilt once per second while the starmap shows; nothing per frame but a timer. A long list scrolls inside the panel.
    /// Pure display: it reveals nothing the starmap and the events do not already say.
    /// </summary>
    internal sealed class DiscoveryLog : MonoBehaviour
    {
        private const float Width = 400f;
        private const float RowHeight = 44f;
        private const float HeaderHeight = 36f;

        /// <summary>The body never grows above this share of the screen's height: a long list scrolls.</summary>
        private const float MaxBodyShare = 0.55f;

        private static DiscoveryLog instance;

        /// <summary>A list a row opens in place.</summary>
        internal enum Open
        {
            None,
            Explored,
            Collected,
        }

        internal sealed class RowSpec
        {
            public Sprite Icon;
            public Color Tint;
            public string Name;

            /// <summary>The small line under the name, or null.</summary>
            public string Line;
            public string Value;
            public int RecordId;
            public Open Expander;
            public bool Expanded;
            public bool Indent;
        }

        private sealed class RowView
        {
            public GameObject Root;
            public HorizontalLayoutGroup Layout;
            public Image Icon;
            public LayoutElement IconSize;
            public LocText Name;
            public LocText Value;
            public RectTransform Arrow;
        }

        private readonly List<RowSpec> specs = new List<RowSpec>();
        private readonly List<RowView> views = new List<RowView>();
        private static readonly List<DiscoveryRecord> sorted = new List<DiscoveryRecord>();

        private MultiToggle header;
        private LocText title;
        private GameObject body;
        private LayoutElement bodySize;
        private RectTransform content;
        private GameObject arrowPrefab;
        private Open open = Open.None;
        private float timer;

        private static bool starmapShown;
        private static bool elsewhere;
        private static Sprite signalSprite;

        // ------------------------------------------------------------------------------------------------
        // Life
        // ------------------------------------------------------------------------------------------------

        public static void OnStarmapShown(bool show)
        {
            starmapShown = show;
            Sync();
        }

        /// <summary>There is something to log in this colony.</summary>
        public static bool HasRows => SpaceDiscoveries.InColony && SpaceDiscoveriesData.Instance != null;

        /// <summary>The PC interface's starmap panel shows the log's rows (<see cref="Collect"/>): this panel stays away.</summary>
        public static bool Elsewhere
        {
            set
            {
                if (elsewhere != value)
                {
                    elsewhere = value;
                    Sync();
                }
            }
        }

        /// <summary>Shows or hides the log to match the starmap and the feature; makes it the first time.</summary>
        public static void Sync()
        {
            bool want = starmapShown && !elsewhere && HasRows;
            if (want && instance == null)
            {
                instance = Make();
            }
            if (instance == null)
            {
                return;
            }
            instance.gameObject.SetActive(want);
            if (want)
            {
                instance.Rebuild();
            }
        }

        /// <summary>The panel goes with the starmap screen when the colony is left.</summary>
        public static void Forget()
        {
            instance = null;
            starmapShown = elsewhere = false;
        }

        private void Update()
        {
            timer += Time.unscaledDeltaTime;
            if (timer >= 1f)
            {
                timer = 0f;
                Rebuild();
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Building the panel from the game's right-hand panel parts
        // ------------------------------------------------------------------------------------------------

        private static DiscoveryLog Make()
        {
            PinnedResourcesPanel pinned = PinnedResourcesPanel.Instance;
            Transform srcHeader = pinned != null ? pinned.transform.Find("Resources/HeaderLayout/Header") : null;
            if (srcHeader == null || ClusterMapScreen.Instance == null)
            {
                Log.Warn("the starmap's panel parts were not found: no discovery log");
                return null;
            }
            GameObject root = new GameObject("GravitasToolkitDiscoveryLog", typeof(RectTransform));
            root.SetActive(false);
            root.transform.SetParent(ClusterMapScreen.Instance.transform, false);
            RectTransform rt = (RectTransform)root.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
            rt.anchoredPosition = new Vector2(12f, 12f);
            rt.sizeDelta = new Vector2(Width, 0f);
            VerticalLayoutGroup stack = root.AddComponent<VerticalLayoutGroup>();
            stack.childControlHeight = stack.childControlWidth = true;
            stack.childForceExpandHeight = false;
            root.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            DiscoveryLog log = root.AddComponent<DiscoveryLog>();
            log.Build(srcHeader);
            return log;
        }

        private void Build(Transform srcHeader)
        {
            GameObject bar = Instantiate(srcHeader.gameObject, transform, false);
            bar.name = "Header";
            Transform indicator = bar.transform.Find("Indicator");
            if (indicator != null)
            {
                DestroyImmediate(indicator.gameObject);
            }
            DestroyImmediate(bar.GetComponent<ToolTip>());
            LayoutElement barSize = bar.GetComponent<LayoutElement>();
            barSize.minWidth = barSize.preferredWidth = Width;
            barSize.minHeight = barSize.preferredHeight = HeaderHeight;
            Transform arrow = bar.transform.Find("Arrow");
            LayoutElement arrowSize = arrow.GetComponent<LayoutElement>();
            arrowSize.minWidth = arrowSize.preferredWidth = arrowSize.minHeight = arrowSize.preferredHeight = HeaderHeight;
            arrowPrefab = arrow.gameObject;
            title = bar.transform.Find("Label").GetComponent<LocText>();
            title.fontSize = 18f;
            header = bar.GetComponent<MultiToggle>();
            header.onClick = ToggleFolded;

            body = new GameObject("Body", typeof(RectTransform));
            body.transform.SetParent(transform, false);
            Image backing = body.AddComponent<Image>();
            Image barBg = srcHeader.Find("BG").GetComponent<Image>();
            backing.sprite = barBg.sprite;
            backing.type = Image.Type.Sliced;
            Color c = barBg.color;
            backing.color = new Color(c.r * 0.75f, c.g * 0.75f, c.b * 0.75f, 0.97f);
            bodySize = body.AddComponent<LayoutElement>();
            bodySize.minWidth = bodySize.preferredWidth = Width;

            GameObject viewport = new GameObject("Viewport", typeof(RectTransform));
            viewport.transform.SetParent(body.transform, false);
            RectTransform vrt = (RectTransform)viewport.transform;
            vrt.anchorMin = Vector2.zero;
            vrt.anchorMax = Vector2.one;
            vrt.offsetMin = new Vector2(6f, 6f);
            vrt.offsetMax = new Vector2(-8f, -4f);
            viewport.AddComponent<RectMask2D>();

            GameObject list = new GameObject("Content", typeof(RectTransform));
            list.transform.SetParent(viewport.transform, false);
            content = (RectTransform)list.transform;
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            VerticalLayoutGroup rows = list.AddComponent<VerticalLayoutGroup>();
            rows.childControlHeight = rows.childControlWidth = true;
            rows.childForceExpandHeight = false;
            rows.childForceExpandWidth = true;
            list.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scroll = body.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = vrt;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            ApplyFolded();
        }

        private RowView NewRow()
        {
            GameObject row = Util.KInstantiateUI(PinnedResourcesPanel.Instance.linePrefab, content.gameObject, force_active: true);
            row.name = "Row";
            foreach (string part in new[] { "Pin", "NotifyPin", "NewLabel" })
            {
                Transform t = row.transform.Find(part);
                if (t != null)
                {
                    DestroyImmediate(t.gameObject);
                }
            }
            DestroyImmediate(row.GetComponent<ToolTip>());
            HierarchyReferences refs = row.GetComponent<HierarchyReferences>();
            RowView view = new RowView
            {
                Root = row,
                Layout = row.GetComponent<HorizontalLayoutGroup>(),
                Icon = refs.GetReference<Image>("Icon"),
                Name = refs.GetReference<LocText>("NameLabel"),
                Value = refs.GetReference<LocText>("ValueLabel"),
            };
            view.Layout.childAlignment = TextAnchor.MiddleLeft;
            view.Layout.spacing = 8f;
            view.Icon.preserveAspect = true;
            view.IconSize = view.Icon.GetComponent<LayoutElement>();
            view.Name.fontSize = 17f;
            view.Name.alignment = TMPro.TextAlignmentOptions.MidlineLeft;
            view.Name.lineSpacing = 4f;
            view.Name.overflowMode = TMPro.TextOverflowModes.Ellipsis;
            view.Name.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            LayoutElement nameSize = view.Name.GetComponent<LayoutElement>();
            nameSize.minWidth = nameSize.preferredWidth = Width * 0.62f;
            nameSize.minHeight = nameSize.preferredHeight = RowHeight;
            view.Value.fontSize = 17f;
            view.Value.color = Color.white;
            view.Value.alignment = TMPro.TextAlignmentOptions.MidlineRight;
            view.Value.GetComponent<LayoutElement>().ignoreLayout = true;
            RectTransform value = view.Value.rectTransform;
            value.anchorMin = new Vector2(1f, 0f);
            value.anchorMax = Vector2.one;
            value.pivot = new Vector2(1f, 0.5f);
            value.sizeDelta = new Vector2(Width * 0.4f, 0f);
            GameObject arrow = Instantiate(arrowPrefab, row.transform, false);
            arrow.GetComponent<LayoutElement>().ignoreLayout = true;
            view.Arrow = (RectTransform)arrow.transform;
            view.Arrow.anchorMin = view.Arrow.anchorMax = new Vector2(1f, 0.5f);
            view.Arrow.pivot = new Vector2(0.5f, 0.5f);
            view.Arrow.anchoredPosition = new Vector2(-15f, 0f);
            view.Arrow.sizeDelta = new Vector2(22f, 22f);
            LayoutElement size = row.GetComponent<LayoutElement>();
            size.minWidth = Width - 14f;
            size.minHeight = size.preferredHeight = RowHeight;
            int index = views.Count;
            row.GetComponent<MultiToggle>().onClick = () => Clicked(index);
            return view;
        }

        // ------------------------------------------------------------------------------------------------
        // Contents
        // ------------------------------------------------------------------------------------------------

        private void Rebuild()
        {
            try
            {
                if (!HasRows)
                {
                    gameObject.SetActive(false);
                    return;
                }
                Count(out int explored, out int all);
                title.SetText(string.Format(SpaceDiscoveriesText.LogTitleFormat, explored, all));
                if (body.activeSelf)
                {
                    Collect(specs, open);
                    Show();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceDiscoveries.LogRebuild", e);
            }
        }

        /// <summary>How many of the colony's discoveries are explored.</summary>
        internal static void Count(out int explored, out int all)
        {
            all = 0;
            explored = 0;
            foreach (DiscoveryRecord record in SpaceDiscoveriesData.Instance.Records)
            {
                if (SpaceDiscoveries.Shown(record))
                {
                    all++;
                    explored += record.State == DiscoveryState.Claimed ? 1 : 0;
                }
            }
        }

        /// <summary>The log's rows, with one list open.</summary>
        internal static void Collect(List<RowSpec> into, Open open)
        {
            into.Clear();
            SpaceDiscoveriesData data = SpaceDiscoveriesData.Instance;
            AxialI home = ClusterManager.Instance.GetStartWorld().GetMyWorldLocation();
            Sorted(data, DiscoveryState.Signal, home);
            if (sorted.Count > 0)
            {
                Add(into, SignalSprite(), Color.white, SpaceDiscoveriesText.LogNearestSignal, Hexes(sorted[0], home), sorted[0].Id)
                    .Line = string.Format(SpaceDiscoveriesText.LogUnreadFormat, sorted.Count);
            }
            Sorted(data, DiscoveryState.Identified, home);
            foreach (DiscoveryRecord record in sorted)
            {
                Add(into, Picture(record), Color.white, SpaceDiscoveries.MarkerName(record.Kind, record.State, record.Look), Progress(record), record.Id).Line = ShortNeed(record);
            }
            Sorted(data, DiscoveryState.Claimed, home);
            AddExpander(into, Assets.GetSprite("icon_positive"), SpaceDiscoveriesText.LogExplored, sorted.Count, Open.Explored, open);
            if (open == Open.Explored)
            {
                foreach (DiscoveryRecord record in sorted)
                {
                    Add(into, Picture(record), Color.white, SpaceDiscoveries.MarkerName(record.Kind, DiscoveryState.Identified, record.Look), Hexes(record, home), record.Id, indent: true);
                }
            }
            AddCollected(into, data, open);
            if (SpaceDiscoveries.VaultOn)
            {
                Add(into, ItemSprite("OrbitalResearchDatabank"), Color.white, SpaceDiscoveriesText.LogCodeFragments,
                    string.Format(SpaceDiscoveriesText.LogCountFormat, Mathf.Min(data.fragments.Count, SpaceStations.FragmentsNeeded), SpaceStations.FragmentsNeeded), -1);
            }
            if (SpaceSchematics.On && SpaceSchematicsData.Instance != null)
            {
                Add(into, ItemSprite("GravitasContainer"), Color.white, SpaceDiscoveriesText.LogSchematics,
                    string.Format(SpaceDiscoveriesText.LogCountFormat, SpaceSchematicsData.Instance.unlocked.Count, SchematicPool.MostPerColony), -1);
            }
        }

        /// <summary>Colony bonuses and the Duplicants' space traits: a count, opened into one row each.</summary>
        private static void AddCollected(List<RowSpec> into, SpaceDiscoveriesData data, Open open)
        {
            int traits = 0;
            foreach (MinionIdentity minion in Components.LiveMinionIdentities.Items)
            {
                foreach (string id in SpaceTraits.All)
                {
                    if (SpaceTraits.Has(minion.gameObject, id))
                    {
                        traits++;
                    }
                }
            }
            int total = data.bonuses.Count + traits;
            if (total == 0 && !SpaceTraits.IsActive)
            {
                return;
            }
            Sprite trait = Assets.GetSprite("ic_rocket");
            AddExpander(into, trait, SpaceDiscoveriesText.LogBonusesAndTraits, total, Open.Collected, open);
            if (open != Open.Collected)
            {
                return;
            }
            Sprite bonus = Assets.GetSprite("icon_positive");
            foreach (string id in data.bonuses)
            {
                Add(into, bonus, Light, SpaceBonuses.Name(id), SpaceBonuses.Effect(id), -1, indent: true);
            }
            foreach (MinionIdentity minion in Components.LiveMinionIdentities.Items)
            {
                foreach (string id in SpaceTraits.All)
                {
                    if (SpaceTraits.Has(minion.gameObject, id))
                    {
                        Add(into, trait, Light, SpaceTraits.Name(id), minion.GetProperName(), -1, indent: true);
                    }
                }
            }
        }

        private static readonly Color Light = new Color(0.8f, 0.82f, 0.9f);

        private static void AddExpander(List<RowSpec> into, Sprite icon, string name, int count, Open which, Open open)
        {
            RowSpec spec = Add(into, icon, Light, name, count.ToString(), -1);
            spec.Expander = which;
            spec.Expanded = open == which;
        }

        private static RowSpec Add(List<RowSpec> into, Sprite icon, Color tint, string name, string value, int recordId, bool indent = false)
        {
            RowSpec spec = new RowSpec { Icon = icon, Tint = tint, Name = name, Value = value, RecordId = recordId, Indent = indent };
            into.Add(spec);
            return spec;
        }

        /// <summary>Puts the specs into the row objects, made as needed and kept.</summary>
        private void Show()
        {
            for (int i = 0; i < specs.Count; i++)
            {
                if (i == views.Count)
                {
                    views.Add(NewRow());
                }
                RowSpec spec = specs[i];
                RowView view = views[i];
                view.Root.SetActive(true);
                view.Layout.padding = new RectOffset(spec.Indent ? 30 : 4, 0, 0, 0);
                float icon = spec.Indent ? 24f : 30f;
                view.IconSize.minWidth = view.IconSize.preferredWidth = view.IconSize.minHeight = view.IconSize.preferredHeight = icon;
                view.Icon.sprite = spec.Icon;
                view.Icon.color = spec.Tint;
                view.Name.SetText(spec.Line != null ? WithLine(spec.Name, spec.Line) : spec.Name);
                view.Value.SetText(spec.Value);
                bool expander = spec.Expander != Open.None;
                view.Arrow.gameObject.SetActive(expander);
                view.Arrow.localEulerAngles = new Vector3(0f, 0f, spec.Expanded ? 0f : 90f);
                view.Value.rectTransform.anchoredPosition = new Vector2(expander ? -30f : -6f, 0f);
            }
            for (int i = specs.Count; i < views.Count; i++)
            {
                views[i].Root.SetActive(false);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            float max = ((RectTransform)transform.parent).rect.height * MaxBodyShare;
            bodySize.minHeight = bodySize.preferredHeight = Mathf.Min(content.rect.height + 10f, max);
        }

        private void Clicked(int index)
        {
            if (index >= specs.Count)
            {
                return;
            }
            RowSpec spec = specs[index];
            if (spec.Expander != Open.None)
            {
                open = open == spec.Expander ? Open.None : spec.Expander;
                Rebuild();
            }
            else if (spec.RecordId >= 0)
            {
                SpaceDiscoveries.ShowOnStarmap(spec.RecordId);
            }
        }

        private void ToggleFolded()
        {
            Options.Instance.SpaceDiscoveriesLogFolded = !Options.Instance.SpaceDiscoveriesLogFolded;
            POptions.WriteSettings(Options.Instance);
            ApplyFolded();
            Rebuild();
        }

        private void ApplyFolded()
        {
            bool folded = Options.Instance.SpaceDiscoveriesLogFolded;
            body.SetActive(!folded);
            header.ChangeState(folded ? 0 : 1);
        }

        // ------------------------------------------------------------------------------------------------
        // Pieces
        // ------------------------------------------------------------------------------------------------

        /// <summary>The records in one state, nearest to the home asteroid first.</summary>
        private static void Sorted(SpaceDiscoveriesData data, DiscoveryState state, AxialI home)
        {
            sorted.Clear();
            foreach (DiscoveryRecord record in data.Records)
            {
                if (record.State == state && SpaceDiscoveries.Shown(record))
                {
                    sorted.Add(record);
                }
            }
            sorted.Sort((a, b) => AxialUtil.GetDistance(a.Hex, home).CompareTo(AxialUtil.GetDistance(b.Hex, home)));
        }

        private static string WithLine(string name, string line) => name + "\n<size=13><color=#A9ADC1>" + line + "</color></size>";

        private static string Hexes(DiscoveryRecord record, AxialI home) => string.Format(SpaceDiscoveriesText.LogHexesFormat, AxialUtil.GetDistance(record.Hex, home));

        /// <summary>What a discovery needs, short enough for one line under its name (the event says it in full).</summary>
        private static string ShortNeed(DiscoveryRecord record)
        {
            string need = MainNeed(record);
            return string.IsNullOrEmpty(record.AlsoSkill) ? need : need + ", " + SkillAboard(record.AlsoSkill);
        }

        private static string MainNeed(DiscoveryRecord record)
        {
            switch (record.ReqKind)
            {
                case RequirementKind.Park: return SpaceDiscoveriesText.LogNeedPark;
                case RequirementKind.Study: return SpaceDiscoveriesText.LogNeedStudy;
                case SpaceArk.ParkWithBay: return SpaceDiscoveriesText.LogNeedArk;
                case RequirementKind.Bring:
                {
                    Tag tag = new Tag(record.ReqTag);
                    string what = ElementLoader.GetElement(tag) != null
                        ? GameUtil.GetFormattedMass(record.ReqAmount) + " " + STRINGS.UI.StripLinkFormatting(tag.ProperName())
                        : DiscoveryRewards.Describe(new RewardItem { Tag = record.ReqTag, Amount = record.ReqAmount });
                    return string.Format(SpaceDiscoveriesText.LogNeedBringFormat, what);
                }
                default:
                    return SkillAboard(record.ReqSkill);
            }
        }

        private static string SkillAboard(string skill) =>
            string.Format(SpaceDiscoveriesText.LogNeedSkillFormat, STRINGS.UI.StripLinkFormatting(DiscoveryEvents.SkillName(skill)));

        /// <summary>Time parked so far for a stay; the amount for a delivery; nothing for a crew member (said under the name).</summary>
        private static string Progress(DiscoveryRecord record)
        {
            switch (record.ReqKind)
            {
                case RequirementKind.Park:
                case RequirementKind.Study:
                case SpaceArk.ParkWithBay:
                    return string.Format(SpaceDiscoveriesText.LogCyclesFormat, Mathf.Min(record.ParkedSeconds / DiscoveryEvents.SecondsPerCycle, record.ReqAmount), record.ReqAmount);
                default:
                    return "";
            }
        }

        /// <summary>The marker's own starmap picture.</summary>
        private static Sprite Picture(DiscoveryRecord record)
        {
            SpaceMarker marker = SpaceDiscoveries.Marker(record.Id);
            return marker != null ? marker.GetUISprite() : SignalSprite();
        }

        private static Sprite SignalSprite()
        {
            if (signalSprite == null)
            {
                signalSprite = Def.GetUISpriteFromMultiObjectAnim(Assets.GetAnim("shower_question_mark_kanim"), "idle");
            }
            return signalSprite;
        }

        private static Sprite ItemSprite(string prefabId)
        {
            GameObject prefab = Assets.TryGetPrefab(prefabId);
            return prefab != null ? Def.GetUISprite(prefab).first : Assets.GetSprite("unknown");
        }
    }
}
