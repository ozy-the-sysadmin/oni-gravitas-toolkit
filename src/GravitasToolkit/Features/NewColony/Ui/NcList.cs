using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using GravitasToolkit.Features.Blueprints.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features.NewColony.Ui
{
    /// <summary>
    /// The list beside the starmap, under two tabs. Asteroids: Starting / Nearby / Distant, one row per asteroid (art, name,
    /// the world traits it will have, a meteor icon when it gets showers, the Tear opener and teleporter). Points of
    /// interest: Nearby / Distant, one row each with what it gives. Rows are pooled and bound only while visible. Hover
    /// shows the bare reroll and remove icons; a click opens the object's card.
    /// </summary>
    internal sealed class NcList : MonoBehaviour
    {
        private const float RowH = 40f;
        private const float HeadH = 22f;
        private const float TabsH = 36f;

        private struct Entry
        {
            public string Header;
            public int Index;
            public float Y;
            public float H;
        }

        private NcWindow host;
        private UiScroll scroll;
        private readonly List<Entry> entries = new List<Entry>();
        private readonly List<NcRow> rows = new List<NcRow>();
        private readonly List<NcPoiRow> poiRows = new List<NcPoiRow>();
        private readonly List<LocText> heads = new List<LocText>();
        private readonly NcTab[] tabs = new NcTab[2];
        private float width;

        /// <summary>The points of interest tab is shown.</summary>
        public bool ShowsPois { get; private set; }

        public static NcList Create(NcWindow host, RectTransform parent, float x, float y, float w, float h)
        {
            RectTransform rt = UiKit.Rect(parent, "List");
            UiKit.Place(rt, x, y, w, h);
            NcList list = rt.gameObject.AddComponent<NcList>();
            list.host = host;
            list.width = w;
            float tabW = (w - 16f) / 2f;
            list.tabs[0] = NcTab.Create(rt, 8f, 8f, tabW, UiArt.Named("ic_asteroid"), NcText.Asteroids, null, () => list.ShowTab(false));
            list.tabs[1] = NcTab.Create(rt, 8f + tabW + 1f, 8f, tabW - 1f, UiArt.Named("ic_asteroid_resource_white"), NcText.Pois, NcText.PoisShort, () => list.ShowTab(true));
            RectTransform body = UiKit.Rect(rt, "Body");
            UiKit.Place(body, 0f, TabsH, w, h - TabsH);
            list.scroll = UiScroll.Create(body, "Scroll");
            list.scroll.Scrolled = list.Bind;
            return list;
        }

        /// <summary>Switches tab (a click on a tab, or on an object of the other kind on the map).</summary>
        public void ShowTab(bool pois)
        {
            if (ShowsPois == pois)
            {
                return;
            }
            ShowsPois = pois;
            // The other tab's entries go first: the scroll rebinds the rows.
            entries.Clear();
            scroll.SetOffset(0f);
            host.TabChanged();
            if (host.View != null)
            {
                Show(host.View);
            }
        }

        /// <summary>Rebuilds the entries from the view (on any change) and rebinds the visible rows.</summary>
        public void Show(NcView view)
        {
            tabs[0].Show(!ShowsPois, view.Setup.Asteroids.Count);
            // The count the slider sets (a point of interest that becomes an artifact is listed, not counted).
            tabs[1].Show(ShowsPois, host.Service.MapPoiCount(view.Setup));
            entries.Clear();
            float y = 6f;
            // A hidden starmap keeps distances and points of interest to itself.
            if (ShowsPois && host.MapHidden)
            {
                entries.Add(new Entry { Header = NcText.PoisHidden, Index = -1, Y = y, H = HeadH });
                y += HeadH;
            }
            else if (ShowsPois)
            {
                AddPois(view, true, NcText.PoiNearby, ref y);
                AddPois(view, false, NcText.PoiDistant, ref y);
            }
            else if (host.MapHidden)
            {
                AddGroup(view, 0, 0, NcText.Starting, ref y);
                AddGroup(view, 1, 2, NcText.OtherAsteroids, ref y);
            }
            else
            {
                AddGroup(view, 0, 0, NcText.Starting, ref y);
                AddGroup(view, 1, 1, NcText.Nearby, ref y);
                AddGroup(view, 2, 2, NcText.Distant, ref y);
            }
            scroll.ContentHeight = y + 4f;
            Bind();
        }

        private void AddGroup(NcView view, int first, int last, string header, ref float y)
        {
            bool any = false;
            for (int i = 0; i < view.Setup.Asteroids.Count; i++)
            {
                if (view.Group[i] < first || view.Group[i] > last)
                {
                    continue;
                }
                if (!any)
                {
                    entries.Add(new Entry { Header = header, Index = -1, Y = y, H = HeadH });
                    y += HeadH;
                    any = true;
                }
                entries.Add(new Entry { Index = i, Y = y, H = RowH });
                y += RowH;
            }
        }

        /// <summary>Nearby: within the inner half of the map's rings. Nearest first.</summary>
        private void AddPois(NcView view, bool nearby, string header, ref float y)
        {
            List<PoiSetup> pois = view.Setup.Pois;
            int radius = view.Setup.Radius;
            List<int> order = new List<int>();
            for (int i = 0; i < pois.Count; i++)
            {
                if (pois[i].Hex.Ring * 2 <= radius == nearby)
                {
                    order.Add(i);
                }
            }
            if (order.Count == 0)
            {
                return;
            }
            order.Sort((a, b) =>
            {
                int c = pois[a].Hex.Ring.CompareTo(pois[b].Hex.Ring);
                return c != 0 ? c : a.CompareTo(b);
            });
            entries.Add(new Entry { Header = header, Index = -1, Y = y, H = HeadH });
            y += HeadH;
            foreach (int i in order)
            {
                entries.Add(new Entry { Index = i, Y = y, H = RowH });
                y += RowH;
            }
        }

        private void Bind()
        {
            if (host == null || host.View == null)
            {
                return;
            }
            float top = scroll.Offset;
            float bottom = top + scroll.ViewHeight;
            int rowUsed = 0;
            int poiUsed = 0;
            int headUsed = 0;
            foreach (Entry entry in entries)
            {
                if (entry.Y + entry.H < top || entry.Y > bottom)
                {
                    continue;
                }
                if (entry.Header != null)
                {
                    LocText head = headUsed < heads.Count ? heads[headUsed] : NewHead();
                    headUsed++;
                    head.gameObject.SetActive(true);
                    UiKit.SetText(head, entry.Header);
                    UiKit.Place(head.rectTransform, 10f, entry.Y + 4f, width - 20f, 16f);
                }
                else if (ShowsPois)
                {
                    NcPoiRow row = poiUsed < poiRows.Count ? poiRows[poiUsed] : NewPoiRow();
                    poiUsed++;
                    row.gameObject.SetActive(true);
                    UiKit.Place((RectTransform)row.transform, 4f, entry.Y, width - 14f, RowH - 2f);
                    row.Bind(host, host.View, entry.Index);
                }
                else
                {
                    NcRow row = rowUsed < rows.Count ? rows[rowUsed] : NewRow();
                    rowUsed++;
                    row.gameObject.SetActive(true);
                    UiKit.Place((RectTransform)row.transform, 4f, entry.Y, width - 14f, RowH - 2f);
                    row.Bind(host, host.View, entry.Index);
                }
            }
            for (int i = rowUsed; i < rows.Count; i++)
            {
                rows[i].gameObject.SetActive(false);
            }
            for (int i = poiUsed; i < poiRows.Count; i++)
            {
                poiRows[i].gameObject.SetActive(false);
            }
            for (int i = headUsed; i < heads.Count; i++)
            {
                heads[i].gameObject.SetActive(false);
            }
        }

        private LocText NewHead()
        {
            LocText head = UiKit.Text(scroll.Content, "Head", "", UiText.Body(11, UiPalette.Caption, true));
            heads.Add(head);
            return head;
        }

        private NcRow NewRow()
        {
            NcRow row = NcRow.Create(scroll.Content, width - 14f, RowH - 2f);
            rows.Add(row);
            return row;
        }

        private NcPoiRow NewPoiRow()
        {
            NcPoiRow row = NcPoiRow.Create(scroll.Content, width - 14f, RowH - 2f);
            poiRows.Add(row);
            return row;
        }

        /// <summary>Scrolls an object's entry into view and binds it.</summary>
        private void Reveal(int index)
        {
            foreach (Entry entry in entries)
            {
                if (entry.Header == null && entry.Index == index)
                {
                    scroll.Reveal(entry.Y, entry.Y + entry.H);
                    Bind();
                    return;
                }
            }
        }

        /// <summary>The bound row of an asteroid (switches tab, scrolls it into view).</summary>
        public NcRow RowOf(int asteroid)
        {
            ShowTab(false);
            Reveal(asteroid);
            return rows.Find(row => row.gameObject.activeSelf && row.Asteroid == asteroid);
        }

        /// <summary>The bound row of a point of interest (switches tab, scrolls it into view).</summary>
        public NcPoiRow PoiRowOf(int poi)
        {
            ShowTab(true);
            Reveal(poi);
            return poiRows.Find(row => row.gameObject.activeSelf && row.Poi == poi);
        }

        /// <summary>A tab (tests): 0 asteroids, 1 points of interest.</summary>
        public NcTab Tab(int index) => tabs[index];

        public int BoundRows => rows.FindAll(row => row.gameObject.activeSelf).Count + poiRows.FindAll(row => row.gameObject.activeSelf).Count;
    }

    /// <summary>One of the list's two tabs: the game's icon, the words and the count; light when selected, as a segmented choice.</summary>
    internal sealed class NcTab : MonoBehaviour
    {
        private UiButton button;
        private Image icon;
        private LocText label;
        private LocText count;
        private float width;
        private string fullText;
        private string shortText;

        public UiButton Button => button;

        public string Count => count.text;

        /// <param name="shortText">The name used when the full one and the count do not fit (null: none).</param>
        public static NcTab Create(Transform parent, float x, float y, float w, Sprite sprite, string text, string shortText, System.Action click)
        {
            UiButton button = UiButton.Create(parent, "Tab", null, null, x, y, w, 24f, click, null, UiButtonKind.Blue);
            NcTab tab = button.gameObject.AddComponent<NcTab>();
            tab.button = button;
            tab.width = w;
            tab.fullText = text;
            tab.shortText = shortText;
            tab.icon = UiKit.Icon(button.transform, "Icon", sprite, UiPalette.Text, 0f, 5f, 14f);
            tab.label = NcUi.Label(button.transform, text, 0f, 0f, 10f, 24f, 12, UiPalette.Text);
            tab.count = NcUi.Label(button.transform, "", 0f, 0f, 10f, 24f, 12, UiPalette.Text, true);
            return tab;
        }

        public void Show(bool on, int n)
        {
            UiKit.SetText(count, n.ToString());
            UiKit.SetText(label, fullText);
            float cw = UiText.Width(count);
            float lw = UiText.Width(label);
            // A large count leaves too little room for the full name: the short one, with the full one as tooltip.
            bool fits = 14f + 6f + lw + 5f + cw + 8f <= width;
            if (!fits && shortText != null)
            {
                UiKit.SetText(label, shortText);
                lw = UiText.Width(label);
            }
            UiKit.Tip(button.gameObject, fits ? null : fullText);
            float x = Mathf.Max(4f, (width - (14f + 6f + lw + 5f + cw)) / 2f);
            ((RectTransform)icon.transform).anchoredPosition = new Vector2(x, -5f);
            UiKit.Place(label.rectTransform, x + 20f, 0f, lw + 1f, 24f);
            UiKit.Place(count.rectTransform, x + 20f + lw + 5f, 0f, cw + 1f, 24f);
            button.enabled = true;
            button.Refresh();
            if (on)
            {
                button.Background.color = UiPalette.SegOn;
            }
            Color text = on ? UiPalette.SegOnText : UiPalette.Text;
            icon.color = text;
            label.color = text;
            count.color = text;
            button.enabled = !on;
        }
    }

    /// <summary>One pooled asteroid row.</summary>
    internal sealed class NcRow : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        private Image back;
        private Image art;
        private LocText nameText;
        private readonly Image[] icons = new Image[9];
        private LocText noTraits;
        private UiInline reroll;
        private UiInline remove;
        private NcWindow host;
        private bool hover;

        public int Asteroid { get; private set; } = -1;

        public UiInline RerollButton => reroll;

        public UiInline RemoveButton => remove;

        public string NameText => nameText.text;

        public static NcRow Create(Transform parent, float w, float h)
        {
            RectTransform rt = UiKit.Rect(parent, "Row");
            UiKit.Place(rt, 0f, 0f, w, h);
            NcRow row = rt.gameObject.AddComponent<NcRow>();
            row.back = UiKit.Image(rt, Color.clear, UiGlyphs.Rounded, true);
            row.art = UiKit.Icon(rt, "Art", null, Color.white, 6f, 4f, 30f);
            row.nameText = UiKit.Text(rt, "Name", "", UiText.Body(13, UiPalette.Text, true));
            UiKit.Place(row.nameText.rectTransform, 44f, 3f, w - 44f - 52f, 18f);
            for (int i = 0; i < row.icons.Length; i++)
            {
                Image icon = UiKit.Icon(rt, "Trait", null, Color.white, 0f, 22f, 14f);
                icon.raycastTarget = true;
                row.icons[i] = icon;
            }
            row.noTraits = UiKit.Text(rt, "None", NcText.NoTraits, UiText.Body(11, UiPalette.Dim));
            row.noTraits.fontStyle = FontStyles.Italic;
            // As wide as its words (a translation may be longer than "No traits"), within the row.
            UiKit.Place(row.noTraits.rectTransform, 44f, 21f, Mathf.Min(Mathf.Max(60f, row.noTraits.preferredWidth + 2f), w - 44f - 60f), 15f);
            row.reroll = UiInline.Create(rt, "Reroll", UiGlyphs.RollOne, w - 50f, (h - 22f) / 2f, () => row.host?.RerollAsteroid(row.Asteroid), NcText.RerollTooltip);
            row.remove = UiInline.Create(rt, "Remove", UiGlyphs.Close, w - 26f, (h - 22f) / 2f, () => row.host?.RemoveAsteroid(row.Asteroid), NcText.RemoveTooltip);
            row.remove.HoverColour = UiPalette.Bad;
            return row;
        }

        public void Bind(NcWindow owner, NcView view, int index)
        {
            host = owner;
            Asteroid = index;
            AsteroidSetup asteroid = view.Setup.Asteroids[index];
            art.sprite = NcArt.World(owner.Service, asteroid.World);
            UiKit.SetText(nameText, view.Names[index]);
            int used = 0;
            float x = 44f;
            List<string> traits = asteroid.Traits;
            for (int t = 0; t < traits.Count && used < icons.Length - 3; t++)
            {
                view.TraitInfos.TryGetValue(traits[t], out TraitInfo info);
                x = Put(used++, NcArt.Trait(info), NcArt.TraitColour(info), info != null ? info.Name : traits[t], x);
            }
            noTraits.gameObject.SetActive(traits.Count == 0);
            if (traits.Count == 0)
            {
                x += UiText.Width(noTraits) + 4f;
            }
            // Traits, then the asteroid's showers and landmarks after a plain gap (no divider line).
            if (view.Meteors[index] != null || view.LandmarkIcons[index].Count > 0)
            {
                x += 6f;
            }
            if (view.Meteors[index] != null)
            {
                x = Put(used++, view.Meteors[index], Color.white, view.MeteorTips[index], x);
            }
            foreach (KeyValuePair<Sprite, string> landmark in view.LandmarkIcons[index])
            {
                if (used < icons.Length)
                {
                    x = Put(used++, landmark.Key, Color.white, landmark.Value, x);
                }
            }
            for (int i = used; i < icons.Length; i++)
            {
                icons[i].gameObject.SetActive(false);
            }
            bool start = asteroid.IsStart;
            remove.gameObject.SetActive(!start && hover);
            reroll.gameObject.SetActive(hover);
            UiKit.Tip(remove.gameObject, view.RemoveTips[index]);
            back.color = hover ? UiPalette.FlatHover : Color.clear;
        }

        private float Put(int slot, Sprite sprite, Color tint, string tooltip, float x)
        {
            Image icon = icons[slot];
            icon.sprite = sprite;
            icon.color = tint;
            icon.gameObject.SetActive(sprite != null);
            if (sprite == null)
            {
                return x;
            }
            ((RectTransform)icon.transform).anchoredPosition = new Vector2(x, -22f);
            UiKit.Tip(icon.gameObject, tooltip);
            return x + 16f;
        }

        public void OnPointerEnter(PointerEventData e)
        {
            hover = true;
            Refresh();
        }

        public void OnPointerExit(PointerEventData e)
        {
            hover = false;
            Refresh();
        }

        private void Refresh()
        {
            back.color = hover ? UiPalette.FlatHover : Color.clear;
            reroll.gameObject.SetActive(hover);
            bool start = host != null && host.View != null && Asteroid >= 0 && Asteroid < host.View.Setup.Asteroids.Count && host.View.Setup.Asteroids[Asteroid].IsStart;
            remove.gameObject.SetActive(hover && !start);
            host?.SetCursor(hover);
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || host == null)
            {
                return;
            }
            try
            {
                UiKit.Click();
                host.OpenAsteroid(Asteroid);
            }
            catch (Exception ex)
            {
                Log.WarnOnce("NewColony.Ui.Row", ex);
            }
        }
    }

    /// <summary>
    /// One pooled point of interest row: art, name, what it gives. Hover lights it on the map and shows reroll (not on a
    /// Temporal Tear or a point of interest that becomes an artifact) and remove; a click opens its card.
    /// </summary>
    internal sealed class NcPoiRow : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        private Image back;
        private Image art;
        private LocText nameText;
        private LocText gives;
        private UiInline reroll;
        private UiInline remove;
        private NcWindow host;
        private bool hover;
        private bool rerollable;
        private float width;

        public int Poi { get; private set; } = -1;

        public UiInline RerollButton => reroll;

        public UiInline RemoveButton => remove;

        public string NameText => nameText.text;

        public string GivesText => gives.text;

        public static NcPoiRow Create(Transform parent, float w, float h)
        {
            RectTransform rt = UiKit.Rect(parent, "PoiRow");
            UiKit.Place(rt, 0f, 0f, w, h);
            NcPoiRow row = rt.gameObject.AddComponent<NcPoiRow>();
            row.width = w;
            row.back = UiKit.Image(rt, Color.clear, UiGlyphs.Rounded, true);
            row.art = UiKit.Icon(rt, "Art", null, Color.white, 7f, 5f, 28f);
            row.nameText = UiKit.Text(rt, "Name", "", UiText.Body(13, UiPalette.Text, true));
            row.gives = UiKit.Text(rt, "Gives", "", UiText.Body(11, UiPalette.Dim));
            row.gives.fontStyle = FontStyles.Italic;
            row.gives.overflowMode = TextOverflowModes.Ellipsis;
            row.reroll = UiInline.Create(rt, "Reroll", UiGlyphs.RollOne, w - 50f, (h - 22f) / 2f, () => row.host?.RerollPoi(row.Poi), NcText.RerollPoiTooltip);
            row.remove = UiInline.Create(rt, "Remove", UiGlyphs.Close, w - 26f, (h - 22f) / 2f, () => row.host?.RemovePoi(row.Poi), NcText.RemoveTooltip);
            row.remove.HoverColour = UiPalette.Bad;
            return row;
        }

        public void Bind(NcWindow owner, NcView view, int index)
        {
            host = owner;
            Poi = index;
            PoiSetup poi = view.Setup.Pois[index];
            PoiTypeInfo info = owner.Service.PoiType(poi.Type);
            art.sprite = info != null ? NcPanels.PoiArt(info) : NcArt.MapObject(poi.Type);
            UiKit.SetText(nameText, owner.PoiName(poi.Type));
            UiKit.SetText(gives, NcPanels.PoiShort(info, poi));
            rerollable = info != null && !info.IsTear && info.BecomesArtifact == null;
            Layout();
            // Measured at the hover width (the inline buttons take room); a cut line reads whole in the row's hover.
            bool cut = UiText.Width(gives) > width - (rerollable ? 54f : 30f) - 44f;
            UiKit.Tip(gameObject, cut ? gives.text : null);
        }

        private void Layout()
        {
            float right = hover ? width - (rerollable ? 54f : 30f) : width - 6f;
            UiKit.Place(nameText.rectTransform, 44f, 3f, right - 44f, 18f);
            UiKit.Place(gives.rectTransform, 44f, 20f, right - 44f, 15f);
            back.color = hover ? UiPalette.FlatHover : Color.clear;
            reroll.gameObject.SetActive(hover && rerollable);
            remove.gameObject.SetActive(hover);
        }

        public void OnPointerEnter(PointerEventData e)
        {
            hover = true;
            Layout();
            Highlight();
            host?.SetCursor(true);
        }

        public void OnPointerExit(PointerEventData e)
        {
            hover = false;
            Layout();
            host?.Map.Highlight(null);
            host?.SetCursor(false);
        }

        private void Highlight()
        {
            if (host != null && host.View != null && Poi >= 0 && Poi < host.View.Setup.Pois.Count)
            {
                host.Map.Highlight(host.View.Setup.Pois[Poi].Type);
            }
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || host == null)
            {
                return;
            }
            try
            {
                UiKit.Click();
                host.OpenPoi(Poi);
            }
            catch (Exception ex)
            {
                Log.WarnOnce("NewColony.Ui.PoiRow", ex);
            }
        }
    }
}
