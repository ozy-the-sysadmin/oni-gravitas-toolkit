using System;
using System.Collections.Generic;
using Klei.CustomSettings;
using ProcGen;
using GravitasToolkit.Core;
using GravitasToolkit.Features.Blueprints.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using T = GravitasToolkit.Features.NewColony.Ui.NcText;

namespace GravitasToolkit.Features.NewColony.Ui
{
    /// <summary>Tiles, detail strips and scroll areas shared by the pickers.</summary>
    internal static class NcTiles
    {
        /// <summary>A tile's or row's hover colour, and an optional callback when the pointer comes over it.</summary>
        public static void Hover(RectTransform rt, Image back, Color rest, System.Action hover = null)
        {
            rt.gameObject.AddComponent<UiPointer>().Hovered = over =>
            {
                back.color = over && rest != UiPalette.Selected ? NcColors.TileHover : rest;
                if (over)
                {
                    hover?.Invoke();
                }
            };
        }

        /// <summary>A tile: icon, label, optional check box; hover and selection looks; dimmed when unavailable.</summary>
        public static RectTransform Tile(Transform parent, float x, float y, float w, float h, Sprite icon, Color tint, string label, Color labelColour,
            bool selected, bool dim, System.Action click, System.Action hover, string tooltip, bool? check = null, bool vertical = false, float iconSize = 22f)
        {
            RectTransform rt = UiKit.Rect(parent, "Tile");
            UiKit.Place(rt, x, y, w, h);
            Image back = UiKit.Image(rt, selected ? UiPalette.Selected : NcColors.Tile, UiGlyphs.Rounded, true);
            if (selected)
            {
                RectTransform line = UiKit.Fill(rt, "Selected");
                UiKit.Image(line, NcColors.SelectedLine, UiGlyphs.Outline);
            }
            UiButton button = rt.gameObject.AddComponent<UiButton>();
            button.Background = back;
            button.Kind = UiButtonKind.Flat;
            button.OnClick = dim ? null : click;
            Hover(rt, back, selected ? UiPalette.Selected : NcColors.Tile, hover);
            float alpha = dim ? 0.4f : 1f;
            if (vertical)
            {
                if (icon != null)
                {
                    Image img = UiKit.Icon(rt, "Icon", icon, UiPalette.WithAlpha(tint, tint.a * alpha), (w - iconSize) / 2f, 6f, iconSize);
                    img.preserveAspect = true;
                }
                // Two lines at most: 11 px when 12 would need more, then an ellipsis (never spills out of the tile).
                bool small = UiText.Width(label, UiText.Body(12, labelColour, true)) > 2f * (w - 12f);
                LocText t = UiKit.Text(rt, "Label", label, UiText.Body(small ? 11 : 12, labelColour, true), TextAlignmentOptions.Top, true);
                t.overflowMode = TextOverflowModes.Ellipsis;
                UiKit.Place(t.rectTransform, 4f, iconSize + 8f, w - 8f, h - iconSize - 10f);
                t.alpha = alpha;
            }
            else
            {
                float tx = 8f;
                if (icon != null)
                {
                    UiKit.Icon(rt, "Icon", icon, UiPalette.WithAlpha(tint, tint.a * alpha), 8f, (h - iconSize) / 2f, iconSize);
                    tx = 8f + iconSize + 6f;
                }
                float right = check.HasValue ? 26f : 6f;
                float lw = w - tx - right;
                // A name too long for one line wraps onto two at 11 px, which fits a 34-36 px tile.
                bool twoLines = UiText.Width(label, UiText.Body(12, labelColour, true)) > lw;
                LocText t = UiKit.Text(rt, "Label", label, UiText.Body(twoLines ? 11 : 12, labelColour, true), TextAlignmentOptions.MidlineLeft, true);
                t.overflowMode = TextOverflowModes.Ellipsis;
                if (twoLines)
                {
                    t.lineSpacing = -12f;
                }
                UiKit.Place(t.rectTransform, tx, 1f, lw, h - 2f);
                t.alpha = alpha;
                if (check.HasValue)
                {
                    Image[] box = NcUi.CheckBox(rt, w - 22f, (h - 15f) / 2f, check.Value);
                    if (dim)
                    {
                        box[0].color = UiPalette.WithAlpha(box[0].color, 0.35f);
                    }
                }
            }
            // The current choice is the outlined, tinted tile: no second mark.
            back.color = selected ? UiPalette.Selected : NcColors.Tile;
            UiKit.Tip(rt.gameObject, tooltip);
            return rt;
        }

        public static RectTransform Tag(Transform tile, string text, string tooltip)
        {
            RectTransform rt = UiKit.Rect(tile, "Tag");
            float w = UiText.Width(text, UiText.Body(10, UiPalette.Soft)) + 10f;
            UiKit.Place(rt, 4f, 4f, w, 15f);
            UiKit.Image(rt, UiPalette.Shade, UiGlyphs.Pill, true);
            LocText t = UiKit.Text(rt, "Text", text, UiText.Body(10, UiPalette.Soft), TextAlignmentOptions.Center);
            UiKit.Stretch(t.rectTransform);
            UiKit.Tip(rt.gameObject, tooltip);
            return rt;
        }

        /// <summary>A clipped vertical scroll area of fixed height; returns its content.</summary>
        public static UiScroll Scroll(Transform parent, float y, float w, float h)
        {
            RectTransform holder = UiKit.Rect(parent, "ScrollHolder");
            UiKit.Place(holder, 0f, y, w, h);
            return UiScroll.Create(holder, "Scroll");
        }

        /// <summary>Height of a tile grid: all rows, up to <paramref name="max"/> (then it scrolls). Fixed per picker, as its tiles are.</summary>
        public static float GridHeight(int count, int cols, float tileH, float max)
        {
            int rows = Math.Max(1, (count + cols - 1) / cols);
            return Mathf.Min(max, rows * (tileH + 6f));
        }

        /// <summary>"Title\nBody" for a tile's tooltip; either part may be empty.</summary>
        public static string Tip(string title, string body)
        {
            if (string.IsNullOrEmpty(body))
            {
                return title;
            }
            return string.IsNullOrEmpty(title) ? body : title + "\n" + body;
        }
    }

    /// <summary>
    /// The asteroid card and its drill-down pickers, all inside one modal and all on a draft of the
    /// whole setup: nothing is applied until the card's OK (or Add), which is one undo step. In a picker, Back restores
    /// the draft as it was when the picker opened, Done keeps it, Reset returns that one setting to the asteroid's own.
    /// </summary>
    internal sealed class NcCards
    {
        private const float CardW = 616f;
        private const float RowH = 44f;

        /// <summary>Tick marks of the asteroid size slider (100 %).</summary>
        private static readonly int[] SizeTicks = { 10 };
        private readonly NcWindow host;
        private ColonySetup draft;
        private int index;
        private bool adding;
        private HexPos? addAt;
        private ColonySetup snapshot;
        /// <summary>The starting-asteroid choice opened from the toolbar: a pick applies at once and closes.</summary>
        private bool startOnly;
        private string search = string.Empty;
        private string dlcFilter;

        public string View { get; private set; }

        public ColonySetup Draft => draft;

        public int Index => index;

        /// <summary>An existing asteroid's card is shown (not a picker, not adding one, not the start picker).</summary>
        public bool BrowsesAsteroid => View == "card" && !adding && !startOnly;

        public bool Adding => adding;

        public NcCards(NcWindow host)
        {
            this.host = host;
        }

        private UiSheet M => host.Modal;

        private ColonyService S => host.Service;

        private AsteroidSetup A => index >= 0 && index < draft.Asteroids.Count ? draft.Asteroids[index] : null;

        private string Name => index >= 0 ? host.AsteroidName(draft, index) : T.AddTitle;

        // ------------------------------------------------------------------------------------------------
        // Opening, closing, applying
        // ------------------------------------------------------------------------------------------------

        /// <summary>
        /// The sizes strip applies a slider change only when it folds, a moment after the pointer leaves it; a card opened
        /// sooner would copy the setup without it, and its Apply would then undo the change.
        /// </summary>
        private void CommitCounts()
        {
            host.Counts?.Expand(false);
        }

        public void OpenAsteroid(int asteroid)
        {
            CommitCounts();
            draft = host.Setup.Clone();
            index = asteroid;
            adding = false;
            startOnly = false;
            addAt = null;
            M.Open(Name, CardW);
            M.Escape = Cancel;
            M.Outside = Cancel;
            ShowCard();
        }

        /// <summary>The toolbar's starting asteroid: the choice of the game's starting asteroids (one per cluster).</summary>
        public void OpenStartPicker()
        {
            CommitCounts();
            draft = host.Setup.Clone();
            index = draft.StartIndex;
            if (index < 0)
            {
                return;
            }
            adding = false;
            startOnly = true;
            addAt = null;
            M.Open(T.PickStart, CardW);
            M.Escape = Cancel;
            M.Outside = Cancel;
            snapshot = draft.Clone();
            ShowPicker();
        }

        /// <summary>The add flow: the picker first, then the new asteroid's card with Add.</summary>
        public void OpenAdd(HexPos? at)
        {
            CommitCounts();
            draft = host.Setup.Clone();
            index = -1;
            adding = true;
            startOnly = false;
            addAt = at;
            M.Open(T.AddTitle, CardW);
            M.Escape = Cancel;
            M.Outside = Cancel;
            snapshot = draft.Clone();
            ShowPicker();
        }

        public void Cancel()
        {
            View = null;
            M.Close();
        }

        public void Apply()
        {
            string label = adding ? string.Format(T.StepAddFormat, Name) : Name;
            ColonySetup result = draft;
            Cancel();
            if (adding || S.ToCode(result) != S.ToCode(host.Setup))
            {
                S.Refresh(result);
                host.Replace(label, result);
            }
        }

        private void Changed()
        {
            S.Refresh(draft);
        }

        private void Enter(string view)
        {
            snapshot = draft.Clone();
            Go(view);
        }

        /// <summary>Shows a view of the card (tests use the names: card, pick, traits, showers, light, size, geysers, geyadd, lm, lmadd).</summary>
        public void Go(string view)
        {
            switch (view)
            {
                case "pick": ShowPicker(); break;
                case "traits": ShowTraits(); break;
                case "showers": ShowShowers(); break;
                case "light": ShowLight(); break;
                case "flares": ShowFlares(); break;
                case "size": ShowSize(); break;
                case "geysers": ShowGeysers(); break;
                case "geyadd": ShowGeyserAdd(); break;
                case "lm": ShowLandmarks(); break;
                case "lmadd": ShowLandmarkAdd(); break;
                default: ShowCard(); break;
            }
        }

