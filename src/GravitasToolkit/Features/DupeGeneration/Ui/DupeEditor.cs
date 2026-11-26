using System;
using GravitasToolkit.Core;
using GravitasToolkit.Features.Blueprints.Ui;
using GravitasToolkit.Features.NewColony.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using T = GravitasToolkit.Features.Dupes.Ui.DupeText;

namespace GravitasToolkit.Features.Dupes.Ui
{
    /// <summary>
    /// The Duplicant editor (approved mock-up, findings\DupeCustomise.md rounds 1-33): a modal window over the selection
    /// screen with a toolbar (undo/redo, points, "?", Reroll), the live card on the left with Outfit / Stress Reaction /
    /// Overjoyed Response under it, Interests and Traits (or Bionic systems) on the right, and a footer (Reset, Cancel, OK).
    /// The trait and interest choosers open inside the body; the single choices are popovers anchored at their rows.
    /// Everything edits an <see cref="IDupeSession"/>; nothing reaches the card before OK. Redraws only on the session's
    /// Changed event and on the window's own actions.
    /// </summary>
    internal sealed partial class DupeEditor : KScreen
    {
        public const string TraitsChooser = "traits";
        public const string InterestsChooser = "interests";
        public const float TitleH = 30f;
        public const float ToolY = 32f;
        public const float ToolH = 44f;
        public const float BodyY = 77f;
        public const float FootH = 46f;
        public const float Pad = 10f;
        public const float Gap = 10f;
        public const float ColW = 262f;
        public const float DockColW = 258f;
        public const float ShortColW = 318f;

        /// <summary>The open editor, or null.</summary>
        public static DupeEditor Current { get; private set; }

        public IDupeSession Session { get; private set; }

        public CharacterContainer Card { get; private set; }

        /// <summary>The open chooser (<see cref="TraitsChooser"/>, <see cref="InterestsChooser"/>) or null.</summary>
        public string Chooser { get; private set; }

        /// <summary>The window's size in its own units and the UI scale it is drawn at.</summary>
        public float WinW { get; private set; }

        public float WinH { get; private set; }

        public float Scale { get; private set; }

        /// <summary>The short-screen layout (window under 600 units high): interests under the portrait, traits on the right.</summary>
        public bool ShortLayout => WinH < 600f;

        private RectTransform root;
        private RectTransform stage;
        private RectTransform window;
        private RectTransform inner;
        private LocText title;
        private Camera cam;

        // ---- toolbar
        public NcButton UndoButton { get; private set; }
        public NcButton RedoButton { get; private set; }
        public NcButton RerollButton { get; private set; }
        private RectTransform toolbar;
        private Image toolSeparator;
        private LocText pointsHead;
        private LocText pointsLeft;
        private LocText pointsOf;
        private LocText pointsTotal;
        private LocText pointsTail;
        private Image totalUnderline;
        private DupeClickArea totalArea;
        private DupeField totalField;
        public NcInline HelpButton { get; private set; }
        public NcButton PointsMinus { get; private set; }
        public NcButton PointsPlus { get; private set; }

        /// <summary>The points stepper (− +) is shown after a click on the total.</summary>
        public bool PointsOpen { get; private set; }

        // ---- footer
        public NcButton ResetButton { get; private set; }
        public NcButton CancelButton { get; private set; }
        public NcButton BackButton { get; private set; }
        public NcButton OkButton { get; private set; }
        private float footerOkW;
        private float footerCancelW;
        private float footerBackW;

        // ---- body
        private RectTransform body;
        private bool refreshing;

        public static DupeEditor Open(CharacterContainer card)
        {
            if (card == null)
            {
                return null;
            }
            Current?.Close();
            IDupeSession session;
            try
            {
                session = DupeCustomiser.Open(card);
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeUi.OpenSession", e);
                return null;
            }
            if (session == null)
            {
                return null;
            }
            RectTransform root = DupeStage.Layer(card, "GravitasToolkitDupeEditor");
            if (root == null)
            {
                return null;
            }
            W.Image(root, DupeColors.Veil, null, true);
            DupeEditor editor = root.gameObject.AddComponent<DupeEditor>();
            Current = editor;
            try
            {
                editor.Init(card, session, root);
                editor.ConsumeMouseScroll = true;
                editor.Activate();
            }
            catch (Exception e)
            {
                Log.Warn("DupeUi: the editor could not be built: " + e);
                Current = null;
                UnityEngine.Object.Destroy(root.gameObject);
                return null;
            }
            return editor;
        }

