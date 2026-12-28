using System;
using System.Collections.Generic;
using OniKit.Ui;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// A question of the game or of another mod (<see cref="ConfirmDialogScreen"/>): what is asked, then its buttons in a
    /// row, the answer most want last and coloured, one that loses something red.
    /// </summary>
    internal sealed class PcQuestionPopup : PcPopup
    {
        private const float Pad = 26f, Gap = 9f, Narrow = 540f, Wide = 760f;

        private readonly ConfirmDialogScreen dialog;

        public PcQuestionPopup(ConfirmDialogScreen dialog)
        {
            this.dialog = dialog;
        }

        public override KScreen Screen => dialog;

        protected override void Clear(Action<Component> clear)
        {
            // Its only other child is the veil.
            Transform panel = dialog.popupMessage.transform;
            while (panel.parent != dialog.transform)
            {
                panel = panel.parent;
            }
            clear(panel);
        }

        protected override int State() => dialog.popupMessage.text.GetHashCode() ^ dialog.titleText.text.GetHashCode();

        protected override void Fill()
        {
            var buttons = new List<(string Text, Look Look, System.Action Click)>();
            Add(buttons, dialog.cancelButton, Look.Plain);
            Add(buttons, dialog.configurableButton, Look.Plain);
            Add(buttons, dialog.confirmButton, Look.Main);
            float room = 0f;
            foreach ((string text, _, _) in buttons)
            {
                room += TextWidth(text) + 44f + Gap;
            }
            float w = Mathf.Clamp(room - Gap + 2f * Pad, Narrow, Wide), inner = w - 2f * Pad;
            bool row = room - Gap <= inner;
            Make(w, null, null, null);
            PcKit.Band(Window, w, 8f);
            float y = Pad;
            if (dialog.image != null && dialog.image.gameObject.activeSelf)
            {
                PcKit.Icon(Window, "Picture", dialog.image.sprite, Pad, y, inner, 128f);
                y += 140f;
            }
            string body = dialog.popupMessage.text.Trim();
            string title = dialog.titleText.text.Trim();
            if (title.Length == 0 || title == STRINGS.UI.CONFIRMDIALOG.DIALOG_HEADER.text.Trim())
            {
                // "Should I quit? \n What it means": the question stands above what it means.
                int line = body.IndexOf('\n');
                title = line > 0 ? body.Substring(0, line).Trim() : body.Length <= 90 ? body : string.Empty;
                body = title.Length <= 90 ? body.Substring(title.Length).Trim() : body;
                title = title.Length <= 90 ? title : string.Empty;
            }
            if (title.Length > 0)
            {
                y += Wrapped(Window, "Question", title, Pad, y, inner, 21f, T.T0, out _, true) + 8f;
            }
            if (body.Length > 0)
            {
                y += DrawBody(body, y, inner, Room.y - y - 160f - (row ? 0f : buttons.Count * 55f));
            }
            y += 20f;
            if (row)
            {
                float x = w - Pad;
                for (int i = buttons.Count - 1; i >= 0; i--)
                {
                    float bw = Mathf.Max(TextWidth(buttons[i].Text) + 44f, 96f);
                    // The way out stands apart from the two that act.
                    x = i == 0 && buttons.Count == 3 ? Pad : x - bw;
                    Press(Window, buttons[i].Text, x, y, bw, buttons[i].Look, buttons[i].Click);
                    x -= Gap;
                }
                y += ButtonHeight;
            }
            else
            {
                for (int i = buttons.Count - 1; i >= 0; i--)
                {
                    Press(Window, buttons[i].Text, Pad, y, inner, buttons[i].Look, buttons[i].Click);
                    y += ButtonHeight + Gap;
                }
                y -= Gap;
            }
            Size(y + 22f);
        }

        private float DrawBody(string text, float y, float w, float room)
        {
            float h = Wrapped(Window, "Text", text, Pad, y, w, 17f, T.T1, out LocText label);
            label.AllowLinks = true;
            if (h <= room)
            {
                return h;
            }
            UiScroll scroll = UiScroll.Create(Window, "Scroll", Pad, y, w + 12f, room);
            PcKit.ThemeScrollbar(scroll);
            label.transform.SetParent(scroll.Content, false);
            h = Mathf.Ceil(label.GetPreferredValues(label.text, w - 8f, 0f).y);
            UiKit.Place(label.rectTransform, 0f, 0f, w - 8f, h);
            scroll.ContentHeight = h;
            return room;
        }

        private void Add(List<(string, Look, System.Action)> buttons, GameObject made, Look look)
        {
            if (made == null || !made.activeSelf)
            {
                return;
            }
            string text = made.GetComponentInChildren<LocText>(true).text;
            KButton button = made.GetComponent<KButton>();
            buttons.Add((Calm(text), Loses(text, look) ? Look.Loses : look, () => button.SignalClick(KKeyCode.Mouse0)));
        }

        /// <summary>The game's answers that lose something: quitting without saving, deleting a save.</summary>
        private bool Loses(string text, Look look)
        {
            if (look != Look.Main)
            {
                return text == STRINGS.UI.FRONTEND.MAINMENU.QUIT.text;
            }
            string delete = STRINGS.UI.FRONTEND.LOADSCREEN.CONFIRMDELETE.text;
            int name = delete.IndexOf("{0}", StringComparison.Ordinal);
            return name > 0 && dialog.popupMessage.text.StartsWith(delete.Substring(0, name), StringComparison.Ordinal);
        }
    }
}
