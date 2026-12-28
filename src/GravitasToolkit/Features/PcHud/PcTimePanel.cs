using System;
using System.Collections.Generic;
using GravitasToolkit.Features.PerfMonitor;
using OniKit.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Top-left: the time panel (mock "timePanel"). The game's asteroid clock with the cycle, the four speed buttons
    /// (pause lit amber, the running speed lit in the accent) and PAUSED, the small buttons of the game's row under the
    /// colony name (red alert, sandbox, the supply closet, and what mods put there, e.g. the achievement tracker) with one for
    /// the game's diagnostics window, the
    /// colony meters on one line (every active entry of the game's meter row, so a mod's meter joins in), and, when the
    /// performance monitor and the real-time clock are on, the frame rate and the time in the corner. No colony name.
    /// The panel hugs what is present.
    /// Replaces: the asteroid clock panel, the top-left control panel (meters, speed buttons, the secondary row, the
    /// colony name). They are shrunk, so they keep updating and the mirrors read them.
    /// </summary>
    internal sealed class PcTimePanel : PcPart
    {
        private const float X = PcLayout.Margin, Y = PcLayout.Margin, H = 118f;
        private const float RefreshSeconds = 0.25f;
        private const float CornerLine = 21f;

        private RectTransform panel;
        private readonly PcButton[] speed = new PcButton[4];
        private readonly Image[] speedIcons = new Image[4];
        private Image[] speedBacks = new Image[4];
        private LocText pausedLabel;
        private LocText cycleNumber;
        private LocText cycleShade;
        private readonly List<Corner> corners = new List<Corner>();
        private readonly List<PcButton> small = new List<PcButton>();
        /// <summary>The game's sign for a building's status (a pulse): its diagnostics window has none of its own.</summary>
        private const string DiagnosticsIcon = "icon_display_screen_status_old";

        private PcButton diagnostics;
        private RectTransform meterRow;
        private readonly List<Meter> meters = new List<Meter>();
        private readonly List<Transform> smallButtons = new List<Transform>();
        private int structure = -1;
        private float nextRefresh;
        private int shownCycle = -1;
        private int lastSpeed = -1;
        private bool lastPaused;

        private sealed class Meter
        {
            public Transform Game;
            public LocText[] Texts;
            public LocText Value;
            public LocText Unit;
        }

        /// <summary>One line at the right: the mod's entry in the game's meters (frame rate, clock) and ours for it.</summary>
        private sealed class Corner
        {
            public LocText Game;
            public LocText Text;
        }

        public override string Name => "TimePanel";

        public override void HideGameParts(Action<Component> hide)
        {
            TopLeftControlScreen top = TopLeftControlScreen.Instance;
            hide(top);
            // The "development build" line in the corner the panel now covers.
            hide(GameScreenManager.Instance.ssOverlayCanvas.transform.Find("BuildWatermark"));
            Transform left = top.transform.parent;
            if (left != null)
            {
                foreach (Transform child in left)
                {
                    if (child.name.StartsWith("AsteroidClockPanel", StringComparison.Ordinal))
                    {
                        hide(child);
                    }
                }
            }
        }

        public override void Build(RectTransform root)
        {
            PcTheme t = PcKit.T;
            structure = Structure();
            Transform clockPanel = ClockPanel();
            // Width: clock, speed group, PAUSED, small buttons, then the corner readout if any.
            smallButtons.Clear();
            CollectSmallButtons(smallButtons);
            List<MeterEntry> entries = CornerEntries();
            float buttonsX = 518f;
            // The colony's diagnostics come last: the game has them in a list of its own, whose place the column takes.
            float buttonsRight = buttonsX + (smallButtons.Count + 1) * 52f;
            float width = Mathf.Max(712f, buttonsRight + (entries.Count > 0 ? 110f : 18f));
            panel = PcKit.Panel(root, "TimePanel", X, Y, width, H);
            // The game's asteroid clock, copied with its own rotation behaviour; the cycle written over it.
            BuildClock(panel, clockPanel);
            // White in every theme, with a dark copy under it: it is written over the game's asteroid art, not the panel.
            // (A TMP outline would change the font's shared material for the whole game; Shadow does not touch TMP meshes.)
            Color under = new Color(0f, 0f, 0f, 0.75f);
            PcKit.Label(panel, "CycleWordShade", PcHudText.CycleWord, 13.5f, 35.5f, 96f, 26f, 22f, under, false, true, TextAlignmentOptions.Center);
            cycleShade = PcKit.Label(panel, "CycleShade", string.Empty, 13.5f, 57.5f, 96f, 26f, 22f, under, false, true, TextAlignmentOptions.Center);
            PcKit.Label(panel, "CycleWord", PcHudText.CycleWord, 12f, 34f, 96f, 26f, 22f, Color.white, false, true, TextAlignmentOptions.Center);
            cycleNumber = PcKit.Label(panel, "Cycle", string.Empty, 12f, 56f, 96f, 26f, 22f, Color.white, false, true, TextAlignmentOptions.Center);
            cycleNumber.overflowMode = TextOverflowModes.Overflow;
            // Speeds: one pill of four.
            bool square = t.Inset.a > 0f;
            RectTransform back = square ? PcKit.Rect(panel, "SpeedBack", 126f, 16f, 4f * 64f - 4f, 44f) : PcKit.Rect(panel, "SpeedBack", 122f, 12f, 4f * 64f + 4f, 52f);
            UiKit.Image(back, square ? t.Inset : PcTheme.A(t.Shade, 0.28f), square ? PcShapes.Fill(t.RadiusS, 0f) : PcShapes.Pill);
            Sprite[] glyphs = { PcGlyphs.Pause, PcGlyphs.Play1, PcGlyphs.Play2, PcGlyphs.Play3 };
            float[] glyphW = { 24f, 26f, 34f, 44f };
            SpeedControlScreen sc = SpeedControlScreen.Instance;
            GameObject[] gameButtons = sc != null
                ? new[] { FindChild(sc.transform, "PauseButton"), sc.speedButtonWidget_slow, sc.speedButtonWidget_medium, sc.speedButtonWidget_fast }
                : new GameObject[4];
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                RectTransform b = PcKit.Rect(panel, "Speed" + i, 126f + i * 64f, 16f, 60f, 44f);
                speedBacks[i] = UiKit.Image(b, Color.clear, square ? PcShapes.Fill(t.RadiusS, 0f) : PcShapes.Pill, true);
                speedIcons[i] = PcKit.Icon(b, "Glyph", glyphs[i], (60f - glyphW[i]) / 2f, (44f - glyphW[i]) / 2f, glyphW[i], glyphW[i], t.T2);
                PcButton button = b.gameObject.AddComponent<PcButton>();
                button.Plain = true;
                button.Clicked = () => OnSpeed(index);
                speed[i] = button;
                if (gameButtons[i] != null && gameButtons[i].TryGetComponent(out ToolTip gameTip))
                {
                    PcMirror.Tip(b.gameObject, gameTip);
                }
            }
            if (square)
            {
                PcKit.PieceFrame(back);
            }
            pausedLabel = PcKit.Strong(panel, "Paused", PcHudText.Paused, 398f, 26f, 110f, 20f, 15f, 17f, t.Att);
            // The game row's small buttons (red alert, sandbox, supply closet, a mod's).
            small.Clear();
            for (int i = 0; i < smallButtons.Count; i++)
            {
                Transform game = smallButtons[i];
                PcButton b = PcKit.Button(panel, "Small" + i, buttonsX + i * 52f, 14f, 48f, 48f, PcMirror.SpriteOf(game), 24f, null, null,
                    () => PcMirror.Press(game.gameObject));
                // The game's small icons are white glyphs: drawn in the theme's text colour.
                b.IconTint = PcTheme.A(t.T1, 0.9f);
                b.On = IsOn(game);
                Inset(b, t);
                b.Refresh();
                small.Add(b);
                if (game.TryGetComponent(out ToolTip gameTip))
                {
                    PcMirror.Tip(b.gameObject, gameTip);
                }
            }
            diagnostics = PcKit.Button(panel, "Diagnostics", buttonsX + smallButtons.Count * 52f, 14f, 48f, 48f, Assets.GetSprite(DiagnosticsIcon), 24f, null,
                STRINGS.UI.DIAGNOSTICS_SCREEN.TITLE, () => AllDiagnosticsScreen.Instance.Show(!AllDiagnosticsScreen.Instance.IsScreenActive()));
            Inset(diagnostics, t);
            BuildCorner(entries, width);
            // Meters on one line under the speeds.
            meterRow = PcKit.Rect(panel, "Meters", 128f, 72f, width - 140f, 36f);
            BuildMeters();
            PcLayout.TimeRight = X + width;
            nextRefresh = 0f;
            lastSpeed = -1;
            shownCycle = -1;
            Refresh();
        }

        private static void Inset(PcButton button, PcTheme t)
        {
            if (t.Inset.a > 0f)
            {
                button.RestColour = t.Inset;
                PcKit.PieceFrame((RectTransform)button.transform);
                button.Refresh();
            }
        }

        private void BuildCorner(List<MeterEntry> entries, float width)
        {
            PcTheme t = PcKit.T;
            corners.Clear();
            for (int i = 0; i < entries.Count; i++)
            {
                GameObject game = entries[i].gameObject;
                RectTransform line = PcKit.Rect(panel, "Corner " + game.name, width - 100f, 11f + i * CornerLine, 90f, CornerLine);
                PcButton press = line.gameObject.AddComponent<PcButton>();
                press.Back = UiKit.Image(line, Color.clear, PcShapes.Fill(5f, 0f), true);
                press.Plain = true;
                press.Silent = true;
                if (game.TryGetComponent(out IPointerClickHandler _))
                {
                    press.Clicked = () => PcMirror.Press(game);
                }
                else
                {
                    press.HoverColour = Color.clear;
                }
                PcMirror.Tip(line.gameObject, game.GetComponent<ToolTip>());
                LocText label = PcKit.Strong(line, "Text", string.Empty, 0f, 0f, 84f, CornerLine, 14f, 16f, t.Headings ? t.T0 : t.T3, TextAlignmentOptions.Right);
                label.overflowMode = TextOverflowModes.Overflow;
                corners.Add(new Corner { Game = game.GetComponentInChildren<LocText>(false), Text = label });
            }
        }

        /// <summary>A button of the game's row that shows something on: the last state of the game's switches (sandbox, red alert), the achievements window.</summary>
        private static bool IsOn(Transform game)
        {
            if (game.TryGetComponent(out MultiToggle many))
            {
                return many.states != null && many.states.Length > 1 && many.CurrentState == many.states.Length - 1;
            }
            return game.TryGetComponent(out KToggle toggle) && toggle.isOn || AchievementTracker.IsOpenButton(game.gameObject);
        }

        private static GameObject FindChild(Transform parent, string name)
        {
            Transform t = parent.Find(name);
            return t != null ? t.gameObject : null;
        }

        private static Transform ClockPanel()
        {
            Transform left = TopLeftControlScreen.Instance.transform.parent;
            if (left == null)
            {
                return null;
            }
            foreach (Transform child in left)
            {
                if (child.name.StartsWith("AsteroidClockPanel", StringComparison.Ordinal))
                {
                    return child;
                }
            }
            return null;
        }

        private static void BuildClock(RectTransform panel, Transform clockPanel)
        {
            RectTransform holder = PcKit.Rect(panel, "Clock", 12f, 12f, 96f, 96f);
            Transform gameClock = clockPanel != null ? clockPanel.Find("AsteroidClock") : null;
            if (gameClock != null)
            {
                GameObject copy = UnityEngine.Object.Instantiate(gameClock.gameObject, holder, false);
                copy.name = "AsteroidClock";
                // The milestone effect is a kanim: not copied (it plays only at milestones and needs the game's own panel).
                Transform effect = copy.transform.Find("MilestoneEffect");
                if (effect != null)
                {
                    UnityEngine.Object.DestroyImmediate(effect.gameObject);
                }
                RectTransform rt = (RectTransform)copy.transform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.localScale = Vector3.one * (96f / Mathf.Max(1f, rt.rect.width));
                foreach (Graphic g in copy.GetComponentsInChildren<Graphic>(true))
                {
                    g.raycastTarget = false;
                }
            }
            else
            {
                UiKit.Image(holder, PcKit.T.PanelBase, PcGlyphs.Disc);
            }
            // The clock's tooltip is the game's (colony, cycles, play time).
            if (clockPanel != null && clockPanel.TryGetComponent(out ToolTip tip))
            {
                UiKit.Image(PcKit.Rect(panel, "ClockHit", 12f, 12f, 96f, 96f), Color.clear, null, true);
                PcMirror.Tip(panel.Find("ClockHit").gameObject, tip);
            }
        }

        private static void CollectSmallButtons(List<Transform> into)
        {
            RectTransform row = TopLeftControlScreen.Instance.secondaryRow;
            if (row == null)
            {
                return;
            }
            foreach (Transform child in row)
            {
                if (child.gameObject.activeSelf && child.GetComponent<SpeedControlScreen>() == null)
                {
                    into.Add(child);
                }
            }
        }

        /// <summary>The meter row's entries other than the corner ones (frame rate, clock), active or not.</summary>
        private static void CollectMeters(List<Transform> into)
        {
            MeterScreen screen = MeterScreen.Instance;
            if (screen == null)
            {
                return;
            }
            foreach (Transform child in screen.transform)
            {
                if (child.GetComponent<MeterGroup>() != null)
                {
                    foreach (Transform inner in child)
                    {
                        if (!IsCorner(inner))
                        {
                            into.Add(inner);
                        }
                    }
                }
                else if (child.GetComponentInChildren<LocText>(true) != null)
                {
                    into.Add(child);
                }
            }
        }

        private static bool IsCorner(Transform t) => t.GetComponent<PerfMeter>() != null || t.GetComponent<ClockMeter>() != null;

        /// <summary>The mod's own meters for the frame rate and the clock, when they are there.</summary>
        private static List<MeterEntry> CornerEntries()
        {
            List<MeterEntry> entries = new List<MeterEntry>();
            if (MeterScreen.Instance != null)
            {
                foreach (MeterEntry entry in MeterScreen.Instance.GetComponentsInChildren<MeterEntry>(false))
                {
                    if (IsCorner(entry.transform) && entry.GetComponentInChildren<LocText>(false) != null)
                    {
                        entries.Add(entry);
                    }
                }
            }
            return entries;
        }

        private readonly List<Transform> scratch = new List<Transform>();

        /// <summary>A number that changes when the game's rows gain or lose an entry (the panel is rebuilt then).</summary>
        private int Structure()
        {
            int n = 0;
            scratch.Clear();
            CollectMeters(scratch);
            foreach (Transform t in scratch)
            {
                n = n * 31 + (t.gameObject.activeSelf ? 1 : 2);
            }
            scratch.Clear();
            CollectSmallButtons(scratch);
            n = n * 31 + scratch.Count;
            foreach (Transform t in scratch)
            {
                n = n * 31 + t.GetSiblingIndex();
            }
            MeterScreen screen = MeterScreen.Instance;
            if (screen != null)
            {
                foreach (MeterEntry entry in screen.GetComponentsInChildren<MeterEntry>(false))
                {
                    n = n * 31 + (IsCorner(entry.transform) ? 7 : 3);
                }
            }
            scratch.Clear();
            return n;
        }

        private void BuildMeters()
        {
            PcTheme t = PcKit.T;
            meters.Clear();
            scratch.Clear();
            CollectMeters(scratch);
            float x = 0f;
            foreach (Transform game in scratch)
            {
                if (!game.gameObject.activeSelf)
                {
                    continue;
                }
                RectTransform item = PcKit.Rect(meterRow, game.name, x, 0f, 160f, 36f);
                Sprite icon = PcMirror.SpriteOf(game);
                PcKit.Icon(item, "Icon", icon, 0f, 4f, 28f, 28f, PcTheme.A(t.T1, 0.9f));
                LocText value = PcKit.Strong(item, "Value", string.Empty, 35f, 4f, 100f, 30f, 24f, 24f, t.T1);
                value.overflowMode = TextOverflowModes.Overflow;
                LocText unit = PcKit.Label(item, "Unit", string.Empty, 35f, t.Headings ? 9f : 10f, 60f, 22f, t.Headings ? 17f : 16f, t.Headings ? t.T0 : t.T3, false, t.Headings);
                unit.overflowMode = TextOverflowModes.Overflow;
                Meter meter = new Meter
                {
                    Game = game,
                    Texts = game.GetComponentsInChildren<LocText>(true),
                    Value = value,
                    Unit = unit,
                };
                meters.Add(meter);
                UiKit.Image(item, Color.clear, null, true);
                if (game.TryGetComponent(out ToolTip tip))
                {
                    PcMirror.Tip(item.gameObject, tip);
                }
                PcButton press = item.gameObject.AddComponent<PcButton>();
                press.Plain = true;
                press.Clicked = () => PcMirror.Press(game.gameObject);
                x += 160f;
            }
            scratch.Clear();
            LayoutMeters();
        }

        /// <summary>Sets each meter's text (number large, its unit small) and packs them with 26 units between.</summary>
        private void LayoutMeters()
        {
            float x = 0f;
            foreach (Meter m in meters)
            {
                string all = string.Empty;
                foreach (LocText text in m.Texts)
                {
                    if (text != null && text.gameObject.activeInHierarchy)
                    {
                        all += text.text;
                    }
                }
                Split(all, out string number, out string unit);
                UiKit.SetText(m.Value, number);
                UiKit.SetText(m.Unit, unit);
                float vw = PcKit.Width(m.Value, number);
                RectTransform unitRt = (RectTransform)m.Unit.transform;
                unitRt.anchoredPosition = new Vector2(35f + vw + 4f, unitRt.anchoredPosition.y);
                float uw = string.IsNullOrEmpty(unit) ? 0f : PcKit.Width(m.Unit, unit) + 4f;
                float w = 35f + vw + uw;
                RectTransform item = (RectTransform)m.Value.transform.parent;
                item.anchoredPosition = new Vector2(x, 0f);
                item.sizeDelta = new Vector2(w, 36f);
                x += w + 26f;
            }
        }

        /// <summary>"18,571 kcal" -> "18,571" + "kcal"; "3/3" -> "3" + "/3"; "5%" -> "5" + "%".</summary>
        private static void Split(string text, out string number, out string unit)
        {
            text = (text ?? string.Empty).Trim();
            int i = 0;
            while (i < text.Length && (char.IsDigit(text[i]) || text[i] == ',' || text[i] == '.' || text[i] == '-' || text[i] == '−' || text[i] == '\u00a0' && i > 0 && i + 1 < text.Length && char.IsDigit(text[i + 1])))
            {
                i++;
            }
            if (i == 0)
            {
                number = text;
                unit = string.Empty;
                return;
            }
            number = text.Substring(0, i);
            unit = text.Substring(i).Trim();
        }

        private void OnSpeed(int index)
        {
            SpeedControlScreen sc = SpeedControlScreen.Instance;
            if (sc == null)
            {
                return;
            }
            if (index == 0)
            {
                sc.TogglePause();
                return;
            }
            sc.SetSpeed(index - 1);
            if (sc.IsPaused)
            {
                sc.Unpause();
            }
        }

        public override void Tick()
        {
            if (panel == null || Time.unscaledTime < nextRefresh)
            {
                return;
            }
            nextRefresh = Time.unscaledTime + RefreshSeconds;
            if (Structure() != structure)
            {
                PcHudLayer.RebuildSoon();
                return;
            }
            Refresh();
        }

        private void Refresh()
        {
            PcTheme t = PcKit.T;
            SpeedControlScreen sc = SpeedControlScreen.Instance;
            bool paused = sc != null && sc.IsPaused;
            int current = sc != null ? sc.GetSpeed() : 0;
            if (paused != lastPaused || current != lastSpeed)
            {
                lastPaused = paused;
                lastSpeed = current;
                for (int i = 0; i < 4; i++)
                {
                    bool pauseLit = i == 0 && paused;
                    bool speedLit = i > 0 && !paused && current == i - 1;
                    speedBacks[i].color = pauseLit ? t.PauseOn : speedLit ? t.SpeedOn : Color.clear;
                    speedIcons[i].color = pauseLit ? t.PauseText : speedLit ? t.SpeedText : t.T2;
                }
                pausedLabel.gameObject.SetActive(paused);
            }
            if (GameClock.Instance != null)
            {
                int cycle = GameClock.Instance.GetCycle() + 1;
                if (cycle != shownCycle)
                {
                    shownCycle = cycle;
                    UiKit.SetText(cycleNumber, cycle.ToString());
                    UiKit.SetText(cycleShade, cycleNumber.text);
                }
            }
            foreach (Corner corner in corners)
            {
                if (corner.Game != null)
                {
                    UiKit.SetText(corner.Text, corner.Game.text);
                }
            }
            for (int i = 0; i < small.Count; i++)
            {
                if (smallButtons[i] != null)
                {
                    small[i].On = IsOn(smallButtons[i]);
                }
            }
            diagnostics.On = AllDiagnosticsScreen.Instance != null && AllDiagnosticsScreen.Instance.IsScreenActive();
            LayoutMeters();
        }

        public override void Forget()
        {
            panel = null;
            diagnostics = null;
            meters.Clear();
            smallButtons.Clear();
            corners.Clear();
            small.Clear();
            structure = -1;
        }
    }
}
