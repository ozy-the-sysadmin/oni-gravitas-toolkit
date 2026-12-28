using System;
using System.IO;
using OniKit.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The pause menu: the game's buttons in its order, whoever added them, in groups; how long ago the colony was saved; the
    /// DLCs, which a click adds to the save as in the game; and the seed.
    /// </summary>
    internal sealed class PcPausePopup : PcPopup
    {
        private const float Width = 430f, Pad = 14f, RowHeight = 46f;

        private static Game game;
        private static System.DateTime loaded;
        private bool copied;

        private static PauseScreen Menu => PauseScreen.Instance;

        public override KScreen Screen => Menu;

        protected override bool Stands
        {
            get
            {
                if (game != Game.Instance)
                {
                    game = Game.Instance;
                    loaded = System.DateTime.UtcNow;
                }
                bool stands = Menu.gameObject.activeInHierarchy && Menu.childDialog == null;
                copied &= stands;
                return stands;
            }
        }

        protected override void Clear(Action<Component> clear) => clear(Menu.title.transform.parent.parent);

        /// <summary>The game makes its buttons again at each change.</summary>
        protected override int State()
        {
            GameObject[] made = Menu.buttonObjects;
            return (made != null && made.Length > 0 && made[0] != null ? made[0].GetInstanceID() : 0) ^ (copied ? 1 : 0);
        }

        protected override void Fill()
        {
            Make(Width, Calm(Menu.title.text), () => Menu.closeButton.SignalClick(KKeyCode.Mouse0), null);
            float y = HeadHeight - 2f, w = Width - 2f * Pad;
            foreach (KButtonMenu.ButtonInfo info in Menu.buttons)
            {
                string does = info.onClick != null && info.onClick.Target == (object)Menu ? info.onClick.Method.Name : null;
                if (does == nameof(PauseScreen.OnSave) || does == nameof(PauseScreen.OnOptions) || does == nameof(PauseScreen.OnQuit))
                {
                    PcKit.Rule(Window, "Rule", Pad + 14f, y + 8f, w - 28f, 1f);
                    y += 17f;
                }
                Row(info, does, y, w);
                y += RowHeight;
            }
            y += 10f;
            y = DrawContent(y, w);
            y = DrawSeed(y, w);
            Size(y + 16f);
            Movable();
        }

        private void Row(KButtonMenu.ButtonInfo info, string does, float y, float w)
        {
            bool main = does == nameof(PauseScreen.OnResume);
            RectTransform row = PcKit.Rect(Window, "Row " + does, Pad, y, w, RowHeight);
            PcButton button = PcWindow.Clickable(row, main ? T.Main : Color.clear, main ? Color.Lerp(T.Main, Color.white, 0.14f) : T.Over, T.RadiusS,
                () => info.uibutton.SignalClick(KKeyCode.Mouse0));
            button.Refresh();
            Color ink = main ? T.MainText : info.isEnabled ? T.T0 : T.T3;
            string right = does == nameof(PauseScreen.OnSave) ? Saved() : main && T.Keys ? PcKeys.Of(global::Action.Escape) : string.Empty;
            string text = does == nameof(PauseScreen.OnSave) ? STRINGS.UI.FRONTEND.PAUSE_SCREEN.SAVE.text : info.text;
            float rightW = right.Length > 0 ? UiText.Width(right, UiText.Body(15, ink)) + 6f : 0f;
            float room = w - 28f - rightW;
            PcKit.SetFitted(PcKit.Label(row, "Text", string.Empty, 14f, 0f, room, RowHeight, 17.5f, ink, true), UiText.Plain(text), room, 17.5f, 14f, RowHeight);
            if (right.Length > 0)
            {
                PcKit.Label(row, "Value", right, w - 14f - rightW, 0f, rightW, RowHeight, 15f, main ? T.MainText : T.T2, false, false, TextAlignmentOptions.Right);
            }
            PcKit.Tip(row.gameObject, info.toolTip);
        }

        /// <summary>How long ago the colony was saved, by the player or by itself. The game knows the file it last wrote or loaded.</summary>
        private static string Saved()
        {
            string file = KCrashReporter.MOST_RECENT_SAVEFILE;
            System.DateTime at = !string.IsNullOrEmpty(file) && File.Exists(file) ? File.GetLastWriteTimeUtc(file) : System.DateTime.MinValue;
            if (at < loaded)
            {
                return PcPopupsText.NotSaved;
            }
            int minutes = (int)(System.DateTime.UtcNow - at).TotalMinutes;
            return minutes < 1 ? PcPopupsText.JustSaved.text
                : minutes < 60 ? string.Format(PcPopupsText.MinutesAgo, minutes) : string.Format(PcPopupsText.HoursAgo, minutes / 60);
        }

        private float DrawContent(float y, float w)
        {
            const float Logo = 66f, Height = 60f;
            MultiToggle[] made = Menu.dlc1ActivationButton.transform.parent.GetComponentsInChildren<MultiToggle>();
            if (made.Length == 0)
            {
                return y;
            }
            // The logos are drawn for a dark ground.
            RectTransform plate = PcKit.Rect(Window, "Content", Pad + 14f, y, w - 28f, Height);
            UiKit.Image(plate, new Color(0.082f, 0.094f, 0.165f), PcShapes.Fill(T.RadiusS, 0f));
            float step = Mathf.Min(Logo + 4f, plate.sizeDelta.x / made.Length), x = (plate.sizeDelta.x - step * made.Length) / 2f;
            foreach (MultiToggle toggle in made)
            {
                Image logo = toggle.GetComponent<Image>();
                RectTransform rt = PcKit.Rect(plate, "Logo", x, 6f, step, Height - 12f);
                PcButton button = PcWindow.Clickable(rt, Color.clear, toggle.onClick != null ? new Color(1f, 1f, 1f, 0.12f) : Color.clear, T.RadiusS, toggle.onClick);
                button.Refresh();
                PcKit.Icon(rt, "Picture", logo.sprite, 3f, 0f, step - 6f, Height - 12f, new Color(0.999f, 0.999f, 0.999f)).material = logo.material;
                PcKit.Tip(rt.gameObject, TipOf(toggle));
                x += step;
            }
            return y + Height + 12f;
        }

        private float DrawSeed(float y, float w)
        {
            string seed = Menu.clipboard.GetText != null ? Menu.clipboard.GetText() : string.Empty;
            if (string.IsNullOrEmpty(seed))
            {
                return y - 12f;
            }
            string copy = copied ? PcPopupsText.Copied : PcPopupsText.Copy;
            float buttonW = PcWindow.TextButton(Window, copy, null, Pad + w - 14f, y, true, () =>
            {
                Menu.clipboard.button.SignalClick(KKeyCode.Mouse0);
                copied = true;
                Draw();
            }, out _);
            float x = Pad + 14f, name = UiText.Width(PcPopupsText.Seed, UiText.Body(15, T.T2)) + 8f, room = w - 28f - buttonW - 10f - name;
            PcKit.Label(Window, "SeedName", PcPopupsText.Seed, x, y, name, 36f, 14.5f, T.T2);
            LocText label = PcKit.Label(Window, "Seed", string.Empty, x + name, y, room, 36f, 14.5f, T.T1, true);
            PcKit.SetFitted(label, seed, room, 14.5f, 12f, 40f);
            label.raycastTarget = true;
            PcKit.Tip(label.gameObject, TipOf(Menu.worldSeed));
            return y + 36f;
        }
    }
}
