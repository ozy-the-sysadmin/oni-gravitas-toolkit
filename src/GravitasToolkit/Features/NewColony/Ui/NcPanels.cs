using System;
using System.Collections.Generic;
using Klei.CustomSettings;
using GravitasToolkit.Core;
using GravitasToolkit.Core.Ui;
using GravitasToolkit.Features.Blueprints.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using T = GravitasToolkit.Features.NewColony.Ui.NcText;

namespace GravitasToolkit.Features.NewColony.Ui
{
    /// <summary>
    /// The window's other modals, each on a draft applied by OK as one undo step: story traits, points of interest (list,
    /// chooser, card), game settings, content and mixing.
    /// </summary>
    internal sealed class NcPanels
    {
        private readonly NcWindow host;
        private ColonySetup draft;
        private string storySel;
        private int poiIndex = -1;
        private HexPos? poiAt;

        public string View { get; private set; }

        public ColonySetup Draft => draft;

        public NcPanels(NcWindow host)
        {
            this.host = host;
        }

        private UiSheet M => host.Modal;

        private IColonySetupService S => host.Service;

        private void Open(string view, string title, float width)
        {
            View = view;
            M.Open(title, width);
            M.Escape = Cancel;
            M.Outside = Cancel;
        }

        public void Cancel()
        {
            View = null;
            host.Map.Highlight(null);
            M.Close();
        }

        private void Apply(string label)
        {
            ColonySetup result = draft;
            Cancel();
            if (S.ToCode(result) != S.ToCode(host.Setup))
            {
                S.Refresh(result);
                host.Replace(label, result);
            }
        }

        private void OkCancel(string label)
        {
            M.FooterButton(T.Ok, UiButtonKind.Pink, () => Apply(label), false);
            M.FooterButton(T.Cancel, UiButtonKind.Blue, Cancel, false);
        }

        // ------------------------------------------------------------------------------------------------
        // Story traits
        // ------------------------------------------------------------------------------------------------

        public void OpenStories()
        {
            draft = host.Setup.Clone();
            Open("stories", T.StoryTraits, 660f);
            ShowStories();
        }

        private static bool IsDemolior(StoryInfo s) => s.SetPiece && s.Id.IndexOf("Demolior", StringComparison.Ordinal) >= 0;

        private bool StoryOn(StoryInfo s)
        {
            if (s.SetPiece && s.ClusterBrings)
            {
                return IsDemolior(s) ? !draft.RemoveDemolior : !draft.RemoveGeothermal;
            }
            return draft.Stories.Contains(s.Id);
        }

        public void ToggleStory(string id)
        {
            StoryInfo s = S.Stories(draft).Find(x => x.Id == id);
            if (s == null || s.Unavailable != null)
            {
                return;
            }
            storySel = id;
            if (s.SetPiece && s.ClusterBrings)
            {
                if (IsDemolior(s))
                {
                    draft.RemoveDemolior = !draft.RemoveDemolior;
                }
                else
                {
                    draft.RemoveGeothermal = !draft.RemoveGeothermal;
                }
            }
            else if (!draft.Stories.Remove(id))
            {
                draft.Stories.Add(id);
            }
            ShowStories();
        }

        public void SelectStory(string id)
        {
            storySel = id;
            ShowStories();
        }

        public void ShuffleStories()
        {
            List<StoryInfo> stories = S.Stories(draft);
            foreach (StoryInfo s in stories)
            {
                if (!s.SetPiece)
                {
                    draft.Stories.Remove(s.Id);
                }
            }
            foreach (string id in ColonyReader.RandomStories(host.Random))
            {
                draft.Stories.Add(id);
            }
            ShowStories();
        }

        public UiSlider DemoliorSlider { get; private set; }

        private void ShowStories()
        {
            M.Begin(T.StoryTraits, 660f);
            RectTransform body = M.Body;
            float w = M.BodyWidth;
            List<StoryInfo> stories = S.Stories(draft);
            if (storySel == null || !stories.Exists(s => s.Id == storySel))
            {
                storySel = stories.Count > 0 ? stories[0].Id : null;
            }
            int chosen = 0;
            foreach (StoryInfo s in stories)
            {
                if (!s.SetPiece && draft.Stories.Contains(s.Id))
                {
                    chosen++;
                }
            }
            LocText count = NcUi.Label(body, string.Format(T.ChosenFormat, chosen), 0f, 0f, 120f, 26f, 13, UiPalette.Text, true);
            if (chosen > 5)
            {
                LocText unstable = NcUi.Label(body, T.Unstable, UiText.Width(count) + 10f, 0f, 120f, 26f, 13, UiPalette.Warn, true);
                unstable.raycastTarget = true;
                UiKit.Tip(unstable.gameObject, T.UnstableTooltip);
            }
            float sw = UiText.Width(T.Shuffle, UiText.Body(13, UiPalette.Text)) + 40f;
            UiButton.Create(body, "Shuffle", T.Shuffle, UiGlyphs.Roll, w - sw, 0f, sw, 26f, ShuffleStories, T.ShuffleTooltip, UiButtonKind.Blue, 13);
            const int cols = 3;
            float tw = (w - (cols - 1) * 6f) / cols;
            const float th = 38f;
            float y = 34f;
            for (int i = 0; i < stories.Count; i++)
            {
                StoryInfo s = stories[i];
                float x = (i % cols) * (tw + 6f);
                float ty = y + (i / cols) * (th + 6f);
                bool on = StoryOn(s);
                bool keep = s.SetPiece && s.ClusterBrings;
                string id = s.Id;
                RectTransform tile = NcTiles.Tile(body, x, ty, tw, th, UiArt.Named(s.Icon) ?? UiArt.Named("codexIconStoryTraits"), Color.white, UiText.Plain(s.Name), UiPalette.Text,
                    s.Id == storySel, s.Unavailable != null, () => SelectStory(id), null, s.Unavailable, keep ? (bool?)null : on, false, 26f);
                if (s.Unavailable != null)
                {
                    continue;
                }
                if (keep)
                {
                    UiSwitch.Create(tile, tw - 36f, (th - 15f) / 2f, on, _ => ToggleStory(id), T.KeepTooltip);
                }
                else
                {
                    // The check box toggles; the rest of the tile selects (shows the details).
                    UiButton tick = UiButton.Create(tile, "Toggle", null, null, tw - 28f, 4f, 26f, th - 8f, () => ToggleStory(id), null, UiButtonKind.Dashed);
                    tick.transform.SetAsLastSibling();
                    Transform dash = tick.transform.Find("Dash");
                    if (dash != null)
                    {
                        dash.gameObject.SetActive(false);
                    }
                }
            }
            y += ((stories.Count + cols - 1) / cols) * (th + 6f) + 4f;
            StoryDetail(body, y, w, stories.Find(s => s.Id == storySel));
            const float detailH = 140f;
            OkCancel(T.StepStories);
            M.Finish(y + detailH);
        }

