using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using T = GravitasToolkit.Features.NewColony.Ui.NcText;

namespace GravitasToolkit.Features.NewColony.Ui
{
    /// <summary>
    /// The count sliders over the starmap's top-left corner (Spaced Out only): folded, a small chip with the starmap radius,
    /// asteroid and point of interest counts; under the pointer it unfolds into three sliders and Apply. The sliders only
    /// set pending values: Apply makes them one undo step, Esc drops them. It folds a third of a second after the pointer
    /// leaves (never during a drag); a pink dot on the chip says values are waiting for Apply.
    /// </summary>
    internal sealed class NcCounts : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private const float ChipH = 24f;
        private const float PanelW = 172f;
        private const float RowH = 40f;
        private const float Pad = 10f;
        private const float FoldDelay = 0.3f;
        private const int CurveAbove = 40;

        /// <summary>One slider: its range, the pending value and where it shows.</summary>
        internal sealed class Count
        {
            public string Key;
            public Sprite Icon;
            public Func<ColonySetup, int> Read;
            public Action<ColonySetup, int, System.Random> Apply;
            public Func<int, string> Step;
            public int Min = -1;
            public int Max = -1;
            public int Own = -2;
            public int Pending;
            public UiSlider Slider;
            public RectTransform Row;
            public LocText Value;
            public Image ChipIcon;
            public LocText ChipValue;

            /// <summary>Wide ranges (hundreds of points of interest) follow a square curve, so the usual small values get most of the track.</summary>
            private bool Curved => Max - Min > CurveAbove;

            public int ValueAt(int step)
            {
                if (!Curved)
                {
                    return Min + step;
                }
                double t = (double)step / (Max - Min);
                return Min + (int)Math.Round((Max - Min) * t * t);
            }

            public int StepOf(int value) =>
                Curved ? (int)Math.Round(Math.Sqrt((double)(value - Min) / (Max - Min)) * (Max - Min)) : value - Min;
        }

        private NcWindow host;
        private RectTransform root;
        private Image back;
        private RectTransform chip;
        private RectTransform panel;
        private Image dot;
        private UiButton applyButton;
        private readonly List<Count> counts = new List<Count>();
        private bool hover;
        private bool dragging;
        private float leftAt;
        private string ownKey;
        private int ownAsteroids;
        private int ownPois;

        public bool Expanded { get; private set; }

        public UiButton ApplyButton => applyButton;

