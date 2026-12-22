using System;
using System.Collections.Generic;
using OniKit.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The build block's search (mock sf.js, recentList; variant B): a field over the category row. Before anything
    /// is typed, the field opens the last buildings taken (newest first, up to six) in a list above it; typing lists the
    /// buildings whose name holds the text (start of the name first, then the start of a word), among those the build
    /// menu offers. Enter takes the lit row (the first), Up/Down move it, Escape clears and leaves, a click takes a row.
    /// Opened by a click, "/" or the game's Find key (Ctrl+F by default), which would otherwise focus the game's own
    /// search field inside the hidden build menu. While the field has focus its screen is "editing", so the game's
    /// hotkeys stop; it sits above the build menu in the screen stack for that.
    /// Taking a building goes through the game's Copy Building path (<see cref="PlanScreen.CopyBuildingOrder(BuildingDef, string)"/>),
    /// which opens its category and selects it as a click in the build menu does.
    /// </summary>
    internal sealed class PcBuildSearch
    {
        private const int MaxRecent = 6;
        private const int MaxResults = 8;
        private const float RowPitch = 50f;

        /// <summary>The buildings last taken, newest first (this session; kept across rebuilds of the interface).</summary>
        private static readonly List<BuildingDef> recent = new List<BuildingDef>(MaxRecent + 1);

        private readonly List<BuildingDef> results = new List<BuildingDef>();
        private readonly List<KeyValuePair<int, BuildingDef>> ranked = new List<KeyValuePair<int, BuildingDef>>();
        private readonly List<RectTransform> rows = new List<RectTransform>();

        private RectTransform holder;
        private RectTransform box;
        private Image boxBack;
        private Image boxEdge;
        private LocText placeholder;
        private TMP_InputField input;
        private RectTransform list;
        private PcSearchScreen screen;
        private float listX, listW, fieldTop;
        private int lit;
        private string shownQuery;
        private bool open;

        /// <summary>The field has focus or its list is open.</summary>
        public bool Open => open;

        /// <summary>Remembers a building just taken (newest first, no repeats).</summary>
        public static void Remember(BuildingDef def)
        {
            if (def == null || !def.ShouldShowInBuildMenu())
            {
                return;
            }
            recent.Remove(def);
            recent.Insert(0, def);
            if (recent.Count > MaxRecent)
            {
                recent.RemoveAt(MaxRecent);
            }
        }

        public static void ForgetRecent() => recent.Clear();

        /// <summary>The newest remembered building this colony's build menu offers, or null (the list lasts the session).</summary>
        public static BuildingDef LatestOffered()
        {
            foreach (BuildingDef def in recent)
            {
                if (def != null && PcBuildBlock.Offered(def))
                {
                    return def;
                }
            }
            return null;
        }

        /// <summary>
        /// Draws the field at (x, y) of <paramref name="block"/> (w wide, h tall); its list opens above the block at
        /// <paramref name="blockX"/> / <paramref name="blockTop"/> (root space), as wide as the field plus 24.
        /// </summary>
        public void Build(RectTransform root, RectTransform block, float x, float y, float w, float h, float blockX, float blockTop)
        {
            PcTheme t = PcKit.T;
            holder = root;
            fieldTop = blockTop;
            listX = blockX;
            listW = w + 24f;
            box = PcKit.Rect(block, "Search", x, y, w, h);
            boxBack = UiKit.Image(box, PcTheme.A(t.Shade, 0.32f), PcShapes.Fill(t.RadiusChip, 0f), true);
            boxEdge = UiKit.Image(UiKit.Fill(box, "Edge"), t.Line, PcShapes.Outline(t.RadiusChip, 0f, 1f));
            PcKit.Icon(box, "Lens", PcGlyphs.Lens, 16f, (h - 22f) / 2f, 22f, 22f, t.T2);
            placeholder = PcKit.Label(box, "Placeholder", PcBuildText.Search, 50f, 0f, w - 100f, h, 19f, t.T3);
            input = UiField.Plain(box, string.Empty, string.Empty, 40, 46f, 2f, w - 92f, h - 4f);
            StyleInput(input, t);
            // Over the field (whose own picture is cleared), so nothing of the field can cover it; it takes no clicks.
            placeholder.transform.SetAsLastSibling();
            RectTransform cap = PcKit.KeyCap(box, "/", w - 36f, (h - 24f) / 2f);
            cap.name = "KeyCap";
            PcButton click = box.gameObject.AddComponent<PcButton>();
            click.Plain = true;
            click.Silent = true;
            click.Clicked = Focus;
            PcKit.Tip(box.gameObject, string.Format(PcBuildText.SearchTip, GameUtil.GetActionString(global::Action.Find)));
            input.onValueChanged.AddListener(_ => Refill());
            input.onSubmit.AddListener(_ => TakeLit());
            input.onEndEdit.AddListener(_ => OnEndEdit());
            input.onSelect.AddListener(_ => OnSelected());
            screen = box.gameObject.AddComponent<PcSearchScreen>();
            screen.Owner = this;
            screen.Activate();
            open = false;
            shownQuery = null;
            ShowFocus(false);
        }

        private static void StyleInput(TMP_InputField field, PcTheme t)
        {
            // The kit's field draws a border and a background; the box is the field's look here.
            foreach (Image back in field.GetComponentsInChildren<Image>(true))
            {
                back.color = Color.clear;
            }
            if (field.textComponent != null)
            {
                TextStyleSetting style = UiText.Body(19, t.T1);
                field.textComponent.font = style.sdfFont;
                field.textComponent.fontSize = 19f;
                field.textComponent.color = t.T1;
                field.textComponent.margin = Vector4.zero;
            }
            if (field.placeholder is TMP_Text ph)
            {
                ph.text = string.Empty;
            }
            field.caretColor = t.T0;
            field.selectionColor = PcTheme.A(t.Acc, 0.4f);
            field.restoreOriginalTextOnEscape = false;
        }

        /// <summary>Gives the field the keyboard and opens the recent list (or the matches of what is already typed).</summary>
        public void Focus()
        {
            if (input == null)
            {
                return;
            }
            open = true;
            UiKit.Focus(input, true);
            SetEditing(true);
            Refill();
        }

        /// <summary>The field took the focus by a click inside it.</summary>
        private void OnSelected()
        {
            open = true;
            SetEditing(true);
            Refill();
        }

        /// <summary>Clears the field and leaves it.</summary>
        public void Close()
        {
            open = false;
            if (input != null)
            {
                input.SetTextWithoutNotify(string.Empty);
                if (input.isFocused)
                {
                    input.DeactivateInputField();
                }
            }
            SetEditing(false);
            DropList();
            ShowFocus(false);
        }

        private void OnEndEdit()
        {
            SetEditing(false);
            // A click on a row takes the focus from the field first: the list stays until that click lands.
            if (list != null && UiKit.Contains(list, KInputManager.GetMousePos()))
            {
                return;
            }
            if (input != null && input.wasCanceled)
            {
                Close();
                return;
            }
            open = false;
            DropList();
            ShowFocus(false);
        }

        private void SetEditing(bool editing)
        {
            if (screen == null)
            {
                return;
            }
            screen.SetIsEditing(editing);
            if (KScreenManager.Instance != null)
            {
                KScreenManager.Instance.RefreshStack();
            }
            ShowFocus(editing || open);
        }

        private void ShowFocus(bool focus)
        {
            PcTheme t = PcKit.T;
            if (boxBack == null)
            {
                return;
            }
            boxBack.color = PcTheme.A(t.Shade, focus ? 0.48f : 0.32f);
            boxEdge.color = focus ? t.Acc : t.Line;
            bool empty = input == null || string.IsNullOrEmpty(input.text);
            placeholder.gameObject.SetActive(empty && !focus);
        }

        /// <summary>Every frame: "/" opens the field, Up/Down move the lit row while it has focus.</summary>
        public void Tick()
        {
            if (input == null)
            {
                return;
            }
            if (input.isFocused)
            {
                if (UnityEngine.Input.GetKeyDown(KeyCode.DownArrow))
                {
                    Light(lit + 1);
                }
                else if (UnityEngine.Input.GetKeyDown(KeyCode.UpArrow))
                {
                    Light(lit - 1);
                }
            }
            else if (UnityEngine.Input.GetKeyDown(KeyCode.Slash) && !OtherFieldFocused())
            {
                Focus();
            }
        }

        private static bool OtherFieldFocused()
        {
            UnityEngine.EventSystems.EventSystem events = UnityEngine.EventSystems.EventSystem.current;
            GameObject selected = events != null ? events.currentSelectedGameObject : null;
            return selected != null && selected.GetComponent<TMP_InputField>() != null;
        }

        private void Light(int index)
        {
            if (results.Count == 0)
            {
                return;
            }
            lit = Mathf.Clamp(index, 0, results.Count - 1);
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].TryGetComponent(out PcButton b))
                {
                    b.On = i == lit;
                }
            }
        }

        private void TakeLit()
        {
            if (lit >= 0 && lit < results.Count)
            {
                BuildingDef def = results[lit];
                Close();
                PcBuildBlock.Take(def);
            }
            else
            {
                Close();
            }
        }

        /// <summary>The list for what is typed now (only when it changed).</summary>
        private void Refill()
        {
            if (input == null)
            {
                return;
            }
            string query = input.text.Trim();
            ShowFocus(true);
            if (query == shownQuery && list != null)
            {
                return;
            }
            shownQuery = query;
            results.Clear();
            if (query.Length == 0)
            {
                foreach (BuildingDef def in recent)
                {
                    if (PcBuildBlock.Offered(def))
                    {
                        results.Add(def);
                    }
                }
            }
            else
            {
                Match(query);
            }
            lit = 0;
            DrawList(query);
        }

        private void Match(string query)
        {
            ranked.Clear();
            foreach (BuildingDef def in PcBuildBlock.AllOffered())
            {
                string name = PcBuildBlock.PlainName(def);
                int at = name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase);
                if (at < 0)
                {
                    continue;
                }
                int rank = at == 0 ? 0 : name[at - 1] == ' ' ? 1 : 2;
                ranked.Add(new KeyValuePair<int, BuildingDef>(rank * 1000 + name.Length, def));
            }
            ranked.Sort((a, b) => a.Key.CompareTo(b.Key));
            for (int i = 0; i < ranked.Count && i < MaxResults; i++)
            {
                results.Add(ranked[i].Value);
            }
            ranked.Clear();
        }

        private void DrawList(string query)
        {
            DropList();
            if (results.Count == 0 && query.Length == 0)
            {
                return;
            }
            PcTheme t = PcKit.T;
            int count = Mathf.Max(1, results.Count);
            float h = 14f + count * RowPitch + 6f;
            list = PcKit.Panel(holder, "SearchList", listX, fieldTop - 10f - h, listW, h, PcPanelKind.Solid);
            if (results.Count == 0)
            {
                PcKit.Label(list, "None", PcBuildText.NoMatch, 22f, 10f, listW - 44f, 46f, 17.5f, t.T3);
                return;
            }
            for (int i = 0; i < results.Count; i++)
            {
                BuildingDef def = results[i];
                PcButton row = PcKit.Button(list, "Row" + i, 10f, 10f + i * RowPitch, listW - 20f, 46f, null, 0f, null, null, () =>
                {
                    Close();
                    PcBuildBlock.Take(def);
                });
                row.Silent = true;
                row.Plain = true;
                RectTransform rt = (RectTransform)row.transform;
                PcKit.Icon(rt, "Icon", PcBuildBlock.Sprite(def), 12f, 6f, 34f, 34f);
                float nameSize = query.Length == 0 ? 17.5f : 19f;
                LocText name = PcKit.Label(rt, "Name", string.Empty, 60f, 0f, listW - 160f, 46f, nameSize, t.T1, true);
                PcKit.SetFitted(name, PcBuildBlock.PlainName(def), listW - 160f, nameSize, 14f, 44f);
                if (!PcBuildBlock.Buildable(def))
                {
                    row.Dim = true;
                    name.color = t.T3;
                }
                rows.Add(rt);
            }
            // The Enter cap on the lit row tells what Enter takes.
            RectTransform enter = PcKit.KeyCap(rows[0], GameUtil.GetKeycodeLocalized(KKeyCode.Return), listW - 20f - 74f, 11f);
            enter.name = "EnterCap";
            Light(0);
        }

        private void DropList()
        {
            rows.Clear();
            if (list != null)
            {
                UnityEngine.Object.Destroy(list.gameObject);
            }
            list = null;
            shownQuery = null;
        }

        public void Forget()
        {
            if (screen != null)
            {
                screen.SetIsEditing(false);
            }
            rows.Clear();
            results.Clear();
            list = null;
            box = null;
            input = null;
            screen = null;
            open = false;
        }

        /// <summary>
        /// The search's place in the screen stack: above the build menu (sort key 2) so the Find key opens this field, not the
        /// game's hidden one; while editing, on top of everything (the game's convention, sort key 50) and eats the keys.
        /// </summary>
        internal sealed class PcSearchScreen : KScreen
        {
            public PcBuildSearch Owner;

            public override float GetSortKey() => isEditing ? 50f : 3f;

            public override void OnKeyDown(KButtonEvent e)
            {
                if (isEditing && e.TryConsume(global::Action.Escape))
                {
                    Owner?.Close();
                    return;
                }
                if (!isEditing && e.TryConsume(global::Action.Find))
                {
                    Owner?.Focus();
                    return;
                }
                base.OnKeyDown(e);
            }

            public override void OnKeyUp(KButtonEvent e)
            {
                // The build menu opens its own search on the key's release: that release is ours.
                if (e.TryConsume(global::Action.Find))
                {
                    return;
                }
                if (isEditing)
                {
                    e.Consumed = true;
                    return;
                }
                base.OnKeyUp(e);
            }
        }
    }
}
