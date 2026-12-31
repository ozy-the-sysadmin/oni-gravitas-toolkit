using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using OniKit.Ui;
using TMPro;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Draws the right side of the Database window: an article (<see cref="PcDatabaseArticle"/>), or tiles. Values stand
    /// right-aligned, short sections share two columns, and what becomes what is one line of pictures.
    /// </summary>
    internal sealed class PcDatabasePage
    {
        private const float Gap = 34f;
        private const float PairHeight = 30f;
        private const float FlowHeight = 60f;
        private const float ReadingWidth = 900f;
        private const float ArtHeight = 150f;
        private const int LongList = 24;

        private static readonly Regex link = new Regex("<link=\"([^\"]*)\">(.*?)</link>", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Singleline);
        private static readonly Regex aside = new Regex(@"^(.*\S)\s*[\((]([^()()]*)[\))]$", RegexOptions.Compiled | RegexOptions.Singleline);
        // What the game writes smaller in an amount ("max.", "when happy"), some of it on a line of its own.
        private static readonly Regex small = new Regex(@"<size=[^>]*>(.*?)</size>", RegexOptions.Compiled | RegexOptions.Singleline);
        private static readonly Regex perSecond = new Regex(@"^\(([^()]*)\)\s*(.+)$", RegexOptions.Compiled);

        /// <summary>The game styles links by itself unless a text already holds its style.</summary>
        private const string OwnLinks = "<b><style=\"KLink\"></style></b>";

        private readonly PcDatabaseIndex index;
        private readonly Action<string> go;
        private readonly Action<int> showAll;
        private readonly HashSet<int> shownWhole;
        private readonly Dictionary<ContentContainer, float> places = new Dictionary<ContentContainer, float>();
        private PcDatabaseArticle article;

        public PcDatabasePage(PcDatabaseIndex index, Action<string> go, Action<int> showAll, HashSet<int> shownWhole)
        {
            this.index = index;
            this.go = go;
            this.showAll = showAll;
            this.shownWhole = shownWhole;
        }

        private static PcTheme T => PcTheme.Current;

        private static bool Light => T.PanelBase.grayscale > 0.5f;

        /// <summary>Where a part of the game's article stands on the page.</summary>
        public bool PlaceOf(ContentContainer part, out float y) => places.TryGetValue(part, out y);

        // ---- An article ----

        /// <summary>Returns the height.</summary>
        public float Draw(Transform parent, PcDatabaseArticle shown, float w)
        {
            article = shown;
            places.Clear();
            float y = DrawTabs(parent, w);
            y = DrawTop(parent, y, w) + 20f;
            List<(PcDatabaseArticle.Section, int)> narrow = new List<(PcDatabaseArticle.Section, int)>();
            for (int i = 0; i < shown.Sections.Count; i++)
            {
                PcDatabaseArticle.Section section = shown.Sections[i];
                if (section.Wide || section.Locked)
                {
                    y = DrawColumns(parent, narrow, y, w);
                    y += DrawSection(parent, section, i, y, 0f, w) + 18f;
                }
                else
                {
                    narrow.Add((section, i));
                }
            }
            return DrawColumns(parent, narrow, y, w);
        }

        private float DrawTabs(Transform parent, float w)
        {
            if (article.Tabs.Count + (article.HasAbout ? 1 : 0) < 2)
            {
                return 0f;
            }
            float x = 0f, y = 0f;
            void Tab(string name, Sprite icon, Color colour, bool on, string id)
            {
                float textW = UiText.Width(name, UiText.Body(16, T.T1, true)) + 4f, tabW = textW + (icon != null ? 65f : 28f);
                if (x + tabW > w)
                {
                    x = 0f;
                    y += 52f;
                }
                RectTransform rt = PcKit.Rect(parent, "Tab " + name, x, y, tabW, 46f);
                PcButton button = PcWindow.Clickable(rt, PcTheme.A(T.Ink, 0.05f), PcTheme.A(T.Ink, 0.12f), 9f, () => go(id));
                if (on)
                {
                    button.RestColour = button.HoverColour = T.Chosen;
                    button.Refresh();
                    UiKit.Image(UiKit.Fill(rt, "Ring"), T.ChosenRing, PcShapes.Outline(9f, 0f, 1.5f));
                }
                if (icon != null)
                {
                    PcKit.Icon(rt, "Icon", icon, 9f, 6f, 34f, 34f, colour);
                }
                PcKit.Label(rt, "Name", name, icon != null ? 51f : 14f, 0f, textW, 46f, 16f, on ? T.ChosenText : T.T1, true).overflowMode = TextOverflowModes.Overflow;
                x += tabW + 6f;
            }
            if (article.HasAbout)
            {
                Tab(PcScreensText.About, null, Color.white, article.Tab == null, article.Tabs[0].Entry.id);
            }
            foreach (PcDatabaseIndex.Page tab in article.Tabs)
            {
                Tab(tab.Name, tab.Icon, tab.Colour, article.Tab == tab, tab.Id);
            }
            return y + 62f;
        }

        private float DrawTop(Transform parent, float y, float w)
        {
            float x = 0f, bottom = y;
            if (article.Pictures.Count > 0)
            {
                float artW = 28f;
                foreach (PcDatabaseArticle.Item picture in article.Pictures)
                {
                    artW += PictureWidth(picture) + 12f;
                }
                artW = Mathf.Max(150f, artW - 12f);
                RectTransform back = PcKit.Rect(parent, "Art", 0f, y, artW, ArtHeight);
                UiKit.Image(back, PcTheme.A(T.Ink, 0.05f), PcShapes.Fill(Mathf.Min(12f, T.Radius), 0f));
                float at = (artW - article.Pictures.Sum(PictureWidth) - 12f * (article.Pictures.Count - 1)) / 2f;
                foreach (PcDatabaseArticle.Item picture in article.Pictures)
                {
                    PcKit.Icon(back, "Picture", picture.Icon, at, 12f, PictureWidth(picture), ArtHeight - 24f, picture.Colour);
                    at += PictureWidth(picture) + 12f;
                }
                x = artW + 24f;
                bottom = y + ArtHeight;
            }
            float room = w - x, textW = Mathf.Min(room, ReadingWidth);
            LocText title = PcKit.Label(parent, "Title", string.Empty, x, y, room, 44f, 34f, T.T0, false, true);
            PcKit.SetFitted(title, article.Title, room, 34f, 26f, 44f);
            y += 48f;
            if (article.Kinds.Count > 0)
            {
                float at = x;
                foreach (PcDatabaseArticle.Item kind in article.Kinds)
                {
                    bool leads = Leads(kind.Link);
                    float nameW = Mathf.Min(room - 34f, UiText.Width(kind.Name, UiText.Body(16, T.T2, true)) + 4f), itemW = nameW + (kind.Icon != null ? 32f : 0f);
                    if (at > x && at + itemW > x + room)
                    {
                        at = x;
                        y += 30f;
                    }
                    RectTransform rt = PcKit.Rect(parent, "Kind " + kind.Name, at, y, itemW, 28f);
                    if (kind.Icon != null)
                    {
                        PcKit.Icon(rt, "Icon", kind.Icon, 0f, 2f, 24f, 24f, kind.Colour);
                    }
                    Rich(rt, leads ? "<link=\"" + kind.Link + "\">" + kind.Name + "</link>" : kind.Name, kind.Icon != null ? 32f : 0f, 3f, nameW + 4f, 15.5f, T.T2, true, false);
                    at += itemW + 14f;
                }
                y += 34f;
            }
            foreach (string paragraph in article.Paragraphs)
            {
                y += Rich(parent, paragraph, x, y, textW, 16.5f, T.T1, false, false) + 8f;
            }
            return Mathf.Max(y, bottom);
        }

        private static float PictureWidth(PcDatabaseArticle.Item picture)
        {
            Rect size = picture.Icon != null ? picture.Icon.rect : new Rect(0f, 0f, 1f, 1f);
            return Mathf.Min(250f, (ArtHeight - 24f) * size.width / Mathf.Max(1f, size.height));
        }

        /// <summary>Sections in two columns, cut where both are closest in height; the order goes down, then right.</summary>
        private float DrawColumns(Transform parent, List<(PcDatabaseArticle.Section Section, int Index)> sections, float y, float w)
        {
            if (sections.Count == 0)
            {
                return y;
            }
            float half = (w - Gap) / 2f;
            if (sections.Count == 1)
            {
                (PcDatabaseArticle.Section section, int number) = sections[0];
                sections.Clear();
                if (section.Lines.Count > 4 && section.Lines.TrueForAll(line => line.Kind == PcDatabaseArticle.Kind.Pair))
                {
                    // One long list of values goes on in the second column.
                    foreach (ContentContainer part in section.Parts)
                    {
                        places[part] = y;
                    }
                    Head(parent, section.Title, y, 0f, w, 0);
                    int cut = (section.Lines.Count + 1) / 2;
                    float left = DrawLines(parent, section, number, 0, cut, y + 34f, 0f, half), right = DrawLines(parent, section, number, cut, section.Lines.Count, y + 34f, half + Gap, half);
                    return y + 34f + Mathf.Max(left, right) + 18f;
                }
                bool alone = section.Lines.Exists(line => line.Kind == PcDatabaseArticle.Kind.Chip) || section.Lines.Count > 8;
                return y + DrawSection(parent, section, number, y, 0f, alone ? w : half) + 18f;
            }
            float[] heights = new float[sections.Count];
            RectTransform[] boxes = new RectTransform[sections.Count];
            for (int i = 0; i < sections.Count; i++)
            {
                boxes[i] = PcKit.Rect(parent, "Section " + sections[i].Section.Title, 0f, y, half, 10f);
                heights[i] = DrawSection(boxes[i], sections[i].Section, sections[i].Index, 0f, 0f, half) + 18f;
            }
            float all = heights.Sum(), first = 0f, best = float.MaxValue;
            int split = 1;
            for (int i = 1; i < sections.Count; i++)
            {
                first += heights[i - 1];
                float tallest = Mathf.Max(first, all - first);
                if (tallest < best - 0.5f)
                {
                    best = tallest;
                    split = i;
                }
            }
            float at = y;
            for (int i = 0; i < sections.Count; i++)
            {
                if (i == split)
                {
                    at = y;
                }
                UiKit.Place(boxes[i], i < split ? 0f : half + Gap, at, half, heights[i]);
                foreach (ContentContainer part in sections[i].Section.Parts)
                {
                    places[part] = at;
                }
                at += heights[i];
            }
            sections.Clear();
            return y + best;
        }

        /// <summary>The heading, with how many it has.</summary>
        private static float Head(Transform parent, string title, float y, float x, float w, int count)
        {
            if (title.Length == 0)
            {
                return 0f;
            }
            PcKit.Caption(parent, title, x, y + 5f, w);
            if (count > 1)
            {
                PcKit.Label(parent, "Count", count.ToString(), x + w - 60f, y + 5f, 50f, 18f, 14f, T.SectionText, false, false, TextAlignmentOptions.Right);
            }
            return 34f;
        }

        private float DrawSection(Transform parent, PcDatabaseArticle.Section section, int number, float y, float x, float w)
        {
            float top = y;
            foreach (ContentContainer part in section.Parts)
            {
                places[part] = y;
            }
            if (section.Locked)
            {
                PcKit.Label(parent, "Locked", PcScreensText.NotFoundYet, x, y, w, 30f, 16.5f, T.T2);
                return 34f;
            }
            y += Head(parent, section.Title, y, x, w, section.Flows.Count);
            bool whole = shownWhole.Contains(number);
            int lines = whole || section.Lines.Count <= LongList + 6 ? section.Lines.Count : LongList;
            y += DrawLines(parent, section, number, 0, lines, y, x, w);
            if (section.Tiles.Count > 0)
            {
                y += DrawTiles(parent, section.Tiles, y + 4f, x, w, 138f, 142f, 78f) + 4f;
            }
            int flows = section.Flows.Count;
            if (flows > 0)
            {
                bool simple = section.Flows.TrueForAll(flow => article.IsOwn(flow) && flow.In.Count < 2 && flow.Out.Count < 2);
                int limit = simple ? 12 : 6;
                flows = whole || flows <= limit + 1 ? flows : limit;
                y += DrawFlows(parent, section.Flows, flows, y + 4f, x, w, simple && section.Flows.Count > 1) + 4f;
            }
            int hidden = Mathf.Max(section.Lines.Count - lines, section.Flows.Count - flows);
            if (hidden > 0)
            {
                PcWindow.TextButton(parent, string.Format(PcScreensText.ShowAll, Mathf.Max(section.Lines.Count, section.Flows.Count)), null, x, y + 8f, false, () => showAll(number), out _);
                y += 50f;
            }
            return y - top;
        }

        // ---- Lines ----

        private float DrawLines(Transform parent, PcDatabaseArticle.Section section, int number, int from, int to, float y, float x, float w)
        {
            float top = y, chipX = 0f;
            bool chips = false;
            for (int i = from; i < to; i++)
            {
                PcDatabaseArticle.Line line = section.Lines[i];
                if (line.Kind == PcDatabaseArticle.Kind.Chip)
                {
                    float chipW = ChipWidth(line.Item, line.Value);
                    if (!chips)
                    {
                        y += 4f;
                        chips = true;
                        chipX = 0f;
                    }
                    else if (chipX + chipW > w)
                    {
                        chipX = 0f;
                        y += 50f;
                    }
                    Chip(parent, line.Item, line.Value, x + chipX, y, Mathf.Min(chipW, w), go);
                    chipX += chipW + 8f;
                    continue;
                }
                if (chips)
                {
                    y += 50f;
                    chips = false;
                }
                float inset = 8f + (line.Deep ? 18f : 0f);
                switch (line.Kind)
                {
                    case PcDatabaseArticle.Kind.Pair:
                        y += DrawPair(parent, line, x + inset, y, w - inset - 8f);
                        break;
                    case PcDatabaseArticle.Kind.Heading:
                        y += 5f + Rich(parent, line.Text, x + inset, y + 5f, w - inset, 15f, T.T2, true, false, line.Tip) + 3f;
                        break;
                    case PcDatabaseArticle.Kind.Bullet:
                        y += Mathf.Max(PairHeight, Rich(parent, line.Text, x + inset, y + 4f, w - inset - 8f, 16f, T.T1, false, false, line.Tip) + 6f);
                        break;
                    case PcDatabaseArticle.Kind.Picture:
                        Rect size = line.Item.Icon.rect;
                        float pictureH = Mathf.Min(190f, size.height, w * size.height / Mathf.Max(1f, size.width));
                        PcKit.Icon(parent, "Picture", line.Item.Icon, x, y + 4f, Mathf.Min(w, pictureH * size.width / Mathf.Max(1f, size.height)), pictureH, line.Item.Colour);
                        y += pictureH + 12f;
                        break;
                    case PcDatabaseArticle.Kind.Video:
                        y += DrawVideo(parent, line.Video, x, y + 4f, w) + 12f;
                        break;
                    default:
                        y += Rich(parent, line.Text, x, y + 3f, Mathf.Min(w, ReadingWidth), 16.5f, T.T1, false, false, line.Tip) + 11f;
                        break;
                }
            }
            return y + (chips ? 50f : 0f) - top;
        }

        /// <summary>A name and its value at the right; what the game adds in brackets goes under it.</summary>
        private float DrawPair(Transform parent, PcDatabaseArticle.Line line, float x, float y, float w)
        {
            string value = line.Value, more = null;
            if (aside.Match(value) is Match cut && cut.Success)
            {
                value = cut.Groups[1].Value;
                more = cut.Groups[2].Value;
            }
            float nameW = UiText.Width(UiText.Plain(line.Text), UiText.Body(16, T.T2)) + 6f, valueW = UiText.Width(UiText.Plain(value), UiText.Body(16, T.T0, true)) + 6f;
            if (nameW + valueW + 14f > w)
            {
                // The shorter one keeps its line.
                float share = (w - 14f) * 0.55f;
                valueW = nameW < w - 14f - share ? w - 14f - nameW : Mathf.Min(valueW, share);
                nameW = w - 14f - valueW;
            }
            float left = Rich(parent, line.Text, x, y + 4f, nameW, 16f, T.T2, false, false, line.Tip);
            float right = Rich(parent, value, x + w - valueW, y + 4f, valueW, 16f, T.T0, true, true, line.Tip);
            if (more != null)
            {
                right += Rich(parent, more, x + nameW + 14f, y + 3f + right, w - nameW - 14f, 14f, T.T2, false, true, line.Tip);
            }
            return Mathf.Max(PairHeight, Mathf.Max(left, right) + 7f);
        }

        /// <summary>The game's own video box, with its player.</summary>
        private static float DrawVideo(Transform parent, CodexVideo video, float x, float y, float w)
        {
            float width = Mathf.Min(w, 480f), height = width * 9f / 16f;
            RectTransform holder = PcKit.Rect(parent, "Video", x, y, width, height);
            GameObject box = Util.KInstantiateUI(ManagementMenu.Instance.codexScreen.prefabVideoWidget, holder.gameObject, true);
            video.ConfigureVideo(box.GetComponent<VideoWidget>(), video.name, video.overlayName, video.overlayTexts);
            UiKit.Stretch((RectTransform)box.transform);
            return height;
        }

        // ---- Pictures with names ----

        private bool Leads(string to) => to != null && !(article != null && article.IsSelf(to)) && index.Find(to) != null;

        public static float ChipWidth(PcDatabaseArticle.Item item, string value)
        {
            return (item.Icon != null ? 49f : 14f) + UiText.Width(item.Name, UiText.Body(16, T.T1, true)) + 3f
                + (string.IsNullOrEmpty(value) ? 0f : 9f + UiText.Width(value, UiText.Body(16, T.T0, true)) + 3f) + 14f;
        }

        /// <summary>A small plate with a picture, a name and maybe an amount; returns its width.</summary>
        public float Chip(Transform parent, PcDatabaseArticle.Item item, string value, float x, float y, float w, Action<string> open)
        {
            if (w <= 0f)
            {
                w = ChipWidth(item, value);
            }
            RectTransform rt = PcKit.Rect(parent, "Chip " + item.Name, x, y, w, 44f);
            if (Leads(item.Link))
            {
                PcWindow.Clickable(rt, PcTheme.A(T.Ink, 0.06f), PcTheme.A(T.Ink, 0.14f), 9f, () => open(item.Link));
            }
            else
            {
                UiKit.Image(rt, PcTheme.A(T.Ink, 0.06f), PcShapes.Fill(9f, 0f), true);
            }
            float at = 14f;
            if (item.Icon != null)
            {
                PcKit.Icon(rt, "Icon", item.Icon, 8f, 6f, 32f, 32f, item.Colour);
                at = 49f;
            }
            float valueW = string.IsNullOrEmpty(value) ? 0f : UiText.Width(value, UiText.Body(16, T.T0, true)) + 3f;
            PcKit.SetLines(PcKit.Label(rt, "Name", string.Empty, at, 0f, w - at - 14f - (valueW > 0f ? valueW + 9f : 0f), 44f, 16f, T.T1, true), item.Name);
            if (valueW > 0f)
            {
                PcKit.Label(rt, "Value", value, w - 14f - valueW, 0f, valueW, 44f, 16f, T.T0, true).overflowMode = TextOverflowModes.Overflow;
            }
            PcKit.Tip(rt.gameObject, item.Tip);
            return w;
        }

        /// <summary>Large pictures over their names, as many beside each other as fit; returns the height.</summary>
        public float DrawTiles(Transform parent, IReadOnlyList<PcDatabaseArticle.Item> tiles, float y, float x, float w, float least, float height, float picture)
        {
            const float gap = 8f;
            int columns = Mathf.Max(1, Mathf.FloorToInt((w + gap) / (least + gap)));
            float tileW = (w - gap * (columns - 1)) / columns;
            for (int i = 0; i < tiles.Count; i++)
            {
                PcDatabaseArticle.Item tile = tiles[i];
                RectTransform rt = PcKit.Rect(parent, "Tile " + tile.Name, x + i % columns * (tileW + gap), y + i / columns * (height + gap), tileW, height);
                if (Leads(tile.Link))
                {
                    PcWindow.Clickable(rt, PcTheme.A(T.Ink, 0.05f), PcTheme.A(T.Ink, 0.13f), Mathf.Min(11f, T.Radius), () => go(tile.Link));
                }
                else
                {
                    UiKit.Image(rt, PcTheme.A(T.Ink, 0.05f), PcShapes.Fill(Mathf.Min(11f, T.Radius), 0f), true);
                }
                float iconTop = (height - picture - 46f) / 2f + 2f;
                PcKit.Icon(rt, "Icon", tile.Icon, 10f, iconTop, tileW - 20f, picture, tile.Colour);
                PcKit.SetLines(PcKit.Label(rt, "Name", string.Empty, 6f, iconTop + picture + 2f, tileW - 12f, 46f, 15.5f, T.T1, true, false, TextAlignmentOptions.Center), tile.Name);
                PcKit.Tip(rt.gameObject, tile.Tip);
            }
            return (tiles.Count + columns - 1) / columns * (height + gap);
        }

        // ---- What becomes what ----

        private float DrawFlows(Transform parent, List<PcDatabaseArticle.Flow> flows, int count, float y, float x, float w, bool two)
        {
            float top = y;
            if (two)
            {
                float half = (w - 24f) / 2f;
                for (int i = 0; i < count; i += 2)
                {
                    float left = DrawFlow(parent, flows[i], y, x, half, false), right = i + 1 < count ? DrawFlow(parent, flows[i + 1], y, x + half + 24f, half, false) : 0f;
                    y += Mathf.Max(left, right);
                }
                return y - top;
            }
            for (int i = 0; i < count; i++)
            {
                y += DrawFlow(parent, flows[i], y, x, w, i % 2 == 0);
            }
            return y - top;
        }

        private float DrawFlow(Transform parent, PcDatabaseArticle.Flow flow, float y, float x, float w, bool plate)
        {
            const float gap = 12f;
            RectTransform row = PcKit.Rect(parent, "Flow", x, y, w, FlowHeight);
            float at = 8f, line = 0f;
            void Room(float needed)
            {
                if (at > 8f && at + needed > w - 8f)
                {
                    at = 8f;
                    line += FlowHeight - 8f;
                }
            }
            void Arrow()
            {
                Room(22f);
                PcKit.Icon(row, "Arrow", PcGlyphs.To, at, line + 19f, 22f, 22f, T.T2);
                at += 22f + gap;
            }
            void One(PcDatabaseArticle.Item item)
            {
                Room(ItemWidth(item, out _, out _));
                at += DrawItem(row, item, at, line + 7f, w - 16f) + gap;
            }
            flow.In.ForEach(One);
            bool own = article.IsOwn(flow);
            if (flow.Change != null)
            {
                Arrow();
                float wordW = flow.ChangeWord != null ? UiText.Width(flow.ChangeWord, UiText.Body(15, T.T2)) + 3f : 0f, changeW = Mathf.Max(wordW, UiText.Width(flow.Change, UiText.Body(17, T.T0, true)) + 4f);
                Room(changeW);
                Color colour = flow.Hot ? T.Danger : flow.Cold ? Light ? new Color32(47, 98, 184, 255) : new Color32(111, 163, 240, 255) : T.T0;
                if (flow.ChangeWord != null)
                {
                    PcKit.Label(row, "Word", flow.ChangeWord, at, line + 10f, changeW, 18f, 14.5f, T.T2).overflowMode = TextOverflowModes.Overflow;
                }
                PcKit.Label(row, "Change", flow.Change, at, line + (flow.ChangeWord != null ? 28f : 18f), changeW, 24f, 16.5f, colour, true).overflowMode = TextOverflowModes.Overflow;
                at += changeW + gap;
            }
            else if (flow.Via != null && !own)
            {
                if (flow.In.Count > 0)
                {
                    Arrow();
                }
                One(flow.Via);
            }
            else if (!string.IsNullOrEmpty(flow.Via?.Amount))
            {
                Arrow();
                float timeW = UiText.Width(flow.Via.Amount, UiText.Body(17, T.T0, true)) + 4f;
                Room(timeW);
                PcKit.Label(row, "Time", flow.Via.Amount, at, line + 18f, timeW, 24f, 16.5f, T.T0, true).overflowMode = TextOverflowModes.Overflow;
                at += timeW + gap;
            }
            if (flow.Out.Count > 0 && (flow.In.Count > 0 || flow.Via != null && !own || flow.Change != null))
            {
                Arrow();
            }
            flow.Out.ForEach(One);
            if (flow.Aid != null && Def.GetUISprite(flow.Aid.spriteName) is Tuple<Sprite, Color> aid && aid.first != null)
            {
                Room(38f);
                PcButton help = PcKit.Button(row, "Aid", at, line + 12f, 36f, 36f, aid.first, 26f, null, flow.Aid.tooltip, () => flow.Aid.onClickActions?.Invoke());
                help.IconTint = aid.second;
                help.Refresh();
            }
            float height = line + FlowHeight;
            row.sizeDelta = new Vector2(w, height);
            if (plate)
            {
                UiKit.Image(row, PcTheme.A(T.Ink, 0.04f), PcShapes.Fill(Mathf.Min(10f, T.Radius), 0f));
            }
            return height;
        }

        /// <summary>The amount, and beside it the same per second and the game's small words, where it has them.</summary>
        private static float ItemWidth(PcDatabaseArticle.Item item, out string amount, out string more)
        {
            string raw = item.Amount ?? string.Empty, words = null;
            if (small.Match(raw) is Match note && note.Success)
            {
                words = UiText.Plain(note.Groups[1].Value).Trim();
                raw = small.Replace(raw, string.Empty);
            }
            amount = UiText.Plain(raw).Replace('\n', ' ').Trim();
            more = null;
            if (perSecond.Match(amount) is Match both && both.Success)
            {
                amount = both.Groups[2].Value;
                more = both.Groups[1].Value;
            }
            if (!string.IsNullOrEmpty(words))
            {
                more = more != null ? more + " · " + words : words;
            }
            float name = UiText.Width(item.Name, amount.Length > 0 ? UiText.Body(15, T.T2) : UiText.Body(17, T.T0, true));
            float value = amount.Length > 0 ? UiText.Width(amount, UiText.Body(17, T.T0, true)) + (more != null ? 9f + UiText.Width(more, UiText.Body(14, T.T2)) : 0f) : 0f;
            return 7f + 38f + 9f + Mathf.Max(name, value) + 11f;
        }

        private float DrawItem(Transform parent, PcDatabaseArticle.Item item, float x, float y, float most)
        {
            const float text = 54f;
            float w = Mathf.Min(most, ItemWidth(item, out string amount, out string more));
            RectTransform rt = PcKit.Rect(parent, "Item " + item.Name, x, y, w, 46f);
            if (Leads(item.Link))
            {
                PcWindow.Clickable(rt, Color.clear, PcTheme.A(T.Ink, 0.12f), 8f, () => go(item.Link));
            }
            else
            {
                UiKit.Image(rt, Color.clear, null, item.Tip != null);
            }
            PcKit.Icon(rt, "Icon", item.Icon, 7f, 4f, 38f, 38f, item.Colour);
            if (amount.Length == 0)
            {
                PcKit.SetLines(PcKit.Label(rt, "Name", string.Empty, text, 0f, w - text - 4f, 46f, 16.5f, T.T0, true), item.Name);
            }
            else
            {
                float amountW = UiText.Width(amount, UiText.Body(17, T.T0, true)) + 2f;
                PcKit.Label(rt, "Amount", amount, text, 3f, amountW, 22f, 16.5f, T.T0, true).overflowMode = TextOverflowModes.Overflow;
                if (more != null)
                {
                    PcKit.Label(rt, "PerSecond", more, text + amountW + 7f, 4f, w - text - amountW - 7f, 22f, 14f, T.T2).overflowMode = TextOverflowModes.Overflow;
                }
                PcKit.SetLines(PcKit.Label(rt, "Name", string.Empty, text, 23f, w - text - 4f, 20f, 14.5f, T.T2), item.Name);
            }
            PcKit.Tip(rt.gameObject, item.Tip);
            return w;
        }

        // ---- Texts with links ----

        /// <summary>A text of the game on as many lines as it needs, its links in the theme's look; returns its height.</summary>
        private float Rich(Transform parent, string text, float x, float y, float w, float size, Color colour, bool bold, bool right, string tip = null)
        {
            bool leads = false;
            string ink = Hex(Light ? T.Acc : T.T0), line = Hex(T.Acc);
            string shown = link.Replace(text, m =>
            {
                if (!Leads(m.Groups[1].Value))
                {
                    return m.Groups[2].Value;
                }
                leads = true;
                return "<link=\"" + m.Groups[1].Value + "\"><color=" + line + "><u><color=" + ink + ">" + m.Groups[2].Value + "</color></u></color></link>";
            });
            LocText label = PcKit.Label(parent, "Text", string.Empty, x, y, w, size * 1.4f, size, colour, bold, false, right ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft);
            label.richText = true;
            label.lineSpacing = 6f;
            label.maxVisibleLines = 99999;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            label.AllowLinks = leads;
            UiKit.SetText(label, leads ? OwnLinks + shown : shown);
            float h = UiText.WrappedHeight(label, w);
            UiKit.Place(label.rectTransform, x, y, w, h);
            if (!string.IsNullOrEmpty(tip))
            {
                label.raycastTarget = true;
                PcKit.Tip(label.gameObject, tip);
            }
            return h;
        }

        private static string Hex(Color colour) => "#" + ColorUtility.ToHtmlStringRGB(colour);
    }
}