        public override float GetSortKey() => 150f;

        public override bool IsModal() => true;

        private void Init(CharacterContainer card, IDupeSession session, RectTransform root)
        {
            Card = card;
            Session = session;
            this.root = root;
            Canvas canvas = root.GetComponentInParent<Canvas>();
            canvas = canvas != null ? canvas.rootCanvas : null;
            cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            Build();
            root.gameObject.AddComponent<DupeResize>().Changed = Rebuild;
            session.Changed += OnSessionChanged;
            Refresh();
        }

        /// <summary>Builds the frame at the current screen size and UI scale (on open, and when either changes).</summary>
        private void Build()
        {
            if (stage != null)
            {
                Destroy(stage.gameObject);
            }
            ForgetViews();
            stage = DupeStage.Create(root, "Stage", out float stageW);
            Scale = DupeStage.UserScale(root);
            Vector2 size = DupeStage.WindowSize(stageW, Scale);
            WinW = size.x;
            WinH = size.y;
            window = W.Rect(stage, "Window");
            W.Place(window, (stageW - WinW * Scale) / 2f, (DupeStage.Height - WinH * Scale) / 2f, WinW, WinH);
            window.localScale = new Vector3(Scale, Scale, 1f);
            W.Image(window, DupeColors.Black, BpGlyphs.Rounded, true);
            inner = W.Fill(window, "Inner", 2f, 2f, 2f, 2f);
            W.Image(inner, DupeColors.Win, BpGlyphs.Rounded, true);
            BuildTitle();
            BuildToolbar();
            body = W.Rect(inner, "Body");
            W.Place(body, 0f, BodyY - 2f, WinW - 4f, BodyH);
            BuildFooter();
            BuildPopoverLayer();
        }

        private void Rebuild()
        {
            if (stage == null || refreshing)
            {
                return;
            }
            float uis = DupeStage.UserScale(root);
            float sw = DupeStage.WidthFor(root);
            Vector2 size = DupeStage.WindowSize(sw, uis);
            DupeStage.Fit(stage);
            if (Mathf.Approximately(uis, Scale) && Mathf.Approximately(size.x, WinW) && Mathf.Approximately(size.y, WinH)
                && Mathf.Approximately(stage.sizeDelta.x, sw))
            {
                return;
            }
            ClosePopover();
            Build();
            Refresh();
        }

        // Window coordinates are of the inner rect (inside the 2-unit border): x 0 .. WinW − 4.
        private float InnerW => WinW - 4f;

        private void BuildTitle()
        {
            RectTransform bar = DupeUi.Box(inner, "Title", 0f, 0f, InnerW, TitleH - 2f, DupeColors.Pink);
            DupeUi.Box(inner, "TitleRule", 0f, TitleH - 2f, InnerW, 2f, DupeColors.Black);
            title = DupeUi.Styled(bar, "Text", "", DupeStyles.Title);
        }

        private void BindTitle()
        {
            string name = Session.Name ?? string.Empty;
            string format = Chooser == TraitsChooser ? T.TitleTraits : Chooser == InterestsChooser ? T.TitleInterests : T.Title;
            string text = string.Format(format, name).ToUpperInvariant();
            W.SetText(title, text);
            float tw = DupeUi.Width(text, DupeStyles.Title);
            DupeUi.At(title, Mathf.Max(8f, (InnerW - tw) / 2f), DupeRow.Baseline(DupeStyles.Title, 0f, TitleH - 2f), tw);
        }

        // ------------------------------------------------------------------------------------------------ toolbar