        private void StoryDetail(RectTransform body, float y, float w, StoryInfo s)
        {
            const float h = 140f;
            RectTransform box = UiKit.Rect(body, "Detail");
            UiKit.Place(box, 0f, y, w, h);
            UiKit.Image(box, UiPalette.Well, UiGlyphs.Rounded);
            DemoliorSlider = null;
            if (s == null)
            {
                return;
            }
            Sprite picture = UiArt.Named(s.Image) ?? UiArt.Named(s.Icon);
            if (picture != null)
            {
                UiKit.Icon(box, "Picture", picture, Color.white, 8f, 8f, 140f).rectTransform.sizeDelta = new Vector2(140f, 84f);
            }
            float x = 160f;
            float tw = w - x - 12f;
            LocText name = NcUi.Label(box, UiText.Plain(s.Name), x, 8f, tw - 30f, 22f, 15, UiPalette.Text, true);
            Image info = UiKit.Icon(box, "Where", UiGlyphs.Question, UiPalette.Dim, x + Mathf.Min(tw - 30f, UiText.Width(name)) + 6f, 12f, 14f);
            info.raycastTarget = true;
            UiKit.Tip(info.gameObject, T.StoryWhere);
            LocText desc = NcUi.Wrapped(box, UiText.FirstSentence(UiText.Plain(s.Description)), x, 32f, tw, 12, UiPalette.Soft, out float dh);
            desc.overflowMode = TextOverflowModes.Ellipsis;
            float ly = 32f + Mathf.Min(dh, 34f) + 4f;
            string state = s.Imperative ? (string)T.ImperativeNote : s.ClusterBrings ? (string)T.InThisCluster : null;
            if (state != null)
            {
                NcUi.Label(box, state, x, ly, tw, 18f, 12, UiPalette.Dim).fontStyle = FontStyles.Italic;
            }
            if (IsDemolior(s) && StoryOn(s))
            {
                DemoliorRow(box, x, h - 34f, tw);
            }
        }

        private static readonly int[] DemoliorStops = BuildStops();

        private static int[] BuildStops()
        {
            List<int> stops = new List<int>();
            for (int c = 10; c <= 300; c += 10)
            {
                stops.Add(c);
            }
            for (int c = 325; c <= 500; c += 25)
            {
                stops.Add(c);
            }
            for (int c = 550; c <= 1000; c += 50)
            {
                stops.Add(c);
            }
            return stops.ToArray();
        }

        private static readonly int[] DemoliorPresets = { 100, 150, 200, 300, 500 };

        private void DemoliorRow(RectTransform box, float x, float y, float w)
        {
            NcUi.Label(box, T.TimeToImpact, x, y, 120f, 24f, 12, UiPalette.Text, true);
            int cycles = S.DemoliorCycles(draft);
            int value = NearestStop(cycles);
            const float valueW = 150f;
            LocText text = NcUi.Label(box, DemoliorText(cycles), x + w - valueW - 24f, y, valueW, 24f, 12, UiPalette.Text, false, TextAlignmentOptions.MidlineRight);
            List<int> marks = new List<int>();
            foreach (int p in DemoliorPresets)
            {
                marks.Add(NearestStop(p));
            }
            DemoliorSlider = UiSlider.Create(box, x + 120f, y + 2f, w - 120f - valueW - 30f, DemoliorStops.Length, value, new[] { NearestStop(200) }, false, marks);
            DemoliorSlider.Changed = v =>
            {
                S.SetDemoliorCycles(draft, DemoliorStops[v]);
                UiKit.SetText(text, DemoliorText(DemoliorStops[v]));
            };
            host.Popover.HelpButton(box, x + w - 22f, y + 2f, b => host.Popover.Toggle(b, T.HelpDemoliorIntro, T.HelpDemolior));
        }

        private static int NearestStop(int cycles)
        {
            int best = 0;
            for (int i = 1; i < DemoliorStops.Length; i++)
            {
                if (Math.Abs(DemoliorStops[i] - cycles) < Math.Abs(DemoliorStops[best] - cycles))
                {
                    best = i;
                }
            }
            return best;
        }

