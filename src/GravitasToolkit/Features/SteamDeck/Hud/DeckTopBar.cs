using System.Collections.Generic;
using GravitasToolkit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.SteamDeck.Hud
{
    /// <summary>
    /// The bar across the top: the time and speed plate, the game's own meter row (moved in by <see cref="DeckHud"/>),
    /// the battery, the Screens button and the alerts plate. Values are read once a second and set only when they change.
    /// Touch: a speed sets it, the rest of the time plate pauses, Screens opens the screens' wheel, the alerts plate the
    /// alerts list.
    /// </summary>
    internal static class DeckTopBar
    {
        public const float Height = 40f;
        public const float MetersLeft = 293f;
        public const float PlatePad = 9f;
        private const float PlateTop = 4f;
        private const float PlateHeight = 32f;
        private const float RefreshSeconds = 1f;
        private const float BatterySeconds = 5f;
        /// <summary>Battery percentages shown in the warning and the alarm colour (not while charging).</summary>
        private const int BatteryWarn = 25;
        private const int BatteryBad = 10;

        private static RectTransform metersPlate;
        private static RectTransform batteryPlate;
        private static LocText cycle;
        private static Image dayFill;
        private static Image pauseInner;
        private static Image pauseIcon;
        private static readonly Image[] speedInner = new Image[3];
        private static readonly LocText[] speedText = new LocText[3];
        private static GlyphBadge viewBadge, speedBadge, screensBadge, alertsBadge;
        private static Image newsDot;
        private static Image alertsPlate;
        private static Image alertsEdge;
        private static RectTransform redChip, yellowChip;
        private static Image yellowChipFill;
        private static LocText redCount, yellowCount, latestRed, yellowMark;
        private static LocText batteryText;
        private static Image batteryFill, batteryOutline, batteryBolt;

        private static float nextRefresh, nextBattery;
        private static float metersRight = MetersLeft + 300f;
        private static int shownCycle = -1, shownSpeed = -1, shownRed = -1, shownYellow = -1;
        private static bool shownPaused, shownRedAlert, newsShown;
        private static string shownLatest;
        private static float flashUntil;

        /// <summary>Red alert names already seen in the alerts list: one not in it is new (bold, the plate flashes).</summary>
        private static readonly HashSet<string> seenRed = new HashSet<string>();
        private static readonly List<Notification> red = new List<Notification>();

        internal static void Build(RectTransform back, RectTransform front)
        {
            Image strip = UiKit.Image(DeckLook.Box(back, "Bar", 0f, 0f, 0f, Height), DeckLook.Bar);
            RectTransform srt = strip.rectTransform;
            srt.anchorMax = new Vector2(1f, 1f);
            srt.sizeDelta = new Vector2(0f, Height);
            metersPlate = DeckLook.Box(back, "MetersPlate", MetersLeft, PlateTop, 300f, PlateHeight);
            DeckLook.Plate(metersPlate, DeckLook.BarPlate);

            BuildTime(front);
            BuildBattery(front);
            BuildScreens(front);
            BuildAlerts(front);
            nextRefresh = 0f;
            nextBattery = 0f;
            shownCycle = shownSpeed = shownRed = shownYellow = -1;
            shownLatest = null;
        }

        private static RectTransform PlateAt(Transform parent, string name, float x, float w, bool right = false)
        {
            RectTransform rt = right ? DeckLook.BoxRight(parent, name, x, PlateTop, w, PlateHeight) : DeckLook.Box(parent, name, x, PlateTop, w, PlateHeight);
            DeckLook.Plate(rt, DeckLook.BarPlate);
            return rt;
        }

        private static void DividerAt(Transform plate, float x)
        {
            UiKit.Image(DeckLook.Box(plate, "Divider", x, 6f, 1f, 20f), DeckLook.Divider);
        }

        private static Button Hit(Transform parent, string name, float x, float y, float w, float h, System.Action click)
        {
            RectTransform rt = DeckLook.Box(parent, name, x, y, w, h);
            Image image = UiKit.Image(rt, new Color(0f, 0f, 0f, 0f), null, true);
            Button button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() =>
            {
                try
                {
                    click();
                }
                catch (System.Exception e)
                {
                    Log.WarnOnce("SteamDeck.BarClick." + name, e);
                }
            });
            return button;
        }

        // ---- Time and speed ----

        private static void BuildTime(Transform front)
        {
            RectTransform plate = PlateAt(front, "Time", 4f, 283f);
            Hit(plate, "PauseHit", 0f, -PlateTop, 101f, Height, TogglePause);
            DeckLook.Text(DeckLook.Box(plate, "CycleWord", 9f, 2f, 44f, 10f), "CYCLE", true, 10, DeckLook.Grey);
            cycle = DeckLook.Text(DeckLook.Box(plate, "Cycle", 9f, 10f, 44f, 20f), "", true, 18, Color.white, true);
            UiKit.Image(DeckLook.Box(plate, "DayTrack", 9f, 29f, 37f, 3f), UiPalette.Hex(0x4d5466));
            dayFill = UiKit.Image(DeckLook.Box(plate, "DayFill", 9f, 29f, 0f, 3f), DeckLook.Soft);
            viewBadge = DeckLook.Badge(plate, global::Action.TogglePause, 63f, 16f, false, true);
            DividerAt(plate, 82f);
            Hit(plate, "Pause", 101f, -PlateTop, 40f, Height, TogglePause);
            pauseInner = DeckLook.Plate(DeckLook.Box(plate, "PauseInner", 106f, 4f, 30f, 24f), DeckLook.SpeedOff);
            pauseIcon = UiKit.Image(DeckLook.Box(plate, "PauseIcon", 112.5f, 7.5f, 17f, 17f), Color.white,
                SpeedControlScreen.Instance != null && SpeedControlScreen.Instance.pauseIcon != null ? SpeedControlScreen.Instance.pauseIcon.sprite : null);
            pauseIcon.preserveAspect = true;
            string[] arrows = { "▶", "▶▶", "▶▶▶" };
            for (int i = 0; i < 3; i++)
            {
                int speed = i;
                float x = 141f + 36f * i;
                Hit(plate, "Speed" + (i + 1), x, -PlateTop, 36f, Height, () => SetSpeed(speed));
                speedInner[i] = DeckLook.Plate(DeckLook.Box(plate, "SpeedInner" + (i + 1), x + 2f, 4f, 32f, 24f), DeckLook.SpeedOff);
                speedText[i] = DeckLook.Text(DeckLook.Box(plate, "SpeedText" + (i + 1), x + 2f, 4f, 32f, 24f), arrows[i], false, 12,
                    new Color(223f / 255f, 226f / 255f, 234f / 255f, 0.6f), true, TextAlignmentOptions.Center);
                speedText[i].characterSpacing = -12f;
            }
            speedBadge = DeckLook.Badge(plate, global::Action.CycleSpeed, 266f, 16f, false, true);
        }

        private static void TogglePause()
        {
            SpeedControlScreen.Instance?.TogglePause();
        }

        private static void SetSpeed(int speed)
        {
            SpeedControlScreen screen = SpeedControlScreen.Instance;
            if (screen == null)
            {
                return;
            }
            screen.SetSpeed(speed);
            if (screen.IsPaused)
            {
                screen.Unpause();
            }
        }

        private static void RefreshTime()
        {
            GameClock clock = GameClock.Instance;
            SpeedControlScreen speeds = SpeedControlScreen.Instance;
            if (clock == null || speeds == null)
            {
                return;
            }
            int day = clock.GetCycle() + 1;
            if (day != shownCycle)
            {
                shownCycle = day;
                UiKit.SetText(cycle, GameUtil.GetFormattedInt(day));
            }
            dayFill.rectTransform.sizeDelta = new Vector2(37f * Mathf.Clamp01(clock.GetCurrentCycleAsPercentage()), 3f);
            bool paused = speeds.IsPaused;
            int speed = speeds.GetSpeed();
            if (paused == shownPaused && speed == shownSpeed)
            {
                return;
            }
            shownPaused = paused;
            shownSpeed = speed;
            dayFill.color = paused ? UiPalette.Hex(0x6d7385) : DeckLook.Soft;
            pauseInner.color = paused ? DeckLook.Magenta : DeckLook.SpeedOff;
            pauseIcon.color = new Color(1f, 1f, 1f, paused ? 1f : 0.85f);
            for (int i = 0; i < 3; i++)
            {
                bool current = i == speed;
                speedInner[i].color = current && !paused ? DeckLook.Magenta : current ? new Color(0f, 0f, 0f, 0f) : DeckLook.SpeedOff;
                speedText[i].color = current ? (paused ? DeckLook.Soft : Color.white) : new Color(223f / 255f, 226f / 255f, 234f / 255f, 0.6f);
            }
        }

        // ---- The game's meter row and the battery ----

        /// <summary>Called by <see cref="DeckHud"/> once the meter row is placed: the plate is sized to it.</summary>
        internal static void MetersRight(float right)
        {
            if (metersPlate == null)
            {
                return;
            }
            metersRight = right + PlatePad;
            metersPlate.sizeDelta = new Vector2(metersRight - MetersLeft, PlateHeight);
            if (batteryPlate != null)
            {
                batteryPlate.anchoredPosition = new Vector2(metersRight + 6f, -PlateTop);
            }
        }

        private static readonly float[] BoltShape = { 9.5f, 0.5f, 3f, 9f, 7.5f, 9f, 6f, 15.5f, 13f, 6.5f, 8.5f, 6.5f };

        /// <summary>A lightning bolt over the battery: charging.</summary>
        private static Sprite BoltSprite => UiGlyphs.Make("DeckBolt", p =>
        {
            p.Fill(BoltShape);
            p.Fill(new[] { BoltShape[10], BoltShape[11], BoltShape[8], BoltShape[9], BoltShape[6], BoltShape[7], BoltShape[4], BoltShape[5], BoltShape[2], BoltShape[3], BoltShape[0], BoltShape[1] });
        });

        private static void BuildBattery(Transform front)
        {
            batteryPlate = PlateAt(front, "Battery", metersRight + 6f, 72f);
            batteryOutline = UiKit.Image(DeckLook.Box(batteryPlate, "Outline", 9f, 10f, 20f, 12f), DeckLook.Grey2, UiGlyphs.Outline);
            batteryOutline.type = Image.Type.Sliced;
            UiKit.Image(DeckLook.Box(batteryPlate, "Tip", 29f, 13.5f, 2f, 5f), DeckLook.Grey2);
            batteryFill = UiKit.Image(DeckLook.Box(batteryPlate, "Fill", 12f, 13f, 0f, 6f), DeckLook.Grey2);
            batteryBolt = UiKit.Image(DeckLook.Box(batteryPlate, "Bolt", 14f, 8f, 10f, 16f), Color.white, BoltSprite);
            batteryBolt.enabled = false;
            batteryText = DeckLook.Text(DeckLook.Box(batteryPlate, "Level", 36f, 6f, 34f, 20f), "", true, 15, DeckLook.Grey2);
            batteryPlate.gameObject.SetActive(false);
            shownBattery = -2;
        }

        private static readonly string[] BatteryNames = { "BAT1", "BAT0" };
        /// <summary>Linux's battery folders: through Proton's Z: drive, or directly for the game's Linux build.</summary>
        private static readonly string[] PowerSupplyRoots = { @"Z:\sys\class\power_supply\", "/sys/class/power_supply/" };

        /// <summary>Test entry: a battery level (0 to 1) to show in place of the machine's, or null.</summary>
        internal static float? BatteryOverride { get; set; }

        internal static bool ChargingOverride { get; set; }

        private static int shownBattery = -2;
        private static bool shownCharging;

        /// <summary>
        /// The Deck's battery as Linux reports it, through Proton's Z: drive or directly for the game's Linux build (the
        /// game's Unity has no battery API); false when it cannot be read (not a Deck).
        /// </summary>
        private static bool ReadBattery(out float level, out bool charging)
        {
            if (BatteryOverride.HasValue)
            {
                level = BatteryOverride.Value;
                charging = ChargingOverride;
                return true;
            }
            return ReadLinuxBattery(out level, out charging);
        }

        private static bool ReadLinuxBattery(out float level, out bool charging)
        {
            level = 0f;
            charging = false;
            if (!SteamDeck.OnDeck)
            {
                return false;
            }
            foreach (string root in PowerSupplyRoots)
            {
                foreach (string name in BatteryNames)
                {
                    try
                    {
                        string dir = root + name + (root.EndsWith("/", System.StringComparison.Ordinal) ? "/" : @"\");
                        if (!System.IO.File.Exists(dir + "capacity")
                            || !float.TryParse(System.IO.File.ReadAllText(dir + "capacity").Trim(), System.Globalization.NumberStyles.Float,
                                System.Globalization.CultureInfo.InvariantCulture, out float percent))
                        {
                            continue;
                        }
                        level = Mathf.Clamp01(percent / 100f);
                        string state = System.IO.File.Exists(dir + "status") ? System.IO.File.ReadAllText(dir + "status").Trim() : string.Empty;
                        charging = state == "Charging" || state == "Full";
                        return true;
                    }
                    catch (System.Exception e)
                    {
                        Log.WarnOnce("SteamDeck.Battery", e);
                    }
                }
            }
            return false;
        }

        private static void RefreshBattery()
        {
            bool has = ReadBattery(out float level, out bool charging);
            int percent = has ? Mathf.RoundToInt(Mathf.Clamp01(level) * 100f) : -1;
            if (percent == shownBattery && charging == shownCharging)
            {
                return;
            }
            shownBattery = percent;
            shownCharging = charging;
            batteryPlate.gameObject.SetActive(has);
            if (!has)
            {
                return;
            }
            Color colour = charging ? DeckLook.Grey2 : percent <= BatteryBad ? DeckLook.Red : percent <= BatteryWarn ? DeckLook.Amber : DeckLook.Grey2;
            batteryOutline.color = colour;
            batteryFill.color = colour;
            batteryFill.rectTransform.sizeDelta = new Vector2(14f * percent / 100f, 6f);
            batteryFill.enabled = !charging;
            batteryBolt.enabled = charging;
            batteryText.color = colour;
            UiKit.SetText(batteryText, GameUtil.GetFormattedPercent(percent));
        }

        // ---- Screens ----

        private static void BuildScreens(Transform front)
        {
            RectTransform plate = PlateAt(front, "Screens", 247f, 81f, true);
            Hit(plate, "Open", 0f, -PlateTop, 81f, Height, OpenScreensWheel);
            screensBadge = DeckLook.Badge(plate, global::Action.ManageSkills, 17f, 16f, true, true);
            DividerAt(plate, 34f);
            for (int i = 0; i < 9; i++)
            {
                UiKit.Image(DeckLook.Box(plate, "Grid" + i, 47f + 8f * (i % 3), 6f + 8f * (i / 3), 5f, 5f), DeckLook.Soft);
            }
            newsDot = UiKit.Image(DeckLook.Box(plate, "News", 71f, -4f, 14f, 14f), Color.white, UiGlyphs.Dot);
            newsDot.enabled = false;
        }

        private static void OpenScreensWheel()
        {
            if (DeckInput.Mode == null)
            {
                IDeckMode wheel = DeckWheels.ForButton(global::Action.ManageSkills, tapped: true);
                if (wheel != null)
                {
                    DeckInput.Open(wheel);
                }
            }
        }

        private static void RefreshNews()
        {
            bool news = false;
            NotificationManager manager = NotificationManager.Instance;
            ManagementMenuNotificationDisplayer displayer = manager != null ? manager.GetComponent<ManagementMenuNotificationDisplayer>() : null;
            if (displayer != null && displayer.displayedManagementMenuNotifications != null)
            {
                news = displayer.displayedManagementMenuNotifications.Count > 0;
            }
            if (news != newsShown)
            {
                newsShown = news;
                newsDot.enabled = news;
            }
        }

        // ---- Alerts ----

        private static void BuildAlerts(Transform front)
        {
            RectTransform plate = DeckLook.BoxRight(front, "Alerts", 8f, PlateTop, 233f, PlateHeight);
            alertsPlate = DeckLook.Plate(plate, DeckLook.BarPlate);
            alertsEdge = UiKit.Image(UiKit.Fill(plate, "Edge"), new Color(0f, 0f, 0f, 0f), UiGlyphs.Outline);
            alertsEdge.type = Image.Type.Sliced;
            Hit(plate, "Open", 0f, -PlateTop, 233f, Height, DeckAlerts.Toggle);
            alertsBadge = DeckLook.Badge(plate, global::Action.TogglePause, 17f, 16f, true, true);
            DividerAt(plate, 36f);
            redChip = Chip(plate, "Red", 52f, DeckLook.Red, out redCount, out _, out _);
            yellowChip = Chip(plate, "Yellow", 87f, DeckLook.Amber, out yellowCount, out yellowChipFill, out yellowMark);
            latestRed = DeckLook.Text(DeckLook.Box(plate, "Latest", 125f, 6f, 100f, 20f), "", false, 14, DeckLook.Grey, true);
            latestRed.overflowMode = TextOverflowModes.Ellipsis;
        }

        private static RectTransform Chip(Transform plate, string name, float x, Color colour, out LocText count, out Image fill, out LocText mark)
        {
            RectTransform chip = DeckLook.Box(plate, name, x, 8f, 34f, 16f);
            fill = UiKit.Image(DeckLook.Box(chip, "Fill", 0f, 0f, 16f, 16f), colour, UiGlyphs.Rounded);
            fill.type = Image.Type.Sliced;
            mark = DeckLook.Text(DeckLook.Box(chip, "Mark", 0f, 0f, 16f, 16f), "!", false, 12, DeckLook.BadgeFill, true, TextAlignmentOptions.Center);
            count = DeckLook.Text(DeckLook.Box(chip, "Count", 19f, -2f, 18f, 20f), "", true, 16, Color.white, true);
            return chip;
        }

        /// <summary>The red notifications (Bad, Duplicant threatening) and the yellow ones (minor), one per title as the game lists them.</summary>
        private static void CountAlerts(out int reds, out int yellows, out string latest)
        {
            reds = yellows = 0;
            latest = null;
            float latestTime = float.MinValue;
            red.Clear();
            NotificationScreen screen = NotificationScreen.Instance;
            if (screen == null)
            {
                return;
            }
            foreach (NotificationScreen.Entry entry in screen.entries)
            {
                if (entry.notifications.Count == 0)
                {
                    continue;
                }
                Notification first = entry.notifications[0];
                switch (first.Type)
                {
                    case NotificationType.Bad:
                    case NotificationType.DuplicantThreatening:
                        reds++;
                        red.Add(first);
                        if (first.Time > latestTime)
                        {
                            latestTime = first.Time;
                            latest = first.titleText;
                        }
                        break;
                    case NotificationType.BadMinor:
                        yellows++;
                        break;
                }
            }
        }

        /// <summary>The red alerts are being looked at (the alerts list opened): none of them is new any more.</summary>
        internal static void MarkSeen()
        {
            foreach (Notification n in red)
            {
                seenRed.Add(n.titleText);
            }
            shownLatest = null;
            flashUntil = 0f;
        }

        private static void RefreshAlerts()
        {
            CountAlerts(out int reds, out int yellows, out string latest);
            bool anyNew = false;
            foreach (Notification n in red)
            {
                if (!seenRed.Contains(n.titleText))
                {
                    anyNew = true;
                    break;
                }
            }
            seenRed.RemoveWhere(title => !red.Exists(n => n.titleText == title));
            WorldContainer world = ClusterManager.Instance != null ? ClusterManager.Instance.activeWorld : null;
            bool redAlert = world != null && world.AlertManager != null && world.AlertManager.IsRedAlertToggledOn();
            if (reds != shownRed)
            {
                if (reds > shownRed && shownRed >= 0 && anyNew)
                {
                    flashUntil = Time.unscaledTime + 1.35f;
                }
                shownRed = reds;
                UiKit.SetText(redCount, reds.ToString());
            }
            if (yellows != shownYellow)
            {
                shownYellow = yellows;
                UiKit.SetText(yellowCount, yellows.ToString());
            }
            redChip.gameObject.SetActive(reds > 0 || redAlert);
            yellowChip.anchoredPosition = new Vector2(reds > 0 || redAlert ? 87f : 52f, -8f);
            // Without a red alert the yellow chip is drawn as an outline: nothing urgent.
            bool quiet = reds == 0;
            yellowChipFill.sprite = quiet ? UiGlyphs.Outline : UiGlyphs.Rounded;
            yellowMark.color = quiet ? DeckLook.Amber : DeckLook.BadgeFill;
            yellowCount.color = quiet ? DeckLook.Grey2 : Color.white;
            string text = latest ?? string.Empty;
            if (text != shownLatest || redAlert != shownRedAlert)
            {
                shownLatest = text;
                shownRedAlert = redAlert;
                UiKit.SetText(latestRed, text);
            }
            latestRed.fontStyle = anyNew ? FontStyles.Bold : FontStyles.Normal;
            latestRed.color = redAlert ? Color.white : anyNew ? UiPalette.Hex(0xff8a78) : DeckLook.Grey;
            Color plate = DeckLook.BarPlate;
            Color edge = new Color(0f, 0f, 0f, 0f);
            if (redAlert)
            {
                plate = DeckLook.RedAlertFill;
                edge = new Color(1f, 140f / 255f, 120f / 255f, 0.6f);
            }
            else if (reds > 0)
            {
                plate = DeckLook.Warm;
                edge = new Color(1f, 200f / 255f, 74f / 255f, 0.45f);
            }
            alertsPlate.color = plate;
            alertsEdge.color = edge;
        }

        private static void Flash()
        {
            if (flashUntil <= Time.unscaledTime)
            {
                return;
            }
            float phase = Mathf.PingPong((flashUntil - Time.unscaledTime) / 0.225f, 1f);
            alertsPlate.color = Color.Lerp(DeckLook.Warm, new Color(220f / 255f, 60f / 255f, 50f / 255f, 0.95f), phase);
        }

        // ---- Each frame ----

        public static void Tick()
        {
            if (cycle == null)
            {
                return;
            }
            float now = Time.unscaledTime;
            if (now >= nextRefresh)
            {
                nextRefresh = now + RefreshSeconds;
                RefreshAlerts();
                RefreshNews();
            }
            RefreshTime();
            Flash();
            if (now >= nextBattery)
            {
                nextBattery = now + BatterySeconds;
                RefreshBattery();
            }
        }

        /// <summary>A button the bar names was pressed: its badge swells.</summary>
        public static void Pressed(global::Action action)
        {
            foreach (GlyphBadge badge in new[] { viewBadge, speedBadge, screensBadge, alertsBadge })
            {
                if (badge != null && badge.Action == action)
                {
                    badge.Pressed();
                }
            }
        }

        public static void Forget()
        {
            metersPlate = batteryPlate = null;
            cycle = null;
            viewBadge = speedBadge = screensBadge = alertsBadge = null;
            red.Clear();
        }
    }
}
