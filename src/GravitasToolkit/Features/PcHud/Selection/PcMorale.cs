using System.Collections.Generic;
using System.Linq;
using GravitasToolkit.Core;
using Klei.AI;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>What a Duplicant's morale comes from and what takes it: the lists behind the number on their card and in Skills.</summary>
    internal static class PcMorale
    {
        public const string Key = "morale";

        private static AttributeInstance Has(GameObject who) => Db.Get().Attributes.QualityOfLife.Lookup(who);

        private static AttributeInstance Needs(GameObject who) => Db.Get().Attributes.QualityOfLifeExpectation.Lookup(who);

        public static void Draw(PcPage page, GameObject who)
        {
            Part(page, UiText.Plain(STRINGS.UI.SKILLS_SCREEN.MORALE), Has(who));
            Part(page, UiText.Plain(STRINGS.UI.SKILLS_SCREEN.MORALE_EXPECTATION), Needs(who));
        }

        private static void Part(PcPage page, string name, AttributeInstance of)
        {
            page.Section(name, () => of.GetTotalDisplayValue().ToString("0.#"));
            foreach (KeyValuePair<string, string> part in PcVital.Modifiers(of))
            {
                page.Row(part.Key, () => part.Value, part.Value.StartsWith("-", System.StringComparison.Ordinal) ? PcTheme.Current.Bad : (Color?)null);
            }
        }

        /// <summary>A click on the card's number opens the lists beside the card.</summary>
        public static void Opens(RectTransform meter, GameObject who, System.Action redraw)
        {
            UnityEngine.UI.Image back = meter.GetComponent<UnityEngine.UI.Image>();
            PcTheme t = PcTheme.Current;
            LocText name = meter.Find("Name").GetComponent<LocText>();
            bool open = PcSideCard.IsOpen(Key);
            RectTransform lit = PcKit.Rect(meter, "Lit", -6f, -6f, meter.sizeDelta.x + 12f, meter.sizeDelta.y + 8f);
            lit.SetAsFirstSibling();
            PcButton button = meter.gameObject.AddComponent<PcButton>();
            button.Back = UiKit.Image(lit, Color.clear, PcShapes.Fill(8f, 0f));
            button.RestColour = PcTheme.A(t.Ink, open ? 0.12f : 0.05f);
            button.HoverColour = PcTheme.A(t.Ink, 0.12f);
            button.Clicked = () => PcSideCard.Toggle(Key, redraw);
            button.Refresh();
            PcKit.Icon(meter, "Opens", PcGlyphs.Right, 34f + PcKit.Width(name, name.text) + 5f, 4f, 13f, 13f, t.T2);
            PcSideCard.Offer(Key, UiText.Plain(STRINGS.UI.SKILLS_SCREEN.MORALE), () => who.GetProperName(), side => Draw(side, who));
        }

        /// <summary>Changes when a list does.</summary>
        public static int State(GameObject who)
        {
            return PcVital.Modifiers(Has(who)).Concat(PcVital.Modifiers(Needs(who))).Aggregate(17, (n, part) => (n * 31 + part.Key.GetHashCode()) * 31 + part.Value.GetHashCode());
        }
    }
}