        private void BuildToolbar()
        {
            toolbar = DupeUi.Box(inner, "Toolbar", 0f, ToolY - 2f, InnerW, ToolH, DupeColors.Toolbar);
            DupeUi.Box(toolbar, "Rule", 0f, ToolH - 1f, InnerW, 1f, DupeColors.Black);
            const float y = 8f;
            UndoButton = NcUi.Button(toolbar, "Undo", null, NcGlyphs.Undo, 8f, y, 30f, 28f, () => Undo());
            RedoButton = NcUi.Button(toolbar, "Redo", null, NcGlyphs.Redo, 44f, y, 30f, 28f, () => Redo());
            toolSeparator = DupeUi.Box(toolbar, "Separator", 86f, 11f, 1f, 22f, DupeColors.Separator).GetComponent<Image>();
            pointsHead = DupeUi.Styled(toolbar, "Head", "", DupeStyles.Points);
            pointsLeft = DupeUi.Styled(toolbar, "Left", "", DupeStyles.PointsValue);
            pointsOf = DupeUi.Styled(toolbar, "Of", "", DupeStyles.Points);
            RectTransform totalRt = W.Rect(toolbar, "Total");
            Image totalBack = W.Image(totalRt, Color.clear, BpGlyphs.Rounded, true);
            totalArea = DupeClickArea.Attach(totalRt, totalBack);
            totalArea.HoverColour = DupeColors.Hover;
            totalArea.Click = TotalClicked;
            pointsTotal = DupeUi.Styled(totalRt, "Value", "", DupeStyles.PointsValue);
            totalUnderline = DupeUi.Dotted(totalRt, "Underline");
            pointsTail = DupeUi.Styled(toolbar, "Tail", "", DupeStyles.Points);
            totalField = DupeField.Create(toolbar, "", DupeStyles.PointsValue, 0f, 6f, 40f, 30f, true, 3, TextAlignmentOptions.Center);
            totalField.Committed = text =>
            {
                if (int.TryParse(text, out int v))
                {
                    TypePoints(v);
                }
                else
                {
                    Refresh();
                }
            };
            totalField.Cancelled = Refresh;
            HelpButton = NcUi.Inline(toolbar, "Help", NcGlyphs.Question, 0f, 12f, () => TogglePopover(DupePopoverKind.Breakdown, (RectTransform)HelpButton.transform, true),
                null, 20f, 15f);
            DupeHover help = HelpButton.gameObject.AddComponent<DupeHover>();
            help.Hovered = over => HelpHover(over);
            PointsMinus = Stepper(toolbar, "PointsMinus", NcGlyphs.Minus, () => StepPoints(-1));
            PointsPlus = Stepper(toolbar, "PointsPlus", NcGlyphs.Plus, () => StepPoints(1));
            RerollButton = DupeRow.TextButton(toolbar, "Reroll", ((string)T.Reroll).ToUpperInvariant(), NcKind.Blue, () => RerollDuplicant(), 28f, out float rw, 0f, NcGlyphs.Roll, 14);
            W.Place((RectTransform)RerollButton.transform, InnerW - 10f - rw, y, rw, 28f);
        }

        /// <summary>A − / + stepper button: one step on press, repeating while held.</summary>
        public static NcButton Stepper(Transform parent, string name, Sprite glyph, Func<bool> step)
        {
            NcButton b = NcUi.Button(parent, name, null, glyph, 0f, 0f, 24f, 24f, null);
            DupeRepeat repeat = b.gameObject.AddComponent<DupeRepeat>();
            repeat.Step = step;
            repeat.CanStep = () => !b.Disabled;
            return b;
        }

        private void BindToolbar()
        {
            bool picking = Chooser != null;
            UndoButton.Disabled = !Session.CanUndo;
            RedoButton.Disabled = !Session.CanRedo;
            UndoButton.SetTooltip(Session.CanUndo ? string.Format(T.Undo, Session.UndoLabel) : T.NothingToUndo);
            RedoButton.SetTooltip(Session.CanRedo ? string.Format(T.Redo, Session.RedoLabel) : T.NothingToRedo);
            bool points = !Session.Bionic;
            DupeUi.Show(toolSeparator, points);
            DupeUi.Show(pointsLeft, points);
            DupeUi.Show(pointsOf, points);
            DupeUi.Show(totalArea, points && !totalField.Active);
            DupeUi.Show(pointsTail, points);
            DupeUi.Show(HelpButton, points);
            DupeUi.Show(PointsMinus, points && PointsOpen);
            DupeUi.Show(PointsPlus, points && PointsOpen);
            if (points)
            {
                LayoutPoints();
            }
            DupeUi.Show(RerollButton, Session.CanReroll);
            // One line through the toolbar: the button's label sits on the points line's baseline.
            DupeUi.At(RerollButton.Label, RerollButton.Label.rectTransform.anchoredPosition.x, DupeRow.Baseline(DupeStyles.Points, 0f, ToolH) - 8f,
                RerollButton.Label.rectTransform.sizeDelta.x);
            RerollButton.Disabled = picking;
            RerollButton.SetTooltip(picking ? T.RerollInChooser : T.RerollTip);
        }

