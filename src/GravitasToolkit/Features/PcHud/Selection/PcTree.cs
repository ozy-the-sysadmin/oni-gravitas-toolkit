using System;
using OniKit.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// A tree with tick boxes: what a storage accepts, what goes into a building. A category folds with the arrow before it;
    /// what is in it stands under it, joined to it by lines.
    /// </summary>
    internal sealed class PcTree
    {
        private const float ArrowWidth = 20f, BoxWidth = 30f, Step = 20f;

        private readonly PcPage page;

        /// <summary>The line down from the category last drawn, and how far it goes by now.</summary>
        private float lineX, lineY;

        public PcTree(PcPage page)
        {
            this.page = page;
        }

        private static PcTheme T => PcTheme.Current;

        private static Color Line => PcTheme.A(T.Ink, 0.2f);

        /// <param name="state">0 none of it, 1 all, 2 some; null when only what is in it can be ticked.</param>
        public void Branch(string name, Func<int> state, System.Action toggle, Func<string> value, bool open, System.Action fold)
        {
            float top = page.Y, box = state != null ? BoxWidth : 0f;
            RectTransform row = page.Row(name, value, T.T2, null, null, fold, ArrowWidth + box);
            // The arrow is part of the line that folds.
            RectTransform reach = PcKit.Rect(page.Content, "Fold", PcPage.Side - 6f, top, ArrowWidth + 4f, row.sizeDelta.y);
            PcButton button = reach.gameObject.AddComponent<PcButton>();
            button.Back = UiKit.Image(reach, Color.clear, null, true);
            button.Plain = true;
            button.HoverColour = Color.clear;
            button.Clicked = fold;
            PcKit.Icon(reach, "Arrow", PcGlyphs.Chevron, 5f, (row.sizeDelta.y - 13f) / 2f, 13f, 13f, T.T2).rectTransform.localEulerAngles = new Vector3(0f, 0f, open ? 0f : 90f);
            if (state != null)
            {
                Box(PcPage.Side + ArrowWidth, top, row.sizeDelta.y, state, toggle);
            }
            lineX = PcPage.Side + (state != null ? ArrowWidth + 10.5f : 5.5f);
            lineY = top + row.sizeDelta.y - 4f;
        }

        /// <param name="state">Null for a line that only is clicked.</param>
        /// <param name="under">In the category drawn before it, not on its own.</param>
        public RectTransform Leaf(string name, Tuple<Sprite, Color> icon, Func<int> state, System.Action toggle, Func<string> value, bool under, string small = null, bool dim = false, string tip = null, GameObject where = null)
        {
            float top = page.Y, left = under ? lineX - PcPage.Side + Step : 0f, box = state != null ? BoxWidth : 0f;
            RectTransform row = page.Row(name, value, dim ? T.T3 : T.T2, icon?.first, icon != null ? PcTheme.A(icon.second, dim ? 0.45f : 1f) : (Color?)null, toggle, left + box, where != null ? 34f : 0f, dim ? T.T2 : T.T1);
            float h = row.sizeDelta.y;
            if (small != null)
            {
                LocText label = row.Find("Name").GetComponent<LocText>();
                label.richText = true;
                UiKit.SetText(label, name + "  <size=14.5>" + PcPage.Tint(small, T.T2) + "</size>");
            }
            if (state != null)
            {
                Box(PcPage.Side + left, top, h, state, toggle);
            }
            if (under)
            {
                float middle = top + h / 2f;
                UiKit.Image(PcKit.Rect(page.Content, "Down", lineX, lineY, 1.5f, middle - lineY), Line);
                UiKit.Image(PcKit.Rect(page.Content, "Across", lineX, middle, Step - 3f, 1.5f), Line);
                lineY = middle;
            }
            if (where != null)
            {
                PcPickList.ShowButton(row, where);
            }
            PcKit.Tip(row.gameObject, tip);
            return row;
        }

        private void Box(float x, float y, float h, Func<int> state, System.Action toggle)
        {
            RectTransform box = PcKit.Rect(page.Content, "Box", x - 4f, y + (h - 29f) / 2f, 30f, 29f);
            Image back = UiKit.Image(box, Color.clear, null, true);
            if (toggle != null)
            {
                PcButton button = box.gameObject.AddComponent<PcButton>();
                button.Back = back;
                button.Plain = true;
                button.HoverColour = Color.clear;
                button.Clicked = toggle;
            }
            PcTheme t = T;
            RectTransform tile = PcKit.Rect(box, "Tile", 4f, 4f, 21f, 21f);
            Image fill = UiKit.Image(tile, Color.clear, PcShapes.Fill(5f, 0f));
            Image edge = UiKit.Image(UiKit.Fill(tile, "Edge"), PcTheme.A(t.T2, toggle != null ? 1f : 0.45f), PcShapes.Outline(5f, 0f, 1.5f));
            Image mark = PcKit.Icon(tile, "Mark", UiGlyphs.Check, 3f, 3f, 15f, 15f);
            mark.color = t.MainText;
            page.Every(() =>
            {
                int now = state();
                fill.color = now == 1 ? PcTheme.A(t.Acc, toggle != null ? 1f : 0.45f) : now == 2 ? PcTheme.A(t.Acc, 0.45f) : Color.clear;
                edge.enabled = now == 0;
                mark.enabled = now != 0;
                mark.sprite = now == 2 ? PcGlyphs.Level(PcPriorityLevels.Standard) : UiGlyphs.Check;
            });
        }
    }
}
