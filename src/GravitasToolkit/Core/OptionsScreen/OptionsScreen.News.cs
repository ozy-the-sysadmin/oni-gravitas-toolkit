using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PeterHan.PLib.Core;
using PeterHan.PLib.Options;
using PeterHan.PLib.UI;
using UnityEngine;
using UnityEngine.UI;
using T = GravitasToolkit.Core.OptionsText;

namespace GravitasToolkit.Core
{
    /// <summary>
    /// The What's new tab: what changed since the player last read it, or release by release, or one feature's whole history.
    /// Its cards stand in the same list as the feature cards, which it borrows for features new to the player. A line leads to
    /// its option. What it showed is forgotten when the window closes, if the tab was opened (<see cref="ForgetNews"/>).
    /// </summary>
    internal sealed partial class OptionsScreen
    {
        /// <summary>Lines on a card before "Show N more", which must stand for two at least.</summary>
        private const int NewsLines = 4;
        /// <summary>With fewer cards than this, every line is shown.</summary>
        private const int NewsFewCards = 3;
        /// <summary>From this many features on, those that are off are one folded row.</summary>
        private const int NewsManyOff = 4;
        private const int FirstReleases = 3;
        private const int MoreReleases = 5;
        private const int HistoryLines = 3;
        private const float NewsKindWidth = 62f;
        private const float CaretSize = 12f;
        private const string NewsVersionColour = "8A8FA3";
        private const string NewsYoursColour = "FFEE6E";
        private const string LinkColour = "E9B8C9";
        private static readonly Color NewsColour = new Color32(111, 211, 224, 255);
        private static readonly Color NewsLineHover = new Color32(71, 77, 98, 255);

        private static TextStyleSetting newsCountStyle;
        private static TextStyleSetting newsMarkStyle;
        private static TextStyleSetting newsKindStyle;

        private readonly OptionsNews news;
        private readonly List<GameObject> bulkButtons = new List<GameObject>();
        /// <summary>What the tab put in the card list, besides the feature cards.</summary>
        private readonly List<GameObject> newsParts = new List<GameObject>();
        /// <summary>Cards folded or opened by the player, by key, and those showing every line.</summary>
        private readonly Dictionary<string, bool> newsOpen = new Dictionary<string, bool>();
        private readonly HashSet<string> newsWhole = new HashSet<string>();
        private GameObject sinceButton;
        private GameObject allButton;
        private GameObject backButton;
        private GameObject helpHistory;
        private bool newsAll;
        private FeatureEntry newsOf;
        /// <summary>The feature cards are out of their order.</summary>
        private bool cardsMoved;
        /// <summary>The tab was opened.</summary>
        private bool newsSeen;

        /// <summary>The tab is open and not covered by a search.</summary>
        private bool NewsShown => currentTab != null && currentTab.IsNews && query.Length == 0;

        private static void EnsureNewsStyles()
        {
            newsCountStyle = PUITuning.Fonts.UILightStyle.DeriveStyle(size: 12, newColor: new Color32(15, 42, 46, 255));
            newsMarkStyle = PUITuning.Fonts.UILightStyle.DeriveStyle(size: 11, newColor: NewsColour);
            newsKindStyle = PUITuning.Fonts.TextLightStyle.DeriveStyle(size: 13, style: TMPro.FontStyles.Bold);
        }

        private void NewsButtons(PPanel row)
        {
            row.AddChild(SmallButton("Since", T.NewsSince, T.NewsSinceTooltip, () => ShowNews(false, null)).AddOnRealize(go => sinceButton = go));
            row.AddChild(SmallButton("AllVersions", T.NewsAll, T.NewsAllTooltip, () => ShowNews(true, null)).AddOnRealize(go => allButton = go));
            row.AddChild(SmallButton("Back", T.NewsBack, T.NewsBackTooltip, () => ShowNews(newsAll, null)).AddOnRealize(go => backButton = go));
        }

        /// <summary>The number of news on the tab, and a dot on the tabs of marked cards.</summary>
        private void MarkTab(Tab tab)
        {
            bool dot = tab.IsNews ? news.Any && news.Count == 0 : !tab.IsAll && tab.Cards.Exists(card => news.MarkOf(card.Entry) != OptionsNews.Mark.None);
            if (tab.IsNews)
            {
                tab.Count.SetText(news.Count.ToString(CultureInfo.CurrentCulture));
                tab.Count.transform.parent.gameObject.SetActive(news.Count > 0);
            }
            if (dot)
            {
                tab.Dot = OptionsIcons.AddDot(tab.Button, new Vector2(0f, 1f), new Vector2(3f, -3f), 9f, NewsColour);
            }
        }