        private string DemoliorText(int cycles)
        {
            if (Array.IndexOf(DemoliorPresets, cycles) >= 0)
            {
                string level = ColonyReader.DemoliorLevel(cycles);
                SettingInfo setting = S.GameSettings(draft).Find(g => g.Id == CustomGameSettingConfigs.DemoliorDifficulty.id);
                SettingLevelInfo info = setting?.Levels.Find(l => l.Id == level);
                if (info != null)
                {
                    return string.Format(T.CyclesPresetFormat, cycles, UiText.Plain(info.Name));
                }
            }
            return string.Format(T.CyclesFormat, cycles);
        }

        // ------------------------------------------------------------------------------------------------
        // Points of interest: list, chooser, card
        // ------------------------------------------------------------------------------------------------

        public void OpenPoiList()
        {
            draft = host.Setup.Clone();
            Open("pois", T.Pois, 640f);
            ShowPoiList();
        }

        private void ShowPoiList()
        {
            View = "pois";
            M.Begin(T.Pois, 640f);
            M.Escape = Cancel;
            M.Outside = Cancel;
            RectTransform body = M.Body;
            float w = M.BodyWidth;
            const float listH = 400f;
            UiScroll scroll = NcTiles.Scroll(body, 0f, w, listH);
            RectTransform c = scroll.Content;
            float cw = w - 10f;
            NcUi.Caption(c, T.InClusterHeader, 2f, 0f, cw);
            float y = 20f;
            List<string> types = new List<string>();
            Dictionary<string, int> counts = new Dictionary<string, int>();
            foreach (PoiSetup p in draft.Pois)
            {
                counts.TryGetValue(p.Type, out int n);
                if (n == 0)
                {
                    types.Add(p.Type);
                }
                counts[p.Type] = n + 1;
            }
            types.Sort((a, b) => string.Compare(host.PoiName(a), host.PoiName(b), StringComparison.CurrentCultureIgnoreCase));
            foreach (string type in types)
            {
                const float h = 36f;
                RectTransform line = UiKit.Rect(c, "Poi");
                UiKit.Place(line, 0f, y, cw, h);
                UiKit.Image(line, NcColors.Row, UiGlyphs.Rounded, true);
                string t = type;
                NcTiles.Hover(line, line.GetComponent<Image>(), NcColors.Row, () => host.Map.Highlight(t));
                PoiTypeInfo info = S.PoiType(type);
                UiKit.Icon(line, "Icon", info != null ? PoiArt(info) : NcArt.MapObject(type), Color.white, 8f, (h - 24f) / 2f, 24f);
                LocText name = NcUi.Label(line, host.PoiName(type), 40f, 0f, 250f, h, 12, UiPalette.Text, true);
                string gives = null;
                if (info != null && info.Elements.Count > 0)
                {
                    List<string> names = new List<string>();
                    foreach (KeyValuePair<string, float> e in info.Elements)
                    {
                        names.Add(UiText.Plain(e.Key));
                    }
                    gives = string.Join(", ", names.ToArray());
                }
                else if (info?.BecomesArtifact != null)
                {
                    gives = T.ArtifactNote;
                    UiKit.Tip(line.gameObject, PoiGives(info));
                }
                if (gives != null)
                {
                    NcUi.Label(line, gives, 40f + UiText.Width(name) + 8f, 0f, cw - 40f - UiText.Width(name) - 8f - 130f, h, 11, UiPalette.Faint);
                }
                UiStepper.Create(line, cw - 100f, (h - 22f) / 2f, counts[type], v => SetPoiCount(t, v), 0, 99, T.RemoveOne, T.AddOne);
                UiInline remove = UiInline.Create(line, "Remove", UiGlyphs.Close, cw - 28f, (h - 22f) / 2f, () => SetPoiCount(t, 0), T.RemoveAll);
                remove.HoverColour = UiPalette.Bad;
                y += h + 4f;
            }
            y += 4f;
            UiButton.Create(c, "AddPoi", T.AddPoiButton, null, 0f, y, UiText.Width(T.AddPoiButton, UiText.Body(13, UiPalette.Text)) + 26f, 26f, () => ShowPoiChooser(false), null, UiButtonKind.Blue, 13);
            y += 34f;
            scroll.ContentHeight = y;
            OkCancel(T.StepPois);
            M.Finish(listH);
        }

        public void SetPoiCount(string type, int count)
        {
            int have = draft.Pois.FindAll(p => p.Type == type).Count;
            while (have > count)
            {
                // The last one the player added, else the last seeded one.
                int remove = draft.Pois.FindLastIndex(p => p.Type == type && p.Source < 0);
                if (remove < 0)
                {
                    remove = draft.Pois.FindLastIndex(p => p.Type == type);
                }
                if (remove < 0)
                {
                    break;
                }
                S.RemovePoi(draft, remove);
                have--;
            }
            while (have < count)
            {
                S.AddPoi(draft, type, null);
                have++;
            }
            S.Refresh(draft);
            ShowPoiList();
        }