        /// <summary>A pending value differs from the setup.</summary>
        public bool Pending
        {
            get
            {
                foreach (Count c in counts)
                {
                    if (c.Pending != c.Read(host.Setup))
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        public static NcCounts Create(NcWindow host, Transform parent, float x, float y)
        {
            RectTransform rt = UiKit.Rect(parent, "Counts");
            UiKit.Place(rt, x, y, 120f, ChipH);
            NcCounts counts = rt.gameObject.AddComponent<NcCounts>();
            counts.host = host;
            counts.root = rt;
            counts.Build();
            return counts;
        }

        private void Build()
        {
            back = UiKit.Image(root, NcColors.Overlay, UiGlyphs.Pill, true);
            IColonySetupService service = host.Service;
            counts.Add(new Count
            {
                Key = "radius",
                Icon = UiArt.Named("spaced_out_overlay"),
                Read = s => s.Radius,
                Apply = (s, v, random) =>
                {
                    s.Radius = v;
                    service.Refresh(s);
                },
                Step = v => string.Format(T.StepRadiusFormat, v),
            });
            counts.Add(new Count
            {
                Key = "asteroids",
                Icon = UiArt.Named("ic_asteroid"),
                Read = s => s.Asteroids.Count,
                Apply = (s, v, random) => service.SetAsteroidCount(s, v, random),
                Step = v => string.Format(T.StepAsteroidsFormat, v),
            });
            counts.Add(new Count
            {
                Key = "pois",
                Icon = UiArt.Named("ic_asteroid_resource_white"),
                Read = s => service.MapPoiCount(s),
                Apply = (s, v, random) => service.SetPoiCount(s, v, random),
                Step = v => string.Format(T.StepPoiCountFormat, v),
            });
            string[] labels = { T.StarmapRadius, T.Asteroids, T.Pois };

            chip = UiKit.Rect(root, "Chip");
            UiKit.Place(chip, 0f, 0f, 120f, ChipH);
            for (int i = 0; i < counts.Count; i++)
            {
                Count c = counts[i];
                c.ChipIcon = UiKit.Icon(chip, "Icon", c.Icon, IconTint, 0f, (ChipH - 13f) / 2f, 13f);
                c.ChipIcon.raycastTarget = true;
                UiKit.Tip(c.ChipIcon.gameObject, labels[i]);
                c.ChipValue = NcUi.Label(chip, "", 0f, 0f, 30f, ChipH, 12, UiPalette.Text, true);
            }
            dot = UiKit.Icon(chip, "Pending", NcGlyphs.Alert, NcColors.SelectedLine, 0f, (ChipH - 6f) / 2f, 6f);
            dot.raycastTarget = true;
            UiKit.Tip(dot.gameObject, T.CountsPending);

            panel = UiKit.Rect(root, "Panel");
            UiKit.Place(panel, 0f, 0f, PanelW, PanelHeight);
            float y = 6f;
            for (int i = 0; i < counts.Count; i++)
            {
                Count c = counts[i];
                c.Row = UiKit.Rect(panel, c.Key);
                UiKit.Place(c.Row, Pad, y, PanelW - 2f * Pad, RowH);
                UiKit.Icon(c.Row, "Icon", c.Icon, IconTint, 0f, (20f - 13f) / 2f, 13f);
                NcUi.Label(c.Row, labels[i], 18f, 0f, PanelW - 2f * Pad - 18f - 34f, 20f, 12, UiPalette.Soft);
                c.Value = NcUi.Label(c.Row, "", PanelW - 2f * Pad - 34f, 0f, 34f, 20f, 12, UiPalette.Text, true, TextAlignmentOptions.MidlineRight);
                y += RowH;
            }
            applyButton = UiButton.Create(panel, "Apply", T.Apply, null, Pad, y + 2f, PanelW - 2f * Pad, 24f, Apply, null, UiButtonKind.Pink, 12);
            panel.gameObject.SetActive(false);
        }

        private static readonly Color IconTint = new Color(1f, 1f, 1f, 0.8f);

        private float PanelHeight => 6f + counts.Count * RowH + 2f + 24f + 8f;

        // ------------------------------------------------------------------------------------------------
        // Showing
        // ------------------------------------------------------------------------------------------------

        /// <summary>After any change of the setup: pending values back to the setup's, ranges and texts.</summary>
        public void Show()
        {
            foreach (Count c in counts)
            {
                c.Pending = c.Read(host.Setup);
            }
            string key = host.Setup.ClusterId + "@" + host.Setup.Seed;
            if (key != ownKey)
            {
                ColonySetup own = host.Service.Baseline(host.Setup);
                ownKey = key;
                ownAsteroids = own.Asteroids.Count;
                ownPois = host.Service.MapPoiCount(own);
            }
            dragging = false;
            ShowRanges();
        }

        /// <summary>Ranges follow the pending radius (the counts a smaller or larger map holds).</summary>
        private void ShowRanges()
        {
            IColonySetupService service = host.Service;
            service.RadiusRange(host.Setup, out int minRadius, out int maxRadius);
            ColonySetup trial = host.Setup;
            if (counts[0].Pending != trial.Radius)
            {
                trial = trial.Clone();
                trial.Radius = counts[0].Pending;
            }
            service.CountRanges(trial, out int maxAsteroids, out int maxPois);
            ClusterInfo cluster = service.Cluster(host.Setup.ClusterId);
            ShowSlider(counts[0], minRadius, maxRadius, cluster != null ? cluster.Radius : -1);
            ShowSlider(counts[1], 1, maxAsteroids, ownAsteroids);
            ShowSlider(counts[2], 0, maxPois, ownPois);
            ShowTexts();
        }

        /// <summary>Remakes the slider when its range changed (the kit's slider has fixed steps), else moves it.</summary>
        private void ShowSlider(Count c, int min, int max, int own)
        {
            int current = c.Read(host.Setup);
            min = Math.Min(min, Math.Min(current, c.Pending));
            max = Math.Max(max, Math.Max(current, c.Pending));
            if (c.Slider == null || min != c.Min || max != c.Max || own != c.Own)
            {
                if (c.Slider != null)
                {
                    UiKit.Destroy(c.Slider.transform);
                }
                c.Min = min;
                c.Max = max;
                c.Own = own;
                c.Slider = UiSlider.Create(c.Row, -4f, 20f, PanelW - 2f * Pad + 8f, max - min + 1, c.StepOf(c.Pending), null, max - min <= CurveAbove);
                c.Slider.Changed = step => SliderChanged(c, c.ValueAt(step));
                c.Slider.Committed = (before, after) => SliderReleased(c);
                UiKit.Tip(c.Slider.gameObject, own >= 0 ? string.Format(T.RadiusOwnFormat, own) : null);
            }
            else
            {
                c.Slider.SetValue(c.StepOf(c.Pending));
            }
        }

        private void ShowTexts()
        {
            float x = 10f;
            foreach (Count c in counts)
            {
                UiKit.SetText(c.Value, c.Pending.ToString());
                UiKit.SetText(c.ChipValue, c.Pending.ToString());
                ((RectTransform)c.ChipIcon.transform).anchoredPosition = new Vector2(x, -(ChipH - 13f) / 2f);
                float w = UiText.Width(c.ChipValue) + 2f;
                UiKit.Place(c.ChipValue.rectTransform, x + 17f, 0f, w, ChipH);
                x += 17f + w + 9f;
            }
            bool pending = Pending;
            dot.gameObject.SetActive(pending);
            if (pending)
            {
                ((RectTransform)dot.transform).anchoredPosition = new Vector2(x - 4f, -(ChipH - 6f) / 2f);
                x += 6f;
            }
            float chipW = x + 1f;
            UiKit.Place(chip, 0f, 0f, chipW, ChipH);
            applyButton.Disabled = !pending;
            Size(chipW);
        }

        private void Size(float chipW)
        {
            Vector2 pos = root.anchoredPosition;
            root.sizeDelta = Expanded ? new Vector2(PanelW, PanelHeight) : new Vector2(chipW, ChipH);
            root.anchoredPosition = pos;
            back.sprite = Expanded ? UiGlyphs.Rounded : UiGlyphs.Pill;
        }

        // ------------------------------------------------------------------------------------------------
        // Editing
        // ------------------------------------------------------------------------------------------------

        private void SliderChanged(Count c, int value)
        {
            dragging = true;
            if (c.Pending == value)
            {
                return;
            }
            c.Pending = value;
            if (c == counts[0])
            {
                ShowRanges();
            }
            else
            {
                ShowTexts();
            }
        }

        private void SliderReleased(Count c)
        {
            dragging = false;
            if (!hover)
            {
                leftAt = Time.unscaledTime;
            }
        }

        /// <summary>The pending values as one undo step (radius first: the counts fit the new map).</summary>
        public void Apply()
        {
            if (!Pending)
            {
                return;
            }
            ColonySetup next = host.Setup.Clone();
            List<string> steps = new List<string>();
            try
            {
                foreach (Count c in counts)
                {
                    if (c.Pending != c.Read(next))
                    {
                        c.Apply(next, c.Pending, host.Random);
                        steps.Add(c.Step(c.Pending));
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("NewColony.Ui.Counts", e);
                return;
            }
            host.Replace(string.Join(", ", steps.ToArray()), next);
        }

        /// <summary>Drops the pending values (Esc). False when there were none.</summary>
        public bool Revert()
        {
            if (!Pending)
            {
                return false;
            }
            foreach (Count c in counts)
            {
                c.Pending = c.Read(host.Setup);
            }
            ShowRanges();
            return true;
        }

        /// <summary>The slider "radius", "asteroids" or "pois" (tests).</summary>
        public UiSlider Slider(string key) => counts.Find(c => c.Key == key)?.Slider;

        /// <summary>The pending value of a slider (tests).</summary>
        public int PendingOf(string key) => counts.Find(c => c.Key == key)?.Pending ?? -1;

        /// <summary>Sets a slider's pending value as a drag released on it would (tests).</summary>
        public void SetPending(string key, int value)
        {
            Count c = counts.Find(x => x.Key == key);
            if (c?.Slider != null)
            {
                SliderChanged(c, Math.Max(c.Min, Math.Min(c.Max, value)));
                SliderReleased(c);
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Folding
        // ------------------------------------------------------------------------------------------------

        public void OnPointerEnter(PointerEventData e)
        {
            hover = true;
            Expand(true);
        }

        public void OnPointerExit(PointerEventData e)
        {
            hover = false;
            leftAt = Time.unscaledTime;
        }

        /// <summary>Unfolds or folds at once (also for tests).</summary>
        public void Expand(bool on)
        {
            if (Expanded == on)
            {
                return;
            }
            Expanded = on;
            chip.gameObject.SetActive(!on);
            panel.gameObject.SetActive(on);
            Size(chip.sizeDelta.x);
        }

        private void Update()
        {
            if (Expanded && !hover && !dragging && Time.unscaledTime - leftAt >= FoldDelay)
            {
                Expand(false);
            }
        }
    }
}
