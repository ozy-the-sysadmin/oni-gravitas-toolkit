using System;
using System.Collections.Generic;
using System.Globalization;
using OniKit.Ui;
using TMPro;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Top-right: the management screens as one bar (mock "screens"). The entries are the game's own live toggle list
    /// (<c>ManagementMenu.toggleInfo</c>, the list its <see cref="KIconToggleMenu"/> was set up with), in its order, so a
    /// screen another mod adds there joins in; then Menu (the pause menu) after a divider. Each entry: the game's icon,
    /// its name and its key while the bar clears the time panel (<see cref="PcLayout.TimeRight"/>), else the icon with
    /// the key in the corner and the name in the tooltip. The open screen is lit; a screen the game greys (no research
    /// station yet) is drawn faint. Badges: Duplicants with skill points on Skills (not those <see cref="QuietSkillPoints"/> silences), the game's own management-menu
    /// notifications on the others; a progress line under Research. A click is a click on the game's toggle
    /// (<see cref="KToggle.Click"/>: the game's sounds, checks and screen switching); the tooltip is the game's.
    /// Replaces: <see cref="ManagementMenu"/>'s buttons, shrunk so its hotkeys and screens keep working.
    /// </summary>
    internal sealed class PcScreensBar : PcPart
    {
        private const float Y = PcLayout.Margin;
        private const float H = 56f;
        private const float Gap = 4f;
        private const float Divider = 16f;
        private const float RefreshSeconds = 0.25f;

        private sealed class Entry
        {
            public KToggle Toggle;
            public global::Action HotKey;
            public PcButton Button;
            public LocText Key;
            public RectTransform Badge;
            public LocText BadgeText;
            public int BadgeShown = -1;
            public RectTransform ProgressFill;
            public float ProgressWidth;
            public bool Research;
            public bool Skills;
        }

        private readonly List<Entry> entries = new List<Entry>();
        private int builtCount = -1;
        private float nextRefresh;

        public override string Name => "ScreensBar";

        public override void HideGameParts(Action<Component> hide)
        {
            hide(ManagementMenu.Instance);
        }

        public override void Build(RectTransform root)
        {
            PcTheme t = PcKit.T;
            entries.Clear();
            ManagementMenu menu = ManagementMenu.Instance;
            IList<KIconToggleMenu.ToggleInfo> infos = menu.toggleInfo;
            builtCount = infos != null ? infos.Count : 0;
            // What each entry shows.
            int n = builtCount + 1;
            string[] names = new string[n];
            string[] keys = new string[n];
            Sprite[] icons = new Sprite[n];
            KToggle[] toggles = new KToggle[n];
            global::Action[] hotKeys = new global::Action[n];
            for (int i = 0; i < builtCount; i++)
            {
                KIconToggleMenu.ToggleInfo info = infos[i];
                names[i] = TitleCase(UiText.Plain(info.text));
                keys[i] = KeyText(info.hotKey);
                icons[i] = SpriteOf(info);
                toggles[i] = info.toggle;
                hotKeys[i] = info.hotKey;
            }
            names[n - 1] = PcAlertsText.Menu;
            keys[n - 1] = PcAlertsText.MenuKey;
            for (int i = 0; i < n; i++)
            {
                keys[i] = t.Keys ? keys[i] : string.Empty;
                names[i] = t.Headings ? names[i].ToUpper(CultureInfo.CurrentCulture) : names[i];
            }
            // Separate buttons need no line before the last.
            bool pieces = t.Piece.a > 0f;
            toggles[n - 1] = menu.PauseMenuButton;
            icons[n - 1] = menu.PauseMenuButton != null && menu.PauseMenuButton.fgImage != null ? menu.PauseMenuButton.fgImage.sprite : null;
            hotKeys[n - 1] = global::Action.Escape;
            // Widths: named while the bar clears the time panel, else icon and key only.
            TextStyleSetting nameStyle = PcKit.StrongStyle(15, 17, t.T1);
            TextStyleSetting keyStyle = UiText.Body(14, t.T2, true);
            float[] named = new float[n];
            float divider = pieces ? 0f : Divider - Gap;
            float total = 12f + divider;
            for (int i = 0; i < n; i++)
            {
                named[i] = 8f + 24f + 9f + UiText.Width(names[i], nameStyle) + (string.IsNullOrEmpty(keys[i]) ? 0f : 9f + UiText.Width(keys[i], keyStyle)) + 10f;
                total += named[i] + Gap;
            }
            total -= Gap;
            bool withNames = PcLayout.Right - total > PcLayout.TimeRight + 24f;
            if (!withNames)
            {
                total = 12f + divider + n * (50f + Gap) - Gap;
            }
            RectTransform panel = PcKit.Panel(root, "Screens", PcLayout.Right - total, Y, total, H);
            PcLayout.ScreensLeft = PcLayout.Right - total;
            float x = 6f;
            for (int i = 0; i < n; i++)
            {
                if (i == n - 1 && !pieces)
                {
                    PcKit.Rule(panel, "Divider", x + Divider / 2f - 4f, 14f, 1f, 28f);
                    x += divider;
                }
                float w = withNames ? named[i] : 50f;
                KToggle toggle = toggles[i];
                PcButton button;
                Entry entry = new Entry
                {
                    Toggle = toggle,
                    HotKey = hotKeys[i],
                    Research = hotKeys[i] == global::Action.ManageResearch,
                    Skills = hotKeys[i] == global::Action.ManageSkills,
                };
                System.Action click = () => Press(toggle);
                if (withNames)
                {
                    button = PcKit.Button(panel, "Screen" + i, x, 6f, w, 44f, null, 0f, null, null, click);
                    button.IconImage = PcKit.Icon(button.transform, "Icon", icons[i], 8f, 11f, 24f, 22f);
                    float keyW = string.IsNullOrEmpty(keys[i]) ? 0f : UiText.Width(keys[i], keyStyle);
                    PcKit.Strong(button.transform, "Name", names[i], 41f, 11f, w - 41f - 10f - (keyW > 0f ? keyW + 9f : 0f), 22f, 14.5f, 17f, t.T1);
                    if (keyW > 0f)
                    {
                        entry.Key = PcKit.Label(button.transform, "Key", keys[i], w - 10f - keyW - 2f, 12f, keyW + 2f, 20f, 14f, t.T2, true, false, TextAlignmentOptions.Right);
                        entry.Key.overflowMode = TextOverflowModes.Overflow;
                    }
                }
                else
                {
                    button = PcKit.Button(panel, "Screen" + i, x, 6f, w, 44f, icons[i], 24f, keys[i], null, click);
                    if (icons[i] == null)
                    {
                        PcKit.FirstLetter(button.transform, names[i], 13f, 10f, 24f, 24f);
                    }
                }
                button.IconTint = PcTheme.A(t.T1, 0.95f);
                PcKit.Piece(button, i == n - 1 || hotKeys[i] == global::Action.ManageReport || hotKeys[i] == global::Action.ManageDatabase);
                button.Refresh();
                if (toggle != null && toggle.TryGetComponent(out ToolTip gameTip))
                {
                    PcMirror.Tip(button.gameObject, gameTip);
                }
                else
                {
                    PcKit.Tip(button.gameObject, names[i]);
                }
                entry.Button = button;
                if (entry.Research)
                {
                    RectTransform track = PcKit.Rect(button.transform, "Progress", 10f, 44f - 6f, w - 20f, 3f);
                    UiKit.Image(track, PcTheme.A(t.Ink, 0.12f), PcShapes.Fill(1.5f, 0f));
                    entry.ProgressWidth = w - 20f;
                    entry.ProgressFill = PcKit.Rect(track, "Fill", 0f, 0f, 0f, 3f);
                    UiKit.Image(entry.ProgressFill, t.Pos, PcShapes.Fill(1.5f, 0f));
                }
                entries.Add(entry);
                x += w + Gap;
            }
            nextRefresh = 0f;
            Refresh();
        }

        private static void Press(KToggle toggle)
        {
            if (toggle != null)
            {
                toggle.Click();
            }
        }

        private static Sprite SpriteOf(KIconToggleMenu.ToggleInfo info)
        {
            if (DupeLife.Ui.ColonyLifeMenu.Is(info))
            {
                // The other screens' icons are white; its own is the game's red one for morale.
                return PcGlyphs.People;
            }
            Sprite sprite = info.getSpriteCB != null ? info.getSpriteCB() : null;
            if (sprite == null && !string.IsNullOrEmpty(info.icon))
            {
                sprite = Assets.GetSprite(info.icon);
            }
            if (sprite == null && info.toggle != null && info.toggle.fgImage != null)
            {
                sprite = info.toggle.fgImage.sprite;
            }
            return sprite;
        }

        /// <summary>The key the player has bound to the screen, as the game writes it (nothing when unbound).</summary>
        private static string KeyText(global::Action action)
        {
            if (action == global::Action.NumActions)
            {
                return string.Empty;
            }
            try
            {
                return PcKeys.Of(action);
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        /// <summary>The game writes screen names in capitals ("VITALS"); the bar writes them as names ("Vitals").</summary>
        public static string TitleCase(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }
            TextInfo info = CultureInfo.CurrentCulture.TextInfo;
            return info.ToTitleCase(info.ToLower(text));
        }

        public override void Tick()
        {
            if (entries.Count == 0 || Time.unscaledTime < nextRefresh)
            {
                return;
            }
            nextRefresh = Time.unscaledTime + RefreshSeconds;
            ManagementMenu menu = ManagementMenu.Instance;
            int count = menu != null && menu.toggleInfo != null ? menu.toggleInfo.Count : 0;
            if (count != builtCount)
            {
                PcHudLayer.RebuildSoon();
                return;
            }
            Refresh();
        }

        private void Refresh()
        {
            PcTheme t = PcKit.T;
            // Not the toggle's own state: the game leaves it off when a key opens the screen.
            ManagementMenu.ScreenData open = ManagementMenu.Instance != null ? ManagementMenu.Instance.activeScreen : null;
            foreach (Entry e in entries)
            {
                KToggle toggle = e.Toggle;
                bool on = toggle != null && open != null && open.toggleInfo.toggle == toggle;
                e.Button.On = on;
                e.Button.Dim = toggle != null && !toggle.interactable;
                if (e.Key != null)
                {
                    e.Key.color = on ? t.AccText : t.T2;
                }
                SetBadge(e, BadgeCount(e));
                if (e.ProgressFill != null)
                {
                    TechInstance tech = Research.Instance != null ? Research.Instance.GetActiveResearch() : null;
                    float f = tech != null ? Mathf.Clamp01(tech.GetTotalPercentageComplete()) : 0f;
                    e.ProgressFill.sizeDelta = new Vector2(e.ProgressWidth * f, 3f);
                }
            }
        }

        private static int BadgeCount(Entry e)
        {
            if (e.Skills)
            {
                int dupes = 0;
                foreach (MinionResume resume in Components.MinionResumes.Items)
                {
                    if (resume != null && resume.AvailableSkillpoints > 0 && !QuietSkillPoints.IsQuiet(resume))
                    {
                        dupes++;
                    }
                }
                return dupes;
            }
            ManagementMenu menu = ManagementMenu.Instance;
            ManagementMenuNotificationDisplayer shown = menu != null ? menu.notificationDisplayer : null;
            if (shown == null || shown.displayedManagementMenuNotifications == null || e.HotKey == global::Action.NumActions)
            {
                return 0;
            }
            int n = 0;
            foreach (ManagementMenuNotification note in shown.displayedManagementMenuNotifications)
            {
                if (note.targetMenu == e.HotKey)
                {
                    n++;
                }
            }
            return n;
        }

        private static void SetBadge(Entry e, int count)
        {
            if (count == e.BadgeShown)
            {
                return;
            }
            e.BadgeShown = count;
            PcTheme t = PcKit.T;
            if (e.Badge == null)
            {
                if (count <= 0)
                {
                    return;
                }
                e.Badge = PcKit.Rect(e.Button.transform, "Badge", 2f, 1f, 19f, 19f);
                UiKit.Image(e.Badge, t.Att, PcShapes.Fill(t.RadiusS * 0.6f, 0f));
                e.BadgeText = PcKit.Label(e.Badge, "Count", string.Empty, 0f, 0f, 19f, 19f, 13f, t.OnAtt, true, false, TextAlignmentOptions.Center);
                e.BadgeText.overflowMode = TextOverflowModes.Overflow;
            }
            e.Badge.gameObject.SetActive(count > 0);
            if (count > 0)
            {
                string text = count.ToString();
                UiKit.SetText(e.BadgeText, text);
                e.Badge.sizeDelta = new Vector2(Mathf.Max(19f, PcKit.Width(e.BadgeText, text) + 8f), 19f);
                ((RectTransform)e.BadgeText.transform).sizeDelta = new Vector2(e.Badge.sizeDelta.x, ((RectTransform)e.BadgeText.transform).sizeDelta.y);
            }
        }

        public override void Forget()
        {
            entries.Clear();
            builtCount = -1;
        }
    }
}