        /// <summary>The chooser of a point of interest type: from the list (adds to the draft) or from "Add here" (applies at once).</summary>
        private void ShowPoiChooser(bool direct)
        {
            View = "poiadd";
            M.Begin(T.AddPoiTitle, 640f);
            RectTransform body = M.Body;
            float w = M.BodyWidth;
            List<PoiTypeInfo> types = S.PoiTypes(direct ? host.Setup : draft);
            const int cols = 4;
            float tw = (w - 10f - (cols - 1) * 6f) / cols;
            const float th = 36f;
            float gridH = NcTiles.GridHeight(types.Count, cols, th, 300f);
            UiScroll scroll = NcTiles.Scroll(body, 0f, w, gridH);
            for (int i = 0; i < types.Count; i++)
            {
                PoiTypeInfo t = types[i];
                string id = t.Id;
                NcTiles.Tile(scroll.Content, (i % cols) * (tw + 6f), (i / cols) * (th + 6f), tw, th, PoiArt(t), Color.white, PoiLabel(t), UiPalette.Text,
                    false, false, () => ChoosePoi(id, direct), null, PoiGives(t), null, false, 24f);
            }
            scroll.ContentHeight = ((types.Count + cols - 1) / cols) * (th + 6f);
            System.Action back = direct ? (System.Action)Cancel : ShowPoiList;
            M.FooterButton(T.Back, UiButtonKind.Pink, back, false);
            M.Escape = back;
            M.Outside = Cancel;
            M.Finish(gridH);
        }

        /// <summary>From the starmap's "Add here".</summary>
        public void OpenPoiChooser(HexPos at)
        {
            poiAt = at;
            draft = host.Setup.Clone();
            Open("poiadd", T.AddPoiTitle, 640f);
            ShowPoiChooser(true);
        }

        public void ChoosePoi(string type, bool direct)
        {
            if (direct)
            {
                HexPos? at = poiAt;
                Cancel();
                host.AddPoiAt(type, at);
                return;
            }
            S.AddPoi(draft, type, null);
            S.Refresh(draft);
            ShowPoiList();
        }

        /// <summary>A point of interest that turns into its artifact at the start is shown as that artifact (it is no starmap object in the colony).</summary>
        internal static string PoiLabel(PoiTypeInfo t) => UiText.Plain(t.BecomesArtifact ?? t.Name);

        internal static Sprite PoiArt(PoiTypeInfo t) => (t.BecomesArtifactId != null ? NcArt.Prefab(t.BecomesArtifactId) : null) ?? NcArt.MapObject(t.Id);

        private static string PoiGives(PoiTypeInfo t)
        {
            if (t.BecomesArtifact != null)
            {
                return string.Format(T.BecomesArtifactFormat, UiText.Plain(t.Name));
            }
            if (t.IsTear)
            {
                return T.TearOpenedBy;
            }
            if (t.Elements.Count > 0)
            {
                List<string> parts = new List<string>();
                foreach (KeyValuePair<string, float> e in t.Elements)
                {
                    parts.Add(string.Format(T.ElementShareFormat, UiText.Plain(e.Key), e.Value * 100f));
                }
                return string.Join(", ", parts.ToArray());
            }
            return t.IsArtifact ? T.GivesArtifact : UiText.FirstSentence(UiText.Plain(t.Description));
        }

        public UiSlider CapacitySlider { get; private set; }
        public UiSlider RefillSlider { get; private set; }

        public void OpenPoiCard(int index)
        {
            draft = host.Setup.Clone();
            poiIndex = index;
            Open("poicard", T.PoiTitle, 560f);
            ShowPoiCard();
        }

        private void ShowPoiCard()
        {
            PoiSetup poi = poiIndex >= 0 && poiIndex < draft.Pois.Count ? draft.Pois[poiIndex] : null;
            if (poi == null)
            {
                Cancel();
                return;
            }
            View = "poicard";
            M.Begin(T.PoiTitle, 560f);
            RectTransform body = M.Body;
            float w = M.BodyWidth;
            PoiTypeInfo info = S.PoiType(poi.Type);
            UiKit.Icon(body, "Art", info != null ? PoiArt(info) : NcArt.MapObject(poi.Type), Color.white, 0f, 0f, 48f);
            NcUi.Label(body, host.PoiName(poi.Type), 60f, 2f, w - 60f, 22f, 14, UiPalette.Text, true);
            NcUi.Label(body, string.Format(poi.Pinned ? T.RingPinnedFormat : T.RingSeedFormat, poi.Hex.Ring), 60f, 24f, w - 60f, 18f, 12, UiPalette.Dim);
            float y = 58f;
            CapacitySlider = null;
            RefillSlider = null;
            if (info != null && info.IsHarvestable)
            {
                NcUi.Label(body, T.Gives, 0f, y, 140f, 24f, 12, UiPalette.Text, true);
                float x = 150f;
                float rowY = y;
                foreach (KeyValuePair<string, float> e in info.Elements)
                {
                    string chip = string.Format(T.ElementShareFormat, UiText.Plain(e.Key), e.Value * 100f);
                    float cw = UiText.Width(chip, UiText.Body(12, UiPalette.Text)) + 16f;
                    if (x + cw > w)
                    {
                        x = 150f;
                        rowY += 26f;
                    }
                    x += NcUi.Chip(body, null, Color.white, chip, UiPalette.Text, x, rowY + 1f) + 6f;
                }
                y = rowY + 34f;
                // Left to the seed, the values are the ones the game will roll on this hex (one value).
                float? capacity = poi.CapacityKg;
                float? refill = poi.RefillCycles;
                if (S.PoiRolls(draft, poiIndex, out float rolledKg, out float rolledCycles))
                {
                    capacity = capacity ?? rolledKg;
                    refill = refill ?? rolledCycles;
                }
                CapacitySlider = Range(body, ref y, w, T.Capacity, info.CapacityMinKg, info.CapacityMaxKg, 0.25f, 2f, 1000f, capacity,
                    v => draft.Pois[poiIndex].CapacityKg = v, v => string.Format(T.KgFormat, v), string.Format(T.RolledKgFormat, info.CapacityMinKg, info.CapacityMaxKg), true);
                RefillSlider = Range(body, ref y, w, T.RefillsIn, info.RefillMinCycles, info.RefillMaxCycles, 0.5f, 2f, 1f, refill,
                    v => draft.Pois[poiIndex].RefillCycles = v, v => string.Format(T.CyclesFormat, Mathf.RoundToInt(v)), string.Format(T.RolledCyclesFormat, info.RefillMinCycles, info.RefillMaxCycles), false);
            }
            else if (info != null)
            {
                NcUi.Label(body, T.Gives, 0f, y, 140f, 24f, 12, UiPalette.Text, true);
                NcUi.Label(body, PoiGives(info), 150f, y, w - 150f, 24f, 12, UiPalette.Soft);
                y += 32f;
            }
            M.FooterButton(T.Remove, UiButtonKind.Red, RemovePoi, true);
            OkCancel(T.StepPois);
            M.Finish(y);
        }