        /// <summary>An outlined "New" or "Changed"; null for no mark.</summary>
        private static PLabel MarkChip(OptionsNews.Mark mark)
        {
            if (mark == OptionsNews.Mark.None)
            {
                return null;
            }
            bool isNew = mark == OptionsNews.Mark.New;
            return new PLabel("Mark")
            {
                Text = isNew ? T.NewsKindNew : T.NewsKindChanged,
                ToolTip = isNew ? T.NewsMarkNewTooltip : T.NewsMarkChangedTooltip,
                TextStyle = newsMarkStyle,
                BackColor = UiPalette.Well,
                Margin = new RectOffset(5, 5, 1, 2),
            }.AddOnRealize(go =>
            {
                Outline outline = go.AddComponent<Outline>();
                outline.effectColor = NewsColour;
                outline.effectDistance = new Vector2(1f, -1f);
            });
        }

        // ---- The tab ---------------------------------------------------------------------------------------

        private void ShowNews(bool allVersions, FeatureEntry only)
        {
            if (!currentTab.IsNews || query.Length > 0)
            {
                SelectTab(tabs.Find(tab => tab.IsNews));
            }
            newsAll = allVersions;
            newsOf = only;
            ApplyFilter();
        }

        /// <summary>Lists the news when the tab is shown, else takes it away and puts the feature cards back in order.</summary>
        private void RefreshNews()
        {
            bool shown = NewsShown;
            bool since = news.Any && !newsAll;
            bool range = shown && news.Any && newsOf == null;
            SetActive(sinceButton, range);
            SetActive(allButton, range);
            SetActive(backButton, shown && newsOf != null);
            SetButtonStyle(sinceButton, !newsAll);
            SetButtonStyle(allButton, newsAll);
            foreach (GameObject button in bulkButtons)
            {
                SetActive(button, !shown);
            }
            foreach (GameObject part in newsParts)
            {
                Discard(part);
            }
            newsParts.Clear();
            foreach (Card card in cards)
            {
                SetActive(card.NewChip, !shown);
                if (shown)
                {
                    SetActive(card.Root, false);
                }
                else if (cardsMoved)
                {
                    card.Root.transform.SetAsLastSibling();
                }
            }
            cardsMoved &= shown;
            heading.alignment = shown ? TMPro.TextAlignmentOptions.TopRight : TMPro.TextAlignmentOptions.TopLeft;
            if (!shown)
            {
                return;
            }
            SetActive(emptyNote, false);
            if (newsOf != null)
            {
                heading.SetText(string.Format(T.NewsOnlyFormat, newsOf.Title));
                AddNewsCard(news.History(newsOf), "of " + newsOf.Id, folded: false, limit: int.MaxValue);
            }
            else if (since)
            {
                heading.SetText(news.Since < ReleaseNotes.Current ? string.Format(T.NewsRangeFormat, news.Since, ReleaseNotes.Current) : NewsVersion());
                ListSince();
            }
            else
            {
                heading.SetText(NewsVersion());
                ListReleases(0, FirstReleases);
            }
        }

        private static string NewsVersion() => ReleaseNotes.Current != null ? string.Format(T.NewsVersionFormat, ReleaseNotes.Current) : " ";