        public void OpenPicker(string view) => Enter(view);

        /// <summary>A picker's Back: the draft as it was when the picker opened.</summary>
        public void Back()
        {
            if (View == "geyadd")
            {
                ShowGeysers();
                return;
            }
            if (View == "lmadd")
            {
                ShowLandmarks();
                return;
            }
            if (adding && index < 0)
            {
                Cancel();
                return;
            }
            if (snapshot != null)
            {
                draft = snapshot;
            }
            ShowCard();
        }

        public void Done() => ShowCard();

        private void PickerFooter(System.Action reset, bool resetEnabled, bool done = true)
        {
            if (reset != null)
            {
                UiButton r = M.FooterButton(T.ResetSetting, UiButtonKind.Red, () =>
                {
                    reset();
                    Changed();
                    Go(View);
                }, true, T.ResetSettingTooltip);
                r.Disabled = !resetEnabled;
            }
            if (done)
            {
                M.FooterButton(T.Done, UiButtonKind.Pink, Done, false);
            }
            M.FooterButton(T.Back, UiButtonKind.Blue, Back, false);
            M.Escape = Back;
            M.Outside = Cancel;
        }

        private void Begin(string view, string setting)
        {
            View = view;
            string role = adding ? T.AddTitle : A != null && A.IsStart ? T.StartingAsteroid : T.AsteroidTitle;
            M.Begin(setting == null ? role : string.Format(T.TitleFormat, Name, setting), CardW);
            worldScroll = null;
        }

        // ------------------------------------------------------------------------------------------------
        // The card
        // ------------------------------------------------------------------------------------------------

        private void ShowCard()
        {
            AsteroidSetup a = A;
            if (a == null)
            {
                Cancel();
                return;
            }
            Begin("card", null);
            M.Escape = Cancel;
            M.Outside = Cancel;
            RectTransform body = M.Body;
            float w = M.BodyWidth;
            WorldInfo world = S.World(a.World);
            UiKit.Icon(body, "Art", NcArt.World(S, a.World), Color.white, 0f, 0f, 64f).preserveAspect = true;
            NcUi.Label(body, Name, 76f, 6f, w - 80f, 26f, 18, UiPalette.Text, true);
            // The biomes, from the world file; the game's own description is the hover.
            string biomes = NcBiomes.Summary(a.World, a.IsStart, a.SizePercent) ?? UiText.FirstSentence(UiText.Plain(world?.Description));
            LocText sentence = NcUi.Label(body, biomes, 76f, 32f, w - 80f, 20f, 12, UiPalette.Soft);
            sentence.textWrappingMode = TextWrappingModes.Normal;
            sentence.alignment = TextAlignmentOptions.TopLeft;
            float textH = Mathf.Max(20f, sentence.GetPreferredValues(biomes, w - 80f, 0f).y);
            sentence.rectTransform.sizeDelta = new Vector2(sentence.rectTransform.sizeDelta.x, textH);
            sentence.raycastTarget = true;
            UiKit.Tip(sentence.gameObject, UiText.Plain(world?.Description));
            float y = Mathf.Max(76f, 32f + textH + 10f);
            WindowUi.Box(body, "Rows", 0f, y, w, RowH * RowCount(), NcColors.Row, UiGlyphs.Rounded);
            Row(ref y, T.RowAsteroid, AsteroidValue, () => Enter("pick"));
            Row(ref y, T.RowSize, SizeValue, () => Enter("size"));
            Row(ref y, T.RowTraits, TraitsValue, () => Enter("traits"));
            Row(ref y, T.RowShowers, ShowersValue, () => Enter("showers"));
            if (Sun)
            {
                Row(ref y, Space.SpaceText.SolarFlares, FlaresValue, () => Enter("flares"));
            }
            Row(ref y, T.RowLight, LightValue, () => Enter("light"));
            Row(ref y, T.RowGeysers, GeysersValue, () => Enter("geysers"));
            if (DlcManager.FeatureClusterSpaceEnabled())
            {
                Row(ref y, T.RowLandmarks, LandmarksValue, () => Enter("lm"));
            }
            UiButton reset = M.FooterButton(T.ResetAsteroid, UiButtonKind.Red, () =>
            {
                S.ResetAsteroid(draft, index);
                ShowCard();
            }, true);
            reset.Disabled = !Edited(a);
            M.FooterButton(adding ? T.AddButton : T.Ok, UiButtonKind.Pink, Apply, false);
            M.FooterButton(adding ? T.DontAdd : T.Cancel, UiButtonKind.Blue, Cancel, false);
            M.Finish(y + 4f);
        }

        private int RowCount() => (DlcManager.FeatureClusterSpaceEnabled() ? 7 : 6) + (Sun ? 1 : 0);

        /// <summary>The colony has a sun: light follows the distance, solar flares get a row.</summary>
        private bool Sun => Space.SpaceSun.InSetup(draft);

        private static bool Edited(AsteroidSetup a)
        {
            return a.TraitsChosen || a.Seasons != null || a.Sunlight != null || a.Radiation != null || a.NorthernLights != null || a.Flares != null
                || a.SizePercent != 100 || !a.Geysers.IsEmpty || a.Landmarks != null;
        }

        private void Row(ref float y, string label, Action<RectTransform, float> value, System.Action open)
        {
            float w = M.BodyWidth;
            RectTransform row = UiKit.Rect(M.Body, "Row");
            UiKit.Place(row, 0f, y, w, RowH);
            UiButton button = row.gameObject.AddComponent<UiButton>();
            button.Background = UiKit.Image(row, Color.clear, UiGlyphs.Rounded, true);
            button.Kind = UiButtonKind.Flat;
            button.OnClick = open;
            NcUi.Label(row, label, 10f, 0f, 130f, RowH, 13, UiPalette.Soft);
            RectTransform area = UiKit.Rect(row, "Value");
            UiKit.Place(area, 140f, 0f, w - 140f - 28f, RowH);
            area.gameObject.AddComponent<RectMask2D>();
            value(area, w - 140f - 28f);
            UiKit.Icon(row, "Chevron", UiGlyphs.ChevronRight, UiPalette.Dim, w - 22f, (RowH - 12f) / 2f, 12f);
            if (y > 77f)
            {
                UiKit.Rule(row, "Line", 8f, 0f, w - 16f, 1f, UiPalette.Border);
            }
            y += RowH;
        }

        private static float Note(RectTransform area, string text, float x, bool italic = false)
        {
            LocText t = NcUi.Label(area, text, x, 0f, 200f, RowH, 12, UiPalette.Faint);
            if (italic)
            {
                t.fontStyle = FontStyles.Italic;
            }
            return x + UiText.Width(t) + 8f;
        }

        private static float Strong(RectTransform area, string text, float x, float maxW = 260f)
        {
            LocText t = NcUi.Label(area, text, x, 0f, maxW, RowH, 13, UiPalette.Text, true);
            return x + Mathf.Min(maxW, UiText.Width(t)) + 8f;
        }

        private string SlotWorld()
        {
            AsteroidSetup a = A;
            if (a == null || a.Source < 0)
            {
                return null;
            }
            List<WorldPlacement> slots = ColonyStarmap.BasePlacements(draft);
            return a.Source < slots.Count ? slots[a.Source].world : null;
        }

        private void AsteroidValue(RectTransform area, float w)
        {
            AsteroidSetup a = A;
            float x = Strong(area, UiText.Plain(S.World(a.World)?.Name ?? a.World), 0f);
            string own = SlotWorld();
            if (own != null && own != a.World)
            {
                Note(area, string.Format(T.InsteadOfFormat, UiText.Plain(S.World(own)?.Name ?? own)), x);
            }
        }

        private void SizeValue(RectTransform area, float w)
        {
            AsteroidSetup a = A;
            WorldInfo info = S.World(a.World);
            int width = info != null ? Mathf.RoundToInt(info.Width * a.SizePercent / 100f) : 0;
            int height = info != null ? Mathf.RoundToInt(info.Height * a.SizePercent / 100f) : 0;
            float x = Strong(area, string.Format(T.SizeFormat, width, height), 0f);
            // An untouched size stands alone; a changed one says by how much.
            if (a.SizePercent != 100)
            {
                Note(area, "· " + string.Format(T.PercentFormat, a.SizePercent), x);
            }
        }

        private void TraitsValue(RectTransform area, float w)
        {
            AsteroidSetup a = A;
            float x = 0f;
            if (a.Traits.Count == 0)
            {
                x += NcUi.Chip(area, NcArt.NoTraits, Color.white, a.TraitsChosen ? T.None : T.NoTraits, UiPalette.Soft, x, 11f) + 6f;
            }
            Dictionary<string, TraitInfo> infos = host.View.TraitInfos;
            int shown = 0;
            foreach (string id in a.Traits)
            {
                infos.TryGetValue(id, out TraitInfo info);
                string name = info != null ? UiText.Plain(info.Name) : id;
                if (shown >= 3 || x + UiText.Width(name, UiText.Body(12, Color.white)) + 40f > w - 110f)
                {
                    break;
                }
                Color colour = NcArt.TraitColour(info);
                x += NcUi.Chip(area, NcArt.Trait(info), colour, name, colour, x, 11f) + 6f;
                shown++;
            }
            if (a.Traits.Count > shown)
            {
                NcUi.Chip(area, null, Color.white, string.Format(T.MoreFormat, a.Traits.Count - shown), UiPalette.Soft, x, 11f);
            }
        }

        private List<string> EffectiveSeasons()
        {
            AsteroidSetup a = A;
            return a.Seasons ?? S.World(a.World)?.OwnSeasons ?? new List<string>();
        }

        private void ShowersValue(RectTransform area, float w)
        {
            if (host.View.ShowersOff)
            {
                Note(area, T.ShowersOff, 0f, true);
                return;
            }
            float x = 0f;
            int shown = 0;
            List<SeasonInfo> chosen = Chosen(S.Seasons(draft, index), EffectiveSeasons());
            foreach (SeasonInfo info in chosen)
            {
                if (shown >= 2)
                {
                    break;
                }
                x += NcUi.Chip(area, NcArt.Season(info), Color.white, SeasonText(info), UiPalette.Text, x, 11f, 22f, null, 150f) + 6f;
                shown++;
            }
            if (chosen.Count > shown)
            {
                NcUi.Chip(area, null, Color.white, string.Format(T.MoreFormat, chosen.Count - shown), UiPalette.Soft, x, 11f);
            }
            if (chosen.Count == 0)
            {
                Note(area, T.NoMeteors, 0f, true);
            }
        }

