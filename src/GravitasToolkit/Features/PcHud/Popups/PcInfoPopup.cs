using System;
using System.Collections.Generic;
using OniKit.Ui;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>What was found by inspecting something, or another notice of the game's <see cref="InfoDialogScreen"/>: its texts, then its buttons.</summary>
    internal sealed class PcInfoPopup : PcPopup
    {
        private const float Width = 560f, Pad = 26f, Gap = 9f, PictureHeight = 128f;

        private readonly InfoDialogScreen dialog;

        public PcInfoPopup(InfoDialogScreen dialog)
        {
            this.dialog = dialog;
        }

        public override KScreen Screen => dialog;

        protected override void Clear(Action<Component> clear)
        {
            // Its only other child is the veil.
            Transform panel = dialog.contentContainer.transform;
            while (panel.parent != dialog.transform)
            {
                panel = panel.parent;
            }
            clear(panel);
        }

        protected override int State()
        {
            int n = dialog.header.text.GetHashCode();
            foreach (LocText text in dialog.contentContainer.GetComponentsInChildren<LocText>())
            {
                n = n * 31 + (text.text ?? string.Empty).GetHashCode();
            }
            return (n * 31 + dialog.leftButtonPanel.transform.childCount) * 31 + dialog.rightButtonPanel.transform.childCount;
        }

        protected override void Fill()
        {
            float inner = Width - 2f * Pad;
            Make(Width, null, null, null);
            PcKit.Band(Window, Width, 8f);
            float y = Pad;
            y += Wrapped(Window, "Title", UiText.Plain(dialog.header.text).Trim(), Pad, y, inner, 21f, T.T0, out _, true) + 8f;
            var texts = new List<string>();
            foreach (Transform piece in dialog.contentContainer.transform)
            {
                if (!piece.gameObject.activeSelf)
                {
                    continue;
                }
                if (piece.TryGetComponent(out InfoScreenSpriteItem picture))
                {
                    PcKit.Icon(Window, "Picture", picture.image.sprite, Pad, y, inner, PictureHeight);
                    y += PictureHeight + 12f;
                }
                else if (piece.TryGetComponent(out InfoScreenPlainText plain))
                {
                    texts.Add(plain.locText.text.Trim());
                }
                else if (piece.TryGetComponent(out InfoScreenLineItem line))
                {
                    texts.Add(line.locText.text.Trim());
                }
                else if (piece.childCount > 0)
                {
                    // Something of its own (another mod's): the game's panel shows it.
                    throw new NotSupportedException(piece.name);
                }
            }
            if (texts.Count > 0)
            {
                y += Body(string.Join("\n\n", texts), Pad, y, inner, Room.y - y - 160f);
            }
            y += 20f;
            float x = Width - Pad;
            x = Row(dialog.rightButtonPanel.transform, Look.Main, x, y);
            Row(dialog.leftButtonPanel.transform, Look.Plain, x, y);
            Size(y + ButtonHeight + 22f);
        }

        /// <summary>The buttons of one side, the first outermost; returns where the next goes.</summary>
        private float Row(Transform panel, Look look, float x, float y)
        {
            foreach (KButton button in panel.GetComponentsInChildren<KButton>())
            {
                KButton game = button;
                string text = Calm(button.GetComponentInChildren<LocText>(true).text);
                float w = Mathf.Max(TextWidth(text) + 44f, 96f);
                x -= w;
                Press(Window, text, x, y, w, look, () => game.SignalClick(KKeyCode.Mouse0));
                x -= Gap;
            }
            return x;
        }
    }
}
