using System;
using System.Collections.Generic;
using System.Linq;
using OniKit.Ui;
using STRINGS;
using TMPro;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The game's database (<see cref="CodexScreen"/>). At the left the categories, or the neighbours of the article read, or
    /// what the search finds; at the right the article. Every link of the game leads through
    /// <see cref="CodexScreen.ChangeArticle"/>, which comes here while this window stands for that screen.
    /// </summary>
    internal sealed class PcDatabaseWindow : PcWindow
    {
        private const int ReadLately = 8;
        private const int MostHits = 60;
        private const int MostSteps = 100;
        private const float RowHeight = 48f;

        private PcDatabaseIndex index;
        private readonly List<string> back = new List<string>(), forward = new List<string>(), lately = new List<string>();
        private readonly HashSet<int> shownWhole = new HashSet<int>();
        private string at = PcDatabaseIndex.Home;
        private string query = string.Empty;
        private List<PcDatabaseIndex.Page> hits = new List<PcDatabaseIndex.Page>();
        private int lit, closedAt = -10;
        private ContentContainer wanted;
        private TMP_InputField field;
        private RectTransform rail;
        private UiScroll page;
        private PcDatabasePage drawn;
        private string listed;
        private bool newPage;

        public override KScreen GameScreen => ManagementMenu.Instance != null ? ManagementMenu.Instance.codexScreen : null;

        protected override string Title => PcScreensText.Database;

        protected override float Width => 1560f;

        protected override float MaxHeight => 1600f;

        private PcDatabaseIndex Index => index ??= new PcDatabaseIndex();

        /// <summary>The article shown.</summary>
        public string At => at;

        protected override void Opened()
        {
            query = string.Empty;
            Busy = false;
            listed = null;
        }

        public override void Forget()
        {
            base.Forget();
            Opened();
            index = null;
            back.Clear();
            forward.Clear();
            lately.Clear();
            shownWhole.Clear();
            hits.Clear();
            at = PcDatabaseIndex.Home;
            wanted = null;
            field = null;
            rail = null;
            page = null;
            drawn = null;
        }

        /// <summary>What is found while the window is open shows.</summary>
        protected override int State() => Game.Instance.unlocks.unlocked.Count;

        protected override Func<System.Action> Before() => () => null;

        // ---- Where one is ----

        /// <summary>Shows an article; a category without a page of its own shows its first one.</summary>
        public void Go(string id)
        {
            PcDatabaseIndex.Page to = Index.Find(id);
            if (to == null && id != null && Index.In(id).Count > 0)
            {
                to = Index.In(id).FirstOrDefault(one => !PcDatabaseIndex.Locked(one)) ?? Index.In(id)[0];
            }
            to ??= Index.Find("PAGENOTFOUND");
            if (to != null && to.Id != at)
            {
                back.Add(at);
                if (back.Count > MostSteps)
                {
                    back.RemoveAt(0);
                }
                forward.Clear();
                Set(to.Id);
            }
            query = string.Empty;
            wanted = null;
            if (IsOpen)
            {
                ClosePopup();
                Redraw();
            }
        }

        /// <summary>Shows this part of the article.</summary>
        public void Focus(ContentContainer part)
        {
            wanted = part;
            if (IsOpen)
            {
                Reveal();
            }
        }

        private void Set(string id)
        {
            at = id;
            newPage = true;
            shownWhole.Clear();
            if (Index.Find(id) is PcDatabaseIndex.Page now && !(now.Entry is CategoryEntry) && !PcDatabaseIndex.Locked(now))
            {
                lately.Remove(now.Entry.id);
                lately.Insert(0, now.Entry.id);
                if (lately.Count > ReadLately)
                {
                    lately.RemoveAt(ReadLately);
                }
            }
        }

        private void Step(List<string> from, List<string> to)
        {
            if (from.Count == 0)
            {
                return;
            }
            string id = from[from.Count - 1];
            from.RemoveAt(from.Count - 1);
            to.Add(at);
            Show(() =>
            {
                Set(id);
                query = string.Empty;
            });
        }

        protected override bool Back()
        {
            if (query.Length > 0)
            {
                query = string.Empty;
                return true;
            }
            // The Esc that emptied the field reaches the window too.
            return Time.frameCount - closedAt <= 1;
        }

        internal override bool Find()
        {
            UiKit.Focus(field, true);
            return true;
        }

        // ---- The title bar ----

        protected override void DrawHead(RectTransform head, float left, float right)
        {
            float x = left, fieldW = PcLayout.Tight ? 230f : 300f;
            Arrow(head, "Back", x, PcGlyphs.Left, back, forward, PcScreensText.GoBack);
            Arrow(head, "Forward", x + 40f, PcGlyphs.Right, forward, back, PcScreensText.GoForward);
            DrawPath(head, x + 92f, right - fieldW - 20f);
            DrawSearch(head, right - fieldW, 18f, fieldW);
        }

        private void Arrow(RectTransform head, string name, float x, Sprite icon, List<string> from, List<string> to, string tip)
        {
            if (from.Count > 0 && Index.Find(from[from.Count - 1]) is PcDatabaseIndex.Page next)
            {
                tip += "\n" + next.Name;
            }
            PcButton button = PcKit.Button(head, name, x, 20f, 36f, 36f, icon, 20f, null, tip, () => Step(from, to));
            button.IconTint = T.T1;
            button.Dim = from.Count == 0;
            PcKit.OnButton(button);
        }

        /// <summary>Index › Buildings › Oxygen › Electrolyzer; without room the middle goes first.</summary>
        private void DrawPath(RectTransform head, float x, float right)
        {
            List<(string Name, string Id)> path = new List<(string, string)>();
            PcDatabaseIndex.Page now = Index.Find(at);
            if (now != null && now.Id != PcDatabaseIndex.Home)
            {
                path.Add((UiText.Plain(now.Entry.name), null));
                string group = PcDatabaseIndex.GroupOf(now.Entry);
                for (int i = 0; i < 6 && group != "Root" && group != PcDatabaseIndex.Home; i++)
                {
                    path.Insert(0, (Index.NameOfGroup(group), group));
                    group = Index.Above(group)?.Id ?? "Root";
                }
            }
            path.Insert(0, (Index.NameOfGroup(PcDatabaseIndex.Home), path.Count > 0 ? PcDatabaseIndex.Home : null));
            TextStyleSetting style = UiText.Body(16, T.T1, true);
            float Needed() => path.Sum(step => UiText.Width(step.Name, style) + 18f) + 14f * (path.Count - 1);
            while (path.Count > 2 && x + Needed() > right)
            {
                path.RemoveAt(1);
            }
            for (int i = 0; i < path.Count; i++)
            {
                (string name, string id) = path[i];
                bool last = i == path.Count - 1;
                float w = Mathf.Min(UiText.Width(name, style) + 18f, right - x);
                if (w < 40f)
                {
                    return;
                }
                RectTransform rt = PcKit.Rect(head, "Step " + name, x, 22f, w, 32f);
                if (id != null)
                {
                    Clickable(rt, Color.clear, PcTheme.A(T.Ink, 0.12f), 7f, () => Go(id));
                }
                PcKit.SetLines(PcKit.Label(rt, "Name", string.Empty, 7f, 0f, w - 10f, 32f, 15.5f, last ? T.T0 : T.T2, true), name);
                x += w;
                if (!last)
                {
                    PcKit.Icon(head, "Then", PcGlyphs.Right, x + 1f, 32f, 12f, 12f, T.T2);
                    x += 14f;
                }
            }
        }

        private void DrawSearch(RectTransform head, float x, float y, float w)
        {
            // A field on a title band is a piece of the page.
            using PcTheme.Scope onPage = PcTheme.On(PcSurface.Page);
            RectTransform box = PcKit.Rect(head, "Search", x, y, w, 40f);
            UiKit.Image(box, T.FieldBack(0.32f), PcShapes.Fill(T.RadiusS, 0f), true);
            UnityEngine.UI.Image edge = UiKit.Image(UiKit.Fill(box, "Edge"), T.EdgeOf(T.Line2), PcShapes.Outline(T.RadiusS, 0f, 1.5f));
            TMP_InputField made = field = PcPage.Field(box, query, PcScreensText.SearchDatabase, 40, 12f, w - 20f, 40f, TextAlignmentOptions.Left);
            made.restoreOriginalTextOnEscape = false;
            made.onSelect.Listen(_ =>
            {
                // Drawn again, the field would lose the keyboard.
                Busy = true;
                edge.color = T.Focus;
            });
            made.onEndEdit.Listen(_ =>
            {
                Busy = false;
                edge.color = T.EdgeOf(T.Line2);
            });
            made.onValueChanged.Listen(text =>
            {
                if (made == field && text != query)
                {
                    query = text;
                    lit = 0;
                    DrawRail();
                }
            });
            made.onSubmit.Listen(_ =>
            {
                if (query.Trim().Length > 0 && lit < hits.Count)
                {
                    Go(hits[lit].Id);
                }
            });
            PcKit.Clear(made);
            PcStepKeys keys = made.gameObject.AddComponent<PcStepKeys>();
            keys.Field = made;
            keys.Step = by =>
            {
                lit = Mathf.Clamp(lit + by, 0, Mathf.Max(0, Mathf.Min(MostHits, hits.Count) - 1));
                DrawRail();
            };
            keys.Escape = () =>
            {
                if (query.Length > 0)
                {
                    closedAt = Time.frameCount;
                    Show(() => query = string.Empty);
                }
            };
        }

        // ---- The list at the left ----

        protected override void DrawBody(RectTransform body, float w, float h)
        {
            float left = PcLayout.Tight ? 270f : 320f, gap = PcLayout.Tight ? 20f : 28f;
            PcKit.Rule(body, "Border", left, 0f, 1f, h);
            rail = PcKit.Rect(body, "Side", 0f, 0f, left - RailGap, h);
            DrawRail();
            DrawPage(PcKit.Rect(body, "Page", left + gap, 0f, w - left - gap, h), w - left - gap, h);
        }

        /// <summary>Drawn again by itself while something is typed.</summary>
        private void DrawRail()
        {
            if (rail == null)
            {
                return;
            }
            float w = rail.sizeDelta.x, h = rail.sizeDelta.y, top = 0f;
            UiKit.Destroy(rail.Find("List") as RectTransform);
            RectTransform holder = PcKit.Rect(rail, "List", 0f, 0f, w, h);
            PcDatabaseIndex.Page now = Index.Find(at);
            string group = now != null && now.Id != PcDatabaseIndex.Home ? PcDatabaseIndex.GroupOf(now.Entry) : "Root", shown = query.Trim().Length > 0 ? "?" : group;
            if (shown != "?" && group != "Root")
            {
                PcDatabaseIndex.Page above = Index.Above(group);
                RectTransform up = PcKit.Rect(holder, "Up", 0f, 0f, w, 40f);
                Clickable(up, PcTheme.A(T.Ink, 0.06f), PcTheme.A(T.Ink, 0.14f), 9f, () => Go(above?.Id ?? PcDatabaseIndex.Home));
                PcKit.Icon(up, "Icon", PcGlyphs.Left, 9f, 13f, 14f, 14f, T.T2);
                PcKit.SetLines(PcKit.Label(up, "Name", string.Empty, 29f, 0f, w - 37f, 40f, 16.5f, T.T0, true), above?.Name ?? PcScreensText.AllCategories);
                top = 48f;
            }
            string name = "Rail " + shown;
            UiScroll list = Scroll(holder, name, 0f, top, w, h - top);
            float inner = w - UiScroll.BarWidth - 4f, y = 0f, litTop = -1f;
            void Head(string text)
            {
                Caption(list.Content, text, 0f, y + 5f, inner);
                y += 36f;
            }
            void Add(string id, string text, Sprite icon, Color colour, bool on, string count, string place)
            {
                if (on)
                {
                    litTop = y;
                }
                DrawRow(list.Content, id, text, icon, colour, on, count, place, y, inner);
                y += RowHeight;
            }
            if (shown == "?")
            {
                hits = Index.Search(query);
                for (int i = 0; i < hits.Count && i < MostHits; i++)
                {
                    PcDatabaseIndex.Page hit = hits[i];
                    Add(hit.Id, hit.Name, hit.Icon ?? hit.Entry.icon, hit.Icon != null ? hit.Colour : hit.Entry.iconColor, i == lit, null, Index.PlaceOf(hit));
                }
                if (hits.Count == 0)
                {
                    PcKit.Label(list.Content, "None", PcScreensText.NothingFound, 8f, 6f, inner - 8f, 30f, 16f, T.T2);
                }
            }
            else if (group != "Root")
            {
                Head(Index.NameOfGroup(group));
                int missing = 0;
                foreach (PcDatabaseIndex.Page one in Index.In(group))
                {
                    if (PcDatabaseIndex.Locked(one))
                    {
                        missing++;
                        continue;
                    }
                    Add(one.Id, one.Name, one.Icon, one.Colour, one.Entry == now.Entry, null, null);
                }
                if (missing > 0)
                {
                    PcKit.Label(list.Content, "Missing", string.Format(PcScreensText.NotFoundYetCount, missing), 10f, y + 6f, inner - 10f, 26f, 14.5f, T.T2);
                    y += 38f;
                }
            }
            else
            {
                Head(PcScreensText.Reference);
                foreach (PcDatabaseIndex.Page one in Index.Categories)
                {
                    int count = Index.Count(one.Id);
                    Add(one.Id, one.Name, one.Icon, one.Colour, one == now, count > 0 ? count.ToString() : null, null);
                }
                foreach (string other in Index.Others)
                {
                    PcDatabaseIndex.Page first = Index.In(other).FirstOrDefault(one => one.Icon != null);
                    Add(other, Index.NameOfGroup(other), first?.Icon, first?.Colour ?? Color.white, false, Index.Count(other).ToString(), null);
                }
                if (Index.Records.Count > 0)
                {
                    y += 14f;
                    Head(PcScreensText.ColonyRecords);
                    foreach (string record in Index.Records)
                    {
                        IReadOnlyList<PcDatabaseIndex.Page> all = Index.In(record);
                        Add(record, Index.NameOfGroup(record), null, Color.white, false, string.Format(PcScreensText.FoundOf, all.Count(one => !PcDatabaseIndex.Locked(one)), all.Count), null);
                    }
                }
            }
            list.ContentHeight = y;
            if (shown == listed)
            {
                Restore(name);
                if (shown == "?")
                {
                    list.Reveal(Mathf.Max(0f, litTop), litTop + RowHeight);
                }
            }
            else if (litTop >= 0f)
            {
                list.SetOffset(litTop - (h - top) / 3f);
            }
            listed = shown;
        }

        private void DrawRow(Transform parent, string id, string name, Sprite icon, Color colour, bool on, string count, string place, float y, float w)
        {
            RectTransform rt = PcKit.Rect(parent, "Row " + name, 0f, y, w, RowHeight - 2f);
            PcButton button = Clickable(rt, Color.clear, PcTheme.A(T.Ink, 0.08f), 10f, () => Go(id));
            if (on)
            {
                Chosen(rt, button, 10f);
            }
            float x = 10f, countW = count != null ? UiText.Width(count, UiText.Body(15, T.T2, true)) + 4f : 0f;
            if (icon != null)
            {
                PcKit.Icon(rt, "Icon", icon, 10f, 6f, 34f, 34f, colour);
                x = 57f;
            }
            float nameW = w - x - 8f - (countW > 0f ? countW + 8f : 0f);
            bool two = !string.IsNullOrEmpty(place);
            LocText label = PcKit.Label(rt, "Name", string.Empty, x, two ? 3f : 0f, nameW, two ? 23f : RowHeight - 2f, 16.5f, on ? T.ChosenText : T.T1, true);
            if (two)
            {
                int from = name.IndexOf(query.Trim(), StringComparison.CurrentCultureIgnoreCase), length = query.Trim().Length;
                label.richText = true;
                PcKit.SetLines(label, from < 0 || from + length > name.Length ? name
                    : name.Substring(0, from) + "<mark=#" + ColorUtility.ToHtmlStringRGB(T.Acc) + "50>" + name.Substring(from, length) + "</mark>" + name.Substring(from + length), false);
                PcKit.SetLines(PcKit.Label(rt, "Place", string.Empty, x, 24f, nameW, 18f, 13.5f, on ? T.ChosenText : T.T2), place, false);
                PcKit.Tip(rt.gameObject, name);
            }
            else
            {
                PcKit.SetLines(label, name);
            }
            if (count != null)
            {
                PcKit.Label(rt, "Count", count, w - 10f - countW, 0f, countW, RowHeight - 2f, 14.5f, on ? T.ChosenText : T.T2, true, false, TextAlignmentOptions.Right).overflowMode = TextOverflowModes.Overflow;
            }
        }

        // ---- The page ----

        private void DrawPage(RectTransform right, float w, float h)
        {
            page = Scroll(right, "Article", 0f, 0f, w, h);
            float inner = w - UiScroll.BarWidth - 4f;
            drawn = new PcDatabasePage(Index, Go, number => Show(() => shownWhole.Add(number)), shownWhole);
            PcDatabaseIndex.Page now = Index.Find(at);
            page.ContentHeight = now == null || now.Id == PcDatabaseIndex.Home ? DrawHome(inner) : drawn.Draw(page.Content, new PcDatabaseArticle(Index, now), inner);
            if (!newPage)
            {
                Restore("Article");
            }
            newPage = false;
            Reveal();
        }

        private float DrawHome(float w)
        {
            float y = 0f;
            List<PcDatabaseIndex.Page> read = lately.Select(Index.Find).Where(one => one != null).ToList();
            if (read.Count > 0)
            {
                Caption(page.Content, PcScreensText.LatelyRead, 0f, 5f, w);
                y = 37f;
                float x = 0f;
                foreach (PcDatabaseIndex.Page one in read)
                {
                    PcDatabaseArticle.Item item = new PcDatabaseArticle.Item { Icon = one.Icon, Colour = one.Colour, Name = one.Name, Link = one.Id };
                    float chipW = PcDatabasePage.ChipWidth(item, null);
                    if (x > 0f && x + chipW > w)
                    {
                        x = 0f;
                        y += 52f;
                    }
                    x += drawn.Chip(page.Content, item, null, x, y, Mathf.Min(w, chipW), Go) + 8f;
                }
                y += 44f + 22f;
            }
            Caption(page.Content, PcScreensText.Reference, 0f, y + 5f, w);
            y += 37f;
            List<PcDatabaseArticle.Item> tiles = Index.Categories.Select(one => new PcDatabaseArticle.Item { Icon = one.Icon, Colour = one.Colour, Name = one.Name, Link = one.Id }).ToList();
            return y + drawn.DrawTiles(page.Content, tiles, y, 0f, w, 168f, 158f, 96f);
        }

        /// <summary>The part of the article the game asked for comes into view.</summary>
        private void Reveal()
        {
            if (wanted != null && drawn != null && drawn.PlaceOf(wanted, out float y))
            {
                page.SetOffset(y);
            }
            wanted = null;
        }
    }
}
