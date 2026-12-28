using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using GravitasToolkit.Features.NewColony.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using T = GravitasToolkit.Features.DupeGeneration.Ui.DupeText;

namespace GravitasToolkit.Features.DupeGeneration.Ui
{
    /// <summary>One care package in the chooser: icon, name, the game's quantity text; the card's current one outlined.</summary>
    internal sealed class DupePackageRow : MonoBehaviour
    {
        public const float Height = 40f;
        private Image icon;
        private LocText nameText;
        private LocText quantity;
        private DupeClickArea area;
        public DupeCarePackage Package;
        public System.Action<DupeCarePackage> Picked;

        public static DupePackageRow Create(Transform parent)
        {
            RectTransform rt = UiKit.Rect(parent, "Package");
            DupePackageRow row = rt.gameObject.AddComponent<DupePackageRow>();
            Image back = UiKit.Image(rt, Color.clear, UiGlyphs.Rounded, true);
            Image border = UiKit.Image(UiKit.Fill(rt, "Border"), Color.clear, UiGlyphs.Outline);
            row.area = DupeClickArea.Attach(rt, back, border);
            row.area.Click = () => row.Picked?.Invoke(row.Package);
            row.icon = DupeUi.GameIcon(rt, "Icon", 6f, 5f, 30f);
            row.nameText = DupeUi.Styled(rt, "Name", "", UiText.Body(13, UiPalette.Text, true));
            row.quantity = DupeUi.Styled(rt, "Quantity", "", UiText.Body(12, UiPalette.Dim));
            return row;
        }

        public void Bind(DupeCarePackage p, bool current, float x, float y, float w)
        {
            Package = p;
            UiKit.Place((RectTransform)transform, x, y, w, Height);
            icon.sprite = DupeArt.CarePackage(p.Info, out Color tint);
            icon.color = tint;
            UiKit.SetText(quantity, p.Quantity);
            TextStyleSetting q = UiText.Body(12, UiPalette.Dim);
            float qw = UiText.Width(p.Quantity, q);
            float baseline = DupeRow.Baseline(UiText.Body(13, UiPalette.Text, true), 0f, Height);
            DupeUi.At(quantity, w - 8f - qw, baseline, qw);
            UiKit.SetText(nameText, p.Name);
            float nw = w - 44f - qw - 16f;
            float tw = UiText.Width(p.Name, UiText.Body(13, UiPalette.Text, true));
            if (tw <= nw)
            {
                nameText.textWrappingMode = TextWrappingModes.NoWrap;
                DupeUi.At(nameText, 44f, baseline, tw);
            }
            else
            {
                // Two lines rather than an ellipsis.
                nameText.textWrappingMode = TextWrappingModes.Normal;
                nameText.alignment = TextAlignmentOptions.Left;
                UiKit.Place(nameText.rectTransform, 44f, 0f, nw, Height);
            }
            area.Rest = current ? DupeColors.Current : Color.clear;
            area.RestBorder = current ? UiPalette.PinkActive : Color.clear;
            area.Refresh();
        }

        public void Press() => area.Press();
    }

    /// <summary>
    /// The care-package chooser (option "choose care packages"): every package the pod could offer now, grouped as the
    /// game's lists suggest, with a filter. A click picks and closes; ✕, Esc or a click outside leaves it unchanged.
    /// </summary>
    internal sealed class DupeCarePackageWindow : KScreen
    {
        public static DupeCarePackageWindow Current { get; private set; }

        public CarePackageContainer Card { get; private set; }

        private RectTransform root;
        private RectTransform stage;
        private RectTransform window;
        private TMP_InputField filter;
        private UiInline clear;
        private UiScroll scroll;
        private UiPool<DupePackageRow> rows;
        private UiPool<LocText> headers;
        private List<DupeCarePackage> packages;
        private CarePackageInfo current;
        private float winW;
        private float winH;

        public string Filter { get; private set; } = string.Empty;

        public TMP_InputField FilterField => filter;

        public List<DupePackageRow> Rows
        {
            get
            {
                var list = new List<DupePackageRow>();
                for (int i = 0; rows != null && i < rows.Count; i++)
                {
                    list.Add(rows[i]);
                }
                return list;
            }
        }

        public static DupeCarePackageWindow Open(CarePackageContainer card)
        {
            if (card == null || !DupeCustomiser.CanChooseCarePackage(card))
            {
                return null;
            }
            Current?.Close();
            RectTransform root = UiStage.Layer(card, "GravitasToolkitCarePackages");
            if (root == null)
            {
                return null;
            }
            UiKit.Image(root, UiPalette.Veil, null, true);
            DupeCarePackageWindow w = root.gameObject.AddComponent<DupeCarePackageWindow>();
            Current = w;
            try
            {
                w.Init(card, root);
                w.ConsumeMouseScroll = true;
                w.Activate();
            }
            catch (Exception e)
            {
                Log.Warn("DupeUi: the care package chooser could not be built: " + e);
                Current = null;
                Destroy(root.gameObject);
                return null;
            }
            return w;
        }

        public override float GetSortKey() => 150f;

        public override bool IsModal() => true;

        private void Init(CarePackageContainer card, RectTransform root)
        {
            Card = card;
            this.root = root;
            current = DupeCustomiser.CurrentCarePackage(card);
            packages = DupeCustomiser.EligibleCarePackages();
            // A click on the dim background leaves the chooser.
            UiPointer outside = root.gameObject.AddComponent<UiPointer>();
            outside.Click = e =>
            {
                if (e.pointerCurrentRaycast.gameObject == root.gameObject)
                {
                    Close();
                }
            };
            Build();
            root.gameObject.AddComponent<UiResize>().Changed = () =>
            {
                Build();
            };
        }

