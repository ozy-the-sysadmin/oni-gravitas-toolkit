using System;
using OniKit.Ui;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// A list that a line of the card opens beside it, where the game opens its second panel. The line offers it each time
    /// the card is drawn; when the line is gone, so is the list.
    /// </summary>
    internal static class PcSideCard
    {
        private static string open;
        private static bool offered;
        private static string title;
        private static Func<string> under;
        private static Action<PcPage> body;

        private static PcTheme T => PcTheme.Current;

        public static bool IsOpen(string key) => open == key;

        public static bool Shown => open != null;

        public static void Close()
        {
            if (open != null)
            {
                open = null;
                body = null;
                PcSettings.ClearSearch();
            }
        }

        /// <summary>Before the card's body is drawn.</summary>
        public static void Begin() => offered = false;

        /// <summary>After it: true when there is a list to draw.</summary>
        public static bool End()
        {
            if (!offered)
            {
                Close();
            }
            return open != null;
        }

        /// <summary>What the line opens: its name, a line under that, its content.</summary>
        public static void Offer(string key, string name, Func<string> small, Action<PcPage> draw)
        {
            if (open == key)
            {
                offered = true;
                title = name;
                under = small;
                body = draw;
            }
        }

        public static void Toggle(string key, System.Action redraw)
        {
            bool on = open != key;
            Close();
            open = on ? key : null;
            redraw();
        }

        public static void DrawHead(RectTransform card, PcPage head, float width, System.Action redraw)
        {
            Head(card, head, width, title, under, () =>
            {
                Close();
                redraw();
            });
        }

        public static void Draw(PcPage page) => body(page);

        /// <summary>The head of a card beside the first: a name, a line under it, a cross.</summary>
        public static void Head(RectTransform card, PcPage head, float width, string name, Func<string> small, System.Action close)
        {
            LocText label = PcKit.Label(card, "Name", string.Empty, PcPage.Side, 14f, width - 80f, 40f, 28f, T.T0, false, true);
            PcKit.SetFitted(label, name, width - 80f, 28f, 22f, 40f);
            PcButton cross = PcKit.Button(card, "Close", width - 46f, 14f, 32f, 32f, PcGlyphs.Cross, 17f, null, PcSelectionText.Close, close);
            cross.IconTint = T.T2;
            cross.Refresh();
            if (small == null)
            {
                head.Space(60f);
                return;
            }
            LocText line = PcKit.Label(card, "Under", string.Empty, PcPage.Side, 54f, width - 60f, 24f, 16f, T.T2, true);
            head.Every(() => UiKit.SetText(line, small()));
            head.Space(90f);
        }
    }
}
