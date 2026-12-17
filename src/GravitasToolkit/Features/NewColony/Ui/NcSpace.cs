using GravitasToolkit.Features.Blueprints.Ui;
using GravitasToolkit.Features.Space;
using TMPro;
using UnityEngine;
using T = GravitasToolkit.Features.NewColony.Ui.NcText;

namespace GravitasToolkit.Features.NewColony.Ui
{
    /// <summary>
    /// The Space sheet (toolbar star button, Spaced Out with the sun feature on): the star on the centre hex, then the
    /// sky events and when they start. Edits a draft; OK applies it as one undo step. The rows below the star are off
    /// while there is no star.
    /// </summary>
    internal sealed class NcSpace
    {
        /// <summary>The star's factor on light and radiation, as the starmap shows them: icon, "×1.25", icon, "×1.25".</summary>
        private static void StarFactorNote(RectTransform tile, float width, float y, float factor)
        {
            string text = string.Format(SpaceText.StarFactorFormat, factor.ToString("0.##"));
            const float icon = 14f;
            const float gap = 3f;
            const float between = 10f;
            float textWidth = Mathf.Max(24f, text.Length * 6.5f);
            float x = (width - 2f * (icon + gap + textWidth) - between) / 2f;
            foreach (Sprite sprite in new[] { NcArt.Sunlight, NcArt.Radiation })
            {
                UiKit.Icon(tile, "Icon", sprite, Color.white, x, y + 2f, icon);
                NcUi.Label(tile, text, x + icon + gap, y, textWidth, 18f, 11, UiPalette.Soft, false, TextAlignmentOptions.Left);
                x += icon + gap + textWidth + between;
            }
        }

        private const float Width = 600f;
        private const float LabelX = 2f;
        private const float ControlX = 160f;
        private const float RowH = 32f;

        private readonly NcWindow host;
        private ColonySetup draft;

        public NcSpace(NcWindow host)
        {
            this.host = host;
        }

        private UiSheet M => host.Modal;

        public bool IsOpen => draft != null && M.IsOpen;

        public ColonySetup Draft => draft;

        public void Open()
        {
            host.Popover.Close();
            draft = host.Setup.Clone();
            M.Open(SpaceText.Title, Width);
            Show();
        }

        public void Cancel()
        {
            draft = null;
            M.Close();
        }

        public void Apply()
        {
            ColonySetup result = draft;
            bool grew = SpaceRules.FitRadius(result);
            Cancel();
            if (host.Service.ToCode(result) != host.Service.ToCode(host.Setup))
            {
                host.Service.Refresh(result);
                host.Replace(SpaceText.StepSpace, result);
                if (grew)
                {
                    host.Message(SpaceText.RadiusRaised);
                }
            }
        }

        /// <summary>Picks a star (tests use it as the tiles do).</summary>
        public void SetStar(StarClass star)
        {
            draft.Space.Star = star;
            Show();
        }

        public void SetEclipses(int level)
        {
            draft.Space.Eclipses = Mathf.Clamp(level, 0, 3);
            Show();
        }

        public void SetFlares(int level)
        {
            draft.Space.Flares = Mathf.Clamp(level, 0, 3);
            Show();
        }

        public void SetHazardStart(int mode, int cycle)
        {
            draft.Space.HazardStart = Mathf.Clamp(mode, 0, 2);
            draft.Space.HazardCycle = Mathf.Max(1, cycle);
            Show();
        }