        private void Build()
        {
            if (stage != null)
            {
                Destroy(stage.gameObject);
            }
            stage = UiStage.Create(root, "Stage");
            float stageW = UiStage.Width(stage);
            float uis = UiStage.UserScale(root);
            Vector2 size = DupeEditor.WindowSize(stageW, uis);
            winW = size.x;
            winH = size.y;
            window = UiKit.Rect(stage, "Window");
            UiKit.Place(window, (stageW - winW * uis) / 2f, (UiStage.Height - winH * uis) / 2f, winW, winH);
            window.localScale = new Vector3(uis, uis, 1f);
            UiKit.Image(window, UiPalette.Border, UiGlyphs.Rounded, true);
            RectTransform inner = UiKit.Fill(window, "Inner", 2f, 2f, 2f, 2f);
            UiKit.Image(inner, UiPalette.Win, UiGlyphs.Rounded, true);
            float iw = winW - 4f;
            RectTransform bar = WindowUi.Box(inner, "Title", 0f, 0f, iw, 28f, UiPalette.Pink);
            WindowUi.Box(inner, "TitleRule", 0f, 28f, iw, 2f, UiPalette.Border);
            string titleText = ((string)T.CarePackage).ToUpperInvariant();
            LocText title = DupeUi.Styled(bar, "Text", titleText, DupeStyles.Title);
            float tw = UiText.Width(titleText, DupeStyles.Title);
            DupeUi.At(title, (iw - tw) / 2f, DupeRow.Baseline(DupeStyles.Title, 0f, 28f), tw);
            // The chooser has no Cancel: ✕ (and Esc, and a click outside) leave it.
            UiInline.Create(bar, "Close", UiGlyphs.Close, iw - 4f - 22f, 3f, Close, T.Close, 22f, 13f);
            filter = UiField.Plain(inner, Filter, T.Filter, 40, iw - 12f - 250f, 38f, 250f, 24f, null);
            filter.restoreOriginalTextOnEscape = false;
            if (filter.TryGetComponent(out Image border))
            {
                border.color = UiPalette.PinkActive;
            }
            foreach (TMP_Text t in new[] { filter.textComponent, filter.placeholder as TMP_Text })
            {
                if (t != null)
                {
                    t.margin = new Vector4(24f, 0f, 22f, 0f);
                }
            }
            UiKit.Icon(filter.transform, "Search", UiGlyphs.Search, UiPalette.Dim, 7f, 5f, 14f);
            clear = UiInline.Create(filter.transform, "Clear", UiGlyphs.Close, 230f, 3f, () => SetFilter(string.Empty), T.Clear, 18f, 11f);
            filter.onValueChanged.AddListener(v =>
            {
                if (v != Filter)
                {
                    Filter = v;
                    Bind();
                }
            });
            filter.onSubmit.AddListener(v => Submit());
            scroll = UiScroll.Create(inner, "List", 12f, 70f, iw - 24f, winH - 4f - 70f - 10f);
            RectTransform content = scroll.Content;
            rows = new UiPool<DupePackageRow>(() =>
            {
                DupePackageRow r = DupePackageRow.Create(content);
                r.Picked = Pick;
                return r;
            });
            headers = new UiPool<LocText>(() => DupeUi.Styled(content, "Group", "", UiText.Head(15, UiPalette.Dim)));
            Bind();
            UiKit.Focus(filter, false);
            WindowMove.On(bar.gameObject, window, "CarePackages");
        }

        private void Bind()
        {
            string q = Filter.Trim().ToLowerInvariant();
            float w = winW - 4f - 24f - UiScroll.BarWidth - 4f;
            const float gap = 10f;
            float colW = (w - gap) / 2f;
            rows.Begin();
            headers.Begin();
            float y = 0f;
            string group = null;
            int col = 0;
            foreach (DupeCarePackage p in packages)
            {
                if (q.Length > 0 && !p.Name.ToLowerInvariant().Contains(q) && !p.Group.ToLowerInvariant().Contains(q))
                {
                    continue;
                }
                if (p.Group != group)
                {
                    if (col == 1)
                    {
                        y += DupePackageRow.Height + 2f;
                    }
                    col = 0;
                    group = p.Group;
                    LocText h = headers.Next();
                    UiKit.SetText(h, group.ToUpperInvariant());
                    TextStyleSetting style = UiText.Head(15, UiPalette.Dim);
                    DupeUi.At(h, 2f, DupeRow.Baseline(style, y + 10f, 20f));
                    y += 10f + 20f + 4f;
                }
                rows.Next().Bind(p, p.Info == current, col * (colW + gap), y, colW);
                if (col == 1)
                {
                    y += DupePackageRow.Height + 2f;
                }
                col = 1 - col;
            }
            if (col == 1)
            {
                y += DupePackageRow.Height + 2f;
            }
            rows.End();
            headers.End();
            scroll.ContentHeight = y + 6f;
            DupeUi.Show(clear, Filter.Length > 0);
        }

        public void SetFilter(string text)
        {
            Filter = text ?? string.Empty;
            if (filter.text != Filter)
            {
                filter.text = Filter;
            }
            Bind();
            UiKit.Focus(filter, false);
        }

        /// <summary>Enter picks the only package the filter left.</summary>
        private void Submit()
        {
            if (rows.Count == 1)
            {
                Pick(rows[0].Package);
            }
            else
            {
                UiKit.Focus(filter, false);
            }
        }

        public void Pick(DupeCarePackage package)
        {
            try
            {
                DupeCustomiser.ReplaceCarePackage(Card, package);
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeUi.ReplaceCarePackage", e);
            }
            Close();
        }

        public void Close()
        {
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
                Close();
                return;
            }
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
                Close();
            }
        }
    }
}