        private void ListSince()
        {
            if (news.NewFeatures.Count > 0)
            {
                AddNews(SectionSpec(T.NewsNewFeatures));
                foreach (FeatureEntry entry in news.NewFeatures)
                {
                    Card card = CardOf(entry);
                    card.Root.transform.SetAsLastSibling();
                    SetActive(card.Root, true);
                    cardsMoved = true;
                }
            }
            if (news.Removed.Count > 0)
            {
                AddNews(SectionSpec(T.NewsRemoved));
                foreach (OptionsNews.RemovedOption removed in news.Removed)
                {
                    AddNews(RemovedSpec(removed));
                }
            }
            if (news.Used.Count > 0)
            {
                AddNews(SectionSpec(T.NewsUsed));
                int limit = news.Used.Count + news.NewFeatures.Count < NewsFewCards ? int.MaxValue : NewsLines;
                foreach (OptionsNews.Group group in news.Used)
                {
                    AddNewsCard(group, "since " + group.Entry.Id, folded: false, limit: limit);
                }
            }
            if (news.Mod != null)
            {
                AddNews(SectionSpec(T.NewsMod));
                AddNewsCard(news.Mod, "since", folded: false, limit: NewsLines);
            }
            if (news.Off.Count > 0)
            {
                AddNews(SectionSpec(T.NewsOff));
                bool many = news.Off.Count >= NewsManyOff;
                if (many)
                {
                    AddNews(OffSpec());
                }
                if (!many || IsNewsOpen("off", false))
                {
                    foreach (OptionsNews.Group group in news.Off)
                    {
                        AddNewsCard(group, "since " + group.Entry.Id, folded: true, limit: many ? NewsLines : int.MaxValue);
                    }
                }
            }
        }

        /// <summary>Appends releases, newest first, and a button for the ones before them.</summary>
        private void ListReleases(int from, int count)
        {
            List<Version> versions = new List<Version>();
            Dictionary<Version, string> days = new Dictionary<Version, string>();
            foreach (ReleaseNote note in ReleaseNotes.All)
            {
                if (!days.ContainsKey(note.Version))
                {
                    days.Add(note.Version, note.Day);
                    versions.Add(note.Version);
                }
            }
            int end = Math.Min(versions.Count, from + count);
            for (int i = from; i < end; i++)
            {
                Version version = versions[i];
                AddNews(SectionSpec("<b><color=#FFFFFF>v" + version + "</color></b>  " + days[version], upper: false));
                foreach (OptionsNews.Group group in news.InRelease(version))
                {
                    AddNewsCard(group, version + " " + group.Entry?.Id, folded: false, limit: NewsLines, versions: false);
                }
            }
            if (end < versions.Count)
            {
                GameObject button = null;
                button = AddNews(SmallButton("Earlier", T.NewsEarlier, null, () =>
                {
                    newsParts.Remove(button);
                    Discard(button);
                    ListReleases(end, MoreReleases);
                    Relayout();
                }));
            }
        }

        private Card CardOf(FeatureEntry entry) => cards.Find(card => card.Entry == entry);

        private GameObject AddNews(IUIComponent part)
        {
            GameObject go = part.Build();
            go.SetParent(cardList);
            newsParts.Add(go);
            return go;
        }

        /// <summary>Out of the layout now; destroyed at the end of the frame.</summary>
        private static void Discard(GameObject go)
        {
            go.SetActive(false);
            UnityEngine.Object.Destroy(go);
        }

        private bool IsNewsOpen(string key, bool otherwise) => newsOpen.TryGetValue(key, out bool open) ? open : otherwise;

        /// <summary>A card of news lines, built again in its place when folded, opened or shown whole.</summary>
        private void AddNewsCard(OptionsNews.Group group, string key, bool folded, int limit, bool versions = true)
        {
            GameObject shown = null;
            void Show()
            {
                GameObject old = shown;
                shown = AddNews(NewsCardSpec(group, key, folded, limit, versions, Show));
                if (group.Entry != null)
                {
                    RefreshCard(CardOf(group.Entry));
                }
                if (old != null)
                {
                    shown.transform.SetSiblingIndex(old.transform.GetSiblingIndex());
                    newsParts.Remove(old);
                    Discard(old);
                    Relayout();
                }
            }
            Show();
        }

