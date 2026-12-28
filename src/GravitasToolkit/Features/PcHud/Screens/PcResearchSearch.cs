using System;
using System.Collections.Generic;
using System.Linq;
using OniKit.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The Research window's search: a field in the title bar and, while it is used, a list under it. Before anything is
    /// typed the list offers the game's preset filters. A line says which research gives the thing; a click, or Enter on the
    /// lit line, shows that research in its branch; its button researches it.
    /// </summary>
    internal sealed class PcResearchSearch
    {
        private const float FieldWidth = 460f;
        private const float ListWidth = 560f;
        private const float RowHeight = 56f;
        private const float ListTop = 70f;

        private readonly PcResearchWindow window;
        private readonly List<PcButton> rows = new List<PcButton>();
        private List<PcResearchData.Hit> hits = new List<PcResearchData.Hit>();
        private TMP_InputField field;
        private RectTransform box, list, catcher;
        private Image edge;
        private UiScroll scroll;
        private string query = string.Empty;
        private string preset;
        private bool open, focusing;
        private int lit, closedAt = -10;

        public PcResearchSearch(PcResearchWindow owner)
        {
            window = owner;
        }

        private static PcTheme T => PcTheme.Current;

        /// <summary>Forgets what was typed; the window is drawn by the caller.</summary>
        public void Reset()
        {
            open = false;
            query = string.Empty;
            preset = null;
            window.Hold(false);
        }

        /// <summary>Ends the search; false when there was none.</summary>
        public bool Close()
        {
            if (!open)
            {
                // The Esc that ended it reaches the window too.
                return Time.frameCount - closedAt <= 1;
            }
            closedAt = Time.frameCount;
            Reset();
            return true;
        }

        public void Focus()
        {
            if (field != null)
            {
                UiKit.Focus(field, true);
            }
        }

        public void DrawField(RectTransform head, float x, float y)
        {
            // A field on a title band is a piece of the page.
            using PcTheme.Scope onPage = PcTheme.On(PcSurface.Page);
            box = PcKit.Rect(head, "Search", x, y, FieldWidth, 42f);
            UiKit.Image(box, T.FieldBack(0.32f), PcShapes.Fill(T.RadiusS, 0f), true);
            edge = UiKit.Image(UiKit.Fill(box, "Edge"), T.EdgeOf(T.Line2), PcShapes.Outline(T.RadiusS, 0f, 1.5f));
            PcKit.Icon(box, "Lens", PcGlyphs.Lens, 13f, 11f, 20f, 20f, T.T2);
            TMP_InputField made = PcPage.Field(box, query, PcScreensText.SearchResearch, 40, 40f, FieldWidth - 52f, 42f, TextAlignmentOptions.Left);
            field = made;
            made.restoreOriginalTextOnEscape = false;
            made.onSelect.Listen(_ => Selected(made));
            made.onValueChanged.Listen(text => Typed(made, text));
            made.onSubmit.Listen(_ => Take(made));
            made.onEndEdit.Listen(_ => Ended(made));
            PcKit.Clear(made);
            PcStepKeys keys = made.gameObject.AddComponent<PcStepKeys>();
            keys.Field = made;
            keys.Step = by => Light(lit + by);
            keys.Escape = () => Escaped(made);
        }

        private void Selected(TMP_InputField from)
        {
            edge.color = T.Focus;
            if (from == field && !focusing && !open)
            {
                open = true;
                window.Hold(true);
                Fill();
            }
        }

        private void Typed(TMP_InputField from, string text)
        {
            if (from != field)
            {
                return;
            }
            query = text;
            preset = null;
            lit = 0;
            Fill();
        }

        private void Take(TMP_InputField from)
        {
            if (from == field && lit < hits.Count)
            {
                window.Go(hits[lit].Entry.Tech);
            }
        }

        private void Ended(TMP_InputField from)
        {
            edge.color = T.EdgeOf(T.Line2);
            // Esc; a click elsewhere is for what it lands on.
            if (from.wasCanceled)
            {
                Escaped(from);
            }
        }

        private void Escaped(TMP_InputField from)
        {
            if (from == field && open && Close())
            {
                window.DrawAgain();
            }
        }

        /// <summary>The window was drawn again: the list and the keyboard come back.</summary>
        public void DrawList()
        {
            list = null;
            catcher = null;
            if (!open)
            {
                return;
            }
            Fill();
            focusing = true;
            Focus();
            field.MoveTextEnd(false);
            focusing = false;
        }

        private void Fill()
        {
            string text = query.Trim();
            hits = text.Length > 0 ? window.Data.Find(text)
                : preset != null ? window.Data.FindPreset(preset, tech => window.Missing(tech).Count) : new List<PcResearchData.Hit>();
            lit = Mathf.Clamp(lit, 0, Mathf.Max(0, hits.Count - 1));
            float kept = scroll != null && list != null ? scroll.Offset : 0f;
            UiKit.Destroy(list);
            UiKit.Destroy(catcher);
            rows.Clear();
            RectTransform root = window.Panel;
            // A click anywhere else ends the search.
            catcher = UiKit.Fill(root, "OutsideSearch");
            UiKit.Image(catcher, Color.clear, null, true);
            PcButton outside = catcher.gameObject.AddComponent<PcButton>();
            outside.Silent = true;
            outside.Clicked = outside.RightClicked = () =>
            {
                Close();
                window.DrawAgain();
            };
            box.SetAsLastSibling();
            list = PcKit.Panel(root, "SearchList", box.anchoredPosition.x, ListTop, ListWidth, 10f, PcPanelKind.Solid, out Image fill);
            fill.color = PcTheme.A(T.PanelBase, 1f);
            float y = 8f;
            if (text.Length == 0)
            {
                y = DrawPresets(14f) + 6f;
            }
            if (hits.Count > 0)
            {
                float viewH = Mathf.Min(hits.Count * RowHeight, root.sizeDelta.y - ListTop - 20f - y - 8f);
                scroll = UiScroll.Create(list, "Hits", 8f, y, ListWidth - 16f, viewH);
                PcKit.ThemeScrollbar(scroll);
                float w = ListWidth - 16f - (hits.Count * RowHeight > viewH ? UiScroll.BarWidth + 4f : 0f);
                for (int i = 0; i < hits.Count; i++)
                {
                    DrawHit(hits[i], i, w, text);
                }
                scroll.ContentHeight = hits.Count * RowHeight;
                scroll.SetOffset(kept);
                Light(lit);
                y += viewH + 8f;
            }
            else if (text.Length > 0 || preset != null)
            {
                PcKit.Label(list, "None", PcBuildText.NoMatch, 18f, y, ListWidth - 36f, 42f, 16f, T.T3);
                y += 50f;
            }
            list.sizeDelta = new Vector2(ListWidth, y);
        }

        private float DrawPresets(float y)
        {
            float x = 14f;
            foreach (string key in ManagementMenu.Instance.researchScreen.sideBar.filterPresets.Keys)
            {
                string name = Strings.Get("STRINGS.UI.RESEARCHSCREEN.FILTER_BUTTONS." + key.ToUpperInvariant());
                float w = UiText.Width(name, UiText.Body(16, T.T1, true)) + 28f;
                if (x + w > ListWidth - 14f)
                {
                    x = 14f;
                    y += 43f;
                }
                RectTransform rt = PcKit.Rect(list, "Preset " + key, x, y, w, 36f);
                PcButton button = PresetButton(rt, preset == name);
                button.Clicked = () =>
                {
                    preset = preset == name ? null : name;
                    lit = 0;
                    list = null;
                    window.DrawAgain();
                };
                PcKit.Label(rt, "Text", name, 0f, 0f, w, 36f, 15.5f, preset == name ? T.T0 : T.T1, true, false, TextAlignmentOptions.Center).overflowMode = TextOverflowModes.Overflow;
                x += w + 7f;
            }
            return y + 36f;
        }

        private static PcButton PresetButton(RectTransform rt, bool on)
        {
            PcButton button = rt.gameObject.AddComponent<PcButton>();
            button.RestColour = PcTheme.A(on ? T.Acc : T.Ink, on ? 0.3f : 0.08f);
            button.HoverColour = PcTheme.A(on ? T.Acc : T.Ink, on ? 0.3f : 0.17f);
            button.Back = UiKit.Image(rt, button.RestColour.Value, PcShapes.Fill(9f, 0f), true);
            return button;
        }

        private void DrawHit(PcResearchData.Hit hit, int index, float w, string text)
        {
            Tech tech = hit.Entry.Tech;
            RectTransform rt = PcKit.Rect(scroll.Content, "Hit " + hit.Name, 0f, index * RowHeight, w, RowHeight);
            PcButton row = rt.gameObject.AddComponent<PcButton>();
            row.Back = UiKit.Image(rt, Color.clear, PcShapes.Fill(9f, 0f), true);
            row.HoverColour = PcTheme.A(T.Ink, 0.12f);
            row.Clicked = () => window.Go(tech);
            rows.Add(row);
            PcKit.Icon(rt, "Icon", hit.Unlock != null ? hit.Unlock.Icon : PcResearchData.PictureOf(hit.Entry), 8f, 7f, 42f, 42f);
            float right = w - 10f;
            int place = window.PlaceOf(tech);
            if (tech.IsComplete())
            {
                float doneW = UiText.Width(PcScreensText.Researched, UiText.Body(15, T.Good, true)) + 3f;
                PcKit.Label(rt, "Done", PcScreensText.Researched, right - doneW, 0f, doneW, RowHeight, 14.5f, T.Good, true).overflowMode = TextOverflowModes.Overflow;
                PcKit.Icon(rt, "Tick", UiGlyphs.Check, right - doneW - 23f, 20f, 16f, 16f, T.Good);
                right -= doneW + 30f;
            }
            else if (place > 0)
            {
                PcResearchWindow.Badge(rt, place, right, 16f);
                right -= 34f;
            }
            else
            {
                int missing = window.Missing(tech).Count;
                string label = missing > 1 ? string.Format(PcScreensText.ResearchMany, missing) : (string)PcScreensText.Research;
                float labelW = UiText.Width(label, UiText.Body(16, Color.white, true)) + 28f;
                RectTransform button = PcKit.Rect(rt, "Start", right - labelW, 10f, labelW, 36f);
                PcButton start = button.gameObject.AddComponent<PcButton>();
                start.RestColour = T.Acc;
                start.HoverColour = Color.Lerp(T.Acc, Color.white, 0.14f);
                start.Back = UiKit.Image(button, T.Acc, PcShapes.Fill(9f, 0f), true);
                start.Clicked = () => window.Press(tech);
                PcKit.Label(button, "Text", label, 0f, 0f, labelW, 36f, 15.5f, Color.white, true, false, TextAlignmentOptions.Center).overflowMode = TextOverflowModes.Overflow;
                right -= labelW + 10f;
            }
            float nameW = right - 62f;
            LocText name = PcKit.Label(rt, "Name", string.Empty, 62f, 6f, nameW, 23f, 16.5f, T.T0, true);
            PcKit.SetLines(name, hit.Name);
            int at = text.Length > 0 ? hit.Name.IndexOf(text, StringComparison.CurrentCultureIgnoreCase) : -1;
            if (at >= 0)
            {
                name.richText = true;
                UiKit.SetText(name, hit.Name.Substring(0, at) + "<color=#" + ColorUtility.ToHtmlStringRGB(T.Att) + ">" + hit.Name.Substring(at, text.Length) + "</color>" + hit.Name.Substring(at + text.Length));
            }
            PcKit.SetLines(PcKit.Label(rt, "Where", string.Empty, 62f, 29f, nameW, 20f, 14.5f, T.T2), Where(hit));
        }

        private static string Where(PcResearchData.Hit hit)
        {
            if (hit.Unlock == null)
            {
                return PcScreensText.Research;
            }
            string at = hit.Made ? string.Format(PcScreensText.MadeAt, hit.Unlock.Name)
                : hit.Unlock.Station != null ? string.Format(PcScreensText.RecipeAt, hit.Unlock.Station) : null;
            return at != null ? at + " · " + hit.Entry.Name : hit.Entry.Name;
        }

        private void Light(int index)
        {
            if (!open || rows.Count == 0)
            {
                return;
            }
            lit = Mathf.Clamp(index, 0, rows.Count - 1);
            for (int i = 0; i < rows.Count; i++)
            {
                rows[i].RestColour = i == lit ? PcTheme.A(T.Ink, 0.12f) : Color.clear;
                rows[i].Refresh();
            }
            scroll.Reveal(lit * RowHeight, (lit + 1) * RowHeight);
        }
    }

    /// <summary>Up, Down and Esc while a field has the keyboard.</summary>
    internal sealed class PcStepKeys : MonoBehaviour
    {
        private readonly PcSurface surface = PcTheme.Surface;
        public TMP_InputField Field;
        public Action<int> Step;
        public System.Action Escape;

        private void Update()
        {
            using PcTheme.Scope on = PcTheme.On(surface);
            if (Field.isFocused)
            {
                if (Input.GetKeyDown(KeyCode.DownArrow))
                {
                    Step(1);
                }
                else if (Input.GetKeyDown(KeyCode.UpArrow))
                {
                    Step(-1);
                }
                else if (Input.GetKeyDown(KeyCode.Escape))
                {
                    Escape();
                }
            }
        }
    }
}
