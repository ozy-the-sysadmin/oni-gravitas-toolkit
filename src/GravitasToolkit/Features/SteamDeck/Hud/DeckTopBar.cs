using System.Collections.Generic;
using GravitasToolkit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.SteamDeck.Hud
{
    /// <summary>
    /// The bar across the top: the time plate (the game's clock, the cycle, pause and speeds, View's key on the pause button), the game's own
    /// meter row (moved in by <see cref="DeckHud"/>),
    /// and the battery (the alerts are in <see cref="DeckColumn"/>, Screens is a corner tile, <see cref="DeckTiles"/>). Values
    /// are read once a second and set only when they change. Touch: a speed sets it, View pauses.
    /// </summary>
    internal static class DeckTopBar
    {
        /// <summary>Tall enough for a finger on the pause and speed buttons.</summary>
        public const float Height = 52f;
        /// <summary>A pause, speed or View button's slot, and the button drawn in it.</summary>
        private const float Slot = 46f;
        private const float ButtonWidth = 40f;
        private const float ButtonHeight = 32f;
        private const float ButtonIcon = 22f;
        private const float TimeWidth = TimeLeft + Slot * 4f + 4f;
        public const float MetersLeft = 4f + TimeWidth + 6f;
        /// <summary>The clock hangs below the bar: taller than the plates, as the game's own is.</summary>
        private const float ClockSize = 84f;

        /// <summary>Where the pause and speed buttons start, right of the clock.</summary>
        private const float TimeLeft = ClockSize + 6f;
        private const float ClockTop = -2f;
        /// <summary>The round window over the turning disc, as a share of the clock's width.</summary>
        private const float RoundWindow = 0.97f;
        public const float PlatePad = 9f;
        private const float PlateTop = 5f;
        private const float PlateHeight = 42f;
        /// <summary>The battery's parts were placed in a 32 px plate: lowered to stay centred.</summary>
        private const float BatteryDrop = (PlateHeight - 32f) / 2f;
        /// <summary>The bar's background is solid to this share of the screen's width, then fades out to the right edge.</summary>
        private const float FadeFrom = 0.6f;
        private const float BatterySeconds = 5f;
        /// <summary>Battery percentages shown in the warning and the alarm colour (not while charging).</summary>
        private const int BatteryWarn = 25;
        private const int BatteryBad = 10;

        private static RectTransform metersPlate;
        private static RectTransform batteryPlate;
        private static LocText cycle;
        private static RectTransform clockTurn;
        private static Image pauseInner;
        private static Image pauseIcon;
        private static readonly Image[] speedInner = new Image[3];
        private static readonly Image[] speedIcon = new Image[3];
        private static readonly Color SpeedIdle = new Color(223f / 255f, 226f / 255f, 234f / 255f, 0.6f);
        private static LocText batteryText;
        private static Image batteryFill, batteryOutline, batteryBolt;

        private static float nextBattery;
        private static float metersRight = MetersLeft + 300f;
        private static int shownCycle = -1, shownSpeed = -1;
        private static bool shownPaused;

        internal static void Build(RectTransform back, RectTransform front)
        {
            Image strip = UiKit.Image(DeckLook.Box(back, "Bar", 0f, 0f, 0f, Height), DeckLook.Bar, FadeRight);
            RectTransform srt = strip.rectTransform;
            srt.anchorMax = new Vector2(1f, 1f);
            srt.sizeDelta = new Vector2(0f, Height);
            metersPlate = DeckLook.Box(back, "MetersPlate", MetersLeft, PlateTop, 300f, PlateHeight);

            BuildTime(front);
            BuildBattery(front);
            BuildMenuMarker(front);
            nextBattery = 0f;
            shownCycle = shownSpeed = -1;
        }

        /// <summary>A group's box in the bar; no fill of its own, the bar's dark shade shows through.</summary>
        private static RectTransform PlateAt(Transform parent, string name, float x, float w, bool right = false)
        {
            return right ? DeckLook.BoxRight(parent, name, x, PlateTop, w, PlateHeight) : DeckLook.Box(parent, name, x, PlateTop, w, PlateHeight);
        }

        /// <summary>A touch area of the bar and what it does.</summary>
        private sealed class HitArea
        {
            public RectTransform Rect;
            public string Name;
            public System.Action Click;
            private float firedAt = -1f;

            /// <summary>Runs the action once per press: the pad's A and the button's own click may both report it.</summary>
            public void Fire()
            {
                float now = Time.unscaledTime;
                if (now - firedAt < 0.4f)
                {
                    return;
                }
                firedAt = now;
                try
                {
                    Click();
                }
                catch (System.Exception e)
                {
                    Log.WarnOnce("SteamDeck.BarClick." + Name, e);
                }
            }
        }

        private static readonly List<HitArea> hitAreas = new List<HitArea>();

        private static Button Hit(Transform parent, string name, float x, float y, float w, float h, System.Action click)
        {
            RectTransform rt = DeckLook.Box(parent, name, x, y, w, h);
            Image image = UiKit.Image(rt, new Color(0f, 0f, 0f, 0f), null, true);
            Button button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            HitArea area = new HitArea { Rect = rt, Name = name, Click = click };
            hitAreas.Add(area);
            button.onClick.AddListener(area.Fire);
            return button;
        }

        /// <summary>
        /// A press of the pad's A (the game's left click) with the cursor on one of the bar's buttons acts on it: the
        /// game's virtual input module does not hand such a press to the bar as a click. True when one was under it.
        /// </summary>
        internal static bool PressAt(Vector2 screen)
        {
            foreach (HitArea area in hitAreas)
            {
                if (area.Rect == null || !area.Rect.gameObject.activeInHierarchy)
                {
                    continue;
                }
                Canvas canvas = area.Rect.GetComponentInParent<Canvas>();
                Camera camera = canvas == null || canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.rootCanvas.worldCamera;
                if (RectTransformUtility.RectangleContainsScreenPoint(area.Rect, screen, camera))
                {
                    area.Fire();
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Top right, in the bar, styled like the corner tiles: a gear with the Deck's Menu button (three lines) as a smaller
        /// badge on its top-right corner; Menu or a tap opens the options (the pause menu).
        /// </summary>
        private static void BuildMenuMarker(Transform front)
        {
            const float width = 58f;
            const float gearSize = 36f;
            const float gearX = 6f;
            const float gearY = 4f;
            RectTransform plate = PlateAt(front, "Menu", 6f, width, true);
            Image gear = UiKit.Image(DeckLook.Box(plate, "Icon", gearX, gearY, gearSize, gearSize), Color.white,
                Assets.GetSprite("icon_gear") ?? Assets.GetSprite("iconSettings"));
            gear.preserveAspect = true;
            CornerKey(plate, "MenuKey", gearX + gearSize - 2f, gearY + 6f, MenuLines);
            // Alone in its corner: taps a little under or beside it count too.
            DeckLook.Reach((RectTransform)Hit(plate, "Open", 0f, 0f, width, PlateHeight, OpenPauseMenu).transform, 6f, 6f, 6f, 12f);
        }

        /// <summary>
        /// The Deck's Menu button: three lines, drawn on a texture near the size it is shown at, each line two texels on the
        /// texel grid (a larger texture shrunk without mipmaps shows the lines at unequal weights).
        /// </summary>
        private static Sprite MenuLines => UiGlyphs.Make("DeckMenuLines16", p =>
        {
            p.Box(3f, 3f, 13f, 5f);
            p.Box(3f, 7f, 13f, 9f);
            p.Box(3f, 11f, 13f, 13f);
        }, 16);

        /// <summary>A Deck button as a corner badge centred on (cx, cy): a dark key with the button's drawn sign.</summary>
        private static void CornerKey(RectTransform plate, string name, float cx, float cy, Sprite sign)
        {
            const float w = 20f, h = 16f;
            RectTransform key = DeckLook.Box(plate, name, cx - w / 2f, cy - h / 2f, w, h);
            DeckLook.Plate(key, DeckLook.BadgeFill);
            // One drawn sprite per sign, so its strokes scale alike (separate thin boxes round to unequal widths).
            Image image = UiKit.Image(DeckLook.Box(key, "Sign", 2f, 0f, 16f, 16f), Color.white, sign);
            image.preserveAspect = true;
        }

                /// <summary>The pause menu, as Escape opens it from the world (the game's own check that it may open now).</summary>
        private static void OpenPauseMenu()
        {
            RootMenu root = RootMenu.Instance;
            if (root != null && root.canTogglePauseScreen && PauseScreen.Instance != null && !PauseScreen.Instance.IsActive())
            {
                SelectTool.Instance?.Select(null);
                root.TogglePauseScreen();
            }
        }

                // ---- Time and speed ----

        private static void BuildTime(Transform front)
        {
            RectTransform plate = PlateAt(front, "Time", 4f, TimeWidth);
            // A soft disc of the bar's shade behind the clock, so the part hanging below the bar grows out of it.
            const float halo = 20f;
            UiKit.Image(DeckLook.Box(plate, "ClockShade", 2f - halo, ClockTop - halo, ClockSize + 2f * halo, ClockSize + 2f * halo), DeckLook.Bar, SoftDisc);
            RectTransform face = BuildClock(plate);
            // The cycle is written on the asteroid, as on the game's own clock, in the game's outlined lettering.
            float middle = ClockSize * 0.5f;
            LocText word = DeckLook.Text(DeckLook.Box(face, "CycleWord", 0f, middle - 15f, ClockSize, 11f), DeckText.CYCLE, true, 10, Color.white, true,
                TextAlignmentOptions.Center);
            cycle = DeckLook.Text(DeckLook.Box(face, "Cycle", 0f, middle - 5f, ClockSize, 22f), "", true, 21, Color.white, true, TextAlignmentOptions.Center);
            LocText gameDay = DateTime.Instance != null ? DateTime.Instance.day : null;
            if (gameDay != null && gameDay.font != null)
            {
                // A material belongs to its font's atlas: the font goes with it, or the glyphs come out as stray bars.
                foreach (LocText text in new[] { word, cycle })
                {
                    text.font = gameDay.font;
                    text.fontSharedMaterial = gameDay.fontSharedMaterial;
                }
            }
            Hit(plate, "Pause", TimeLeft, -PlateTop, Slot, Height, TogglePause);
            pauseInner = DeckLook.Plate(ButtonBox(plate, "PauseInner", TimeLeft), DeckLook.SpeedOff);
            SpeedControlScreen speeds = SpeedControlScreen.Instance;
            pauseIcon = SpeedIcon(plate, "PauseIcon", TimeLeft, speeds != null && speeds.pauseIcon != null ? speeds.pauseIcon.sprite : null);
            for (int i = 0; i < 3; i++)
            {
                int speed = i;
                float x = TimeLeft + Slot * (i + 1);
                Hit(plate, "Speed" + (i + 1), x, -PlateTop, Slot, Height, () => SetSpeed(speed));
                speedInner[i] = DeckLook.Plate(ButtonBox(plate, "SpeedInner" + (i + 1), x), DeckLook.SpeedOff);
                speedIcon[i] = SpeedIcon(plate, "SpeedIcon" + (i + 1), x, SpeedSprite(i + 1));
            }
            // View pauses: its key is a badge on the pause button's top-right corner, as on the corner tiles.
            float pauseRight = TimeLeft + (Slot + ButtonWidth) / 2f;
            CornerKey(plate, "ViewKey", pauseRight - 2f, (PlateHeight - ButtonHeight) / 2f + 2f, ViewSprite);
        }

        /// <summary>The button drawn in the slot starting at <paramref name="x"/>, centred in the plate.</summary>
        private static RectTransform ButtonBox(RectTransform plate, string name, float x)
        {
            return DeckLook.Box(plate, name, x + (Slot - ButtonWidth) / 2f, (PlateHeight - ButtonHeight) / 2f, ButtonWidth, ButtonHeight);
        }

        /// <summary>A strip solid to <see cref="FadeFrom"/> of its width, then fading out.</summary>
        private static Sprite FadeRight
        {
            get
            {
                if (fadeRight == null)
                {
                    const int width = 256;
                    Texture2D texture = new Texture2D(width, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                    for (int x = 0; x < width; x++)
                    {
                        float t = Mathf.InverseLerp(FadeFrom, 1f, (x + 0.5f) / width);
                        texture.SetPixel(x, 0, new Color(1f, 1f, 1f, 1f - Mathf.SmoothStep(0f, 1f, t)));
                    }
                    texture.Apply();
                    fadeRight = Sprite.Create(texture, new Rect(0f, 0f, width, 1f), new Vector2(0.5f, 0.5f));
                }
                return fadeRight;
            }
        }

        private static Sprite fadeRight;

        /// <summary>A white disc solid to <see cref="SoftDiscSolid"/> of its radius, then fading out to its edge.</summary>
        private static Sprite SoftDisc
        {
            get
            {
                if (softDisc == null)
                {
                    const int size = 128;
                    Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                    float centre = size / 2f;
                    for (int y = 0; y < size; y++)
                    {
                        for (int x = 0; x < size; x++)
                        {
                            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(centre, centre)) / centre;
                            float t = Mathf.InverseLerp(SoftDiscSolid, 1f, d);
                            texture.SetPixel(x, y, new Color(1f, 1f, 1f, 1f - Mathf.SmoothStep(0f, 1f, t)));
                        }
                    }
                    texture.Apply();
                    softDisc = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
                }
                return softDisc;
            }
        }

        private const float SoftDiscSolid = 0.8f;
        private static Sprite softDisc;

        /// <summary>The Deck's View button: two overlapping windows, on the texel grid at about the size shown (see MenuLines).</summary>
        private static Sprite ViewSprite => UiGlyphs.Make("DeckView16", p =>
        {
            // The back window's frame, two texels wide, where the front one does not cover it; the front window filled.
            p.Box(1f, 2f, 11f, 4f);
            p.Box(1f, 2f, 3f, 11f);
            p.Box(9f, 2f, 11f, 5f);
            p.Box(1f, 9f, 5f, 11f);
            p.Box(6f, 6f, 15f, 14f);
        }, 16);

        /// <summary>The game's speed or pause sprite, centred in the button of the slot starting at <paramref name="x"/>.</summary>
        private static Image SpeedIcon(RectTransform plate, string name, float x, Sprite sprite)
        {
            Image icon = UiKit.Image(DeckLook.Box(plate, name, x + (Slot - ButtonIcon) / 2f, (PlateHeight - ButtonIcon) / 2f, ButtonIcon, ButtonIcon),
                Color.white, sprite);
            icon.preserveAspect = true;
            return icon;
        }

        /// <summary>
        /// A speed's sign: 1, 2 or 3 filled triangles of one height and weight. The game's own three sprites differ (its
        /// fastest is drawn thinner), so they are drawn here alike.
        /// </summary>
        private static Sprite SpeedSprite(int count) => UiGlyphs.Make("DeckSpeedB" + count, p =>
        {
            const float low = 2f, high = 14f;
            float width = count == 1 ? 10f : 15f / count;
            float left = (16f - width * count) / 2f;
            for (int n = 0; n < count; n++)
            {
                float x = left + n * width;
                p.Triangle(x, low, x + width, 8f, x, high);
            }
        });

        /// <summary>
        /// The game's asteroid clock, larger and hanging below the bar: the day disc with the night's slice turns under the
        /// fixed marker, so day or night and the time within the day read at a glance. Its parts are the game's own images,
        /// placed from their layout settings (the game's clock may not be laid out yet): the marker straddles the top of
        /// the disc, so the disc is lowered by what sticks out above it. Returns the face, the disc's square.
        /// </summary>
        private static RectTransform BuildClock(RectTransform plate)
        {
            AsteroidClock game = Object.FindAnyObjectByType<AsteroidClock>();
            RectTransform whole = game != null ? (RectTransform)game.transform : null;
            Vector2 size = whole != null ? whole.sizeDelta : Vector2.zero;
            if (game == null || game.rotationTransform == null || size.x <= 0f || size.y <= 0f)
            {
                RectTransform plain = DeckLook.Box(plate, "Clock", 2f, ClockTop, ClockSize, ClockSize);
                clockTurn = UiKit.Fill(plain, "Turn");
                UiKit.Image(clockTurn, DeckLook.Soft, UiGlyphs.Dot);
                return plain;
            }
            float sx = ClockSize / size.x, sy = ClockSize / size.y;
            float above = 0f;
            foreach (Transform part in game.transform)
            {
                if (Shown(game, part, out _, out RectTransform rt))
                {
                    above = Mathf.Max(above, (Edges(rt, size).w - size.y) * sy);
                }
            }
            RectTransform face = DeckLook.Box(plate, "Clock", 2f, ClockTop + above, ClockSize, ClockSize);
            // The turning images sit in a round window that does not turn, a little inside the square they are drawn on: on
            // the Deck a turning square's edge draws as a thin diagonal line across the clock and the bar (its border pixels
            // are not quite clear), and the circle cuts every edge off whatever the angle.
            RectTransform round = UiKit.Fill(face, "Round");
            float inset = ClockSize * (1f - RoundWindow) / 2f;
            round.offsetMin = new Vector2(inset, inset);
            round.offsetMax = new Vector2(-inset, -inset);
            UiKit.Image(round, Color.white, UiGlyphs.Dot).gameObject.AddComponent<Mask>().showMaskGraphic = false;
            // Stretched over the face, pivot in the centre: the disc turns about its middle.
            clockTurn = UiKit.Fill(round, "Turn");
            clockTurn.offsetMin = new Vector2(-inset, -inset);
            clockTurn.offsetMax = new Vector2(inset, inset);
            clockTurn.pivot = new Vector2(0.5f, 0.5f);
            foreach (Transform part in game.rotationTransform)
            {
                if (part.TryGetComponent(out Image source) && source.sprite != null)
                {
                    Copy(source, UiKit.Image(UiKit.Fill(clockTurn, part.name), source.color, source.sprite));
                }
            }
            foreach (Transform part in game.transform)
            {
                if (Shown(game, part, out Image source, out RectTransform rt))
                {
                    Vector4 e = Edges(rt, size);
                    RectTransform box = DeckLook.Box(face, part.name, e.x * sx, (size.y - e.w) * sy, (e.z - e.x) * sx, (e.w - e.y) * sy);
                    Copy(source, UiKit.Image(box, source.color, source.sprite));
                }
            }
            return face;
        }

        /// <summary>A fixed part of the game's clock that is drawn: active, with an image (the turning disc excluded).</summary>
        private static bool Shown(AsteroidClock game, Transform part, out Image source, out RectTransform rt)
        {
            rt = part as RectTransform;
            source = null;
            return part != game.rotationTransform && part.gameObject.activeSelf && rt != null && part.TryGetComponent(out source)
                && source.sprite != null;
        }

        /// <summary>A child's left, bottom, right, top in its parent of <paramref name="parent"/> size, from its anchors and offsets.</summary>
        private static Vector4 Edges(RectTransform rt, Vector2 parent) => new Vector4(
            rt.anchorMin.x * parent.x + rt.offsetMin.x, rt.anchorMin.y * parent.y + rt.offsetMin.y,
            rt.anchorMax.x * parent.x + rt.offsetMax.x, rt.anchorMax.y * parent.y + rt.offsetMax.y);

        private static void Copy(Image from, Image to)
        {
            to.type = from.type;
            to.fillMethod = from.fillMethod;
            to.fillOrigin = from.fillOrigin;
            to.fillClockwise = from.fillClockwise;
            to.fillAmount = from.fillAmount;
            to.preserveAspect = true;
            to.raycastTarget = false;
            // An image that keeps its aspect is drawn against its pivot: centre it, the box staying where it is (the
            // marker's sprite is tall and narrow, and sat against its box's left edge).
            RectTransform rt = to.rectTransform;
            Vector2 centre = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition += Vector2.Scale(centre - rt.pivot, rt.sizeDelta);
            rt.pivot = centre;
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
            clockTurn.localRotation = Quaternion.Euler(0f, 0f, -360f * clock.GetCurrentCycleAsPercentage());
            bool paused = speeds.IsPaused;
            int speed = speeds.GetSpeed();
            if (paused == shownPaused && speed == shownSpeed)
            {
                return;
            }
            shownPaused = paused;
            shownSpeed = speed;
            pauseInner.color = paused ? DeckLook.Magenta : DeckLook.SpeedOff;
            pauseIcon.color = new Color(1f, 1f, 1f, paused ? 1f : 0.85f);
            for (int i = 0; i < 3; i++)
            {
                bool current = i == speed;
                speedInner[i].color = current && !paused ? DeckLook.Magenta : current ? new Color(0f, 0f, 0f, 0f) : DeckLook.SpeedOff;
                speedIcon[i].color = current ? (paused ? DeckLook.Soft : Color.white) : SpeedIdle;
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
            PlaceBattery();
        }

        /// <summary>
        /// The battery at the end of the meter plate, after the clock; the plate grows to hold it. The bolt's room before
        /// the battery is taken only while plugged in.
        /// </summary>
        private static void PlaceBattery()
        {
            bool shown = batteryPlate != null && batteryPlate.gameObject.activeSelf;
            if (batteryPlate != null)
            {
                batteryPlate.anchoredPosition = new Vector2(metersRight - PlatePad + BatteryGap - (shownCharging ? 0f : BoltRoom), -PlateTop);
            }
            float right = shown ? metersRight + BatteryGap + BatteryWidth - (shownCharging ? 0f : BoltRoom) - (shownFull ? LevelRoom : 0f) - PlatePad : metersRight;
            metersPlate.sizeDelta = new Vector2(right - MetersLeft, PlateHeight);
        }

        private const float BatteryGap = 10f;
        private const float BatteryWidth = BoltRoom + 62f;
        private const float BoltRoom = 11f;
        /// <summary>The percentage's room, given back while the plug shows (full: no number).</summary>
        private const float LevelRoom = 34f;
        /// <summary>The battery's colour while plugged in, as on a phone.</summary>
        private static readonly Color Charging = UiPalette.Hex(0x6ed36a);

        /// <summary>A lightning bolt (two triangles meeting in the middle): plugged in.</summary>
        private static Sprite BoltSprite => UiGlyphs.Make("DeckBolt", p =>
        {
            p.Triangle(10.5f, 0.5f, 3.5f, 9.2f, 8.8f, 9.2f);
            p.Triangle(5.5f, 15.5f, 12.5f, 6.8f, 7.2f, 6.8f);
        }, 48);

        /// <summary>A plug (two prongs, the body, the cord): plugged in and full.</summary>
        private static Sprite PlugSprite => UiGlyphs.Make("DeckPlug", p =>
        {
            p.Box(5f, 0.5f, 6.6f, 5f);
            p.Box(9.4f, 0.5f, 11f, 5f);
            p.Box(3.5f, 5f, 12.5f, 9.5f);
            p.Triangle(3.5f, 9.4f, 12.5f, 9.4f, 8f, 12.5f);
            p.Box(7.2f, 11.5f, 8.8f, 15.5f);
        }, 48);

        /// <summary>The battery's body and tip, outlined, in a 16-unit square (body 13 x 8 units, centred).</summary>
        private static Sprite BatterySprite => UiGlyphs.Make("DeckBattery", p =>
        {
            p.Box(1.6f, 4f, 12.4f, 5.3f);
            p.Box(1.6f, 10.7f, 12.4f, 12f);
            p.Box(0.5f, 5.1f, 1.8f, 10.9f);
            p.Box(12.2f, 5.1f, 13.5f, 10.9f);
            p.Disc(1.6f, 5.1f, 1.1f);
            p.Disc(12.4f, 5.1f, 1.1f);
            p.Disc(1.6f, 10.9f, 1.1f);
            p.Disc(12.4f, 10.9f, 1.1f);
            p.Box(14.2f, 6.4f, 15.6f, 9.6f);
        }, 64);

        private static void BuildBattery(Transform front)
        {
            // No plate of its own: it sits in the meter plate, after the clock (see PlaceBattery).
            batteryPlate = DeckLook.Box(front, "Battery", metersRight, PlateTop, BatteryWidth, PlateHeight);
            // The bolt before the battery while plugged in (inside, it is lost at this size).
            batteryBolt = UiKit.Image(DeckLook.Box(batteryPlate, "Bolt", -1f, 8f + BatteryDrop, 12f, 16f), Charging, BoltSprite);
            batteryBolt.preserveAspect = true;
            batteryBolt.enabled = false;
            batteryOutline = UiKit.Image(DeckLook.Box(batteryPlate, "Body", BoltRoom, 4f + BatteryDrop, 24f, 24f), DeckLook.Grey2, BatterySprite);
            batteryFill = UiKit.Image(DeckLook.Box(batteryPlate, "Fill", BoltRoom + 3.5f, 12.5f + BatteryDrop, 0f, 7f), DeckLook.Grey2);
            batteryText = DeckLook.Text(DeckLook.Box(batteryPlate, "Level", BoltRoom + 27f, 6f + BatteryDrop, 34f, 20f), "", true, 15, DeckLook.Grey2);
            batteryPlate.gameObject.SetActive(false);
            shownBattery = -2;
            AddBatteryTip();
        }

        /// <summary>
        /// A hover window like the meters' (the game's ToolTip, placed as theirs): level, state, power drawn and the time
        /// left or to full.
        /// </summary>
        private static void AddBatteryTip()
        {
            ToolTip tip = batteryPlate.gameObject.AddComponent<ToolTip>();
            Transform row = TopLeftControlScreen.Instance != null ? TopLeftControlScreen.Instance.transform.Find("StatusDisplay") : null;
            ToolTip like = row != null ? row.GetComponentInChildren<ToolTip>(true) : null;
            if (like != null)
            {
                tip.toolTipPosition = like.toolTipPosition;
                tip.tooltipPivot = like.tooltipPivot;
                tip.tooltipPositionOffset = like.tooltipPositionOffset;
                tip.parentPositionAnchor = like.parentPositionAnchor;
                tip.SizingSetting = like.SizingSetting;
                tip.WrapWidth = like.WrapWidth;
            }
            tip.refreshWhileHovering = true;
            tip.OnToolTip = BatteryTip;
            // The plate takes the pointer for its hover window (its parts stay see-through to it).
            Image hit = batteryPlate.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
        }

        private static string BatteryTip()
        {
            if (!ReadBattery(out float level, out bool charging))
            {
                return string.Empty;
            }
            System.Text.StringBuilder text = new System.Text.StringBuilder();
            text.Append("<b>").Append(string.Format(DeckText.BATTERY_LEVEL, GameUtil.GetFormattedPercent(Mathf.RoundToInt(level * 100f)))).Append("</b>");
            text.Append('\n').Append(BatteryState(level, charging));
            if (lastFlow.watts > 0.05f)
            {
                text.Append('\n').Append(string.Format(DeckText.BATTERY_DRAW, lastFlow.watts.ToString("0.0", System.Globalization.CultureInfo.CurrentCulture)));
            }
            if (lastFlow.hours > 0f && lastFlow.hours < 48f && !(charging && level >= FullLevel))
            {
                int whole = Mathf.FloorToInt(lastFlow.hours), minutes = Mathf.RoundToInt((lastFlow.hours - whole) * 60f);
                string time = whole > 0 ? string.Format(DeckText.HOURS_MINUTES, whole, minutes) : string.Format(DeckText.MINUTES, minutes);
                text.Append('\n').Append(string.Format(lastFlow.filling ? DeckText.BATTERY_TO_FULL : DeckText.BATTERY_LEFT, time));
            }
            return text.ToString();
        }

        private static string BatteryState(float level, bool charging)
        {
            if (!charging)
            {
                return DeckText.BATTERY_ON_BATTERY;
            }
            if (level >= FullLevel)
            {
                return DeckText.BATTERY_FULL;
            }
            return lastFlow.filling ? DeckText.BATTERY_CHARGING : DeckText.BATTERY_PLUGGED;
        }

        /// <summary>Shown as full (the plug in place of the bolt) from 99 %: the Deck stops charging just short of 100.</summary>
        private const float FullLevel = 0.99f;

        /// <summary>What the battery reported last: power drawn or taken in, and the hours left or to full (0 when unknown).</summary>
        private struct BatteryFlow
        {
            public float watts;
            public float hours;
            public bool filling;
        }

        private static BatteryFlow lastFlow;

        private static readonly string[] BatteryNames = { "BAT1", "BAT0" };
        /// <summary>Linux's mains supplies: the Deck's is ACAD.</summary>
        private static readonly string[] MainsNames = { "ACAD", "AC", "ADP1" };
        /// <summary>Linux's battery folders: through Proton's Z: drive, or directly for the game's Linux build.</summary>
        private static readonly string[] PowerSupplyRoots = { @"Z:\sys\class\power_supply\", "/sys/class/power_supply/" };

        /// <summary>Test entry: a battery level (0 to 1) to show in place of the machine's, or null.</summary>
        internal static float? BatteryOverride { get; set; }

        internal static bool ChargingOverride { get; set; }

        private static int shownBattery = -2;
        private static bool shownCharging;
        private static bool shownFull;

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
                lastFlow = new BatteryFlow { watts = 9.3f, hours = 1.5f, filling = charging };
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
                        // Plugged in counts: near full the Deck reports "Not charging" while on mains.
                        charging = state == "Charging" || state == "Full" || OnMains(root);
                        lastFlow = ReadFlow(dir, state == "Charging");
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

        /// <summary>
        /// Power and time from the battery's files: charge (µAh), current (µA) and voltage (µV) as the Deck reports them, or
        /// energy (µWh) and power (µW) as other machines do.
        /// </summary>
        private static BatteryFlow ReadFlow(string dir, bool filling)
        {
            BatteryFlow flow = new BatteryFlow { filling = filling };
            float now, full, rate;
            if (ReadNumber(dir + "charge_now", out now) && ReadNumber(dir + "charge_full", out full) && ReadNumber(dir + "current_now", out rate))
            {
                if (ReadNumber(dir + "voltage_now", out float volts))
                {
                    flow.watts = Mathf.Abs(rate) * volts / 1e12f;
                }
            }
            else if (ReadNumber(dir + "energy_now", out now) && ReadNumber(dir + "energy_full", out full) && ReadNumber(dir + "power_now", out rate))
            {
                flow.watts = Mathf.Abs(rate) / 1e6f;
            }
            else
            {
                return flow;
            }
            rate = Mathf.Abs(rate);
            if (rate > 0f)
            {
                flow.hours = (filling ? Mathf.Max(0f, full - now) : now) / rate;
            }
            return flow;
        }

        private static bool ReadNumber(string path, out float value)
        {
            value = 0f;
            return System.IO.File.Exists(path) && float.TryParse(System.IO.File.ReadAllText(path).Trim(), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out value);
        }

        private static bool OnMains(string root)
        {
            string separator = root.EndsWith("/", System.StringComparison.Ordinal) ? "/" : @"\";
            foreach (string name in MainsNames)
            {
                string online = root + name + separator + "online";
                if (System.IO.File.Exists(online) && System.IO.File.ReadAllText(online).Trim() == "1")
                {
                    return true;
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
            shownFull = has && charging && percent >= FullLevel * 100f;
            batteryPlate.gameObject.SetActive(has);
            PlaceBattery();
            if (!has)
            {
                return;
            }
            Color colour = charging ? Charging : percent <= BatteryBad ? DeckLook.Red : percent <= BatteryWarn ? DeckLook.Amber : DeckLook.Grey2;
            batteryOutline.color = colour;
            batteryFill.color = colour;
            batteryFill.rectTransform.sizeDelta = new Vector2(14f * percent / 100f, 7f);
            batteryBolt.enabled = charging;
            batteryBolt.sprite = shownFull ? PlugSprite : BoltSprite;
            batteryText.gameObject.SetActive(!shownFull);
            batteryText.color = colour;
            UiKit.SetText(batteryText, GameUtil.GetFormattedPercent(percent));
        }

        // ---- Each frame ----

        public static void Tick()
        {
            if (cycle == null)
            {
                return;
            }
            float now = Time.unscaledTime;
            RefreshTime();
            if (now >= nextBattery)
            {
                nextBattery = now + BatterySeconds;
                RefreshBattery();
            }
        }

        public static void Forget()
        {
            metersPlate = batteryPlate = null;
            cycle = null;
            clockTurn = null;
            hitAreas.Clear();
        }
    }
}