        /// <summary>"0 of 3 points left (?)": four labels on one baseline, the total a quiet click target with a dotted underline.</summary>
        private void LayoutPoints()
        {
            // The read-out follows the format's own order, so a translation may put text first or the total before
            // what is left: head {first} mid {second} tail.
            string format = T.PointsLeft;
            int leftAt = format.IndexOf("{0}", StringComparison.Ordinal);
            int totalAt = format.IndexOf("{1}", StringComparison.Ordinal);
            bool totalFirst = totalAt >= 0 && leftAt > totalAt;
            int first = totalFirst ? totalAt : leftAt;
            int second = totalFirst ? leftAt : totalAt;
            string head = first > 0 ? format.Substring(0, first).Trim() : string.Empty;
            string ofText = first >= 0 && second > first ? format.Substring(first + 3, second - first - 3).Trim() : string.Empty;
            string tail = second >= 0 ? format.Substring(second + 3).Trim() : string.Empty;
            float baseline = DupeRow.Baseline(DupeStyles.Points, 0f, ToolH);
            float x = 99f;
            const float gap = 5f;
            W.SetText(pointsHead, head);
            DupeUi.Show(pointsHead, head.Length > 0 && !Session.Bionic);
            if (head.Length > 0)
            {
                x += DupeUi.At(pointsHead, x, baseline) + gap;
            }
            if (totalFirst)
            {
                x = PlaceTotal(x, baseline, gap);
                W.SetText(pointsOf, ofText);
                x += DupeUi.At(pointsOf, x, baseline) + gap;
                x = PlaceLeft(x, baseline, gap);
            }
            else
            {
                x = PlaceLeft(x, baseline, gap);
                W.SetText(pointsOf, ofText);
                x += DupeUi.At(pointsOf, x, baseline) + gap;
                x = PlaceTotal(x, baseline, gap);
            }
            W.SetText(pointsTail, tail);
            x += DupeUi.At(pointsTail, x, baseline) + 6f;
            PlaceAfterPoints(x);
        }

        private float PlaceLeft(float x, float baseline, float gap)
        {
            W.SetText(pointsLeft, Session.Left.ToString());
            if (LeftChanged(Session.Left))
            {
                DupeFlash.Play(pointsLeft, DupeColors.Text, DupeColors.PinkActive);
            }
            return x + DupeUi.At(pointsLeft, x, baseline) + gap;
        }

        private float PlaceTotal(float x, float baseline, float gap)
        {
            string total = Session.Budget.ToString();
            W.SetText(pointsTotal, total);
            float tw = DupeUi.Width(total, DupeStyles.PointsValue);
            bool adjustable = Session.PointsAdjustable;
            var totalRt = (RectTransform)totalArea.transform;
            float totalW = totalField.Active ? Mathf.Max(40f, tw + 14f) : tw + 6f;
            W.Place(totalRt, x - 3f, 9f, tw + 6f, 26f);
            DupeUi.At(pointsTotal, 3f, baseline - 9f, tw);
            totalUnderline.gameObject.SetActive(adjustable);
            W.Place(totalUnderline.rectTransform, 3f, baseline - 9f + 3f, tw, DupeUi.Hairline(totalUnderline));
            totalUnderline.color = PointsOpen ? DupeColors.PinkActive : DupeColors.Underline;
            totalArea.Disabled = !adjustable;
            totalArea.Rest = PointsOpen ? new Color(0.79f, 0.45f, 0.62f, 0.22f) : Color.clear;
            totalArea.Refresh();
            NcUi.Tip(totalArea.gameObject, !adjustable ? null : Session.Budget != Session.RolledBudget
                ? string.Format(T.TotalChangedTip, Session.RolledBudget) : T.TotalTip);
            if (totalField.Active)
            {
                W.Place((RectTransform)totalField.Input.transform, x - 3f, 7f, totalW, 30f);
            }
            return x + totalW - 3f + gap;
        }