        private UiSlider Range(RectTransform body, ref float y, float w, string label, float min, float max, float lowFactor, float highFactor, float step,
            float? value, Action<float> set, Func<float, string> text, string rolled, bool help)
        {
            NcUi.Label(body, label, 0f, y, 120f, 24f, 12, UiPalette.Text, true);
            if (help)
            {
                host.Popover.HelpButton(body, UiText.Width(label, UiText.Body(12, UiPalette.Text, true)) + 6f, y + 2f, b => host.Popover.Toggle(b, T.HelpCapacityIntro, T.HelpCapacity));
            }
            float lo = Mathf.Max(step, Mathf.Floor(min * lowFactor / step) * step);
            float hi = Mathf.Ceil(max * highFactor / step) * step;
            int steps = Mathf.Clamp(Mathf.RoundToInt((hi - lo) / step) + 1, 2, 301);
            float unit = (hi - lo) / (steps - 1);
            int ToIndex(float v) => Mathf.Clamp(Mathf.RoundToInt((v - lo) / unit), 0, steps - 1);
            float current = value ?? (min + max) / 2f;
            const float valueW = 130f;
            LocText valueText = NcUi.Label(body, value.HasValue ? text(current) : rolled, w - valueW, y, valueW, 24f, 12, UiPalette.Text, false, TextAlignmentOptions.MidlineRight);
            UiSlider slider = UiSlider.Create(body, 150f, y + 2f, w - 150f - valueW - 12f, steps, ToIndex(current), null, false, new[] { ToIndex(min), ToIndex(max) });
            slider.Changed = v =>
            {
                float chosen = Mathf.Round((lo + v * unit) / step) * step;
                set(chosen);
                UiKit.SetText(valueText, text(chosen));
            };
            y += 32f;
            return slider;
        }

        public void RemovePoi()
        {
            if (poiIndex < 0 || poiIndex >= host.Setup.Pois.Count)
            {
                Cancel();
                return;
            }
            int index = poiIndex;
            string name = host.PoiName(host.Setup.Pois[index].Type);
            Cancel();
            host.Edit(string.Format(T.StepRemoveFormat, name), s => S.RemovePoi(s, index), false);
        }

        // ------------------------------------------------------------------------------------------------
        // Game settings
        // ------------------------------------------------------------------------------------------------

        private static readonly Dictionary<string, int> Groups = new Dictionary<string, int>
        {
            { "ImmuneSystem", 0 }, { "CalorieBurn", 0 }, { "Morale", 0 }, { "Stress", 0 }, { "StressBreaks", 0 }, { "BionicWattage", 0 },
            { "Durability", 1 }, { "CarePackages", 1 }, { "SandboxMode", 1 }, { "SaveToCloud", 1 },
            { "MeteorShowers", 2 }, { "Radiation", 2 }, { GermDifficulty.SettingId, 2 }, { "Teleporters", 2 },
        };

        /// <summary>Settings listed right after another one in their group (else the game's order).</summary>
        private static readonly Dictionary<string, string> ListedAfter = new Dictionary<string, string>
        {
            { GermDifficulty.SettingId, "Radiation" },
        };

        private static void Reorder(List<SettingInfo> group)
        {
            foreach (KeyValuePair<string, string> pair in ListedAfter)
            {
                int moved = group.FindIndex(s => s.Id == pair.Key);
                if (moved < 0 || group.FindIndex(s => s.Id == pair.Value) < 0)
                {
                    continue;
                }
                SettingInfo setting = group[moved];
                group.RemoveAt(moved);
                group.Insert(group.FindIndex(s => s.Id == pair.Value) + 1, setting);
            }
        }