        private void Show()
        {
            M.Begin(SpaceText.Title, Width);
            M.Escape = Cancel;
            M.Outside = Cancel;
            RectTransform body = M.Body;
            float w = M.BodyWidth;
            SpaceSetup space = draft.Space;
            float y = 0f;
            NcUi.Caption(body, SpaceText.StarCaption, 2f, y, w);
            y += 20f;
            StarClass[] stars = { StarClass.None, StarClass.Red, StarClass.Yellow, StarClass.Blue };
            float tw = (w - 3f * 8f) / 4f;
            const float th = 112f;
            for (int i = 0; i < stars.Length; i++)
            {
                StarClass star = stars[i];
                bool none = star == StarClass.None;
                Sprite icon = none ? NcGlyphs.HexDashed : SpaceArt.Sun(star, 116);
                string tip = none ? (string)SpaceText.StarNoneTooltip : string.Format(SpaceText.StarTooltipFormat, SpaceArt.StarName(star), SpaceRules.StarFactor(star).ToString("0.##"));
                RectTransform tile = NcTiles.Tile(body, i * (tw + 8f), y, tw, th, icon, none ? new Color(1f, 1f, 1f, 0.35f) : Color.white, SpaceArt.StarName(star),
                    UiPalette.Text, space.Star == star, false, () => SetStar(star), null, tip, null, true, 56f);
                Transform label = tile.Find("Label");
                if (label != null)
                {
                    ((RectTransform)label).sizeDelta = new Vector2(tw - 8f, 20f);
                }
                if (none)
                {
                    NcUi.Label(tile, SpaceText.StarNoneNote, 4f, th - 24f, tw - 8f, 18f, 11, UiPalette.Soft, false, TextAlignmentOptions.Center);
                }
                else
                {
                    StarFactorNote(tile, tw, th - 24f, SpaceRules.StarFactor(star));
                }
            }
            y += th + 14f;
            bool off = !space.HasStar;
            string[] levels = { SpaceText.LevelOff, SpaceText.LevelCalm, SpaceText.LevelNormal, SpaceText.LevelWild };
            string[][] levelRows =
            {
                new[] { (string)SpaceText.LevelCalm, (string)SpaceText.CalmHelp },
                new[] { (string)SpaceText.LevelNormal, (string)SpaceText.NormalHelp },
                new[] { (string)SpaceText.LevelWild, (string)SpaceText.WildHelp },
            };
            Segments(body, ref y, w, SpaceText.Eclipses, levels, space.Eclipses, off, SetEclipses, SpaceText.EclipsesHelp + " " + SpaceText.LevelsHelp, levelRows);
            Segments(body, ref y, w, SpaceText.SolarFlares, levels, space.Flares, off, SetFlares, SpaceText.FlaresHelp + " " + SpaceText.LevelsHelp, levelRows);
            string[] starts = { SpaceText.StartAfterLaunch, SpaceText.StartAtOnce, SpaceText.StartAtCycle };
            string[][] startRows =
            {
                new[] { (string)SpaceText.StartAfterLaunch, (string)SpaceText.AfterLaunchHelp },
                new[] { (string)SpaceText.StartAtOnce, (string)SpaceText.AtOnceHelp },
                new[] { (string)SpaceText.StartAtCycle, (string)SpaceText.AtCycleHelp },
            };
            bool noEvents = off || (space.Eclipses == 0 && space.Flares == 0);
            UiSegments seg = Segments(body, ref y, w, SpaceText.EventsStart, starts, space.HazardStart, noEvents, v => SetHazardStart(v, space.HazardCycle),
                SpaceText.EventsStartHelp, startRows);
            if (space.HazardStart == 2 && !noEvents)
            {
                UiStepper.Create(body, ControlX + seg.Width + 10f, y - RowH + 5f, space.HazardCycle, v => draft.Space.HazardCycle = v, 1, 999);
            }
            if (SkyVariety.Offered)
            {
                SkyVarietyRow(body, ref y, w, off);
            }
            if (Wormholes.Offered)
            {
                WormholesRow(body, ref y, w, off);
            }
            M.FooterButton(T.Ok, UiButtonKind.Pink, Apply, false);
            M.FooterButton(T.Cancel, UiButtonKind.Blue, Cancel, false);
            M.Finish(y);
        }

        // ---- Sky variety (Features/Space/SkyVariety) ----------------------------------------------------

        public void SetSkyVariety(int variety)
        {
            draft.Space.SkyVariety = Mathf.Clamp(variety, SkyVariety.Vanilla, SkyVariety.Wild);
            Show();
        }

        private void SkyVarietyRow(RectTransform body, ref float y, float w, bool off)
        {
            string[] varieties = { SpaceFieldsText.VarietyVanilla, SpaceFieldsText.VarietyVaried, SpaceFieldsText.VarietyWild };
            string[][] rows =
            {
                new[] { (string)SpaceFieldsText.VarietyVanilla, (string)SpaceFieldsText.VanillaHelp },
                new[] { (string)SpaceFieldsText.VarietyVaried, (string)SpaceFieldsText.VariedHelp },
                new[] { (string)SpaceFieldsText.VarietyWild, (string)SpaceFieldsText.WildHelp },
            };
            Segments(body, ref y, w, SpaceFieldsText.SkyVariety, varieties, draft.Space.SkyVariety, off, SetSkyVariety, SpaceFieldsText.SkyVarietyHelp, rows);
        }

        // ---- Wormholes (Features/Space/Wormholes) ------------------------------------------------------

        public void SetWormholes(int pairs)
        {
            draft.Space.Wormholes = Mathf.Clamp(pairs, 0, 2);
            Show();
        }

        private void WormholesRow(RectTransform body, ref float y, float w, bool off)
        {
            string[] counts = { WormholeText.None, "1", "2" };
            string[][] rows =
            {
                new[] { (string)WormholeText.None, (string)WormholeText.NoneHelp },
                new[] { "1", (string)WormholeText.OneHelp },
                new[] { "2", (string)WormholeText.TwoHelp },
            };
            Segments(body, ref y, w, WormholeText.SheetRow, counts, draft.Space.Wormholes, off, SetWormholes, WormholeText.SheetHelp, rows);
        }

        private UiSegments Segments(RectTransform body, ref float y, float w, string label, string[] options, int selected, bool off, System.Action<int> changed,
            string intro, string[][] rows)
        {
            bool noStar = !draft.Space.HasStar;
            string help = noStar ? SpaceText.NeedsStar + " " + intro : intro;
            host.Popover.HelpButton(body, w - 22f, y + 6f, b => host.Popover.Toggle(b, help, rows));
            NcUi.Label(body, label, LabelX, y, 150f, RowH, 12, off ? UiPalette.Dim : UiPalette.Text, true);
            UiSegments seg = UiSegments.Create(body, ControlX, y + 4f, 24f, options, selected);
            seg.Changed = changed;
            if (off)
            {
                for (int k = 0; k < options.Length; k++)
                {
                    seg.SetDisabled(k, true);
                }
                if (noStar)
                {
                    UiKit.Tip(seg.gameObject, SpaceText.NeedsStar);
                }
                // The segments' own disabled look only dims the selected choice: fade the whole row.
                seg.gameObject.AddComponent<CanvasGroup>().alpha = 0.45f;
            }
            y += RowH;
            return seg;
        }
    }
}