        private PPanel NewsCardSpec(OptionsNews.Group group, string key, bool folded, int limit, bool versions, System.Action again)
        {
            FeatureEntry entry = group.Entry;
            Card card = entry != null ? CardOf(entry) : null;
            bool open = entry == null || IsNewsOpen(key, !folded);
            Sprite icon = entry != null ? OptionsIcons.ForFeature(entry.Info?.Icon, entry.Category, out Color tint) : OptionsIcons.ForTab(OptionsIcons.Mod, out tint);
            PPanel info = new PPanel("Info") { Direction = PanelDirection.Vertical, Alignment = TextAnchor.UpperLeft, Spacing = 1, FlexSize = Vector2.right };
            PPanel titleRow = new PPanel("TitleRow") { Direction = PanelDirection.Horizontal, Alignment = TextAnchor.MiddleLeft, Spacing = 8, FlexSize = Vector2.right };
            titleRow.AddChild(new PLabel("Title") { Text = entry != null ? entry.Title : (string)T.NewsMod, TextStyle = titleStyle, TextAlignment = TextAnchor.MiddleLeft }
                .AddOnRealize(go =>
                {
                    LocText title = go.GetComponentInChildren<LocText>();
                    if (card != null)
                    {
                        title.color = entry.IsWanted(model.Working) ? Color.white : UiPalette.Dim;
                        card.Titles.Add(title);
                    }
                }));
            CanvasGroup settings = null;
            if (entry != null)
            {
                OptionsLabel stage = OptionsLabels.ForStage(entry.Stage);
                if (stage != OptionsLabel.None)
                {
                    titleRow.AddChild(LabelChip(stage));
                }
                titleRow.AddChild(new PSpacer { PreferredSize = Vector2.zero, FlexSize = Vector2.right });
                titleRow.AddChild(new PButton("Settings")
                {
                    Text = T.NewsSettings,
                    ToolTip = T.NewsSettingsTooltip,
                    TextStyle = chipStyle,
                    Margin = new RectOffset(8, 8, 3, 3),
                    Color = PUITuning.Colors.ButtonBlueStyle,
                    OnClick = _ => Guard("Settings", () => GoTo(entry, null)),
                }.AddOnRealize(go =>
                {
                    settings = go.AddComponent<CanvasGroup>();
                    ShowGroup(settings, false);
                }));
            }
            info.AddChild(titleRow);
            if (open)
            {
                bool whole = newsWhole.Contains(key) || group.Lines.Count - 1 <= limit;
                int count = whole ? group.Lines.Count : limit;
                for (int i = 0; i < count; i++)
                {
                    info.AddChild(NewsLineSpec(entry, group.Lines[i], versions));
                }
                if (!whole)
                {
                    // Under the lines' texts.
                    info.AddChild(new PPanel("More") { Direction = PanelDirection.Horizontal, Alignment = TextAnchor.MiddleLeft, Margin = new RectOffset((int)NewsKindWidth + 10, 0, 0, 0), FlexSize = Vector2.right }
                        .AddChild(LinkSpec(string.Format(T.NewsMoreFormat, group.Lines.Count - count), () =>
                        {
                            newsWhole.Add(key);
                            again();
                        })));
                }
            }
            else
            {
                info.AddChild(new WrappedText("Counts", Counts(group), dimWrapStyle));
            }
            PPanel header = NewsHeader(icon, tint, entry != null ? open : (bool?)null).AddChild(info);
            if (card != null)
            {
                header.AddChild(MasterBox(card, () => GoTo(entry, null)));
            }
            return header.AddOnRealize(go =>
            {
                if (entry == null)
                {
                    return;
                }
                Image back = go.GetComponent<Image>();
                PointerRelay relay = go.AddComponent<PointerRelay>();
                relay.Enter = () =>
                {
                    back.color = CardHoverColour;
                    ShowGroup(settings, true);
                    ShowHelp(entry, null);
                };
                relay.Exit = () =>
                {
                    back.color = CardColour;
                    ShowGroup(settings, false);
                    ShowHelp(selectedFeature, null);
                };
                relay.Click = () =>
                {
                    newsOpen[key] = !open;
                    KFMOD.PlayUISound(GlobalAssets.GetSound("HUD_Click"));
                    again();
                };
            });
        }

        /// <summary>The caret and the icon, as on a feature's card; without a caret (null) its room is kept.</summary>
        private static PPanel NewsHeader(Sprite icon, Color tint, bool? open)
        {
            PPanel header = new PPanel("News")
            {
                Direction = PanelDirection.Horizontal,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 10,
                Margin = new RectOffset(8, 10, 8, 8),
                FlexSize = Vector2.right,
                BackColor = CardColour,
            };
            if (open.HasValue)
            {
                header.AddChild(new PLabel("Caret")
                {
                    Sprite = open.Value ? PUITuning.Images.Contract : PUITuning.Images.Expand,
                    SpriteSize = new Vector2(CaretSize, CaretSize),
                    Margin = new RectOffset(0, 0, (int)(CardPlateSize - CaretSize) / 2, 0),
                });
            }
            else
            {
                header.AddChild(new PSpacer { PreferredSize = new Vector2(CaretSize, 0f), FlexSize = Vector2.zero });
            }
            if (icon != null)
            {
                header.AddChild(new IconPlate("Icon", icon, tint, CardPlateSize, (CardPlateSize - CardIconSize) / 2f, IconPlateColour));
            }
            return header;
        }