        private static string HelpIntro(string id, out string[][] rows)
        {
            switch (id)
            {
                case "CalorieBurn": rows = T.HelpHunger; return T.HelpHungerIntro;
                case "Stress": rows = T.HelpStress; return T.HelpStressIntro;
                case "Morale": rows = T.HelpMorale; return T.HelpMoraleIntro;
                case "ImmuneSystem": rows = T.HelpDisease; return T.HelpDiseaseIntro;
                case "Durability": rows = T.HelpDurability; return T.HelpDurabilityIntro;
                case "MeteorShowers": rows = T.HelpMeteor; return T.HelpMeteorIntro;
                case "Radiation": rows = T.HelpRadiation; return T.HelpRadiationIntro;
                case "StressBreaks": rows = T.HelpStressBreaks; return T.HelpStressBreaksIntro;
                case "CarePackages": rows = T.HelpCare; return T.HelpCareIntro;
                case "BionicWattage": rows = T.HelpBionic; return T.HelpBionicIntro;
                case "SandboxMode": rows = T.HelpSandbox; return T.HelpSandboxIntro;
                case "SaveToCloud": rows = T.HelpCloud; return T.HelpCloudIntro;
                case "Teleporters": rows = T.HelpTeleporters; return T.HelpTeleportersIntro;
                default: rows = null; return null;
            }
        }

        private UiSegments presetSwitch;

        /// <summary>Sliders and switches of the settings modal by setting id (tests).</summary>
        public readonly Dictionary<string, UiSlider> SettingSliders = new Dictionary<string, UiSlider>();
        public readonly Dictionary<string, UiSwitch> SettingSwitches = new Dictionary<string, UiSwitch>();

        public void OpenGameSettings()
        {
            draft = host.Setup.Clone();
            Open("settings", T.GameSettings, 600f);
            ShowGameSettings();
        }

        private int PresetIndex()
        {
            string preset = S.Preset(draft);
            return preset == "Survival" ? 0 : preset == "NoSweat" ? 1 : 2;
        }

        public void ApplyPreset(int index)
        {
            S.ApplyPreset(draft, index == 0 ? "Survival" : "NoSweat");
            ShowGameSettings();
        }

        private void ShowGameSettings()
        {
            M.Begin(T.GameSettings, 600f);
            SettingSliders.Clear();
            SettingSwitches.Clear();
            RectTransform body = M.Body;
            float w = M.BodyWidth;
            presetSwitch = UiSegments.Create(body, 0f, 0f, 24f, new string[] { T.Survival, T.NoSweat, T.Custom }, PresetIndex());
            presetSwitch.SetDisabled(2, true);
            presetSwitch.Changed = i =>
            {
                if (i < 2)
                {
                    ApplyPreset(i);
                }
            };
            List<SettingInfo> settings = S.GameSettings(draft).FindAll(s => s.Unavailable == null && s.Id != CustomGameSettingConfigs.DemoliorDifficulty.id && s.Levels.Count >= 2);
            const float listH = 440f;
            UiScroll scroll = NcTiles.Scroll(body, 34f, w, listH);
            RectTransform c = scroll.Content;
            float cw = w - 10f;
            float y = 0f;
            string[] groupNames = { T.Duplicants, T.Colony, T.World };
            for (int g = 0; g < 3; g++)
            {
                List<SettingInfo> group = settings.FindAll(s => (Groups.TryGetValue(s.Id, out int k) ? k : 1) == g);
                if (group.Count == 0)
                {
                    continue;
                }
                Reorder(group);
                NcUi.Caption(c, groupNames[g], 2f, y + 4f, cw);
                y += 24f;
                foreach (SettingInfo s in group)
                {
                    SettingRow(c, ref y, cw, s);
                }
            }
            scroll.ContentHeight = y + 4f;
            OkCancel(T.StepSettings);
            M.Finish(34f + listH);
        }

        private void SettingRow(RectTransform c, ref float y, float w, SettingInfo s)
        {
            const float h = 28f;
            NcUi.Label(c, UiText.Plain(s.Name), 2f, y, 150f, h, 12, UiPalette.Text, true).raycastTarget = true;
            draft.GameSettings.TryGetValue(s.Id, out string level);
            level = level ?? s.DefaultLevel;
            int value = Math.Max(0, s.Levels.FindIndex(l => l.Id == level));
            const float valueW = 130f;
            LocText text = NcUi.Label(c, UiText.Plain(s.Levels[value].Name), w - valueW - 28f, y, valueW, h, 12, UiPalette.Text, false, TextAlignmentOptions.MidlineRight);
            text.raycastTarget = true;
            UiKit.Tip(text.gameObject, UiText.Plain(s.Levels[value].Tooltip));
            if (s.Levels.Count == 2)
            {
                UiSwitch sw = UiSwitch.Create(c, 160f, y + 6f, value == 1, on =>
                {
                    SettingLevelInfo l = s.Levels[on ? 1 : 0];
                    draft.GameSettings[s.Id] = l.Id;
                    UiKit.SetText(text, UiText.Plain(l.Name));
                    presetSwitch.Select(PresetIndex());
                }, UiText.Plain(s.Tooltip));
                SettingSwitches[s.Id] = sw;
            }
            else
            {
                int survival = s.Levels.FindIndex(l => l.Id == s.DefaultLevel);
                UiSlider slider = UiSlider.Create(c, 160f, y + 4f, w - 160f - valueW - 40f, s.Levels.Count, value, survival >= 0 ? new[] { survival } : null, true);
                slider.Changed = v =>
                {
                    draft.GameSettings[s.Id] = s.Levels[v].Id;
                    UiKit.SetText(text, UiText.Plain(s.Levels[v].Name));
                    UiKit.Tip(text.gameObject, UiText.Plain(s.Levels[v].Tooltip));
                    presetSwitch.Select(PresetIndex());
                };
                UiKit.Tip(slider.gameObject, UiText.Plain(s.Tooltip));
                SettingSliders[s.Id] = slider;
            }
            string intro = HelpIntro(s.Id, out string[][] rows);
            if (s.Id == GermDifficulty.SettingId)
            {
                host.Popover.HelpButton(c, w - 22f, y + 4f, b =>
                {
                    draft.GameSettings.TryGetValue(s.Id, out string now);
                    string[] columns = s.Levels.ConvertAll(l => UiText.Plain(l.Name)).ToArray();
                    host.Popover.ToggleGrid(b, GermDifficultyText.HelpIntro, columns, GermDifficultyText.HelpRows(),
                        s.Levels.FindIndex(l => l.Id == (now ?? s.DefaultLevel)), s.Levels.FindIndex(l => l.Id == s.DefaultLevel),
                        T.SurvivalMark, GermDifficultyText.HelpAfter());
                });
            }
            else if (intro != null)
            {
                string id = s.Id;
                host.Popover.HelpButton(c, w - 22f, y + 4f, b =>
                {
                    draft.GameSettings.TryGetValue(id, out string now);
                    host.Popover.Toggle(b, intro, rows, now ?? s.DefaultLevel, s.DefaultLevel, lv => UiText.Plain(s.Levels.Find(l => l.Id == lv)?.Name ?? lv), T.SurvivalMark);
                });
            }
            y += h;
        }