        /// <summary>The entries the asteroid's season ids select, each once (several ids can share an entry).</summary>
        private static List<SeasonInfo> Chosen(List<SeasonInfo> seasons, List<string> ids)
        {
            List<SeasonInfo> result = new List<SeasonInfo>();
            foreach (SeasonInfo info in seasons)
            {
                if (info.Ids.Exists(ids.Contains))
                {
                    result.Add(info);
                }
            }
            return result;
        }

        /// <summary>What falls: "Copper, Ice, Slimy".</summary>
        public static string SeasonLabel(SeasonInfo info) => string.Join(", ", info.Showers.ToArray());

        /// <summary>What falls, and the period when another entry drops the same: "Copper, Iron, Gold  50c".</summary>
        public static string SeasonText(SeasonInfo info) => info.Note == null ? SeasonLabel(info) : SeasonLabel(info) + "  " + info.Note;

        private string LevelName(string category, string id)
        {
            foreach (FixedLevelInfo level in S.FixedLevels(category))
            {
                if (level.Id == id)
                {
                    return level.Name;
                }
            }
            return id;
        }

        private void LightValue(RectTransform area, float w)
        {
            float x = 0f;
            if (Sun)
            {
                float u = Space.SpaceRules.AreaShare(A.Hex, draft.Radius);
                StarClass star = draft.Space.Star;
                x = Pair(area, NcArt.Sunlight, Color.white, string.Format(Space.SpaceText.LuxShortFormat, Space.SpaceArt.Short(Space.SpaceRules.Lux(u, star))), x, T.Sunlight);
                x = Pair(area, NcArt.Radiation, Color.white, string.Format(Space.SpaceText.RadsShortFormat, Space.SpaceArt.Short(Space.SpaceRules.Rads(u, star))), x, T.CosmicRadiation);
                LocText far = NcUi.Label(area, string.Format(Space.SpaceText.HexesFromSunFormat, Space.SpaceRules.Distance(A.Hex)), x, 0f, 160f, RowH, 11, UiPalette.Soft);
                far.raycastTarget = false;
                return;
            }
            x = Pair(area, NcArt.Sunlight, Color.white, LevelName(ColonyCatalog.SunlightCategory, S.FixedLevel(draft, index, ColonyCatalog.SunlightCategory)), x, T.Sunlight);
            x = Pair(area, NcArt.Radiation, Color.white, LevelName(ColonyCatalog.RadiationCategory, S.FixedLevel(draft, index, ColonyCatalog.RadiationCategory)), x, T.CosmicRadiation);
            bool on = S.FixedLevel(draft, index, ColonyCatalog.NorthernLightsCategory) == ColonyCatalog.NorthernLightsLevels[1];
            Pair(area, NcArt.NorthernLights, NcArt.NorthernTint, on ? T.On : T.Off, x, T.NorthernLights);
        }

        private static float Pair(RectTransform area, Sprite icon, Color tint, string text, float x, string tooltip)
        {
            Image img = UiKit.Icon(area, "Icon", icon, tint, x, (RowH - 16f) / 2f, 16f);
            img.raycastTarget = true;
            UiKit.Tip(img.gameObject, tooltip);
            LocText t = NcUi.Label(area, text, x + 20f, 0f, 120f, RowH, 12, UiPalette.Text);
            return x + 20f + UiText.Width(t) + 12f;
        }

        private void GeysersValue(RectTransform area, float w)
        {
            GeyserSummary summary = S.Geysers(draft, index);
            int usually = 0;
            foreach (GeyserRow row in summary.Usually)
            {
                usually += row.Count;
            }
            string usuallyText = usually > 0 ? string.Format(T.UsuallyFormat, usually) : null;
            string randomText = summary.Random > 0 ? string.Format(T.RandomGeysersFormat, summary.Random) : null;
            // The notes and a "+n" chip always fit: chips stop early rather than push them under the chevron.
            TextStyleSetting noteStyle = UiText.Body(12, UiPalette.Faint);
            float reserve = 44f + (usuallyText != null ? UiText.Width(usuallyText, noteStyle) + 10f : 0f)
                + (randomText != null ? UiText.Width(randomText, noteStyle) + 8f : 0f);
            float x = 0f;
            int shown = 0;
            int total = 0;
            bool full = false;
            foreach (GeyserRow row in summary.Guaranteed)
            {
                if (row.Count <= 0)
                {
                    continue;
                }
                total++;
                if (shown >= 2 || full)
                {
                    continue;
                }
                string name = GeyserRowName(row);
                if (row.Count > 1)
                {
                    name = string.Format(T.NameTimesFormat, name, row.Count);
                }
                // The chip adds its icon and padding (about 36 px) to the text width it is given.
                float max = Mathf.Min(160f, w - reserve - x - 36f);
                if (max < 60f)
                {
                    full = true;
                    continue;
                }
                x += NcUi.Chip(area, row.Prefabs.Count > 0 ? NcArt.Prefab(row.Prefabs[0]) : null, Color.white, name, UiPalette.Text, x, 11f, 22f, null, max) + 6f;
                shown++;
            }
            if (total > shown)
            {
                x += NcUi.Chip(area, null, Color.white, string.Format(T.MoreFormat, total - shown), UiPalette.Soft, x, 11f) + 6f;
            }
            if (total == 0)
            {
                x = Note(area, T.NoGeysers, 0f, true);
            }
            if (usuallyText != null)
            {
                x = Note(area, usuallyText, x + 2f);
            }
            if (randomText != null)
            {
                Note(area, randomText, x);
            }
        }

        private static string GeyserRowName(GeyserRow row)
        {
            List<string> names = new List<string>();
            foreach (string n in row.Names)
            {
                names.Add(UiText.Plain(n));
            }
            return string.Join(" / ", names.ToArray());
        }

        private void LandmarksValue(RectTransform area, float w)
        {
            float x = 0f;
            List<KeyValuePair<string, string>> items = LandmarkItems();
            foreach (KeyValuePair<string, string> item in items)
            {
                host.View.LandmarkInfos.TryGetValue(item.Key, out LandmarkInfo info);
                x += NcUi.Chip(area, NcArt.Landmark(info), Color.white, item.Value, UiPalette.Text, x, 11f, 22f, null, 220f) + 6f;
            }
            if (items.Count == 0)
            {
                Note(area, T.NoLandmarks, 0f, true);
            }
        }

        private bool TeleportersOn()
        {
            draft.GameSettings.TryGetValue(CustomGameSettingConfigs.Teleporters.id, out string level);
            return level != ColonyCatalog.Disabled;
        }