        private void PlaceAfterPoints(float x)
        {
            W.Place((RectTransform)HelpButton.transform, x, (ToolH - 20f) / 2f, 20f, 20f);
            x += 20f + 8f;
            if (PointsOpen)
            {
                W.Place((RectTransform)PointsMinus.transform, x, (ToolH - 24f) / 2f, 24f, 24f);
                W.Place((RectTransform)PointsPlus.transform, x + 27f, (ToolH - 24f) / 2f, 24f, 24f);
                DupeReason less = Session.PreviewBudgetStep(-1);
                DupeReason more = Session.PreviewBudgetStep(1);
                PointsMinus.Disabled = !less.IsNone;
                PointsPlus.Disabled = !more.IsNone;
                PointsMinus.SetTooltip(less.IsNone ? T.PointLess : less.ToString());
                PointsPlus.SetTooltip(more.IsNone ? T.PointMore : more.ToString());
            }
        }

        private void TotalClicked()
        {
            if (!Session.PointsAdjustable)
            {
                return;
            }
            if (!PointsOpen)
            {
                PointsOpen = true;
                Refresh();
                return;
            }
            // A second click types the total.
            totalField.Begin(Session.Budget.ToString());
            Refresh();
        }

        // ------------------------------------------------------------------------------------------------ footer

        private void BuildFooter()
        {
            float top = WinH - 4f - FootH;
            RectTransform foot = DupeUi.Box(inner, "Footer", 0f, top, InnerW, FootH, DupeColors.Footer);
            DupeUi.Box(foot, "Rule", 0f, 0f, InnerW, 1f, DupeColors.Black);
            const float y = 8f;
            const float h = 30f;
            ResetButton = DupeRow.TextButton(foot, "Reset", T.Reset, NcKind.Red, () => Reset(), h, out float resetW, 0f);
            W.Place((RectTransform)ResetButton.transform, 10f, y, resetW, h);
            ResetButton.SetTooltip(T.ResetTip);
            OkButton = DupeRow.TextButton(foot, "Ok", T.Ok, NcKind.Pink, () => Ok(), h, out footerOkW);
            CancelButton = DupeRow.TextButton(foot, "Cancel", T.Cancel, NcKind.Blue, () => Cancel(), h, out footerCancelW);
            BackButton = DupeRow.TextButton(foot, "Back", T.Back, NcKind.Blue, () => ChooserBack(), h, out footerBackW);
            BackButton.SetTooltip(T.BackTip);
            W.Place((RectTransform)OkButton.transform, InnerW - 10f - footerOkW, y, footerOkW, h);
            W.Place((RectTransform)CancelButton.transform, InnerW - 10f - footerOkW - 8f - footerCancelW, y, footerCancelW, h);
            W.Place((RectTransform)BackButton.transform, InnerW - 10f - footerOkW - 8f - footerBackW, y, footerBackW, h);
        }

        private void BindFooter()
        {
            bool picking = Chooser != null;
            // Hidden in a chooser but keeping its place, so nothing moves.
            ResetButton.gameObject.SetActive(!picking);
            ResetButton.Disabled = Session.IsRolled;
            DupeUi.Show(CancelButton, !picking);
            DupeUi.Show(BackButton, picking);
            string okTip = picking ? T.KeepTip : !Session.Bionic && Session.Left > 0 ? string.Format(T.Unspent, T.Points(Session.Left)) : null;
            OkButton.SetTooltip(okTip);
        }

        // ------------------------------------------------------------------------------------------------ refresh

        private void OnSessionChanged()
        {
            if (this != null && isActiveAndEnabled)
            {
                Refresh();
            }
        }

        /// <summary>Redraws everything from the session (after a change or a window action).</summary>
        public void Refresh()
        {
            if (refreshing || Session == null || window == null)
            {
                return;
            }
            refreshing = true;
            try
            {
                BindTitle();
                BindToolbar();
                BindBody();
                BindFooter();
                RebindPopover();
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeUi.Refresh", e);
            }
            finally
            {
                refreshing = false;
            }
        }

        // ------------------------------------------------------------------------------------------------ actions

        public bool Undo()
        {
            EndEdits();
            return Session.Undo();
        }

        public bool Redo()
        {
            EndEdits();
            return Session.Redo();
        }

        public bool StepPoints(int delta) => Session.StepBudget(delta);

        public bool TypePoints(int value)
        {
            bool changed = Session.SetBudget(value);
            if (!changed)
            {
                Refresh();
            }
            return changed;
        }

        /// <summary>Opens or closes the points stepper (a click on the total).</summary>
        public void SetPointsOpen(bool open)
        {
            if (PointsOpen == open)
            {
                return;
            }
            PointsOpen = open;
            if (!open && totalField.Active)
            {
                // A click away keeps what was typed (Esc reverts it before this is reached).
                totalField.Finish(true);
            }
            Refresh();
        }

