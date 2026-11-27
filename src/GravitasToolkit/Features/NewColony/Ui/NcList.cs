using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using GravitasToolkit.Core.Ui;
using GravitasToolkit.Features.Blueprints.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features.NewColony.Ui
{
    /// <summary>
    /// The asteroid list: Starting / Nearby / Distant, one row per asteroid (art, name, the world traits it will have,
    /// a meteor icon when it gets showers, the Tear opener and teleporter). Rows are pooled and bound only while visible.
    /// Hover shows the bare reroll and remove icons; a click opens the asteroid's card.
    /// </summary>
    internal sealed class NcList : MonoBehaviour
    {
        private const float RowH = 40f;
        private const float HeadH = 22f;

        private struct Entry
        {
            public string Header;
            public int Asteroid;
            public float Y;
            public float H;
        }

        private NcWindow host;
        private UiScroll scroll;
        private readonly List<Entry> entries = new List<Entry>();
        private readonly List<NcRow> rows = new List<NcRow>();
        private readonly List<LocText> heads = new List<LocText>();
        private float width;

        public static NcList Create(NcWindow host, RectTransform parent, float x, float y, float w, float h)
        {
            RectTransform rt = UiKit.Rect(parent, "List");
            UiKit.Place(rt, x, y, w, h);
            NcList list = rt.gameObject.AddComponent<NcList>();
            list.host = host;
            list.width = w;
            list.scroll = UiScroll.Create(rt, "Scroll");
            list.scroll.Scrolled = list.Bind;
            return list;
        }

        /// <summary>Rebuilds the entries from the view (on any change) and rebinds the visible rows.</summary>
        public void Show(NcView view)
        {
            entries.Clear();
            float y = 6f;
            AddGroup(view, 0, NcText.Starting, ref y);
            AddGroup(view, 1, NcText.Nearby, ref y);
            AddGroup(view, 2, NcText.Distant, ref y);
            scroll.ContentHeight = y + 4f;
            Bind();
        }

        private void AddGroup(NcView view, int group, string header, ref float y)
        {
            bool any = false;
            for (int i = 0; i < view.Setup.Asteroids.Count; i++)
            {
                if (view.Group[i] != group)
                {
                    continue;
                }
                if (!any)
                {
                    entries.Add(new Entry { Header = header, Asteroid = -1, Y = y, H = HeadH });
                    y += HeadH;
                    any = true;
                }
                entries.Add(new Entry { Asteroid = i, Y = y, H = RowH });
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
                    UiKit.SetText(head, entry.Header.ToUpperInvariant());
                    UiKit.Place(head.rectTransform, 10f, entry.Y + 4f, width - 20f, 16f);
                }
                else
                {
                    NcRow row = rowUsed < rows.Count ? rows[rowUsed] : NewRow();
                    rowUsed++;
                    row.gameObject.SetActive(true);
                    UiKit.Place((RectTransform)row.transform, 4f, entry.Y, width - 14f, RowH - 2f);
                    row.Bind(host, host.View, entry.Asteroid);
                }
            }
            for (int i = rowUsed; i < rows.Count; i++)
            {
                rows[i].gameObject.SetActive(false);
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

        /// <summary>The bound row of an asteroid (scrolls it into view), for tests.</summary>
        public NcRow RowOf(int asteroid)
        {
            foreach (Entry entry in entries)
            {
                if (entry.Asteroid == asteroid)
                {
                    scroll.Reveal(entry.Y, entry.Y + entry.H);
                    Bind();
                    break;
                }
            }
            foreach (NcRow row in rows)
            {
                if (row.gameObject.activeSelf && row.Asteroid == asteroid)
                {
                    return row;
                }
            }
            return null;
        }

        public int BoundRows
        {
            get
            {
                int n = 0;
                foreach (NcRow row in rows)
                {
                    if (row.gameObject.activeSelf)
                    {
                        n++;
                    }
                }
                return n;
            }
        }
    }

    /// <summary>One pooled list row.</summary>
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
            back.color = hover ? NcColors.RowHover : Color.clear;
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
            back.color = hover ? NcColors.RowHover : Color.clear;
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
}