        private static void ShowGroup(CanvasGroup group, bool shown)
        {
            if (group != null)
            {
                group.alpha = shown ? 1f : 0f;
                group.blocksRaycasts = shown;
            }
        }

        private PPanel NewsLineSpec(FeatureEntry entry, OptionsNews.Line line, bool version)
        {
            string text = line.Yours == null ? line.Text : line.Text + " <color=#" + NewsYoursColour + ">" + line.Yours + "</color>";
            PPanel row = new PPanel("Line")
            {
                Direction = PanelDirection.Horizontal,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 8,
                Margin = new RectOffset(2, 8, 2, 3),
                FlexSize = Vector2.right,
                BackColor = Color.clear,
            };
            row.AddChild(new PLabel("Kind") { Text = "<color=#" + KindColour(line.Note.Kind) + ">" + KindName(line.Note.Kind) + "</color>", TextStyle = newsKindStyle, TextAlignment = TextAnchor.UpperLeft }
                .AddOnRealize(go => go.SetMinUISize(new Vector2(NewsKindWidth, 0f))));
            row.AddChild(new WrappedText("Text", text, wrapStyle));
            if (version)
            {
                row.AddChild(new PLabel("Version") { Text = line.Note.Version.ToString(), TextStyle = countStyle, TextAlignment = TextAnchor.UpperRight });
            }
            return row.AddOnRealize(go =>
            {
                if (entry == null)
                {
                    return;
                }
                Image back = go.GetComponent<Image>();
                PointerRelay relay = go.AddComponent<PointerRelay>();
                relay.Enter = () => back.color = NewsLineHover;
                relay.Exit = () => back.color = Color.clear;
                relay.Click = () => GoTo(entry, line.Option);
            });
        }

        private static PLabel LinkSpec(string text, System.Action click)
        {
            return new PLabel("Link") { Text = "<color=#" + LinkColour + ">" + text + "</color>", TextStyle = fieldStyle, Margin = new RectOffset(0, 0, 3, 3) }
                .AddOnRealize(go =>
                {
                    // Something for the pointer to hit across the whole label.
                    if (!go.TryGetComponent(out Image back))
                    {
                        back = go.AddComponent<Image>();
                    }
                    back.color = Color.clear;
                    PointerRelay relay = go.AddComponent<PointerRelay>();
                    relay.Click = click;
                    relay.Enter = () => back.color = NewsLineHover;
                    relay.Exit = () => back.color = Color.clear;
                });
        }

        private PPanel RemovedSpec(OptionsNews.RemovedOption removed)
        {
            string text = removed.WasOn ? removed.Text + " <color=#" + NewsYoursColour + ">" + T.NewsHadOn + "</color>" : removed.Text;
            PPanel info = new PPanel("Info") { Direction = PanelDirection.Vertical, Alignment = TextAnchor.UpperLeft, Spacing = 3, FlexSize = Vector2.right }
                .AddChild(new PLabel("Title") { Text = removed.Title, TextStyle = titleStyle }.AddOnRealize(go => go.GetComponentInChildren<LocText>().color = UiPalette.Dim))
                .AddChild(new WrappedText("Text", text, summaryStyle));
            return NewsHeader(OptionsIcons.ForTab(OptionsIcons.Generic, out Color tint), new Color(tint.r, tint.g, tint.b, GreyedAlpha), null)
                .AddChild(info)
                .AddChild(new PLabel("Version") { Text = removed.Version.ToString(), TextStyle = countStyle });
        }

