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
    /// asteroid and point of interest counts; under the pointer it unfolds into three sliders, Default and Apply. The sliders
    /// only set pending values. Moving the radius scales both counts with it, at the number per ring the setup has (the
    /// game's own clusters keep about the same number per ring at every size). Apply makes the pending values one undo step;
    /// so does folding, a third of a second after the pointer leaves (never during a drag), so nothing waits out of sight.
    /// Esc while it is open drops them.
    /// </summary>
    internal sealed class NcCounts : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private const float ChipH = 24f;
        private const float PanelW = 172f;
        private const float RowH = 40f;
        private const float Pad = 10f;
        private const float FoldDelay = 0.3f;
        private const float DefaultW = 62f;

        /// <summary>Points of interest are only dots on the starmap; more than this only crowds it.</summary>
        public const int MostPois = 200;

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
        }

        private NcWindow host;
        private RectTransform root;
        private Image back;
        private RectTransform chip;
        private RectTransform panel;
        private UiButton applyButton;
        private UiButton defaultButton;
        private readonly List<Count> counts = new List<Count>();
        private bool hover;
        private bool dragging;
        private float leftAt;
        private string ownKey;
        private int ownRadius;
        private int ownAsteroids;
        private int ownPois;
        private double asteroidsPerRing;
        private double poisPerRing;

        public bool Expanded { get; private set; }

        public UiButton ApplyButton => applyButton;

        public UiButton DefaultButton => defaultButton;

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
            back = UiKit.Image(root, UiPalette.Toolbar, UiGlyphs.Pill, true);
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
            defaultButton = UiButton.Create(panel, "Default", T.Default, null, Pad, y + 2f, DefaultW, 24f, Default, null, UiButtonKind.Blue, 12);
            applyButton = UiButton.Create(panel, "Apply", T.Apply, null, Pad + DefaultW + 6f, y + 2f, PanelW - 2f * Pad - DefaultW - 6f, 24f, Apply, null, UiButtonKind.Pink, 12);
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
                ownRadius = own.Radius;
                ownAsteroids = own.Asteroids.Count;
                ownPois = host.Service.MapPoiCount(own);
            }
            Density();
            dragging = false;
            ShowRanges();
        }

        /// <summary>The counts per ring of the pending values: what a radius change keeps.</summary>
        private void Density()
        {
            int radius = Math.Max(1, counts[0].Pending);
            asteroidsPerRing = (double)counts[1].Pending / radius;
            poisPerRing = (double)counts[2].Pending / radius;
        }

        /// <summary>Ranges follow the pending radius (the counts a smaller or larger map holds), within the window's caps.</summary>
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
            ShowSlider(counts[0], minRadius, maxRadius, ownRadius);
            ShowSlider(counts[1], 1, Math.Min(maxAsteroids, MostAsteroids), ownAsteroids);
            ShowSlider(counts[2], 0, Math.Min(maxPois, MostPois), ownPois);
            ShowTexts();
        }

        /// <summary>The asteroid slider's cap (the mod's option).</summary>
        public static int MostAsteroids => Math.Max(1, Math.Min(ColonyCatalog.MaxAsteroids, Options.Instance.ClusterSetupMostAsteroids));

        /// <summary>Remakes the slider when its range changed (the kit's slider has fixed steps), else moves it.</summary>
        private void ShowSlider(Count c, int min, int max, int own)
        {
            // A setup already beyond a cap (a preset, a code) keeps its own value reachable.
            int current = c.Read(host.Setup);
            min = Math.Min(min, current);
            max = Math.Max(max, current);
            c.Pending = Math.Max(min, Math.Min(max, c.Pending));
            if (c.Slider == null || min != c.Min || max != c.Max || own != c.Own)
            {
                if (c.Slider != null)
                {
                    UiKit.Destroy(c.Slider.transform);
                }
                c.Min = min;
                c.Max = max;
                c.Own = own;
                c.Slider = UiSlider.Create(c.Row, -4f, 20f, PanelW - 2f * Pad + 8f, max - min + 1, c.Pending - min, null, max - min <= 40);
                c.Slider.Changed = step => SliderChanged(c, c.Min + step);
                c.Slider.Committed = (before, after) => SliderReleased(c);
                UiKit.Tip(c.Slider.gameObject, own >= 0 ? string.Format(T.RadiusOwnFormat, own) : null);
            }
            else
            {
                c.Slider.SetValue(c.Pending - min);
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
            float chipW = x + 1f;
            UiKit.Place(chip, 0f, 0f, chipW, ChipH);
            applyButton.Disabled = !Pending;
            bool atDefault = counts[0].Pending == ownRadius && counts[1].Pending == ownAsteroids && counts[2].Pending == ownPois;
            defaultButton.Disabled = atDefault;
            defaultButton.SetTooltip(string.Format(T.DefaultTooltipFormat, ownRadius, ownAsteroids, ownPois));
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
                // The counts follow the radius at the setup's number per ring; the caps apply in ShowRanges.
                counts[1].Pending = Math.Max(1, (int)Math.Round(asteroidsPerRing * value));
                counts[2].Pending = Math.Max(0, (int)Math.Round(poisPerRing * value));
                ShowRanges();
            }
            else
            {
                Density();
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

        /// <summary>The cluster's own radius and counts for this seed (the game's sizes), pending until Apply.</summary>
        public void Default()
        {
            counts[0].Pending = ownRadius;
            counts[1].Pending = ownAsteroids;
            counts[2].Pending = ownPois;
            Density();
            ShowRanges();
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

        /// <summary>Drops the pending values (Esc while open). False when there were none.</summary>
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
            Density();
            ShowRanges();
            return true;
        }

        /// <summary>The slider "radius", "asteroids" or "pois" (tests).</summary>
        public UiSlider Slider(string key) => counts.Find(c => c.Key == key)?.Slider;

        /// <summary>The pending value of a slider (tests).</summary>
        public int PendingOf(string key) => counts.Find(c => c.Key == key)?.Pending ?? -1;

        /// <summary>The slider's highest value (tests).</summary>
        public int MaxOf(string key) => counts.Find(c => c.Key == key)?.Max ?? -1;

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

        /// <summary>Unfolds or folds at once (also for tests); folding applies what is pending.</summary>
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
            if (!on && Pending)
            {
                Apply();
            }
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