        private int TeleporterFar()
        {
            for (int i = 0; i < draft.Asteroids.Count; i++)
            {
                if (S.LandmarksOf(draft, i).Contains(ColonyLandmarks.Teleporter))
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>(landmark id, label) of the asteroid; the starting asteroid shows the teleporter's home end.</summary>
        private List<KeyValuePair<string, string>> LandmarkItems()
        {
            List<KeyValuePair<string, string>> result = new List<KeyValuePair<string, string>>();
            bool tele = TeleportersOn();
            foreach (string id in S.LandmarksOf(draft, index))
            {
                if (id == ColonyLandmarks.Teleporter)
                {
                    if (tele)
                    {
                        result.Add(new KeyValuePair<string, string>(id, string.Format(T.TeleporterPairFormat, host.AsteroidName(draft, draft.StartIndex))));
                    }
                    continue;
                }
                host.View.LandmarkInfos.TryGetValue(id, out LandmarkInfo info);
                result.Add(new KeyValuePair<string, string>(id, info != null ? info.Name : id));
            }
            int far = TeleporterFar();
            if (A.IsStart && tele && far >= 0)
            {
                result.Add(new KeyValuePair<string, string>(ColonyLandmarks.Teleporter, string.Format(T.TeleporterPairFormat, host.AsteroidName(draft, far))));
            }
            return result;
        }

        // ------------------------------------------------------------------------------------------------
        // Asteroid picker (start: whole cluster or starting asteroid only; swap; add)
        // ------------------------------------------------------------------------------------------------

        private void ShowPicker()
        {
            AsteroidSetup a = A;
            worldScroll = null;
            bool start = a != null && a.IsStart && !adding;
            if (adding && index < 0)
            {
                View = "pick";
                M.Begin(T.AddTitle, CardW);
            }
            else
            {
                Begin("pick", start ? T.PickStart : T.PickSwap);
            }
            RectTransform body = M.Body;
            float w = M.BodyWidth;
            float y = 0f;
            const float gridH = 270f;
            // The start comes with its cluster: one tile per starting asteroid of the game's clusters, which sets the sizes too.
            if (start)
            {
                ClusterGrid(body, y, w, gridH);
            }
            else
            {
                WorldGrid(body, y, w, gridH, false);
            }
            float total = y + (start ? 0f : 36f) + gridH;
            if (startOnly)
            {
                M.FooterButton(T.Cancel, UiButtonKind.Blue, Cancel, false);
                M.Escape = Cancel;
                M.Outside = Cancel;
                M.Finish(total);
                return;
            }
            if (!start && (!adding || index >= 0))
            {
                string own = start ? S.Cluster(draft.ClusterId)?.StartWorld : SlotWorld();
                M.FooterButton(T.ResetSetting, UiButtonKind.Red, () =>
                {
                    if (own != null)
                    {
                        S.SetWorld(draft, index, own);
                    }
                    ShowCard();
                }, true, T.ResetSettingTooltip).Disabled = own == null || a == null || own == a.World;
            }
            M.FooterButton(T.Back, UiButtonKind.Blue, Back, false);
            M.Escape = Back;
            M.Outside = Cancel;
            M.Finish(total);
        }

        private void ClusterGrid(RectTransform body, float y, float w, float h)
        {
            UiScroll scroll = NcTiles.Scroll(body, y, w, h);
            ClusterInfo current = S.Cluster(draft.ClusterId);
            int style = current != null ? current.Category : 0;
            List<ClusterInfo> clusters = S.Clusters().FindAll(c => c.Category == style || c.Category == 3 || !DlcManager.FeatureClusterSpaceEnabled());
            clusters.Sort((a, b) => a.Id == draft.ClusterId ? -1 : b.Id == draft.ClusterId ? 1 : a.Category != b.Category ? a.Category.CompareTo(b.Category) : a.MenuOrder.CompareTo(b.MenuOrder));
            const int cols = 5;
            float tw = (w - 10f - (cols - 1) * 6f) / cols;
            const float th = 96f;
            for (int i = 0; i < clusters.Count; i++)
            {
                ClusterInfo c = clusters[i];
                bool selected = c.Id == draft.ClusterId;
                string facts = string.Format(T.ClusterFactsFormat, c.Worlds.Count, UiText.Plain(S.World(c.StartWorld)?.Name ?? c.StartWorld));
                NcTiles.Tile(scroll.Content, (i % cols) * (tw + 6f), (i / cols) * (th + 6f), tw, th, NcArt.World(S, c.StartWorld), Color.white, UiText.Plain(c.Name), UiPalette.Text,
                    selected, false, () => PickCluster(c.Id), null, NcTiles.Tip(facts, UiText.FirstSentence(UiText.Plain(c.Description))), null, true, 52f);
            }
            scroll.ContentHeight = ((clusters.Count + cols - 1) / cols) * (th + 6f);
        }

        public void PickCluster(string id)
        {
            if (id != draft.ClusterId)
            {
                draft = S.ChangeCluster(draft, id);
                index = Math.Max(0, draft.StartIndex);
            }
            if (startOnly)
            {
                Apply();
                return;
            }
            ShowCard();
        }

        private float WorldGrid(RectTransform body, float y, float w, float h, bool start)
        {
            TMP_InputField field = UiField.Plain(body, search, T.Search, 40, 0f, y, 300f, 26f);
            field.onValueChanged.AddListener(text =>
            {
                search = text ?? string.Empty;
                RebuildWorldTiles();
            });
            string filterLabel = dlcFilter == null ? T.AllContent : dlcFilter == "" ? T.BaseGame : DlcNames.Title(dlcFilter);
            UiButton filter = UiButton.Create(body, "Filter", filterLabel, UiGlyphs.ChevronDown, 308f, y, 170f, 26f, null, null, UiButtonKind.Blue, 12);
            filter.OnClick = () => FilterMenu(filter);
            UiButton.Create(body, "Random", T.Random, UiGlyphs.RollOne, w - 96f, y, 96f, 26f, PickRandom, null, UiButtonKind.Blue, 13);
            y += 36f;
            UiScroll scroll = NcTiles.Scroll(body, y, w, h);
            worldScroll = scroll;
            RebuildWorldTiles();
            return y;
        }

        private UiScroll worldScroll;
        private List<WorldChoice> lastChoices;

        /// <summary>World tiles of the picker as shown (tests).</summary>
        public List<WorldChoice> Choices => lastChoices;

        private void RebuildWorldTiles()
        {
            if (worldScroll == null)
            {
                return;
            }
            UiKit.DestroyChildren(worldScroll.Content);
            List<WorldChoice> choices = S.WorldChoices(draft, adding && index < 0 ? -1 : index);
            string needle = search.Trim();
            choices = choices.FindAll(c =>
                (needle.Length == 0 || UiText.Plain(c.World.Name).IndexOf(needle, StringComparison.CurrentCultureIgnoreCase) >= 0)
                && (dlcFilter == null || (dlcFilter == "" ? c.World.RequiredDlcs.FindAll(d => !string.IsNullOrEmpty(d) && d != DlcManager.EXPANSION1_ID).Count == 0 : c.World.RequiredDlcs.Contains(dlcFilter))));
            lastChoices = choices;
            const int cols = 5;
            float w = M.BodyWidth;
            float tw = (w - 10f - (cols - 1) * 6f) / cols;
            const float th = 96f;
            // Different worlds can share a name (start and outer variants): their size tells them apart.
            Dictionary<string, int> names = new Dictionary<string, int>();
            foreach (WorldChoice c in choices)
            {
                string n = UiText.Plain(c.World.Name);
                names[n] = names.TryGetValue(n, out int k) ? k + 1 : 1;
            }
            for (int i = 0; i < choices.Count; i++)
            {
                WorldChoice c = choices[i];
                bool selected = c.IsCurrent && !(adding && index < 0);
                WorldChoice captured = c;
                string label = UiText.Plain(c.World.Name);
                if (names[label] > 1)
                {
                    label += "\n" + string.Format(T.SizeFormat, c.World.Width, c.World.Height) + (c.World.CanStart ? T.StartVariant : "");
                }
                RectTransform tile = NcTiles.Tile(worldScroll.Content, (i % cols) * (tw + 6f), (i / cols) * (th + 6f), tw, th, NcArt.Asteroid(c.World.Icon), Color.white,
                    label, UiPalette.Text, selected, c.Unavailable != null, () => PickWorld(captured.World.Path), null, WorldTip(c), null, true, 52f);
                if (c.InCluster && !selected)
                {
                    NcTiles.Tag(tile, T.InCluster, T.InClusterTooltip);
                }
            }
            worldScroll.ContentHeight = ((choices.Count + cols - 1) / cols) * (th + 6f);
            worldScroll.SetOffset(0f);
        }

        private string WorldTip(WorldChoice c)
        {
            string facts = string.Format(T.SizeFormat, c.World.Width, c.World.Height) + (c.IsOwn ? "  ·  " + T.ClusterOwn : "");
            string biomes = NcBiomes.Summary(c.World.Path, A != null && A.IsStart, 100) ?? UiText.FirstSentence(UiText.Plain(c.World.Description));
            return NcTiles.Tip(facts, c.Unavailable ?? biomes);
        }

        private void FilterMenu(UiButton anchor)
        {
            List<UiMenuItem> items = new List<UiMenuItem>
            {
                new UiMenuItem { Label = T.AllContent, Radio = dlcFilter == null, OnClick = () => SetFilter(null) },
                new UiMenuItem { Label = T.BaseGame, Radio = dlcFilter == "", OnClick = () => SetFilter("") },
            };
            foreach (string dlc in new[] { DlcManager.DLC2_ID, DlcManager.DLC3_ID, DlcManager.DLC4_ID, DlcManager.DLC5_ID })
            {
                if (DlcManager.IsContentSubscribed(dlc))
                {
                    string id = dlc;
                    items.Add(new UiMenuItem { Label = DlcNames.Title(dlc), Radio = dlcFilter == dlc, OnClick = () => SetFilter(id) });
                }
            }
            host.Menu.ShowBelow((RectTransform)anchor.transform, items, alignLeft: true);
        }

        private void SetFilter(string dlc)
        {
            dlcFilter = dlc;
            ShowPicker();
        }

        public void SetSearch(string text)
        {
            search = text ?? string.Empty;
            RebuildWorldTiles();
        }

        public void PickWorld(string path)
        {
            if (adding && index < 0)
            {
                index = S.AddAsteroid(draft, path, addAt);
                if (index < 0)
                {
                    return;
                }
                ShowCard();
                return;
            }
            S.SetWorld(draft, index, path);
            ShowCard();
        }

        public void PickRandom()
        {
            if (adding && index < 0)
            {
                int added = S.AddRandomAsteroid(draft, host.Random);
                if (added < 0)
                {
                    return;
                }
                index = added;
                if (addAt.HasValue)
                {
                    draft.Asteroids[index].Hex = addAt.Value;
                    draft.Asteroids[index].Pinned = true;
                    Changed();
                }
                ShowCard();
                return;
            }
            S.RerollAsteroid(draft, index, host.Random);
            ShowCard();
        }

        // ------------------------------------------------------------------------------------------------
        // World traits
        // ------------------------------------------------------------------------------------------------

        private void ShowTraits()
        {
            Begin("traits", T.RowTraits);
            AsteroidSetup a = A;
            RectTransform body = M.Body;
            float w = M.BodyWidth;
            int mode = !a.TraitsChosen ? 0 : a.Traits.Count > 0 ? 1 : 2;
            UiSegments seg = UiSegments.Create(body, 0f, 0f, 24f, new string[] { T.TraitsRandom, T.TraitsChosen, T.TraitsNone }, mode);
            seg.Changed = SetTraitMode;
            UiButton.Create(body, "Reroll", null, UiGlyphs.RollOne, w - 28f, 0f, 28f, 24f, RollTraits, T.TraitsReroll);
            List<TraitInfo> traits = S.Traits(draft, index);
            const int cols = 4;
            float tw = (w - 10f - (cols - 1) * 6f) / cols;
            const float th = 36f;
            float gridH = NcTiles.GridHeight(traits.Count, cols, th, 248f);
            UiScroll scroll = NcTiles.Scroll(body, 34f, w, gridH);
            for (int i = 0; i < traits.Count; i++)
            {
                TraitInfo t = traits[i];
                bool on = a.Traits.Contains(t.Id);
                Color colour = NcArt.TraitColour(t);
                NcTiles.Tile(scroll.Content, (i % cols) * (tw + 6f), (i / cols) * (th + 6f), tw, th, NcArt.Trait(t), colour, UiText.Plain(t.Name), colour,
                    false, false, () => ToggleTrait(t.Id), null, TraitTip(t), on, false, 20f);
            }
            scroll.ContentHeight = ((traits.Count + cols - 1) / cols) * (th + 6f);
            PickerFooter(() => A.TraitsChosen = false, a.TraitsChosen);
            M.Finish(34f + gridH);
        }

        private string TraitTip(TraitInfo t)
        {
            List<string> clash = new List<string>();
            foreach (string id in t.NeverWith)
            {
                if (A.Traits.Contains(id) && host.View.TraitInfos.TryGetValue(id, out TraitInfo other))
                {
                    clash.Add(UiText.Plain(other.Name));
                }
            }
            string body = UiText.Plain(t.Description);
            if (clash.Count > 0)
            {
                body = string.Format(T.TraitNeverWithFormat, string.Join(", ", clash.ToArray()), body);
            }
            else if (!t.Usual)
            {
                body = string.Format(T.TraitUnusualFormat, body);
            }
            return body;
        }

        public void SetTraitMode(int mode)
        {
            AsteroidSetup a = A;
            switch (mode)
            {
                case 0:
                    a.TraitsChosen = false;
                    break;
                case 1:
                    a.TraitsChosen = true;
                    break;
                default:
                    a.TraitsChosen = true;
                    a.Traits = new List<string>();
                    break;
            }
            Changed();
            ShowTraits();
        }

        public void ToggleTrait(string id)
        {
            AsteroidSetup a = A;
            List<string> list = new List<string>(a.Traits);
            if (!list.Remove(id))
            {
                list.Add(id);
            }
            a.TraitsChosen = true;
            a.Traits = list;
            Changed();
            ShowTraits();
        }

        public void RollTraits()
        {
            AsteroidSetup a = A;
            a.TraitsChosen = true;
            a.Traits = S.RandomTraits(draft, index, host.Random);
            Changed();
            ShowTraits();
        }

        // ------------------------------------------------------------------------------------------------
        // Meteor showers
        // ------------------------------------------------------------------------------------------------

        private void ShowShowers()
        {
            Begin("showers", T.RowShowers);
            AsteroidSetup a = A;
            RectTransform body = M.Body;
            float w = M.BodyWidth;
            UiSegments seg = UiSegments.Create(body, 0f, 0f, 24f, new string[] { T.ShowersOwn, T.ShowersChosen }, a.Seasons == null ? 0 : 1);
            seg.Changed = i =>
            {
                A.Seasons = i == 0 ? null : new List<string>(EffectiveSeasons());
                Changed();
                ShowShowers();
            };
            List<SeasonInfo> seasons = S.Seasons(draft, index);
            List<string> effective = EffectiveSeasons();
            // Three columns: every label (what falls, up to three names beside their icons) fits on two lines.
            const int cols = 3;
            float tw = (w - 10f - (cols - 1) * 6f) / cols;
            const float th = 36f;
            float gridH = NcTiles.GridHeight(seasons.Count + 1, cols, th, 248f);
            UiScroll scroll = NcTiles.Scroll(body, 34f, w, gridH);
            int i2 = 0;
            foreach (SeasonInfo s in seasons)
            {
                bool on = s.Ids.Exists(effective.Contains);
                SeasonInfo captured = s;
                RectTransform tile = NcTiles.Tile(scroll.Content, (i2 % cols) * (tw + 6f), (i2 / cols) * (th + 6f), tw, th, null, Color.white, SeasonLabel(s), UiPalette.Text,
                    false, s.Unavailable != null, () => ToggleSeason(captured.Id), null, SeasonTip(s), on);
                ShowerIcons(tile, s, th, s.Note);
                i2++;
            }
            bool none = !seasons.Exists(s => s.Ids.Exists(effective.Contains));
            NcTiles.Tile(scroll.Content, (i2 % cols) * (tw + 6f), (i2 / cols) * (th + 6f), tw, th, UiArt.Named("NoTraits"), UiPalette.Dim, T.NoMeteors, UiPalette.Text,
                false, false, () =>
                {
                    A.Seasons = new List<string>();
                    Changed();
                    ShowShowers();
                }, null, null, none, false, 18f);
            i2++;
            scroll.ContentHeight = ((i2 + cols - 1) / cols) * (th + 6f);
            PickerFooter(() => A.Seasons = null, a.Seasons != null);
            M.Finish(34f + gridH);
        }

        private static string SeasonTip(SeasonInfo s)
        {
            string period = string.Format(ColonyText.PeriodFormat, s.PeriodCycles);
            return s.Unavailable ?? NcTiles.Tip(s.Own ? (string)T.OwnMark : null, period);
        }

        /// <summary>Up to three shower icons at the tile's left, pushing the label right; the period note, if any, before the check box.</summary>
        private static void ShowerIcons(RectTransform tile, SeasonInfo s, float h, string note)
        {
            float x = 6f;
            int n = 0;
            foreach (string prefab in s.ShowerPrefabs)
            {
                Sprite sprite = NcArt.Prefab(prefab);
                if (sprite == null || n >= 3)
                {
                    continue;
                }
                UiKit.Icon(tile, "Shower", sprite, Color.white, x, (h - 18f) / 2f, 18f);
                x += n == 0 ? 14f : 10f;
                n++;
            }
            Transform label = tile.Find("Label");
            if (label == null)
            {
                return;
            }
            RectTransform rt = (RectTransform)label;
            float noteW = 0f;
            if (note != null)
            {
                noteW = UiText.Width(note, UiText.Body(11, UiPalette.Faint)) + 6f;
                float width = tile.sizeDelta.x;
                NcUi.Label(tile, note, width - 26f - noteW, 0f, noteW, h, 11, UiPalette.Faint, false, TextAlignmentOptions.MidlineRight);
            }
            float left = n > 0 ? x + 8f : rt.anchoredPosition.x;
            float shift = left - rt.anchoredPosition.x + noteW;
            rt.anchoredPosition = new Vector2(left, rt.anchoredPosition.y);
            rt.sizeDelta = new Vector2(rt.sizeDelta.x - shift, rt.sizeDelta.y);
            LocText text = label.GetComponent<LocText>();
            if (text != null && UiText.Width(text.text, UiText.Body(12, Color.white, true)) > rt.sizeDelta.x)
            {
                text.fontSize = 11f;
                text.lineSpacing = -12f;
            }
        }

        /// <summary>Ticks or unticks a shower entry (by any of its season ids): unticking removes every season of the entry.</summary>
        public void ToggleSeason(string id)
        {
            AsteroidSetup a = A;
            SeasonInfo entry = S.Seasons(draft, index).Find(s => s.Ids.Contains(id));
            List<string> ids = entry != null ? entry.Ids : new List<string> { id };
            List<string> list = new List<string>(EffectiveSeasons());
            if (list.RemoveAll(ids.Contains) == 0)
            {
                list.Add(entry != null ? entry.Id : id);
            }
            a.Seasons = list;
            Changed();
            ShowShowers();
        }

        // ------------------------------------------------------------------------------------------------
        // Light and radiation
        // ------------------------------------------------------------------------------------------------

        private void ShowLight()
        {
            if (Sun)
            {
                ShowSunLight();
                return;
            }
            Begin("light", T.RowLight);
            lightSliders.Clear();
            AsteroidSetup a = A;
            RectTransform body = M.Body;
            float w = M.BodyWidth;
            WorldInfo world = S.World(a.World);
            float y = 4f;
            LightRow(body, ref y, w, NcArt.Sunlight, Color.white, T.Sunlight, ColonyCatalog.SunlightCategory, world?.OwnSunlight, v => A.Sunlight = v);
            LightRow(body, ref y, w, NcArt.Radiation, Color.white, T.CosmicRadiation, ColonyCatalog.RadiationCategory, world?.OwnRadiation, v => A.Radiation = v);
            UiKit.Icon(body, "Icon", NcArt.NorthernLights, NcArt.NorthernTint, 0f, y + 4f, 18f);
            NcUi.Label(body, T.NorthernLights, 26f, y, 140f, 26f, 13, UiPalette.Text, true);
            string onId = ColonyCatalog.NorthernLightsLevels[1];
            string ownNl = world?.OwnNorthernLights;
            bool on = S.FixedLevel(draft, index, ColonyCatalog.NorthernLightsCategory) == onId;
            LocText value = NcUi.Label(body, on ? T.On : T.Off, 210f, y, 60f, 26f, 12, UiPalette.Text);
            UiSwitch sw = UiSwitch.Create(body, 172f, y + 5f, on, v =>
            {
                string id = v ? onId : ColonyCatalog.NorthernLightsLevels[0];
                A.NorthernLights = id == ownNl ? null : id;
                UiKit.SetText(value, v ? T.On : T.Off);
            });
            lightSwitch = sw;
            // The whole row toggles: the pill alone is too small a target for a finger or the Deck's cursor.
            RectTransform row = UiKit.Rect(body, "NorthernLightsRow");
            UiKit.Place(row, 0f, y, 270f, 26f);
            UiKit.Image(row, Color.clear, null, true);
            UiPointer press = row.gameObject.AddComponent<UiPointer>();
            press.Clicked = sw.Toggle;
            UiKit.Tip(row.gameObject, string.Format(T.OwnValueFormat, ownNl == onId ? T.On : T.Off));
            y += 34f;
            PickerFooter(() =>
            {
                A.Sunlight = null;
                A.Radiation = null;
                A.NorthernLights = null;
            }, a.Sunlight != null || a.Radiation != null || a.NorthernLights != null);
            M.Finish(y);
        }

        /// <summary>
        /// Light with a sun: one step slider each for light and radiation; picking a step moves (and pins) the asteroid to the
        /// nearest hex at that distance, and both values follow. Northern lights stay the asteroid's choice.
        /// </summary>
        private void ShowSunLight()
        {
            Begin("light", T.RowLight);
            lightSliders.Clear();
            AsteroidSetup a = A;
            RectTransform body = M.Body;
            float w = M.BodyWidth;
            float y = 4f;
            LocText far = null;
            LocText luxText = null;
            LocText radText = null;
            UiSlider luxSlider = null;
            UiSlider radSlider = null;
            LocText note = null;
            void Refresh()
            {
                float u = Space.SpaceRules.AreaShare(A.Hex, draft.Radius);
                StarClass star = draft.Space.Star;
                int li = Space.SpaceRules.LuxIndex(u, star);
                int ri = Space.SpaceRules.RadIndex(u, star);
                UiKit.SetText(luxText, GameUtil.GetFormattedLux(Space.SpaceRules.LuxSteps[li]));
                UiKit.SetText(radText, GameUtil.GetFormattedRads(Space.SpaceRules.RadSteps[ri]));
                UiKit.SetText(far, string.Format(Space.SpaceText.HexesFromSunFormat, Space.SpaceRules.Distance(A.Hex)));
                if (luxSlider.Value != li)
                {
                    luxSlider.SetValue(li);
                }
                if (radSlider.Value != ri)
                {
                    radSlider.SetValue(ri);
                }
            }
            void Pick(bool radiation, int step)
            {
                float before = Space.SpaceRules.Distance(A.Hex);
                if (Space.SpaceRules.MoveToStep(draft, index, radiation, step))
                {
                    Changed();
                    UiKit.SetText(note, string.Format(Space.SpaceText.MovedFormat, before, Space.SpaceRules.Distance(A.Hex)));
                }
                else
                {
                    UiKit.SetText(note, Space.SpaceText.NoHexForStep);
                }
                Refresh();
            }
            const float valueW = 110f;
            UiKit.Icon(body, "Icon", NcArt.Sunlight, Color.white, 0f, y + 4f, 18f);
            NcUi.Label(body, T.Sunlight, 26f, y, 140f, 26f, 13, UiPalette.Text, true);
            luxText = NcUi.Label(body, "", w - valueW, y, valueW, 26f, 12, UiPalette.Text, false, TextAlignmentOptions.MidlineRight);
            luxSlider = UiSlider.Create(body, 166f, y + 3f, w - 166f - valueW - 16f, Space.SpaceRules.LuxSteps.Length, 0, null, true);
            luxSlider.Changed = v => Pick(false, v);
            lightSliders[ColonyCatalog.SunlightCategory] = luxSlider;
            y += 34f;
            UiKit.Icon(body, "Icon", NcArt.Radiation, Color.white, 0f, y + 4f, 18f);
            NcUi.Label(body, T.CosmicRadiation, 26f, y, 140f, 26f, 13, UiPalette.Text, true);
            radText = NcUi.Label(body, "", w - valueW, y, valueW, 26f, 12, UiPalette.Text, false, TextAlignmentOptions.MidlineRight);
            radSlider = UiSlider.Create(body, 166f, y + 3f, w - 166f - valueW - 16f, Space.SpaceRules.RadSteps.Length, 0, null, true);
            radSlider.Changed = v => Pick(true, v);
            lightSliders[ColonyCatalog.RadiationCategory] = radSlider;
            y += 34f;
            far = NcUi.Label(body, "", 26f, y, 200f, 20f, 12, UiPalette.Text);
            note = NcUi.Label(body, "", 0f, y + 22f, w, 20f, 12, UiPalette.Soft);
            UiKit.SetText(note, string.Format(Space.SpaceText.LightSetByDistanceFormat, Space.SpaceRules.Distance(A.Hex)));
            y += 50f;
            Refresh();
            PickerFooter(() =>
            {
                A.Pinned = false;
                A.NorthernLights = null;
            }, a.Pinned);
            M.Finish(y);
        }

        // ------------------------------------------------------------------------------------------------
        // Solar flares (with a sun)
        // ------------------------------------------------------------------------------------------------

        /// <summary>The flare level the asteroid has: its choice, or the one rolled from its distance.</summary>
        private int FlareLevel() =>
            A.Flares ?? Space.SpaceRules.RolledFlare(draft.Seed, index, Space.SpaceRules.AreaShare(A.Hex, draft.Radius));

        private static string FlareName(int level) =>
            level == Space.SpaceRules.FlareStrong ? Space.SpaceText.FlareStrong : level == Space.SpaceRules.FlareMild ? (string)Space.SpaceText.FlareMild : Space.SpaceText.FlareNone;

        private void FlaresValue(RectTransform area, float w)
        {
            int level = FlareLevel();
            string text;
            if (draft.Space.Flares == 0)
            {
                text = Space.SpaceText.FlaresOff;
            }
            else if (level == Space.SpaceRules.FlareNone)
            {
                text = Space.SpaceText.FlareNone;
            }
            else
            {
                text = string.Format(Space.SpaceText.FlareChipFormat, FlareName(level),
                    Mathf.RoundToInt(Space.SpaceColonyData.TypicalFlarePeriod(level, draft.Space.Flares)));
            }
            Pair(area, NcArt.Radiation, new Color(1f, 0.8f, 0.4f), text, 0f, A.Flares == null ? (string)Space.SpaceText.FlareRolled : Space.SpaceText.SolarFlares);
        }

        private void ShowFlares()
        {
            Begin("flares", Space.SpaceText.SolarFlares);
            RectTransform body = M.Body;
            float w = M.BodyWidth;
            int level = FlareLevel();
            int[] levels = { Space.SpaceRules.FlareNone, Space.SpaceRules.FlareMild, Space.SpaceRules.FlareStrong };
            string[] helps = { Space.SpaceText.FlareNoneHelp, Space.SpaceText.FlareMildHelp, Space.SpaceText.FlareStrongHelp };
            float tw = (w - 2f * 8f) / 3f;
            const float th = 64f;
            for (int i = 0; i < levels.Length; i++)
            {
                int captured = levels[i];
                NcTiles.Tile(body, i * (tw + 8f), 4f, tw, th, captured == Space.SpaceRules.FlareNone ? UiArt.Named("NoTraits") : NcArt.Radiation,
                    captured == Space.SpaceRules.FlareNone ? UiPalette.Dim : captured == Space.SpaceRules.FlareStrong ? new Color(1f, 0.55f, 0.3f) : new Color(1f, 0.8f, 0.4f),
                    FlareName(captured), UiPalette.Text, level == captured, false, () =>
                    {
                        int rolled = Space.SpaceRules.RolledFlare(draft.Seed, index, Space.SpaceRules.AreaShare(A.Hex, draft.Radius));
                        A.Flares = captured == rolled ? (int?)null : captured;
                        Changed();
                        ShowFlares();
                    }, null, helps[i], null, true, 24f);
            }
            float y = th + 14f;
            string sub = A.Flares == null ? (string)Space.SpaceText.FlareRolled : helps[level];
            if (draft.Space.Flares == 0)
            {
                sub = Space.SpaceText.FlaresOff;
            }
            NcUi.Label(body, sub, 0f, y, w, 20f, 12, UiPalette.Soft);
            y += 28f;
            PickerFooter(() => A.Flares = null, A.Flares != null);
            M.Finish(y);
        }

        private UiSwitch lightSwitch;
        private readonly Dictionary<string, UiSlider> lightSliders = new Dictionary<string, UiSlider>();

        public UiSlider LightSlider(string category) => lightSliders.TryGetValue(category, out UiSlider s) ? s : null;

        public UiSwitch LightSwitch => lightSwitch;

        private void LightRow(RectTransform body, ref float y, float w, Sprite icon, Color tint, string label, string category, string own, Action<string> set)
        {
            UiKit.Icon(body, "Icon", icon, tint, 0f, y + 4f, 18f);
            NcUi.Label(body, label, 26f, y, 140f, 26f, 13, UiPalette.Text, true);
            List<FixedLevelInfo> levels = S.FixedLevels(category);
            string current = S.FixedLevel(draft, index, category);
            int value = Math.Max(0, levels.FindIndex(l => l.Id == current));
            int ownIndex = levels.FindIndex(l => l.Id == own);
            const float valueW = 190f;
            LocText text = NcUi.Label(body, LevelText(category, levels[value]), w - valueW, y, valueW, 26f, 12, UiPalette.Text, false, TextAlignmentOptions.MidlineRight);
            UiSlider slider = UiSlider.Create(body, 166f, y + 3f, w - 166f - valueW - 16f, levels.Count, value, ownIndex >= 0 ? new[] { ownIndex } : null, true);
            slider.Changed = v =>
            {
                set(levels[v].Id == own ? null : levels[v].Id);
                UiKit.SetText(text, LevelText(category, levels[v]));
            };
            lightSliders[category] = slider;
            y += 34f;
        }

        private static string LevelText(string category, FixedLevelInfo level)
        {
            string name = UiText.Plain(level.Name);
            if (category == ColonyCatalog.SunlightCategory)
            {
                return string.Format(T.LuxFormat, name, level.Value);
            }
            if (category == ColonyCatalog.RadiationCategory)
            {
                return string.Format(T.RadsFormat, name, level.Value);
            }
            return name;
        }

        // ------------------------------------------------------------------------------------------------
        // Size
        // ------------------------------------------------------------------------------------------------

        public UiSlider SizeSlider { get; private set; }

        private void ShowSize()
        {
            Begin("size", T.RowSize);
            AsteroidSetup a = A;
            RectTransform body = M.Body;
            float w = M.BodyWidth;
            WorldInfo info = S.World(a.World);
            NcUi.Label(body, T.RowSize, 0f, 4f, 140f, 26f, 13, UiPalette.Text, true);
            const float valueW = 130f;
            LocText value = NcUi.Label(body, "", w - valueW - 26f, 4f, valueW, 26f, 12, UiPalette.Text, false, TextAlignmentOptions.MidlineRight);
            host.Popover.HelpButton(body, w - 22f, 7f, b => host.Popover.Toggle(b, T.HelpSizeIntro, T.HelpSize));
            // One short line, its height reserved so the picker never changes size; the rest is behind "?".
            LocText warn = NcUi.Label(body, "", 150f, 36f, w - 150f, 20f, 12, UiPalette.Warn);
            void ShowValue(int percent)
            {
                int width = info != null ? Mathf.RoundToInt(info.Width * percent / 100f) : 0;
                int height = info != null ? Mathf.RoundToInt(info.Height * percent / 100f) : 0;
                UiKit.SetText(value, string.Format(T.SizeFormat, width, height) + "  ·  " + string.Format(T.PercentFormat, percent));
                bool small = info != null && info.Width * info.Height < 128 * 160;
                string text = percent < (small ? 90 : 80) ? T.SizeSmall : percent > 130 ? T.SizeLarge : info != null && info.FixedLayout && percent != 100 ? T.SizeFixed : "";
                UiKit.SetText(warn, text);
            }
            SizeSlider = UiSlider.Create(body, 150f, 7f, w - 150f - valueW - 40f, 31, (a.SizePercent - 50) / 5, SizeTicks, false);
            SizeSlider.Changed = v =>
            {
                A.SizePercent = 50 + 5 * v;
                ShowValue(A.SizePercent);
            };
            ShowValue(a.SizePercent);
            PickerFooter(() => A.SizePercent = 100, a.SizePercent != 100);
            M.Finish(60f);
        }

        // ------------------------------------------------------------------------------------------------
        // Geysers and volcanoes
        // ------------------------------------------------------------------------------------------------

        private const float GeyserHeadH = 32f;
        private const float CertainTileH = 90f;
        private const float CertainIcon = 40f;
        private const float PoolTileH = 76f;
        private const float PoolIcon = 32f;
        /// <summary>The stepper of a section header, enlarged so its buttons are 26 units (fingers on the Deck).</summary>
        private const float StepperScale = 26f / 18f;

        /// <summary>
        /// Three sections: Certain (one tile per geyser, the asteroid's own locked or removable, the added ones, then "+ Add"),
        /// Likely (the "placed when there is room" rules in framed wells: single types as tiles like the certain ones, each
        /// pool of several types in its own well, "n of these m"), Any type (random geysers, one stepper). Every control is
        /// at least 26 units and nothing needs hover.
        /// </summary>
        private void ShowGeysers()
        {
            Begin("geysers", T.RowGeysers);
            AsteroidSetup a = A;
            RectTransform body = M.Body;
            float w = M.BodyWidth;
            GeyserSummary summary = S.Geysers(draft, index);
            Dictionary<string, GeyserTypeInfo> types = new Dictionary<string, GeyserTypeInfo>();
            foreach (GeyserTypeInfo t in S.GeyserTypes(draft))
            {
                types[t.PrefabId] = t;
            }
            const float listH = 400f;
            UiScroll scroll = NcTiles.Scroll(body, 0f, w, listH);
            RectTransform c = scroll.Content;
            float cw = w - 10f;
            float y = 0f;

            List<KeyValuePair<GeyserRow, string>> tiles = new List<KeyValuePair<GeyserRow, string>>();
            List<GeyserRow> pools = new List<GeyserRow>();
            int certain = SplitGeysers(summary.Guaranteed, tiles, pools);
            GeyserHead(c, y, T.Certain, certain > 0 ? certain.ToString() : null, T.CertainNote);
            y += GeyserHeadH + 2f;
            float tw = (cw - 3f * 6f) / 4f;
            for (int i = 0; i <= tiles.Count; i++)
            {
                float x = (i % 4) * (tw + 6f);
                float ty = y + (i / 4) * (CertainTileH + 6f);
                if (i == tiles.Count)
                {
                    UiButton.Create(c, "AddGeyser", T.AddButton, UiGlyphs.Plus, x, ty, tw, CertainTileH, () => ShowGeyserAdd(), T.AddGeyserTitle, UiButtonKind.Dashed, 15);
                }
                else
                {
                    GeyserTile(c, x, ty, tw, CertainTileH, CertainIcon, tiles[i].Key, tiles[i].Value, types);
                }
            }
            y += (tiles.Count / 4 + 1) * (CertainTileH + 6f);
            foreach (GeyserRow row in pools)
            {
                PoolLine(c, ref y, cw, row);
                GeyserPool(c, ref y, cw, row, types);
            }

            tiles.Clear();
            pools.Clear();
            SplitGeysers(summary.Usually, tiles, pools);
            if (tiles.Count + pools.Count > 0)
            {
                y += 6f;
                // One pool alone (the usual case) carries its chip and stepper on the section's own line.
                GeyserRow only = tiles.Count == 0 && pools.Count == 1 ? pools[0] : null;
                GeyserHead(c, y, T.Likely, only != null ? PoolChip(only) : null, T.LikelyNote);
                if (only != null)
                {
                    PoolStepper(c, cw, y, only);
                }
                y += GeyserHeadH + 2f;
                if (tiles.Count > 0)
                {
                    RectTransform well = Well(c, ref y, cw, tiles.Count, out float wtw);
                    for (int i = 0; i < tiles.Count; i++)
                    {
                        GeyserTile(well, WellPad + (i % 4) * (wtw + 6f), WellPad + (i / 4) * (PoolTileH + 6f), wtw, PoolTileH, PoolIcon, tiles[i].Key, tiles[i].Value, types);
                    }
                }
                foreach (GeyserRow row in pools)
                {
                    if (only == null)
                    {
                        PoolLine(c, ref y, cw, row);
                    }
                    GeyserPool(c, ref y, cw, row, types);
                }
            }

            y += 4f;
            UiKit.Rule(c, "Line", 0f, y, cw, 1f, UiPalette.Separator);
            y += 8f;
            float nx = GeyserHead(c, y, T.AnyType, null, T.AnyTypeNote);
            host.Popover.HelpButton(c, nx + 4f, y + (GeyserHeadH - 20f) / 2f, b => host.Popover.Toggle(b, T.HelpGeysersIntro, T.HelpGeysers));
            float sx = cw - 62f * StepperScale;
            int ownRandom = summary.RandomOwn;
            GeyserStepper(c, sx, y, summary.Random, v =>
            {
                A.Geysers.Random = v == ownRandom ? (int?)null : v;
                Changed();
                ShowGeysers();
            }, 999);
            if (a.Geysers.Random != null)
            {
                NcUi.Label(c, string.Format(T.NormallyFormat, ownRandom), sx - 110f, y, 102f, GeyserHeadH, 12, UiPalette.Faint, false, TextAlignmentOptions.MidlineRight);
            }
            y += GeyserHeadH + 4f;
            if (summary.MayNotFit)
            {
                NcUi.Label(c, T.MayNotFit, 0f, y, cw, 20f, 12, UiPalette.Warn);
                y += 24f;
            }
            scroll.ContentHeight = y;
            PickerFooter(() => A.Geysers = new GeyserSetup(), !a.Geysers.IsEmpty);
            M.Finish(listH);
        }

        /// <summary>A section header: title, an optional count chip, a dim note; returns the x after the note.</summary>
        private static float GeyserHead(RectTransform c, float y, string title, string chip, string note)
        {
            LocText t = NcUi.Label(c, title.ToUpperInvariant(), 2f, y, 300f, GeyserHeadH, 15, UiPalette.Text, false, TextAlignmentOptions.MidlineLeft, false);
            float x = 2f + UiText.Width(t);
            UiKit.Place(t.rectTransform, 2f, y, x - 2f + 2f, GeyserHeadH);
            x += 8f;
            if (chip != null)
            {
                x += NcUi.Chip(c, null, Color.white, chip, UiPalette.Soft, x, y + (GeyserHeadH - 20f) / 2f, 20f) + 8f;
            }
            LocText n = NcUi.Label(c, note, x, y, 300f, GeyserHeadH, 12, UiPalette.Dim, false, TextAlignmentOptions.MidlineLeft);
            float nw = UiText.Width(n);
            UiKit.Place(n.rectTransform, x, y, nw + 2f, GeyserHeadH);
            return x + nw;
        }

        private static UiStepper GeyserStepper(RectTransform c, float x, float y, int value, System.Action<int> changed, int max)
        {
            UiStepper s = UiStepper.Create(c, x, y + (GeyserHeadH - 22f * StepperScale) / 2f, value, changed, 0, max, T.RemoveOne, T.AddOne);
            s.transform.localScale = new Vector3(StepperScale, StepperScale, 1f);
            return s;
        }

        /// <summary>"3 of these 8".</summary>
        private static string PoolChip(GeyserRow row) => string.Format(T.OfTheseFormat, row.Count, row.Prefabs.Count);

        /// <summary>The stepper of a pool, right-aligned on its line; none when the rule cannot change.</summary>
        private void PoolStepper(RectTransform c, float cw, float y, GeyserRow row)
        {
            if (!row.Removable)
            {
                return;
            }
            string key = row.Key;
            int own = row.OwnCount;
            // More than the rule's own number would only add more of its first type.
            GeyserStepper(c, cw - 62f * StepperScale, y, row.Count, v => SetGeyserCount(key, false, own, v), Math.Max(own, row.Count));
        }

        /// <summary>
        /// Rows shown as single tiles (one type, or a set-piece's geysers, one locked tile each) and pools (one of several
        /// types, changed as a whole); returns how many geysers the rows place.
        /// </summary>
        private static int SplitGeysers(List<GeyserRow> rows, List<KeyValuePair<GeyserRow, string>> tiles, List<GeyserRow> pools)
        {
            int count = 0;
            foreach (GeyserRow row in rows)
            {
                if (row.Count <= 0 && !row.Removable || row.Prefabs.Count == 0)
                {
                    continue;
                }
                count += row.Count;
                if (row.Prefabs.Count == 1 || !row.Removable)
                {
                    foreach (string prefab in row.Prefabs)
                    {
                        tiles.Add(new KeyValuePair<GeyserRow, string>(row, prefab));
                    }
                }
                else
                {
                    pools.Add(row);
                }
            }
            return count;
        }

        /// <summary>A pool's own line when a section holds several: its chip and stepper.</summary>
        private void PoolLine(RectTransform c, ref float y, float cw, GeyserRow row)
        {
            NcUi.Chip(c, null, Color.white, PoolChip(row), UiPalette.Soft, 2f, y + (GeyserHeadH - 20f) / 2f, 20f);
            PoolStepper(c, cw, y, row);
            y += GeyserHeadH + 2f;
        }

        private const float WellPad = 6f;

        /// <summary>A framed dark well for <paramref name="count"/> small tiles, four a row; gives the tile width.</summary>
        private static RectTransform Well(RectTransform c, ref float y, float cw, int count, out float tileW)
        {
            int rows = (count + 3) / 4;
            float h = WellPad * 2f + rows * PoolTileH + (rows - 1) * 6f;
            RectTransform well = UiKit.Rect(c, "Pool");
            UiKit.Place(well, 0f, y, cw, h);
            UiKit.Image(well, UiPalette.Well, UiGlyphs.Rounded);
            UiKit.Image(UiKit.Fill(well, "Frame"), UiPalette.Separator, UiGlyphs.Outline);
            tileW = (cw - 2f * WellPad - 3f * 6f) / 4f;
            y += h + 6f;
            return well;
        }

        /// <summary>A pool's types as small tiles in a well.</summary>
        private static void GeyserPool(RectTransform c, ref float y, float cw, GeyserRow row, Dictionary<string, GeyserTypeInfo> types)
        {
            RectTransform well = Well(c, ref y, cw, row.Prefabs.Count, out float tw);
            for (int i = 0; i < row.Prefabs.Count; i++)
            {
                string prefab = row.Prefabs[i];
                NcTiles.Tile(well, WellPad + (i % 4) * (tw + 6f), WellPad + (i / 4) * (PoolTileH + 6f), tw, PoolTileH, NcArt.Prefab(prefab), Color.white,
                    UiText.Plain(row.Names[i]), UiPalette.Text, false, row.Count <= 0, null, null, GeyserTip(row.Names[i], prefab, types, row.Fixed), null, true, PoolIcon);
            }
        }

        /// <summary>One geyser: picture over name, "×n", a lock (the asteroid's own, fixed) or ✕ (one fewer; + brings back a removed one).</summary>
        private void GeyserTile(RectTransform c, float x, float y, float w, float h, float iconSize, GeyserRow row, string prefab, Dictionary<string, GeyserTypeInfo> types)
        {
            string name = row.Names[row.Prefabs.IndexOf(prefab)];
            bool gone = row.Count <= 0;
            RectTransform tile = NcTiles.Tile(c, x, y, w, h, NcArt.Prefab(prefab), Color.white, UiText.Plain(name), UiPalette.Text,
                false, gone, null, null, GeyserTip(name, prefab, types, row.Fixed), null, true, iconSize);
            if (row.Count > 1 && row.Prefabs.Count == 1)
            {
                NcTiles.Tag(tile, string.Format(T.TimesFormat, row.Count), null);
            }
            if (!row.Removable)
            {
                UiKit.Icon(tile, "Lock", UiGlyphs.Lock, UiPalette.WithAlpha(UiPalette.Dim, 0.6f), w - 18f, 6f, 12f);
                return;
            }
            string key = row.Key;
            bool added = row.Added;
            int own = row.OwnCount;
            int count = row.Count;
            if (gone)
            {
                UiInline.Create(tile, "Restore", UiGlyphs.Plus, w - 28f, 2f, () => SetGeyserCount(key, added, own, 1), T.AddOne, 26f, 14f);
                return;
            }
            UiInline remove = UiInline.Create(tile, "Remove", UiGlyphs.Close, w - 28f, 2f, () => SetGeyserCount(key, added, own, count - 1), count > 1 ? T.RemoveOne : T.RemoveAll, 26f, 12f);
            remove.HoverColour = UiPalette.Bad;
        }

        /// <summary>A geyser tile's tooltip: name, what it puts out and how hot, and why it cannot be removed.</summary>
        private static string GeyserTip(string name, string prefab, Dictionary<string, GeyserTypeInfo> types, string fixedReason)
        {
            string detail = types.TryGetValue(prefab, out GeyserTypeInfo t)
                ? string.Format(T.GeyserDetailFormat, UiText.Plain(t.Element), GameUtil.GetFormattedTemperature(t.Temperature, roundInDestinationFormat: true))
                : null;
            return NcTiles.Tip(UiText.Plain(name), NcTiles.Tip(detail, fixedReason));
        }

        public void SetGeyserCount(string key, bool added, int own, int count)
        {
            GeyserSetup g = A.Geysers;
            if (added)
            {
                if (count <= 0)
                {
                    g.Added.Remove(key);
                }
                else
                {
                    g.Added[key] = count;
                }
            }
            else if (count == own)
            {
                g.Own.Remove(key);
            }
            else
            {
                g.Own[key] = count;
            }
            Changed();
            ShowGeysers();
        }

        private UiScroll geyserScroll;
        private string geyserSearch = string.Empty;

        private void ShowGeyserAdd()
        {
            Begin("geyadd", T.AddGeyserTitle);
            RectTransform body = M.Body;
            float w = M.BodyWidth;
            geyserSearch = string.Empty;
            TMP_InputField field = UiField.Plain(body, geyserSearch, T.Search, 40, 0f, 0f, 300f, 26f);
            field.onValueChanged.AddListener(text =>
            {
                geyserSearch = text ?? string.Empty;
                RebuildGeyserTiles();
            });
            const float top = 36f;
            float gridH = NcTiles.GridHeight(S.GeyserTypes(draft).Count, GeyserCols, GeyserTileH, 290f);
            geyserScroll = NcTiles.Scroll(body, top, w, gridH);
            RebuildGeyserTiles();
            M.FooterButton(T.Back, UiButtonKind.Pink, ShowGeysers, false);
            M.Escape = ShowGeysers;
            M.Outside = Cancel;
            M.Finish(top + gridH);
        }

        private const int GeyserCols = 4;
        private const float GeyserTileH = 36f;

        /// <summary>The geyser tiles matching the search, by name or by what they put out.</summary>
        private void RebuildGeyserTiles()
        {
            if (geyserScroll == null)
            {
                return;
            }
            UiKit.DestroyChildren(geyserScroll.Content);
            string needle = geyserSearch.Trim();
            List<GeyserTypeInfo> types = S.GeyserTypes(draft).FindAll(t => needle.Length == 0
                || UiText.Plain(t.Name).IndexOf(needle, StringComparison.CurrentCultureIgnoreCase) >= 0
                || UiText.Plain(t.Element).IndexOf(needle, StringComparison.CurrentCultureIgnoreCase) >= 0);
            float tw = (M.BodyWidth - 10f - (GeyserCols - 1) * 6f) / GeyserCols;
            for (int i = 0; i < types.Count; i++)
            {
                GeyserTypeInfo t = types[i];
                NcTiles.Tile(geyserScroll.Content, (i % GeyserCols) * (tw + 6f), (i / GeyserCols) * (GeyserTileH + 6f), tw, GeyserTileH, NcArt.Prefab(t.PrefabId), Color.white, UiText.Plain(t.Name), UiPalette.Text,
                    false, t.Unavailable != null, () => AddGeyser(t.Id), null,
                    t.Unavailable ?? string.Format(T.GeyserDetailFormat, UiText.Plain(t.Element), GameUtil.GetFormattedTemperature(t.Temperature, roundInDestinationFormat: true)), null, false, 22f);
            }
            geyserScroll.ContentHeight = ((types.Count + GeyserCols - 1) / GeyserCols) * (GeyserTileH + 6f);
            geyserScroll.SetOffset(0f);
        }

        public void AddGeyser(string type)
        {
            GeyserSetup g = A.Geysers;
            g.Added.TryGetValue(type, out int n);
            g.Added[type] = n + 1;
            Changed();
            ShowGeysers();
        }

        // ------------------------------------------------------------------------------------------------
        // Landmarks
        // ------------------------------------------------------------------------------------------------

        private void ShowLandmarks()
        {
            Begin("lm", T.RowLandmarks);
            RectTransform body = M.Body;
            float w = M.BodyWidth;
            NcUi.Caption(body, T.OnThisAsteroid, 2f, 0f, w);
            float y = 20f;
            List<KeyValuePair<string, string>> items = LandmarkItems();
            foreach (KeyValuePair<string, string> item in items)
            {
                const float h = 34f;
                RectTransform line = UiKit.Rect(body, "Landmark");
                UiKit.Place(line, 0f, y, w, h);
                UiKit.Image(line, NcColors.Row, UiGlyphs.Rounded, true);
                host.View.LandmarkInfos.TryGetValue(item.Key, out LandmarkInfo info);
                UiKit.Icon(line, "Icon", NcArt.Landmark(info), Color.white, 10f, (h - 22f) / 2f, 22f);
                NcUi.Label(line, item.Value, 40f, 0f, w - 120f, h, 12, UiPalette.Text, true);
                UiKit.Tip(line.gameObject, info != null ? UiText.Plain(info.Description) : null);
                string id = item.Key;
                UiInline remove = UiInline.Create(line, "Remove", UiGlyphs.Close, w - 28f, (h - 22f) / 2f, () => RemoveLandmark(id), T.RemoveAll);
                remove.HoverColour = UiPalette.Bad;
                y += h + 4f;
            }
            if (items.Count == 0)
            {
                NcUi.Label(body, T.NoLandmarks, 2f, y, w, 24f, 12, UiPalette.Faint).fontStyle = FontStyles.Italic;
                y += 28f;
            }
            y += 4f;
            UiButton.Create(body, "AddLandmark", T.AddLandmark, null, 0f, y, UiText.Width(T.AddLandmark, UiText.Body(13, UiPalette.Text)) + 26f, 26f, ShowLandmarkAdd, null, UiButtonKind.Blue, 13);
            y += 30f;
            PickerFooter(ResetLandmarks, A.Landmarks != null);
            M.Finish(Math.Max(y, 120f));
        }

        private void ResetLandmarks()
        {
            A.Landmarks = null;
            if (A.IsStart)
            {
                draft.GameSettings[CustomGameSettingConfigs.Teleporters.id] = ColonyCatalog.Enabled;
            }
        }

        /// <summary>Sets an asteroid's landmarks explicitly (its effective list, changed).</summary>
        private void SetLandmarks(int asteroid, Action<List<string>> change)
        {
            List<string> list = S.LandmarksOf(draft, asteroid);
            change(list);
            draft.Asteroids[asteroid].Landmarks = list;
        }

        public void RemoveLandmark(string id)
        {
            if (id == ColonyLandmarks.Teleporter)
            {
                // The pair is one fact with the game's Teleporters setting.
                for (int i = 0; i < draft.Asteroids.Count; i++)
                {
                    if (S.LandmarksOf(draft, i).Contains(id))
                    {
                        SetLandmarks(i, l => l.Remove(id));
                    }
                }
                draft.GameSettings[CustomGameSettingConfigs.Teleporters.id] = ColonyCatalog.Disabled;
            }
            else
            {
                SetLandmarks(index, l => l.Remove(id));
            }
            Changed();
            ShowLandmarks();
        }

        private void ShowLandmarkAdd()
        {
            Begin("lmadd", T.AddLandmarkTitle);
            RectTransform body = M.Body;
            float w = M.BodyWidth;
            // Small tiles in one row: icon and name; what it is and why it cannot go here are in the tooltip.
            const int cols = 4;
            float tw = (w - (cols - 1) * 6f) / cols;
            const float th = 36f;
            List<LandmarkInfo> infos = S.Landmarks();
            List<string> here = S.LandmarksOf(draft, index);
            for (int i = 0; i < infos.Count; i++)
            {
                LandmarkInfo info = infos[i];
                string why = S.LandmarkUnavailable(draft, index, info.Id);
                bool already = here.Contains(info.Id) && (info.Id != ColonyLandmarks.Teleporter || TeleportersOn());
                NcTiles.Tile(body, (i % cols) * (tw + 6f), (i / cols) * (th + 6f), tw, th, NcArt.Landmark(info), Color.white, UiText.Plain(info.Name), UiPalette.Text,
                    false, why != null || already, () => AddLandmark(info.Id), null, why ?? UiText.Plain(info.Description), null, false, 24f);
            }
            M.FooterButton(T.Back, UiButtonKind.Pink, ShowLandmarks, false);
            M.Escape = ShowLandmarks;
            M.Outside = Cancel;
            M.Finish(((infos.Count + cols - 1) / cols) * (th + 6f) - 6f);
        }

        public void AddLandmark(string id)
        {
            if (S.LandmarkUnavailable(draft, index, id) != null)
            {
                return;
            }
            string movedFrom = null;
            List<LandmarkInfo> infos = S.Landmarks();
            LandmarkInfo info = infos.Find(l => l.Id == id);
            if (info != null && info.Single)
            {
                for (int i = 0; i < draft.Asteroids.Count; i++)
                {
                    if (i != index && S.LandmarksOf(draft, i).Contains(id))
                    {
                        movedFrom = movedFrom ?? host.AsteroidName(draft, i);
                        SetLandmarks(i, l => l.Remove(id));
                    }
                }
            }
            SetLandmarks(index, l =>
            {
                if (!l.Contains(id))
                {
                    l.Add(id);
                }
            });
            if (id == ColonyLandmarks.Teleporter)
            {
                draft.GameSettings[CustomGameSettingConfigs.Teleporters.id] = ColonyCatalog.Enabled;
            }
            Changed();
            ShowLandmarks();
            if (movedFrom != null && info != null)
            {
                M.SetMessage(string.Format(T.LandmarkMovedFormat, info.Name, movedFrom));
            }
        }
    }
}
