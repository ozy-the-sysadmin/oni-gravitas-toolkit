using System;
using System.Collections.Generic;
using GravitasToolkit.Features.DupeLife;
using GravitasToolkit.Features.DupeLife.Life;
using GravitasToolkit.Features.DupeLife.Ui;
using OniKit.Ui;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>A perk of Dupe Life to choose: its rows, for the Colony life window and for a card beside the Duplicant's own.</summary>
    internal static class PcPerks
    {
        /// <summary>Whose choice is open beside the card.</summary>
        private static MinionIdentity asked;

        private static PcTheme T => PcTheme.Current;

        public static void Reset() => asked = null;

        /// <summary>Opens the choice beside the Duplicant's card, or closes it; false when the card is not there to show it.</summary>
        public static bool Toggle(MinionIdentity who)
        {
            if (PcSelection.Card == null || DetailsScreen.Instance == null || who == null || DetailsScreen.Instance.target != who.gameObject)
            {
                return false;
            }
            asked = asked == who ? null : who;
            return true;
        }

        private static LifeRecord Waiting(MinionIdentity who)
        {
            LifeRecord record = who != null && LifeOptions.Fulfilment ? LifeRecord.Of(who) : null;
            return record != null && record.PendingCount > 0 ? record : null;
        }

        public static bool OpenOn(GameObject target) => asked != null && asked.gameObject == target && Waiting(asked) != null;

        public static int Shape(GameObject target)
        {
            if (!OpenOn(target))
            {
                return 0;
            }
            LifeRecord record = Waiting(asked);
            return ((int)record.PendingTrack * 31 + record.PendingMilestone) * 31 + record.PendingCount + 1;
        }

        public static void DrawHead(RectTransform card, PcPage head, float width, System.Action redraw)
        {
            LifeRecord record = Waiting(asked);
            LocText title = PcKit.Label(card, "Name", string.Empty, PcPage.Side, 14f, width - 80f, 40f, 28f, T.T0, false, true);
            PcKit.SetFitted(title, PcPicksText.ChoosePerk, width - 80f, 28f, 22f, 40f);
            PcButton close = PcKit.Button(card, "Close", width - 46f, 14f, 32f, 32f, PcGlyphs.Cross, 17f, null, PcSelectionText.Close, () =>
            {
                asked = null;
                redraw();
            });
            close.IconTint = T.T2;
            close.Refresh();
            PcKit.Label(card, "For", string.Format(PcPicksText.PerkFor, LifeTracks.Name(record.PendingTrack), record.PendingMilestone), PcPage.Side, 54f, width - 60f, 24f, 16f, T.T2, true);
            head.Space(90f);
        }

        public static void Draw(PcPage page, System.Action redraw)
        {
            const float side = 8f;
            page.Space(8f);
            float y = DrawRows(page.Content, asked, side, page.Y, page.Width - 2f * side, take =>
            {
                take();
                redraw();
            });
            page.Space(y - page.Y);
        }

        /// <summary>The perks to choose from, each with its effect and a button, and when it is lost again; returns where they end.</summary>
        public static float DrawRows(Transform parent, MinionIdentity who, float x, float y, float w, Action<System.Action> run)
        {
            const float row = 62f;
            LifeRecord record = who != null ? LifeRecord.Of(who) : null;
            List<LifeCard> cards = record != null ? record.PendingCards : new List<LifeCard>();
            for (int i = 0; i < cards.Count; i++)
            {
                int index = i;
                LifePerks.Perk perk = LifePerks.Find(cards[i].TraitId);
                RectTransform rt = PcKit.Rect(parent, "Perk " + cards[i].TraitId, x, y, w, row);
                float buttonW = PcWindow.TextButton(rt, LifeText.ChooseButton, null, w - 12f, (row - 36f) / 2f, true, () => run(() => record.Choose(index)), out PcButton _);
                float textW = w - buttonW - 38f;
                PcKit.SetLines(PcKit.Label(rt, "Name", string.Empty, 12f, 9f, textW, 22f, 16.5f, T.T0, true), perk != null ? perk.Name() : cards[i].TraitId);
                PcKit.SetLines(PcKit.Label(rt, "Effect", string.Empty, 12f, 31f, textW, 20f, 14.5f, T.T2), perk != null ? perk.Effect() : "");
                UiKit.Image(rt, Color.clear, null, true);
                PcKit.Tip(rt.gameObject, LifeLook.CardReason(cards[i], who.GetProperName()));
                y += row;
            }
            if (cards.Count > 0)
            {
                string lost = string.Format(PcScreensText.PerkLost, LifeTracks.Name(record.PendingTrack), record.PendingMilestone - (int)LifeRecord.PerkMargin);
                PcKit.SetLines(PcKit.Label(parent, "Lost", string.Empty, x + 12f, y + 2f, w - 24f, 22f, 14.5f, T.T2), lost);
                y += 30f;
            }
            return y;
        }
    }
}