        /// <summary>One row naming the features that are off and have news; a click lists their cards below it.</summary>
        private PPanel OffSpec()
        {
            StringBuilder names = new StringBuilder();
            foreach (OptionsNews.Group group in news.Off)
            {
                names.Append(names.Length > 0 ? (string)T.NameJoin : string.Empty).Append(group.Entry.Title);
            }
            bool open = IsNewsOpen("off", false);
            return new PPanel("Off") { Direction = PanelDirection.Horizontal, Alignment = TextAnchor.UpperLeft, Spacing = 10, Margin = new RectOffset(8, 10, 8, 8), FlexSize = Vector2.right, BackColor = CardColour }
                .AddChild(new PLabel("Caret") { Sprite = open ? PUITuning.Images.Contract : PUITuning.Images.Expand, SpriteSize = new Vector2(CaretSize, CaretSize), Margin = new RectOffset(0, 0, 2, 0) })
                .AddChild(new WrappedText("Names", names.ToString(), dimWrapStyle))
                .AddOnRealize(go =>
                {
                    Image back = go.GetComponent<Image>();
                    PointerRelay relay = go.AddComponent<PointerRelay>();
                    relay.Enter = () => back.color = CardHoverColour;
                    relay.Exit = () => back.color = CardColour;
                    relay.Click = () =>
                    {
                        float top = cardScroll.content.anchoredPosition.y;
                        newsOpen["off"] = !open;
                        KFMOD.PlayUISound(GlobalAssets.GetSound("HUD_Click"));
                        RefreshNews();
                        LayoutRebuilder.ForceRebuildLayoutImmediate(cardScroll.content);
                        cardScroll.content.anchoredPosition = new Vector2(cardScroll.content.anchoredPosition.x, top);
                    };
                });
        }

        private static string Counts(OptionsNews.Group group)
        {
            StringBuilder counts = new StringBuilder();
            foreach (ChangeKind kind in (ChangeKind[])Enum.GetValues(typeof(ChangeKind)))
            {
                int count = group.Lines.FindAll(line => line.Note.Kind == kind).Count;
                if (count > 0)
                {
                    counts.Append(counts.Length > 0 ? (string)T.NameJoin : string.Empty).AppendFormat(CountFormat(kind), count);
                }
            }
            return counts.ToString();
        }

        private static string CountFormat(ChangeKind kind)
        {
            switch (kind)
            {
                case ChangeKind.New: return T.NewsCountNew;
                case ChangeKind.Changed: return T.NewsCountChanged;
                case ChangeKind.Fixed: return T.NewsCountFixed;
                default: return T.NewsCountRemoved;
            }
        }

        private static string KindName(ChangeKind kind)
        {
            switch (kind)
            {
                case ChangeKind.New: return T.NewsKindNew;
                case ChangeKind.Changed: return T.NewsKindChanged;
                case ChangeKind.Fixed: return T.NewsKindFixed;
                default: return T.NewsKindRemoved;
            }
        }

        private static string KindColour(ChangeKind kind)
        {
            switch (kind)
            {
                case ChangeKind.New: return "8FDBA6";
                case ChangeKind.Changed: return "B4C0F5";
                case ChangeKind.Fixed: return "A5A9BA";
                default: return "F0A48F";
            }
        }

        // ---- From a line to its option ---------------------------------------------------------------------

        /// <summary>Opens a feature's card in its own tab, at a setting's row when one is given, and outlines it for a moment.</summary>
        private void GoTo(FeatureEntry entry, OptionEntry option)
        {
            Card card = CardOf(entry);
            Tab home = tabs.Find(tab => !tab.IsAll && tab.Lists(entry));
            if (card == null || home == null)
            {
                return;
            }
            KFMOD.PlayUISound(GlobalAssets.GetSound("HUD_Click"));
            selectedFeature = entry;
            SelectTab(home);
            // Also when the labels picked in the filter leave it out.
            SetActive(card.Root, true);
            SetActive(emptyNote, false);
            if (!card.Expanded)
            {
                SetExpanded(card, true);
            }
            ShowHelp(entry, option);
            GameObject row = option != null ? card.Controls.Find(control => control.Option == option)?.Row : null;
            screen.StartCoroutine(Reveal(card.Root, row));
        }

        private IEnumerator Reveal(GameObject card, GameObject row)
        {
            // The texts of a card just opened get their height once their width is known, a frame later.
            Relayout();
            yield return null;
            yield return null;
            RectTransform target = (RectTransform)(row != null ? row : card).transform;
            RectTransform content = cardScroll.content;
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            float hidden = content.rect.height - cardScroll.viewport.rect.height;
            if (hidden > 0f)
            {
                Vector3[] corners = new Vector3[4];
                target.GetWorldCorners(corners);
                float below = content.rect.yMax - content.InverseTransformPoint(corners[1]).y;
                // A row stands in the middle of the view, a card at its top.
                float above = row != null ? cardScroll.viewport.rect.height / 2f : 0f;
                cardScroll.verticalNormalizedPosition = 1f - Mathf.Clamp01((below - above) / hidden);
            }
            target.gameObject.AddComponent<FlashFrame>().Colour = NewsColour;
        }

