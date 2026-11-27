// Duplicant customiser: layout checks (in the spirit of NcLayoutTest). Colony-start screen or the Printing Pod.
// arg: ';'-separated steps (default "all": both UI scales, every view):
//   scale:<f>      sets the game's UI scale (every KCanvasScaler.SetUserScale; not saved)
//   open:<i>       opens the editor on card i (closes one that is open)
//   view:<name>    overview | traits | negative | filter | interests | outfit | stress | joy | ledger | points | eight | six
//   check          every check below on what is shown now
//   cards          the selection cards: underline as wide as the name, the gear inside the name bar
//   close          closes the editor
// Checks: labels of one row share one baseline (TMP line metrics, world space); no label wider than its own rect, none
// cut with "…", none outside the window; the name and points underlines are exactly as wide as their text; every
// clipped list that is taller than its view shows its scrollbar; the window fits the screen.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GravitasToolkit.Core.Ui;
using GravitasToolkit.Features.DupeGeneration;
using GravitasToolkit.Features.DupeGeneration.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ToolkitTests
{
    public static class DupeLayoutTest
    {
        private static DupeEditor Ed => DupeEditor.Current;

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("DupeLayout " + arg, output);
            if (string.IsNullOrEmpty(arg) || arg == "all")
            {
                var steps = new List<string>();
                foreach (string scale in new[] { "1", "1.35" })
                {
                    steps.Add("scale:" + scale);
                    steps.Add("cards");
                    steps.Add("open:0");
                    foreach (string view in new[] { "overview", "points", "ledger", "outfit", "stress", "joy", "traits", "negative", "filter", "interests", "eight", "six" })
                    {
                        steps.Add("view:" + view);
                        steps.Add("check");
                    }
                    steps.Add("close");
                }
                steps.Add("scale:1");
                arg = string.Join(";", steps.ToArray());
            }
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0)
                {
                    continue;
                }
                int colon = step.IndexOf(':');
                string name = colon < 0 ? step : step.Substring(0, colon);
                string rest = colon < 0 ? "" : step.Substring(colon + 1);
                r.Info("> " + step);
                switch (name)
                {
                    case "scale":
                        foreach (KCanvasScaler s in Object.FindObjectsOfType<KCanvasScaler>())
                        {
                            s.SetUserScale(float.Parse(rest, System.Globalization.CultureInfo.InvariantCulture));
                        }
                        yield return Kit.Frames(6);
                        break;
                    case "open":
                    {
                        Ed?.Close();
                        yield return Kit.Frames(2);
                        var cards = CharacterContainer.containers.Where(c => c != null && c.stats != null && c.isActiveAndEnabled).ToList();
                        int i = int.Parse(rest);
                        if (r.Require(i < cards.Count, "card " + i))
                        {
                            // "open:<i>" on a Bionic card gives way to the first standard card (the views need interests).
                            CharacterContainer card = cards[i];
                            if (card.stats.personality.model == GameTags.Minions.Models.Bionic)
                            {
                                card = cards.FirstOrDefault(c => c.stats.personality.model != GameTags.Minions.Models.Bionic) ?? card;
                            }
                            DupeEditor.Open(card);
                            yield return Kit.Frames(6);
                            r.Check(Ed != null, "editor open");
                        }
                        break;
                    }
                    case "view":
                        if (Ed != null)
                        {
                            Show(Ed, rest);
                            yield return Kit.Frames(4);
                        }
                        break;
                    case "check":
                        if (Ed != null)
                        {
                            Check(r, Ed);
                        }
                        break;
                    case "cards":
                        yield return Kit.Frames(2);
                        Cards(r);
                        break;
                    case "close":
                        Ed?.Close();
                        yield return Kit.Frames(2);
                        break;
                    default:
                        r.Check(false, "unknown step " + name);
                        break;
                }
            }
            r.Summary();
        }

        private static void Show(DupeEditor ed, string view)
        {
            IDupeSession s = ed.Session;
            ed.ClosePopover();
            ed.SetPointsOpen(false);
            if (ed.Chooser != null)
            {
                ed.ChooserBack();
            }
            while (s.CanUndo)
            {
                ed.Undo();
            }
            switch (view)
            {
                case "points":
                    ed.SetPointsOpen(true);
                    break;
                case "ledger":
                    ed.TogglePopover(DupePopoverKind.Breakdown, (RectTransform)ed.HelpButton.transform, true);
                    break;
                case "outfit":
                    ed.TogglePopover(DupePopoverKind.Outfit, (RectTransform)ed.OutfitSlot.transform, true);
                    break;
                case "stress":
                    ed.TogglePopover(DupePopoverKind.Stress, (RectTransform)ed.StressSlot.transform, true);
                    break;
                case "joy":
                    ed.TogglePopover(DupePopoverKind.Joy, (RectTransform)ed.JoySlot.transform, true);
                    break;
                case "traits":
                    ed.OpenChooser(DupeEditor.TraitsChooser);
                    break;
                case "negative":
                    ed.OpenChooser(DupeEditor.TraitsChooser);
                    ed.SetTab(false);
                    break;
                case "filter":
                    ed.OpenChooser(DupeEditor.TraitsChooser);
                    ed.SetFilter("e");
                    break;
                case "interests":
                    ed.OpenChooser(DupeEditor.InterestsChooser);
                    break;
                case "eight":
                    // Eight traits: rows, the live card's tightening, the scroll of a long list.
                    ed.TypePoints(DupeRules.MaxPoints);
                    ed.OpenChooser(DupeEditor.TraitsChooser);
                    for (int g = 0; g < 16 && s.State.Traits.Count < DupeRules.MaxTraits; g++)
                    {
                        DupeTile t = ed.Tiles.FirstOrDefault(x => x.Allowed);
                        if (t == null)
                        {
                            ed.SetTab(!ed.PositiveTab);
                            t = ed.Tiles.FirstOrDefault(x => x.Allowed);
                        }
                        if (t == null)
                        {
                            break;
                        }
                        ed.PickTrait(t.Trait);
                    }
                    ed.ChooserOk();
                    break;
                case "six":
                    ed.TypePoints(DupeRules.MaxPoints);
                    ed.OpenChooser(DupeEditor.InterestsChooser);
                    for (int g = 0; g < 8 && ed.Chooser != null; g++)
                    {
                        DupeOptionRow o = ed.Options.FirstOrDefault(x => x.Allowed);
                        if (o == null)
                        {
                            break;
                        }
                        ed.PickInterest(o.Interest);
                    }
                    ed.ChooserOk();
                    break;
            }
        }

        // ------------------------------------------------------------------------------------------------ checks

        private static void Check(Report r, DupeEditor ed)
        {
            Canvas.ForceUpdateCanvases();
            string where = (ed.Chooser ?? "overview") + (ed.PopoverOpen ? "+" + ed.PopoverKind : "") + " @" + ed.Scale;
            WindowFits(r, ed, where);
            Baselines(r, ed, where);
            Labels(r, ed, where);
            Underlines(r, ed, where);
            Scrollbars(r, ed, where);
            TilePills(r, ed, where);
        }

        /// <summary>Trait tiles: every pill of one grid column sits at the same x and the same offset from its tile's top.</summary>
        private static void TilePills(Report r, DupeEditor ed, string where)
        {
            var tiles = ed.GetComponentsInChildren<DupeTile>(false);
            if (tiles.Length == 0)
            {
                return;
            }
            var byColumn = new Dictionary<int, List<Vector2>>();
            foreach (DupeTile tile in tiles)
            {
                Transform pill = tile.transform.Find("Pill");
                if (pill == null || !pill.gameObject.activeSelf)
                {
                    continue;
                }
                Rect t = WorldRect((RectTransform)tile.transform);
                Rect p = WorldRect((RectTransform)pill);
                int col = Mathf.RoundToInt(t.xMin);
                if (!byColumn.TryGetValue(col, out List<Vector2> list))
                {
                    byColumn[col] = list = new List<Vector2>();
                }
                list.Add(new Vector2(p.xMax, t.yMax - p.yMax));
            }
            var bad = new List<string>();
            foreach (KeyValuePair<int, List<Vector2>> c in byColumn)
            {
                float dx = c.Value.Max(v => v.x) - c.Value.Min(v => v.x);
                float dy = c.Value.Max(v => v.y) - c.Value.Min(v => v.y);
                if (dx > 1f || dy > 1f)
                {
                    bad.Add("column at " + c.Key + ": x spread " + dx.ToString("F1") + ", top offset spread " + dy.ToString("F1"));
                }
            }
            r.Check(bad.Count == 0, where + ": tile pills aligned in every grid column (" + byColumn.Count + " columns, " + tiles.Length + " tiles)", string.Join("; ", bad.ToArray()));
            // One-line tiles (the row height of the editor's trait rows) for the whole grid or for none: never mixed.
            int oneLine = tiles.Count(t => ((RectTransform)t.transform).rect.height <= DupeTile.CompactHeight + 0.5f);
            r.Check(oneLine == 0 || oneLine == tiles.Length, where + ": tiles all one-line or all two-line (" + oneLine + " of " + tiles.Length + " one-line)");
            // One-line tiles keep every chip: nothing left out for lack of room.
            bool headers = ed.Sort == DupeSort.Type && ed.Filter.Length == 0;
            var cut = tiles.Where(t =>
            {
                bool one = ((RectTransform)t.transform).rect.height <= DupeTile.CompactHeight + 0.5f;
                int want = one ? DupeTile.CompactEffects(t.Trait, headers).Count : DupeEffects.Of(t.Trait).Count;
                return t.GetComponentsInChildren<DupeChip>(false).Length != want;
            }).Select(t => t.Trait.Name).ToList();
            r.Check(cut.Count == 0, where + ": every tile shows all its effect chips", string.Join(", ", cut.ToArray()));
            UiScroll scroll = tiles[0].GetComponentInParent<UiScroll>();
            int visible = 0;
            if (scroll != null)
            {
                Rect view = WorldRect((RectTransform)scroll.transform);
                visible = tiles.Count(t => { Rect tr = WorldRect((RectTransform)t.transform); return tr.yMin >= view.yMin - 0.5f && tr.yMax <= view.yMax + 0.5f; });
            }
            r.Info(where + ": " + (oneLine == tiles.Length ? "one-line" : "two-line") + " tiles, " + visible + " of " + tiles.Length + " visible without scrolling");
        }

        private static Rect WorldRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        }

        private static void WindowFits(Report r, DupeEditor ed, string where)
        {
            RectTransform window = ed.transform.GetComponentsInChildren<RectTransform>(true).First(t => t.name == "Window");
            Rect w = WorldRect(window);
            Rect screen = WorldRect((RectTransform)ed.transform);
            r.Check(w.xMin >= screen.xMin - 1f && w.xMax <= screen.xMax + 1f && w.yMin >= screen.yMin - 1f && w.yMax <= screen.yMax + 1f,
                where + ": window inside the screen", w + " in " + screen);
        }

        /// <summary>Single-line labels that are siblings (one row) share one baseline, whatever their sizes.</summary>
        private static void Baselines(Report r, DupeEditor ed, string where)
        {
            int rows = 0;
            int bad = 0;
            var detail = new StringBuilder();
            bool IsRow(Transform t) => t.name == "InterestRow" || t.name == "TraitRow" || t.name == "Chosen" || t.name == "Option" || t.name == "Toolbar" || t.name == "Head";
            foreach (Transform row in ed.transform.GetComponentsInChildren<Transform>(false).Where(IsRow))
            {
                var lines = new List<KeyValuePair<string, float>>();
                foreach (LocText t in row.GetComponentsInChildren<LocText>(false))
                {
                    if (!t.isActiveAndEnabled || string.IsNullOrEmpty(t.text) || t.textWrappingMode != TextWrappingModes.NoWrap || t.GetComponentInParent<TMP_InputField>() != null)
                    {
                        continue;
                    }
                    // A label belongs to its nearest row (a chosen-list column holds rows of its own).
                    Transform owner = t.transform.parent;
                    while (owner != null && owner != row && !IsRow(owner))
                    {
                        owner = owner.parent;
                    }
                    if (owner != row)
                    {
                        continue;
                    }
                    // A pill is its own box; effect chips sit on the row's line only in a trait row (tiles wrap them below).
                    bool inEffects = t.transform.parent.parent != null && t.transform.parent.parent.name == "Effects";
                    if (t.transform.parent.name == "Pill" || (inEffects && row.name != "TraitRow"))
                    {
                        continue;
                    }
                    t.ForceMeshUpdate();
                    if (t.textInfo.lineCount != 1)
                    {
                        continue;
                    }
                    float baseline = t.transform.TransformPoint(new Vector3(0f, t.textInfo.lineInfo[0].baseline, 0f)).y;
                    lines.Add(new KeyValuePair<string, float>(t.text, baseline));
                }
                if (lines.Count < 2)
                {
                    continue;
                }
                rows++;
                float min = lines.Min(l => l.Value);
                float max = lines.Max(l => l.Value);
                if (max - min > 1.01f)
                {
                    bad++;
                    detail.Append(row.name).Append(": ").Append(string.Join(", ", lines.Select(l => l.Key + " " + l.Value.ToString("F1")).ToArray())).Append("; ");
                }
            }
            r.Check(bad == 0, where + ": labels of a row share a baseline (" + rows + " rows)", detail.ToString());
        }

        /// <summary>No one-line label is wider than its rect, cut with "…", or outside the window.</summary>
        private static void Labels(Report r, DupeEditor ed, string where)
        {
            RectTransform window = ed.transform.GetComponentsInChildren<RectTransform>(true).First(t => t.name == "Window");
            Rect win = WorldRect(window);
            int wide = 0;
            int cut = 0;
            int outside = 0;
            var detail = new StringBuilder();
            foreach (LocText t in window.GetComponentsInChildren<LocText>(false))
            {
                if (!t.isActiveAndEnabled || string.IsNullOrEmpty(t.text) || t.GetComponentInParent<TMP_InputField>() != null)
                {
                    continue;
                }
                if (t.overflowMode == TextOverflowModes.Ellipsis || t.overflowMode == TextOverflowModes.Truncate)
                {
                    t.ForceMeshUpdate();
                    if (t.isTextTruncated || t.isTextOverflowing)
                    {
                        cut++;
                        detail.Append("cut '").Append(t.text).Append("'; ");
                    }
                }
                if (t.textWrappingMode == TextWrappingModes.NoWrap)
                {
                    float need = t.GetPreferredValues(t.text).x;
                    if (need > t.rectTransform.rect.width + 1.5f)
                    {
                        wide++;
                        detail.Append("wide '").Append(t.text).Append("' ").Append(need.ToString("F0")).Append(">").Append(t.rectTransform.rect.width.ToString("F0")).Append("; ");
                    }
                }
                // Inside a clipped list, the list's own viewport decides what is visible.
                if (t.GetComponentInParent<RectMask2D>() != null)
                {
                    continue;
                }
                Rect rt = WorldRect(t.rectTransform);
                if (rt.xMin < win.xMin - 1f || rt.xMax > win.xMax + 1f || rt.yMin < win.yMin - 1f || rt.yMax > win.yMax + 1f)
                {
                    outside++;
                    detail.Append("outside '").Append(t.text).Append("'; ");
                }
            }
            r.Check(wide == 0 && cut == 0 && outside == 0, where + ": every label fits, none cut, none outside", detail.ToString());
        }

        /// <summary>An underline is a hairline: one canvas unit thick (1 px at 100 % on 1080p, scaling with the UI scale).</summary>
        internal static bool Hairline(Image line, out string detail)
        {
            Canvas root = line.canvas != null ? line.canvas.rootCanvas : null;
            float px = line.rectTransform.rect.height * line.rectTransform.lossyScale.y;
            float unit = root != null ? root.transform.lossyScale.y : 1f;
            detail = "thickness " + px.ToString("F2") + " px, one canvas unit " + unit.ToString("F2") + " px";
            return Mathf.Abs(px - unit) <= 0.35f;
        }

        private static void Fonts(Report r, DupeEditor ed, string where)
        {
            TMPro.TMP_FontAsset body = UiText.Body(13, UiPalette.Text).sdfFont;
            TMPro.TMP_FontAsset head = UiText.Head(13, UiPalette.Text).sdfFont;
            Transform toolbar = ed.transform.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Toolbar");
            if (toolbar == null)
            {
                return;
            }
            var wrong = new List<string>();
            foreach (LocText t in toolbar.GetComponentsInChildren<LocText>(false))
            {
                bool readOut = t.name == "Left" || t.name == "Of" || t.name == "Tail" || t.name == "Value";
                if (readOut && t.isActiveAndEnabled && t.font != body)
                {
                    wrong.Add(t.name + " '" + t.text + "' in " + (t.font == head ? "the heading font" : t.font?.name));
                }
            }
            r.Check(wrong.Count == 0 && body != head, where + ": the points read-out is in the body font", string.Join("; ", wrong.ToArray()));
        }

        private static void Underlines(Report r, DupeEditor ed, string where)
        {
            Fonts(r, ed, where);
            DupeCardView cv = ed.CardView;
            if (cv != null && cv.Root.gameObject.activeInHierarchy && cv.NameUnderline.gameObject.activeInHierarchy)
            {
                r.Check(Hairline(cv.NameUnderline, out string d1), where + ": name underline is a hairline", d1);
            }
            Image totalLine = ed.transform.GetComponentsInChildren<Transform>(false).FirstOrDefault(t => t.name == "Total")?.Find("Underline")?.GetComponent<Image>();
            if (totalLine != null && totalLine.gameObject.activeInHierarchy)
            {
                r.Check(Hairline(totalLine, out string d2), where + ": points underline is a hairline", d2);
            }
            DupeCardView card = ed.CardView;
            if (card != null && card.Root.gameObject.activeInHierarchy && card.NameUnderline.gameObject.activeInHierarchy)
            {
                LocText name = card.NameLabel;
                name.ForceMeshUpdate();
                float text = name.textBounds.size.x * name.rectTransform.lossyScale.x;
                float line = card.NameUnderline.rectTransform.rect.width * card.NameUnderline.rectTransform.lossyScale.x;
                r.Check(Mathf.Abs(text - line) <= 2.5f * name.rectTransform.lossyScale.x + 0.5f, where + ": name underline as wide as the name",
                    text.ToString("F1") + " / " + line.ToString("F1"));
            }
            Transform total = ed.transform.GetComponentsInChildren<Transform>(false).FirstOrDefault(t => t.name == "Total");
            if (total != null)
            {
                LocText value = total.GetComponentInChildren<LocText>();
                Image line = total.Find("Underline")?.GetComponent<Image>();
                if (value != null && line != null && line.gameObject.activeInHierarchy)
                {
                    value.ForceMeshUpdate();
                    float tw = value.textBounds.size.x * value.rectTransform.lossyScale.x;
                    float lw = line.rectTransform.rect.width * line.rectTransform.lossyScale.x;
                    r.Check(Mathf.Abs(tw - lw) <= 2.5f * value.rectTransform.lossyScale.x + 0.5f, where + ": points underline as wide as the total", tw.ToString("F1") + " / " + lw.ToString("F1"));
                }
            }
        }

        /// <summary>Anything clipped is either fully shown or has its bar visible.</summary>
        private static void Scrollbars(Report r, DupeEditor ed, string where)
        {
            int lists = 0;
            int hidden = 0;
            foreach (UiScroll s in ed.GetComponentsInChildren<UiScroll>(false))
            {
                lists++;
                bool overflowing = s.ContentHeight > s.ViewHeight + 0.5f;
                Transform track = s.transform.Find("Track");
                if (overflowing && (track == null || !track.gameObject.activeSelf))
                {
                    hidden++;
                }
            }
            // A text field's own viewport (TMP_InputField "Text Area") is not a list.
            int otherMasks = ed.GetComponentsInChildren<RectMask2D>(false).Count(m => m.GetComponent<UiScroll>() == null && m.GetComponentInParent<TMP_InputField>() == null);
            r.Check(hidden == 0 && otherMasks == 0, where + ": nothing hidden without a scrollbar (" + lists + " lists)", "hidden " + hidden + ", other clips " + otherMasks);
        }

        private static void Cards(Report r)
        {
            foreach (CharacterContainer c in CharacterContainer.containers.Where(c => c != null && c.stats != null && c.isActiveAndEnabled))
            {
                DupeCardDecor decor = c.GetComponent<DupeCardDecor>();
                if (decor == null || decor.Underline == null || !decor.Underline.gameObject.activeInHierarchy)
                {
                    continue;
                }
                decor.TitleText.ForceMeshUpdate();
                float text = decor.TitleText.textBounds.size.x * decor.TitleText.rectTransform.lossyScale.x;
                float line = decor.Underline.rectTransform.rect.width * decor.Underline.rectTransform.lossyScale.x;
                r.Check(Mathf.Abs(text - line) <= 2.5f, c.stats.Name + ": card underline as wide as the name", text.ToString("F1") + " / " + line.ToString("F1"));
                float underBase = decor.Underline.rectTransform.position.y;
                float baseline = decor.TitleText.transform.TransformPoint(new Vector3(0f, decor.TitleText.textInfo.lineInfo[0].baseline, 0f)).y;
                float unit = decor.Underline.canvas != null ? decor.Underline.canvas.rootCanvas.transform.lossyScale.y : 1f;
                r.Check(underBase < baseline && baseline - underBase < 6f * unit, c.stats.Name + ": underline just under the baseline", (baseline - underBase).ToString("F1"));
                r.Check(Hairline(decor.Underline, out string hd), c.stats.Name + ": card underline is a hairline", hd);
                if (decor.Gear != null)
                {
                    Rect bar = WorldRect((RectTransform)c.characterNameTitle.transform);
                    Rect gear = WorldRect((RectTransform)decor.Gear.transform);
                    r.Check(gear.xMin >= bar.xMin - 1f && gear.xMax <= bar.xMax + 1f && gear.yMin >= bar.yMin - 2f && gear.yMax <= bar.yMax + 2f, c.stats.Name + ": gear inside the name bar");
                }
            }
        }
    }
}
