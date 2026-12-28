using System.Collections.Generic;
using GravitasToolkit.Core;
using GravitasToolkit.Features.DupeLife.Life;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.DupeLife.Ui
{
    /// <summary>
    /// The perk choice: three cards from the track that reached a level, each with its reason from the Duplicant's
    /// record, the first selected. Opened only by the player (the gold row of the Life tab, the colony screen's count),
    /// never by the game. "Choose" takes the selected card for the oldest waiting choice; "Later" or Escape leaves it
    /// waiting.
    /// </summary>
    internal sealed class PerkWindow : KModalScreen
    {
        private const float Width = 540f;
        private const float CardPad = 12f;
        private const float CardGap = 8f;

        /// <summary>The window open now, or null.</summary>
        public static PerkWindow Current { get; private set; }

        private MinionIdentity minion;
        private LifeRecord record;
        private List<LifeCard> cards;
        private readonly List<Image> cardBoxes = new List<Image>();
        private readonly List<Outline> cardLines = new List<Outline>();

        public int Selected { get; private set; }

        public MinionIdentity Minion => minion;

        public IReadOnlyList<LifeCard> Cards => cards;

        /// <summary>Opens the window for the oldest waiting choice of <paramref name="m"/>; null when nothing waits or Fulfilment is off.</summary>
        public static PerkWindow Open(MinionIdentity m)
        {
            LifeRecord r = LifeRecord.Of(m);
            if (!LifeOptions.Fulfilment || r == null || r.PendingCount == 0 || GameScreenManager.Instance == null)
            {
                return null;
            }
            if (Current != null)
            {
                Current.Deactivate();
            }
            RectTransform rt = UiBits.Rect(GameScreenManager.Instance.ssOverlayCanvas.transform, "DupeLifePerkWindow");
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.gameObject.SetActive(false);
            PerkWindow w = rt.gameObject.AddComponent<PerkWindow>();
            w.minion = m;
            w.record = r;
            w.cards = r.PendingCards;
            rt.gameObject.SetActive(true);
            Current = w;
            return w;
        }

        public override void OnPrefabInit()
        {
            base.OnPrefabInit();
            try
            {
                Build();
            }
            catch (System.Exception e)
            {
                Log.WarnOnce("PerkWindow.Build", e);
            }
        }

        protected override void OnCleanUp()
        {
            if (Current == this)
            {
                Current = null;
            }
            base.OnCleanUp();
        }

        private void Build()
        {
            LifeTrack track = (LifeTrack)cards[0].Track;
            int level = cards[0].Milestone;

            VerticalLayoutGroup win = UiBits.Column(transform, "Window", 0f);
            RectTransform wrt = win.rectTransform();
            wrt.anchorMin = wrt.anchorMax = new Vector2(0.5f, 0.5f);
            wrt.pivot = new Vector2(0.5f, 0.5f);
            wrt.sizeDelta = new Vector2(Width, 0f);
            win.gameObject.AddComponent<CanvasRenderer>();
            win.gameObject.AddComponent<Image>().color = UiBits.DarkBack;
            ContentSizeFitter fit = win.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            HorizontalLayoutGroup title = UiBits.Row(win.transform, "Title", 10f);
            UiBits.Pad(title, 12, 12, 8, 8);
            title.gameObject.AddComponent<CanvasRenderer>();
            title.gameObject.AddComponent<Image>().color = UiBits.DarkHead;
            ColonyLifeScreen.Portrait(title.transform, minion, 36f, 40f);
            VerticalLayoutGroup words = UiBits.Column(title.transform, "Words", 1f);
            UiBits.Size(words, flexWidth: 1f);
            LocText head = UiBits.Label(words.transform, "Head", 1.1f, UiBits.DarkText, bold: true, head: true);
            UiBits.SetText(head, string.Format(LifeText.PerkWindowTitle, minion.GetProperName(), LifeTracks.Name(track), level).ToUpperInvariant());
            LocText sub = UiBits.Label(words.transform, "Sub", 0.9f, UiBits.DarkDim, wrap: true);
            UiBits.SetText(sub, string.Format(LifeText.PerkWindowSubtitle, LifeTracks.Name(track), level - (int)LifeRecord.PerkMargin));

            HorizontalLayoutGroup row = UiBits.Row(win.transform, "Cards", CardGap, TextAnchor.UpperLeft);
            UiBits.Pad(row, (int)CardPad, (int)CardPad, 10, 10);
            row.childForceExpandHeight = true;
            // A fixed width per card: a flexible width would add each card's longest line to its share.
            float cardWidth = (Width - 2f * CardPad - CardGap * (cards.Count - 1)) / cards.Count;
            for (int i = 0; i < cards.Count; i++)
            {
                Card(row.transform, i, cardWidth);
            }

            HorizontalLayoutGroup buttons = UiBits.Row(win.transform, "Buttons", 8f, TextAnchor.MiddleRight);
            UiBits.Pad(buttons, 12, 12, 8, 8);
            Image rule = UiBits.Box(buttons.transform, "Space", Color.clear);
            UiBits.Size(rule, flexWidth: 1f);
            UiBits.TextButton(buttons.transform, LifeText.PerkLater, UiBits.Hex(0x4a4f60), Color.white, 0.95f, Deactivate, out Image later);
            later.GetComponent<LayoutGroup>().padding = new RectOffset(14, 14, 4, 5);
            UiBits.TextButton(buttons.transform, LifeText.ChooseButton, UiBits.DarkTabOn, Color.white, 0.95f, Confirm, out Image choose);
            choose.GetComponent<LayoutGroup>().padding = new RectOffset(14, 14, 4, 5);
            Select(0);
            LayoutRebuilder.ForceRebuildLayoutImmediate(wrt);
            WindowMove.On(title.gameObject, wrt, "Perk");
        }

        private void Card(Transform parent, int index, float width)
        {
            LifeCard card = cards[index];
            LifePerks.Perk perk = LifePerks.Find(card.TraitId);
            VerticalLayoutGroup col = UiBits.Column(parent, "Card" + index, 2f);
            UiBits.Pad(col, 8, 8, 8, 8);
            UiBits.Size(col, width);
            col.childForceExpandHeight = false;
            col.gameObject.AddComponent<CanvasRenderer>();
            Image box = col.gameObject.AddComponent<Image>();
            box.color = UiBits.DarkRow;
            Outline line = col.gameObject.AddComponent<Outline>();
            line.effectDistance = new Vector2(1f, -1f);
            cardBoxes.Add(box);
            cardLines.Add(line);
            LocText name = UiBits.Label(col.transform, "Name", 1.05f, UiBits.DarkText, bold: true, wrap: true);
            UiBits.SetText(name, perk != null ? perk.Name() : card.TraitId);
            LocText fx = UiBits.Label(col.transform, "Effect", 0.9f, UiBits.Friend, wrap: true);
            UiBits.SetText(fx, perk != null ? perk.Effect() : "");
            Image gap = UiBits.Box(col.transform, "Gap", Color.clear);
            UiBits.Size(gap, height: 4f);
            LocText why = UiBits.Label(col.transform, "Why", 0.85f, UiBits.DarkDim, wrap: true);
            UiBits.SetText(why, LifeLook.CardReason(card, minion.GetProperName()));
            UiBits.Click(box, () => Select(index));
        }

        public void Select(int index)
        {
            Selected = Mathf.Clamp(index, 0, cards.Count - 1);
            for (int i = 0; i < cardBoxes.Count; i++)
            {
                bool sel = i == Selected;
                cardBoxes[i].color = sel ? UiBits.Hex(0x3d3550) : UiBits.DarkRow;
                cardLines[i].effectColor = sel ? UiBits.Lilac : UiBits.Hex(0x4a4f60);
            }
        }

        /// <summary>Takes the selected card and closes.</summary>
        public void Confirm()
        {
            if (record != null && record.PendingCount > 0)
            {
                record.Choose(Selected);
            }
            Deactivate();
        }
    }
}