        public bool RerollDuplicant()
        {
            if (Chooser != null)
            {
                return false;
            }
            EndEdits();
            ClosePopover();
            return Session.RerollDuplicant();
        }

        public bool Reset()
        {
            EndEdits();
            return Session.Reset();
        }

        /// <summary>OK: writes the Duplicant to the card and closes.</summary>
        public void Ok()
        {
            if (Chooser != null)
            {
                ChooserOk();
                return;
            }
            EndEdits(true);
            try
            {
                Session.Commit();
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeUi.Commit", e);
            }
            Close();
        }

        /// <summary>Cancel: drops the session; nothing reached the card.</summary>
        public void Cancel() => Close();

        /// <summary>Esc: closes what is open, innermost first; with nothing open it is Cancel.</summary>
        public void Escape()
        {
            if (DupeField.LastEndFrame == Time.frameCount)
            {
                return;
            }
            if (PopoverOpen)
            {
                ClosePopover();
            }
            else if (EndEdits())
            {
                Refresh();
            }
            else if (PointsOpen)
            {
                SetPointsOpen(false);
            }
            else if (Chooser != null)
            {
                if (!string.IsNullOrEmpty(Filter))
                {
                    SetFilter(string.Empty);
                }
                else
                {
                    ChooserBack();
                }
            }
            else
            {
                Cancel();
            }
        }

        /// <summary>Ends any in-place edit (name, total, level); returns true when one was open.</summary>
        private bool EndEdits(bool keep = false)
        {
            bool any = false;
            if (totalField != null && totalField.Active)
            {
                totalField.Finish(keep);
                any = true;
            }
            any |= EndCardEdits(keep);
            any |= EndLevelEdits(keep);
            return any;
        }

        public void Close()
        {
            if (Session != null)
            {
                Session.Changed -= OnSessionChanged;
            }
            if (Current == this)
            {
                Current = null;
            }
            if (isActive)
            {
                Deactivate();
            }
            else if (this != null)
            {
                Destroy(gameObject);
            }
        }

        protected override void OnDeactivate()
        {
            if (Session != null)
            {
                Session.Changed -= OnSessionChanged;
            }
            if (Current == this)
            {
                Current = null;
            }
            base.OnDeactivate();
        }

        public override void OnKeyDown(KButtonEvent e)
        {
            if (e.TryConsume(Action.Escape))
            {
                Escape();
                return;
            }
            // Modal: nothing reaches the selection screen below.
            e.Consumed = true;
        }

        public override void OnKeyUp(KButtonEvent e)
        {
            e.Consumed = true;
        }

        private void Update()
        {
            if (Card == null || !Card.isActiveAndEnabled)
            {
                // The selection screen went away under the editor.
                Close();
                return;
            }
            if (Input.GetMouseButtonDown(0))
            {
                ClickAnywhere();
            }
            if (!Input.anyKeyDown || TextFieldFocused())
            {
                return;
            }
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            if (!ctrl)
            {
                return;
            }
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (Input.GetKeyDown(KeyCode.Z))
            {
                if (shift)
                {
                    Redo();
                }
                else
                {
                    Undo();
                }
            }
            else if (Input.GetKeyDown(KeyCode.Y))
            {
                Redo();
            }
        }

        /// <summary>A press outside an open popover or the points stepper closes it (the press still reaches what it hits).</summary>
        private void ClickAnywhere()
        {
            Vector2 p = Input.mousePosition;
            if (PopoverOpen && !Over(popover.Panel, p) && !Over(popover.Anchor, p))
            {
                ClosePopover();
            }
            if (PointsOpen && !Over((RectTransform)totalArea.transform, p) && !Over((RectTransform)PointsMinus.transform, p)
                && !Over((RectTransform)PointsPlus.transform, p) && !(totalField.Active && Over((RectTransform)totalField.Input.transform, p)))
            {
                SetPointsOpen(false);
            }
        }

        private bool Over(RectTransform rt, Vector2 screen)
        {
            return rt != null && rt.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(rt, screen, cam);
        }

        private static bool TextFieldFocused()
        {
            UnityEngine.EventSystems.EventSystem events = UnityEngine.EventSystems.EventSystem.current;
            GameObject selected = events != null ? events.currentSelectedGameObject : null;
            return selected != null && selected.TryGetComponent(out TMP_InputField field) && field.isFocused;
        }
    }
}