        // ------------------------------------------------------------------------------------------------
        // Content and mixing
        // ------------------------------------------------------------------------------------------------

        public readonly Dictionary<string, UiSwitch> PackSwitches = new Dictionary<string, UiSwitch>();
        public readonly Dictionary<string, UiSegments> MixSegments = new Dictionary<string, UiSegments>();
        private ColonySetup contentStart;

        public void OpenContent()
        {
            draft = host.Setup.Clone();
            contentStart = host.Setup.Clone();
            Open("content", T.ContentTitle, 760f);
            ShowContent();
        }

        private void ShowContent()
        {
            M.Begin(T.ContentTitle, 760f);
            PackSwitches.Clear();
            MixSegments.Clear();
            RectTransform body = M.Body;
            float w = M.BodyWidth;
            const float listH = 380f;
            UiScroll scroll = NcTiles.Scroll(body, 0f, w, listH);
            RectTransform c = scroll.Content;
            float cw = w - 10f;
            float y = 0f;
            List<SettingInfo> mixing = S.MixingSettings(draft);
            List<SettingInfo> packs = mixing.FindAll(m => m.Kind == SettingKind.ContentPack);
            if (packs.Count > 0)
            {
                NcUi.Caption(c, T.Packs, 2f, y, cw);
                y += 20f;
                float pw = (cw - 3f * 8f) / 4f;
                for (int i = 0; i < packs.Count; i++)
                {
                    SettingInfo p = packs[i];
                    float x = (i % 4) * (pw + 8f);
                    float py = y + (i / 4) * 50f;
                    RectTransform card = UiKit.Rect(c, "Pack");
                    UiKit.Place(card, x, py, pw, 44f);
                    UiKit.Image(card, NcColors.Tile, UiGlyphs.Rounded, true);
                    NcTiles.Hover(card, card.GetComponent<Image>(), NcColors.Tile);
                    string tip = p.Unavailable ?? UiText.Plain(p.Tooltip);
                    UiKit.Tip(card.gameObject, NcTiles.Tip(UiText.Plain(p.Name), tip));
                    Sprite logo = UiArt.Named(DlcManager.GetDlcSmallLogo(p.Dlc));
                    if (logo != null)
                    {
                        Image img = UiKit.Icon(card, "Logo", logo, Color.white, 8f, 5f, 34f);
                        img.rectTransform.sizeDelta = new Vector2(pw - 60f, 34f);
                    }
                    else
                    {
                        NcUi.Label(card, UiText.Plain(p.Name), 8f, 0f, pw - 60f, 44f, 12, UiPalette.Text, true);
                    }
                    draft.Mixing.TryGetValue(p.Id, out string level);
                    bool on = level == ColonyCatalog.Enabled || p.Unavailable != null;
                    string id = p.Id;
                    UiSwitch sw = UiSwitch.Create(card, pw - 40f, 14f, on, v => SetPack(id, v), tip);
                    sw.Disabled = p.Unavailable != null;
                    PackSwitches[id] = sw;
                }
                y += ((packs.Count + 3) / 4) * 50f + 6f;
            }
            y = MixSection(c, y, cw, mixing.FindAll(m => m.Kind == SettingKind.AsteroidRemix), T.Asteroids, true);
            y = MixSection(c, y, cw, mixing.FindAll(m => m.Kind == SettingKind.BiomeRemix), T.Biomes, false);
            scroll.ContentHeight = y + 4f;
            M.FooterButton(T.Ok, UiButtonKind.Pink, ApplyContent, false);
            M.FooterButton(T.Cancel, UiButtonKind.Blue, Cancel, false);
            M.Finish(listH);
        }