        // ---- A feature's history ---------------------------------------------------------------------------

        private static PPanel HistorySpec()
        {
            return new PPanel("History") { Direction = PanelDirection.Vertical, Alignment = TextAnchor.UpperLeft, Spacing = 6, FlexSize = Vector2.right, Margin = new RectOffset(0, 0, 6, 0) };
        }

        /// <summary>The last notes of a feature under its help, with a link to all of them; nothing for null.</summary>
        private void FillHistory(GameObject history, FeatureEntry entry)
        {
            if (history == null)
            {
                return;
            }
            for (int i = history.transform.childCount - 1; i >= 0; i--)
            {
                Discard(history.transform.GetChild(i).gameObject);
            }
            List<OptionsNews.Line> lines = entry != null ? news.History(entry).Lines : null;
            SetActive(history, lines != null && lines.Count > 0);
            if (lines == null || lines.Count == 0)
            {
                return;
            }
            Add(Block("Rule", new Vector2(0f, 1f), Vector2.right, IconPlateColour, null));
            Add(new PLabel("Heading") { Text = T.NewsHistory, TextStyle = stageHeadingStyle });
            for (int i = 0; i < lines.Count && i < HistoryLines; i++)
            {
                ReleaseNote note = lines[i].Note;
                Add(new WrappedText("Note", "<size=90%><color=#" + NewsVersionColour + ">" + string.Format(T.NewsHistoryFormat, note.Version, KindName(note.Kind)) + "</color></size>\n" + lines[i].Text, wrapStyle));
            }
            if (lines.Count > HistoryLines)
            {
                Add(LinkSpec(string.Format(T.NewsHistoryAllFormat, lines.Count), () => ShowNews(newsAll, entry)));
            }

            void Add(IUIComponent part) => part.Build().SetParent(history);
        }

        // ---- Closing ---------------------------------------------------------------------------------------

        /// <summary>The news read is no longer new. Written at once, apart from Apply and Cancel; a damaged file is left for
        /// the player to repair.</summary>
        private void ForgetNews()
        {
            if (newsSeen && !OptionsFileConverter.Damaged && OptionsNews.MarkSeen(Options.Instance))
            {
                POptions.WriteSettings(Options.Instance);
            }
        }
    }

    /// <summary>A coloured frame that fades out over what a news line led to, then removes itself.</summary>
    internal sealed class FlashFrame : MonoBehaviour
    {
        private const float Hold = 0.6f;
        private const float Fade = 1.2f;
        private const float Width = 2f;

        public Color Colour;

        private CanvasGroup frame;
        private float started;

        private void Start()
        {
            GameObject root = PUIElements.CreateUI(gameObject, "Flash");
            root.AddComponent<LayoutElement>().ignoreLayout = true;
            frame = root.AddComponent<CanvasGroup>();
            frame.blocksRaycasts = false;
            Stretch((RectTransform)root.transform, Vector2.zero, Vector2.one, Vector2.zero);
            Edge(new Vector2(0f, 1f), Vector2.one, new Vector2(0f, Width));
            Edge(Vector2.zero, new Vector2(1f, 0f), new Vector2(0f, Width));
            Edge(Vector2.zero, new Vector2(0f, 1f), new Vector2(Width, 0f));
            Edge(new Vector2(1f, 0f), Vector2.one, new Vector2(Width, 0f));
            started = Time.unscaledTime;

            void Edge(Vector2 min, Vector2 max, Vector2 size)
            {
                GameObject edge = PUIElements.CreateUI(root, "Edge");
                edge.AddComponent<Image>().color = Colour;
                Stretch((RectTransform)edge.transform, min, max, size);
            }
        }

        private static void Stretch(RectTransform rect, Vector2 min, Vector2 max, Vector2 size)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.pivot = (min + max) / 2f;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = size;
        }

        private void Update()
        {
            float age = Time.unscaledTime - started;
            frame.alpha = 1f - Mathf.Clamp01((age - Hold) / Fade);
            if (age > Hold + Fade)
            {
                Destroy(frame.gameObject);
                Destroy(this);
            }
        }
    }
}
