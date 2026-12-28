using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using OniKit.Ui;
using STRINGS;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// An article of the game's database read out of its widgets: the head (pictures, name, what it is) and sections cut at
    /// the game's headings, with "name: value" lines taken apart. Words are the game's: nothing is recognised by its text
    /// except the game's own headings, compared in the current language.
    /// </summary>
    internal sealed class PcDatabaseArticle
    {
        /// <summary>A picture with a name that may lead somewhere, and an amount.</summary>
        public sealed class Item
        {
            public Sprite Icon;
            public Color Colour = Color.white;
            public string Name;
            public string Link;
            public string Amount;
            public string Tip;
        }

        public enum Kind
        {
            Pair,
            Heading,
            Bullet,
            Text,
            Picture,
            Chip,
            Video,
        }

        public sealed class Line
        {
            public Kind Kind;
            /// <summary>The name of a pair, or the text.</summary>
            public string Text;
            public string Value;
            public string Tip;
            public bool Deep;
            public Item Item;
            public CodexVideo Video;
        }

        /// <summary>What goes in, where, and what comes out.</summary>
        public sealed class Flow
        {
            public readonly List<Item> In = new List<Item>(), Out = new List<Item>();
            public Item Via;
            /// <summary>In the place of <see cref="Via"/>: a temperature, or a change of state without one.</summary>
            public string Change, ChangeWord;
            public bool Hot, Cold;
            public CodexConversionPanel.IconSettings Aid;
        }

        public sealed class Section
        {
            public string Title = string.Empty;
            /// <summary>Over the whole width; the others share two columns.</summary>
            public bool Wide;
            public bool Locked;
            public readonly List<Line> Lines = new List<Line>();
            public readonly List<Flow> Flows = new List<Flow>();
            public readonly List<Item> Tiles = new List<Item>();
            /// <summary>The game's parts that are shown here.</summary>
            public readonly List<ContentContainer> Parts = new List<ContentContainer>();

            public bool Empty => !Locked && Lines.Count == 0 && Flows.Count == 0 && Tiles.Count == 0;
        }

        private const int MaxPictures = 4;
        private static readonly Regex pair = new Regex(@"^([^:：.!?]{2,60}?)(?::\s+|：\s*)(\S.{0,70})$", RegexOptions.Compiled);
        private static readonly Regex colon = new Regex(@"(?::(?![^<]*>)(?=(?:</\w+>)*\s))|：", RegexOptions.Compiled);
        private static readonly Regex heading = new Regex(@"[:：](?:</\w+>)*$", RegexOptions.Compiled);
        private static readonly Regex dropped = new Regex(@"</?(?:style|smallcaps|size|alpha|color|indent|line-height|align)\b[^>]*>", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public string Title;
        public readonly List<Item> Kinds = new List<Item>();
        public readonly List<string> Paragraphs = new List<string>();
        public readonly List<Item> Pictures = new List<Item>();
        public List<Section> Sections = new List<Section>();

        /// <summary>The parts of the article that have a tab of their own.</summary>
        public readonly List<PcDatabaseIndex.Page> Tabs = new List<PcDatabaseIndex.Page>();
        public bool HasAbout;
        /// <summary>The tab shown; null: About, or an article without tabs.</summary>
        public PcDatabaseIndex.Page Tab;

        private readonly HashSet<string> self = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly bool story;
        private string flavour;
        private Section current;

        public PcDatabaseArticle(PcDatabaseIndex index, PcDatabaseIndex.Page page)
        {
            CodexEntry entry = page.Entry;
            story = index.Records.Contains(PcDatabaseIndex.GroupOf(entry));
            List<ContentContainer> parts = Cut(index, page);
            Title = UiText.Plain(Tab != null ? Tab.Name : entry.name);
            self.Add(entry.id);
            if (Tab != null)
            {
                self.Add(CodexCache.FormatLinkID(Tab.Id));
            }
            else if (entry.subEntries.Count == 1)
            {
                self.Add(CodexCache.FormatLinkID(entry.subEntries[0].id));
            }
            for (int i = 0; i < parts.Count; i++)
            {
                if (!Game.IsCorrectDlcActiveForCurrentSave(parts[i]))
                {
                    continue;
                }
                Read(parts[i], i);
            }
            if (flavour != null)
            {
                Paragraphs.Add(flavour);
            }
            if (Pictures.Count == 0 && entry.icon != null && !(entry is CategoryEntry))
            {
                Pictures.Add(Tab?.Icon != null ? new Item { Icon = Tab.Icon, Colour = Tab.Colour } : new Item { Icon = entry.icon, Colour = entry.iconColor });
            }
            if (entry is CategoryEntry)
            {
                Pictures.Clear();
            }
            else if (Pictures.Count > MaxPictures)
            {
                Pictures.RemoveRange(MaxPictures, Pictures.Count - MaxPictures);
            }
            Arrange();
        }

        /// <summary>A link to the article shown.</summary>
        public bool IsSelf(string link) => link != null && self.Contains(CodexCache.FormatLinkID(link));

        /// <summary>This article makes it: its own name is left out.</summary>
        public bool IsOwn(Flow flow) => flow.Via != null && IsSelf(flow.Via.Link);

        /// <summary>The containers of the tab shown.</summary>
        private List<ContentContainer> Cut(PcDatabaseIndex index, PcDatabaseIndex.Page page)
        {
            List<ContentContainer> parts = page.Entry.contentContainers ?? new List<ContentContainer>();
            List<(int At, SubEntry Sub)> starts = new List<(int, SubEntry)>();
            foreach (SubEntry sub in page.Entry.subEntries)
            {
                int at = sub.contentContainers != null && sub.contentContainers.Count > 0 ? parts.IndexOf(sub.contentContainers[0]) : -1;
                if (at >= 0)
                {
                    starts.Add((at, sub));
                }
            }
            if (starts.Count < 2)
            {
                return parts;
            }
            starts.Sort((a, b) => a.At.CompareTo(b.At));
            foreach ((int At, SubEntry Sub) start in starts)
            {
                if (index.Find(start.Sub.id) is PcDatabaseIndex.Page tab && tab.Entry == page.Entry && tab.Sub != null && !PcDatabaseIndex.Locked(tab))
                {
                    Tabs.Add(tab);
                }
            }
            int first = starts[0].At;
            for (int i = 0; i < first; i++)
            {
                HasAbout |= parts[i].content != null && parts[i].content.OfType<CodexText>().Any(text => text.style == CodexTextStyle.Body && UI.StripLinkFormatting(text.text ?? string.Empty).Trim() != string.Empty && !OnlyLink(text.text));
            }
            Tab = page.Sub != null ? Tabs.Find(tab => tab.Sub == page.Sub) : null;
            if (Tab == null && !HasAbout && Tabs.Count > 0)
            {
                Tab = Tabs[0];
            }
            if (Tab == null)
            {
                return parts.GetRange(0, first);
            }
            int from = starts.Find(start => start.Sub == Tab.Sub).At, next = starts.FindIndex(start => start.At > from);
            return parts.GetRange(from, (next < 0 ? parts.Count : starts[next].At) - from);
        }

        private static bool OnlyLink(string text)
        {
            text = text.Trim();
            return text.StartsWith("<link", StringComparison.OrdinalIgnoreCase) && text.IndexOf("</link>", StringComparison.OrdinalIgnoreCase) == text.Length - 7;
        }

        private Section Open(string title, bool wide)
        {
            current = new Section { Title = title, Wide = wide };
            Sections.Add(current);
            return current;
        }

        private Section Here(bool wide = false) => current ?? Open(string.Empty, wide);

        private void Read(ContentContainer part, int index)
        {
            if (PcDatabaseIndex.Locked(part.lockID))
            {
                if (current == null || !current.Locked)
                {
                    Open(string.Empty, true).Locked = true;
                    current.Parts.Add(part);
                }
                return;
            }
            if (part.content == null)
            {
                return;
            }
            List<ICodexWidget> widgets = part.content.Where(w => Game.IsCorrectDlcActiveForCurrentSave(w as IHasDlcRestrictions)).ToList();
            int before = Sections.Count;
            if (!ReadRow(part, widgets))
            {
                foreach (ICodexWidget widget in widgets)
                {
                    Read(widget, index);
                }
            }
            for (int i = before; i < Sections.Count; i++)
            {
                Sections[i].Parts.Add(part);
            }
            if (Sections.Count == before && Sections.Count > 0)
            {
                Sections[Sections.Count - 1].Parts.Add(part);
            }
        }

        /// <summary>A container that is one thing as a whole: a grid of pictures, or a picture with its text beside it.</summary>
        private bool ReadRow(ContentContainer part, List<ICodexWidget> widgets)
        {
            if (part.contentLayout != ContentContainer.ContentLayout.Vertical && part.contentLayout != ContentContainer.ContentLayout.Horizontal)
            {
                List<Item> tiles = widgets.Select(LabelOf).Where(item => item != null).ToList();
                if (tiles.Count == 0)
                {
                    return false;
                }
                Section section = current != null && current.Empty && current.Title.Length > 0 ? current : Open(string.Empty, true);
                section.Wide = true;
                section.Tiles.AddRange(tiles);
                return true;
            }
            if (part.contentLayout != ContentContainer.ContentLayout.Horizontal)
            {
                return false;
            }
            string text = string.Join(" ", widgets.Select(w => (w as CodexText)?.text ?? (w as CodexTextWithTooltip)?.text).Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()));
            Item label = widgets.Select(LabelOf).FirstOrDefault(item => item != null);
            List<CodexImage> images = widgets.OfType<CodexImage>().Where(image => image.sprite != null).ToList();
            if (label != null)
            {
                Here().Lines.Add(new Line { Kind = Kind.Chip, Item = label, Value = UiText.Plain(text) });
                return true;
            }
            if (images.Count == 0)
            {
                return false;
            }
            if (Sections.Count == 0)
            {
                Pictures.AddRange(images.Select(PictureOf));
                return true;
            }
            if (text.Length == 0)
            {
                return false;
            }
            Item chip = PictureOf(images[0]);
            chip.Name = UiText.Plain(text);
            chip.Link = LinkOf(text);
            Here().Lines.Add(new Line { Kind = Kind.Chip, Item = chip });
            return true;
        }

        private static Item PictureOf(CodexImage image) => new Item { Icon = image.sprite, Colour = image.color };

        /// <summary>A label with an icon, whichever of the game's three.</summary>
        private static Item LabelOf(ICodexWidget widget)
        {
            switch (widget)
            {
                case CodexLabelWithIcon one:
                    return LabelOf(one.label, one.icon, one.stringKey, one.batchedAnimPrefabSourceID, one.spriteName, (one as CodexLabelWithLargeIcon)?.linkID);
                case CodexIndentedLabelWithIcon one:
                    return LabelOf(one.label, one.icon, one.stringKey, one.batchedAnimPrefabSourceID, one.spriteName, null);
                default:
                    return null;
            }
        }

        private static Item LabelOf(CodexText label, CodexImage icon, string key, string prefab, string sprite, string link)
        {
            if (!string.IsNullOrEmpty(key))
            {
                label.stringKey = key;
            }
            if (!string.IsNullOrEmpty(prefab))
            {
                icon.batchedAnimPrefabSourceID = prefab;
            }
            if (!string.IsNullOrEmpty(sprite))
            {
                icon.spriteName = sprite;
            }
            Item item = PictureOf(icon);
            item.Name = UiText.Plain(label.text).Trim();
            item.Link = link ?? LinkOf(label.text);
            return item;
        }

        private static string LinkOf(string text)
        {
            return text != null && text.IndexOf("<link=", StringComparison.OrdinalIgnoreCase) >= 0 ? UI.ExtractLinkID(text) : null;
        }

        private void Read(ICodexWidget widget, int index)
        {
            bool head = Sections.Count == 0;
            switch (widget)
            {
                case CodexText text:
                    ReadText(text.text, text.style, null, index);
                    break;
                case CodexTextWithTooltip text:
                    ReadText(text.text, text.style, text.tooltip, index);
                    break;
                case CodexImage image when image.sprite != null:
                    if (head)
                    {
                        if (!Pictures.Exists(known => known.Icon == image.sprite && known.Colour == image.color))
                        {
                            Pictures.Add(PictureOf(image));
                        }
                    }
                    else
                    {
                        Here().Lines.Add(new Line { Kind = Kind.Picture, Item = PictureOf(image) });
                    }
                    break;
                case CodexSpacer _:
                case CodexLargeSpacer _:
                    if (current != null && !current.Empty)
                    {
                        current = null;
                    }
                    break;
                case CodexElementCategoryList list:
                    Section elements = Open(UiText.Plain(UI.CODEX.CATEGORYNAMES.ELEMENTS), true);
                    foreach (GameObject prefab in Assets.GetPrefabsWithTag(list.categoryTag))
                    {
                        elements.Tiles.Add(ItemOf(prefab.PrefabID(), null));
                    }
                    break;
                case CodexCollapsibleHeader header:
                    Open(UiText.Plain(header.label), true);
                    break;
                case CodexPreTitleLinks links:
                    Section references = Open(UiText.Plain(CODEX.HEADERS.REFERENCES), true);
                    foreach ((string label, string pageId, string iconId) in links.links)
                    {
                        references.Tiles.Add(new Item { Icon = Assets.GetSprite(iconId), Name = UiText.Plain(label), Link = pageId });
                    }
                    current = null;
                    break;
                case CodexVideo video:
                    Open(string.Empty, true).Lines.Add(new Line { Kind = Kind.Video, Video = video });
                    break;
                case CodexConversionPanel panel:
                    AddFlow(FlowOf(panel));
                    break;
                case CodexRecipePanel panel:
                    AddFlow(FlowOf(panel));
                    break;
                case CodexTemperatureTransitionPanel panel:
                    AddFlow(FlowOf(panel));
                    break;
                case CodexConfigurableConsumerRecipePanel panel when panel.data != null:
                    AddFlow(FlowOf(panel.data));
                    break;
                default:
                    if (LabelOf(widget) is Item item)
                    {
                        if (head && index == 0)
                        {
                            Kinds.Add(item);
                        }
                        else
                        {
                            Here().Lines.Add(new Line { Kind = Kind.Chip, Item = item });
                        }
                    }
                    break;
            }
        }

        // ---- Texts ----

        /// <summary>Without the markup our labels do not take over from the game's.</summary>
        private static string Bare(string text) => dropped.Replace(text ?? string.Empty, string.Empty);

        private void ReadText(string text, CodexTextStyle style, string tip, int index)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }
            bool head = Sections.Count == 0;
            if (style == CodexTextStyle.Title)
            {
                if (!head)
                {
                    Open(UiText.Plain(text).Trim(), true);
                }
                else if (UiText.Plain(text).Trim() is string title && title != CODEX.HEADERS.REFERENCES)
                {
                    Title = title;
                }
                return;
            }
            if (style == CodexTextStyle.Subtitle)
            {
                string name = UiText.Plain(text).Trim();
                if (head && Paragraphs.Count == 0 && index < 2 && !IsSectionName(name))
                {
                    Kinds.Add(new Item { Name = name });
                    return;
                }
                Open(name, false);
                return;
            }
            text = Bare(text);
            string trimmed = text.Trim();
            if (story)
            {
                Here(true).Lines.Add(new Line { Kind = Kind.Text, Text = trimmed });
                return;
            }
            if (trimmed.StartsWith("<i>", StringComparison.Ordinal) && trimmed.EndsWith("</i>", StringComparison.Ordinal))
            {
                flavour = trimmed;
                return;
            }
            foreach (string line in text.Split('\n'))
            {
                if (!string.IsNullOrWhiteSpace(line))
                {
                    ReadLine(line, tip);
                }
            }
        }

        /// <summary>Not what the article is about: a building without a description starts with these.</summary>
        private static bool IsSectionName(string name)
        {
            return name == CODEX.HEADERS.BUILDINGREQUIREMENTS || name == CODEX.HEADERS.BUILDINGEFFECTS || name == CODEX.HEADERS.BUILDINGCONSTRUCTIONPROPS
                || name == UI.CODEX.DETAILS || name == CODEX.HEADERS.TECH_UNLOCKS || name == CODEX.HEADERS.PREREQUISITE_TECH;
        }

        private void ReadLine(string line, string tip)
        {
            int indent = line.Length - line.TrimStart().Length;
            string body = line.Trim();
            bool bullet = body.StartsWith("•", StringComparison.Ordinal) || indent > 3, deep = indent > 6;
            body = body.TrimStart('•', ' ');
            string plain = UiText.Plain(body);
            if (pair.IsMatch(plain) && colon.Match(body) is Match cut && cut.Success)
            {
                Here().Lines.Add(new Line { Kind = Kind.Pair, Text = Whole(body.Substring(0, cut.Index)), Value = Whole(body.Substring(cut.Index + 1)).Trim(), Deep = deep, Tip = tip });
            }
            else if (heading.IsMatch(body) && plain.Length < 90)
            {
                Here().Lines.Add(new Line { Kind = Kind.Heading, Text = body, Deep = deep, Tip = tip });
            }
            else if (!bullet && current == null && (Paragraphs.Count == 0 || !Sections.Exists(section => section.Title.Length > 0)))
            {
                Paragraphs.Add(body);
            }
            else
            {
                Here().Lines.Add(new Line { Kind = bullet ? Kind.Bullet : Kind.Text, Text = body, Deep = deep, Tip = tip });
            }
        }

        /// <summary>One side of a cut line: bold or italics that began on the other side are closed, or go.</summary>
        private static string Whole(string text)
        {
            foreach (string tag in new[] { "b", "i", "u" })
            {
                string open = "<" + tag + ">", close = "</" + tag + ">";
                int opened = text.Split(new[] { open }, StringSplitOptions.None).Length, closed = text.Split(new[] { close }, StringSplitOptions.None).Length;
                if (opened != closed)
                {
                    text = text.Replace(open, string.Empty).Replace(close, string.Empty);
                }
            }
            return text;
        }

        // ---- What becomes what ----

        private void AddFlow(Flow flow)
        {
            if (flow == null || flow.In.Count + flow.Out.Count == 0)
            {
                return;
            }
            Section section = Here(true);
            section.Wide = true;
            section.Flows.Add(flow);
        }

        private static Item ItemOf(Tag tag, string amount)
        {
            GameObject prefab = Assets.TryGetPrefab(tag);
            Element element = ElementLoader.GetElement(tag);
            Tuple<Sprite, Color> look = element != null ? Def.GetUISprite(element) : prefab != null ? Def.GetUISprite(prefab)
                : Assets.GetSprite(tag.Name) is Sprite sprite ? new Tuple<Sprite, Color>(sprite, Color.white) : null;
            string name = tag.ProperName();
            // Some items have a name on their prefab only.
            if (name.StartsWith("MISSING.", StringComparison.Ordinal) || name == tag.Name && prefab != null)
            {
                name = prefab != null ? prefab.GetProperName() : tag.Name;
            }
            Item item = new Item { Icon = look?.first, Colour = look?.second ?? Color.white, Name = UiText.Plain(name), Link = LinkOf(name), Amount = amount };
            if (prefab != null && prefab.TryGetComponent(out Edible food))
            {
                item.Tip = item.Name + "\n    • " + string.Format(UI.GAMEOBJECTEFFECTS.FOOD_QUALITY, GameUtil.GetFormattedFoodQuality(food.GetQuality()));
            }
            return item;
        }

        private static void Add(List<Item> to, ElementUsage[] uses)
        {
            foreach (ElementUsage use in uses)
            {
                if (use.tag != Tag.Invalid)
                {
                    to.Add(ItemOf(use.tag, use.customFormating != null ? use.customFormating(use.tag, use.amount, use.continuous)
                        : GameUtil.GetFormattedByTag(use.tag, use.amount, use.continuous ? GameUtil.TimeSlice.PerCycle : GameUtil.TimeSlice.None)));
                }
            }
        }

        private static Flow FlowOf(CodexConversionPanel panel)
        {
            Flow flow = new Flow { Aid = panel.aidIcon };
            Add(flow.In, panel.ins);
            Add(flow.Out, panel.outs);
            if (panel.Converter != null)
            {
                flow.Via = ItemOf(panel.Converter.PrefabID(), null);
            }
            return flow;
        }

        private static Flow FlowOf(CodexRecipePanel panel)
        {
            Flow flow = new Flow();
            if (panel.recipe is Recipe simple)
            {
                simple.Ingredients.ForEach(need => flow.In.Add(ItemOf(need.tag, GameUtil.GetFormattedByTag(need.tag, need.amount))));
                flow.Out.Add(ItemOf(simple.Result, GameUtil.GetFormattedByTag(simple.Result, simple.OutputUnits)));
                return flow;
            }
            ComplexRecipe recipe = panel.complexRecipe;
            if (recipe == null || !Game.IsCorrectDlcActiveForCurrentSave(recipe))
            {
                return null;
            }
            foreach (ComplexRecipe.RecipeElement one in recipe.ingredients)
            {
                flow.In.Add(ItemOf(one.material, GameUtil.GetFormattedByTag(one.material, one.amount)));
            }
            foreach (ComplexRecipe.RecipeElement one in recipe.results)
            {
                flow.Out.Add(ItemOf(one.material, GameUtil.GetFormattedByTag(one.material, one.amount)));
            }
            if (recipe.fabricators != null && recipe.fabricators.Count > 0)
            {
                flow.Via = ItemOf(recipe.fabricators[0], GameUtil.GetFormattedTime(recipe.time));
            }
            return flow;
        }

        private static Flow FlowOf(IConfigurableConsumerOption option)
        {
            Flow flow = new Flow();
            foreach (IConfigurableConsumerIngredient need in option.GetIngredients())
            {
                Tag[] tags = need.GetIDSets();
                if (tags.Length > 0)
                {
                    flow.In.Add(ItemOf(tags[0], GameUtil.GetFormattedByTag(tags[0], need.GetAmount())));
                }
            }
            flow.Out.Add(new Item { Icon = option.GetIcon(), Name = UiText.Plain(option.GetName()), Tip = option.GetDescription() });
            return flow;
        }

        private static Flow FlowOf(CodexTemperatureTransitionPanel panel)
        {
            Element source = panel.sourceElement, main, second = null;
            Flow flow = new Flow();
            float part = 0f;
            switch (panel.transitionType)
            {
                case CodexTemperatureTransitionPanel.TransitionType.HEAT:
                    main = source.highTempTransition;
                    second = ElementLoader.FindElementByHash(source.highTempTransitionOreID);
                    part = source.highTempTransitionOreMassConversion;
                    flow.Hot = true;
                    flow.Change = GameUtil.GetFormattedTemperature(source.highTemp);
                    flow.ChangeWord = PcScreensText.Above;
                    break;
                case CodexTemperatureTransitionPanel.TransitionType.COOL:
                    main = source.lowTempTransition;
                    second = ElementLoader.FindElementByHash(source.lowTempTransitionOreID);
                    part = source.lowTempTransitionOreMassConversion;
                    flow.Cold = true;
                    flow.Change = GameUtil.GetFormattedTemperature(source.lowTemp);
                    flow.ChangeWord = PcScreensText.Below;
                    break;
                default:
                    main = ElementLoader.FindElementByHash(source.sublimateId);
                    if (main == null && Assets.TryGetPrefab(source.tag) is GameObject ore && ore.TryGetComponent(out Sublimates gas))
                    {
                        main = ElementLoader.FindElementByHash(gas.info.sublimatedElement);
                    }
                    flow.Change = panel.transitionType == CodexTemperatureTransitionPanel.TransitionType.SUBLIMATE ? CODEX.FORMAT_STRINGS.SUBLIMATION_NAME : CODEX.FORMAT_STRINGS.OFFGASS_NAME;
                    break;
            }
            if (main == null)
            {
                return null;
            }
            // The shares matter only where there are two.
            flow.In.Add(ItemOf(source.tag, second != null ? GameUtil.GetFormattedMass(1f) : null));
            flow.Out.Add(ItemOf(main.tag, second != null ? GameUtil.GetFormattedMass(1f - part) : null));
            if (second != null)
            {
                flow.Out.Add(ItemOf(second.tag, GameUtil.GetFormattedMass(part)));
            }
            return flow;
        }

        // ---- The order ----

        /// <summary>What the article itself makes first, then its plain values, then the rest as the game has it.</summary>
        private void Arrange()
        {
            string entries = CODEX.HEADERS.SUBENTRIES;
            entries = entries.Substring(0, Mathf.Max(0, entries.IndexOf("{0}", StringComparison.Ordinal)));
            Section values = null;
            List<Section> kept = new List<Section>();
            foreach (Section section in Sections)
            {
                // The game's list of the parts: they have tabs.
                if (section.Empty || Tabs.Count > 0 && entries.Length > 1 && section.Title.StartsWith(entries, StringComparison.Ordinal))
                {
                    continue;
                }
                if (section.Title.Length == 0 && section.Flows.Count == 0 && section.Tiles.Count == 0 && section.Lines.Count > 0)
                {
                    if (section.Lines.TrueForAll(line => line.Kind == Kind.Pair))
                    {
                        if (values != null)
                        {
                            values.Lines.AddRange(section.Lines);
                            values.Parts.AddRange(section.Parts);
                            continue;
                        }
                        section.Title = PcScreensText.Properties;
                        values = section;
                    }
                    else if (section.Lines[0].Kind == Kind.Heading)
                    {
                        section.Title = UiText.Plain(section.Lines[0].Text).TrimEnd(':', '：', ' ');
                        section.Lines.RemoveAt(0);
                    }
                }
                kept.Add(section);
            }
            Sections = kept.OrderBy(section => section.Flows.Count > 0 && section.Flows.Count < 4 && section.Flows.TrueForAll(IsOwn) ? 0 : section == values ? 1 : 2).ToList();
        }
    }
}