        private float MixSection(RectTransform c, float y, float w, List<SettingInfo> items, string caption, bool help)
        {
            // Remixes of a pack that is off are absent (they appear when it is turned on).
            items = items.FindAll(m => m.Unavailable == null || m.Unavailable == ColonyText.RemixNotForCluster);
            if (items.Count == 0)
            {
                return y;
            }
            NcUi.Caption(c, caption, 2f, y, 120f);
            if (help)
            {
                host.Popover.HelpButton(c, UiText.Width(caption.ToUpperInvariant(), UiText.Head(11, UiPalette.Caption, true)) + 8f, y - 2f,
                    b => host.Popover.Toggle(b, T.HelpMixingIntro, T.HelpMixing));
            }
            y += 20f;
            const int cols = 5;
            float tw = (w - (cols - 1) * 6f) / cols;
            const float th = 112f;
            for (int i = 0; i < items.Count; i++)
            {
                SettingInfo m = items[i];
                float x = (i % cols) * (tw + 6f);
                float ty = y + (i / cols) * (th + 6f);
                Sprite icon = MixIcon(m.Id);
                string tip = m.Unavailable ?? UiText.Plain(m.Tooltip);
                RectTransform tile = NcTiles.Tile(c, x, ty, tw, th, icon, Color.white, UiText.Plain(m.Name), UiPalette.Text, false, m.Unavailable != null, null,
                    null, tip, null, true, 44f);
                Transform label = tile.Find("Label");
                if (label != null)
                {
                    ((RectTransform)label).sizeDelta = new Vector2(tw - 8f, 30f);
                }
                draft.Mixing.TryGetValue(m.Id, out string level);
                int value = Math.Max(0, m.Levels.FindIndex(l => l.Id == level));
                string[] names = { T.MixOff, T.MixLikely, T.MixGuaranteed };
                string[] options = new string[Math.Min(3, m.Levels.Count)];
                Array.Copy(names, options, options.Length);
                UiSegments seg = UiSegments.Create(tile, 4f, th - 24f, 20f, options, Math.Min(value, options.Length - 1), null, 10, tw - 8f);
                RectTransform segRt = (RectTransform)seg.transform;
                segRt.anchoredPosition = new Vector2(Mathf.Max(2f, (tw - seg.Width) / 2f), -(th - 24f));
                string id = m.Id;
                List<SettingLevelInfo> levels = m.Levels;
                seg.Changed = v => draft.Mixing[id] = levels[v].Id;
                if (m.Unavailable != null)
                {
                    for (int k = 0; k < options.Length; k++)
                    {
                        seg.SetDisabled(k, true);
                    }
                }
                MixSegments[id] = seg;
            }
            return y + ((items.Count + cols - 1) / cols) * (th + 6f) + 6f;
        }

        private static Sprite MixIcon(string id)
        {
            try
            {
                if (CustomGameSettings.Instance != null && CustomGameSettings.Instance.MixingSettings.TryGetValue(id, out SettingConfig config)
                    && config is MixingSettingConfig mixing)
                {
                    return mixing.icon;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("NewColony.Ui.MixIcon", e);
            }
            return UiArt.Named("codexIconBiome");
        }

        public void SetPack(string id, bool on)
        {
            draft.Mixing[id] = on ? ColonyCatalog.Enabled : ColonyCatalog.Disabled;
            ShowContent();
        }

        /// <summary>
        /// OK of Content: a pack turned off takes its asteroids, story rows and added geysers with it in the same step,
        /// and the band says what went.
        /// </summary>
        public void ApplyContent()
        {
            List<string> removed = new List<string>();
            List<string> offPacks = new List<string>();
            foreach (SettingInfo m in S.MixingSettings(draft))
            {
                if (m.Kind != SettingKind.ContentPack || m.Unavailable != null)
                {
                    continue;
                }
                contentStart.Mixing.TryGetValue(m.Id, out string before);
                draft.Mixing.TryGetValue(m.Id, out string after);
                if (before == ColonyCatalog.Enabled && after != ColonyCatalog.Enabled)
                {
                    offPacks.Add(UiText.Plain(m.Name));
                }
            }
            if (offPacks.Count > 0)
            {
                for (int i = draft.Asteroids.Count - 1; i >= 0; i--)
                {
                    AsteroidSetup a = draft.Asteroids[i];
                    if (a.IsStart)
                    {
                        continue;
                    }
                    List<WorldChoice> choices = S.WorldChoices(draft, i);
                    WorldChoice mine = choices.Find(c => c.World.Path == a.World);
                    if (mine != null && mine.Unavailable != null)
                    {
                        removed.Add(host.AsteroidName(draft, i));
                        S.RemoveAsteroid(draft, i, true);
                    }
                }
                foreach (StoryInfo s in S.Stories(draft))
                {
                    if (s.Unavailable != null && draft.Stories.Remove(s.Id))
                    {
                        removed.Add(UiText.Plain(s.Name));
                    }
                }
                List<GeyserTypeInfo> types = S.GeyserTypes(draft);
                foreach (AsteroidSetup a in draft.Asteroids)
                {
                    foreach (string type in new List<string>(a.Geysers.Added.Keys))
                    {
                        GeyserTypeInfo t = types.Find(x => x.Id == type);
                        if (t == null || t.Unavailable != null)
                        {
                            a.Geysers.Added.Remove(type);
                            removed.Add(t != null ? UiText.Plain(t.Name) : type);
                        }
                    }
                }
            }
            ColonySetup result = draft;
            Cancel();
            if (S.ToCode(result) == S.ToCode(host.Setup))
            {
                return;
            }
            S.Refresh(result);
            host.Replace(T.StepContent, result);
            if (removed.Count > 0)
            {
                host.Message(string.Format(T.PackOffFormat, string.Join(", ", offPacks.ToArray())), detail: string.Format(T.PackOffDetailFormat, string.Join(", ", removed.ToArray())));
            }
        }
    }
}
