using System;
using System.Collections.Generic;
using System.Linq;
using GravitasToolkit.Core;
using Klei.AI;
using OniKit.Ui;
using STRINGS;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>What a building is made of, at the bottom of its Details: the facts of the material, and Change, which lists the others with what each would change.</summary>
    internal static class PcMaterialFacts
    {
        private static bool choosing;
        private static Tag picked = Tag.Invalid;
        private static bool opening;
        private static float top;

        private static PcTheme T => PcTheme.Current;

        public static void Reset()
        {
            choosing = false;
            picked = Tag.Invalid;
        }

        /// <summary>The list was just opened: where to scroll to show it.</summary>
        public static bool Opened(out float at)
        {
            at = top;
            bool now = opening;
            opening = false;
            return now;
        }

        private static Reconstructable Changing(GameObject target) => target.TryGetComponent(out Reconstructable change) && change.ReconstructRequested ? change : null;

        /// <summary>As on the game's Material tab: what can be taken down and built again, once researched.</summary>
        private static bool CanChange(GameObject target)
        {
            return target.TryGetComponent(out Reconstructable change) && change.AllowReconstruct
                && (Db.Get().TechItems.IsTechItemComplete(target.GetComponent<Building>().Def.PrefabID) || DebugHandler.InstantBuildMode || Game.Instance.SandboxModeActive);
        }

        public static int Shape(GameObject target)
        {
            return (choosing ? 1 : 0) + (Changing(target) != null ? 2 : 0) + (CanChange(target) ? 4 : 0);
        }

        private static float Overheat(Element element)
        {
            AttributeModifier bonus = element?.attributeModifiers.Find(m => m.AttributeId == Db.Get().BuildingAttributes.OverheatTemperature.Id);
            return bonus?.Value ?? 0f;
        }

        private static string Conductivity(Element element, BuildingDef def) => Number(GameUtil.GetDisplayThermalConductivity(element.thermalConductivity * def.ThermalConductivity));

        public static string Number(float value) => value.ToString(value >= 100f ? "0" : value >= 10f ? "0.#" : "0.###");

        public static void Draw(PcPage page, GameObject target, System.Action redraw)
        {
            if (!target.TryGetComponent(out PrimaryElement body) || body.Element == null)
            {
                return;
            }
            Building building = target.GetComponent<Building>();
            BuildingDef def = building.Def;
            Element now = body.Element;
            Reconstructable order = Changing(target);
            top = page.Y;
            page.Section(PcSelectionText.Material);
            Tuple<Sprite, Color> picture = Def.GetUISprite(now);
            string small = GameUtil.GetFormattedMass(body.Mass);
            if (def.ThermalConductivity < 1f)
            {
                small = string.Format(PcSelectionText.Subtitle, small, UiText.Plain(UI.GAMEOBJECTEFFECTS.INSULATED.NAME));
            }
            if (order != null)
            {
                small = string.Format(PcSelectionText.ChangingTo, UiText.Plain(order.PrimarySelectedElementTag.ProperName()));
            }
            string text = order != null || choosing ? PcSelectionText.Cancel : PcSelectionText.Change;
            RectTransform row = page.Thing(picture?.first, picture?.second, UiText.Plain(now.name), () => small, null, () => order != null ? T.Att : T.T2);
            if (CanChange(target) || order != null)
            {
                float w = UiText.Width(text, UiText.Body(15, T.T1, true)) + 28f;
                PcButton button = PcKit.Rect(row, "Change", row.sizeDelta.x - 8f - w, (row.sizeDelta.y - 34f) / 2f, w, 34f).gameObject.AddComponent<PcButton>();
                button.Back = UiKit.Image((RectTransform)button.transform, Color.clear, PcShapes.Fill(8f, 0f), true);
                button.RestColour = T.Button;
                button.HoverColour = T.ButtonOver;
                button.Clicked = () =>
                {
                    if (order != null)
                    {
                        order.CancelReconstructOrder();
                        global::Game.Instance.userMenu.Refresh(target);
                    }
                    choosing = order == null && !choosing;
                    opening = choosing;
                    picked = Tag.Invalid;
                    redraw();
                };
                button.Refresh();
                PcKit.Label(button.transform, "Text", text, 0f, 0f, w, 34f, 15f, PcTheme.Of(PcSurface.Button).T1, true, false, TMPro.TextAlignmentOptions.Center);
            }
            Element next = choosing && picked.IsValid ? ElementLoader.GetElement(picked) : null;
            Facts(page, target, def, now, next);
            if (choosing)
            {
                Choices(page, target, def, now, redraw);
            }
        }

        private static void Facts(PcPage page, GameObject target, BuildingDef def, Element now, Element next)
        {
            List<PcPage.Fact> facts = new List<PcPage.Fact>
            {
                Compared(PcSelectionText.Conductivity, UI.ELEMENTAL.THERMALCONDUCTIVITY.NAME, now, next, one => Conductivity(one, def)),
                Compared(PcSelectionText.HeatCapacity, UI.ELEMENTAL.SHC.NAME, now, next, one => Number(GameUtil.GetDisplaySHC(one.specificHeatCapacity))),
                Compared(PcSelectionText.MeltsAt, UI.ELEMENTAL.MELTINGPOINT.NAME, now, next, one => GameUtil.GetFormattedTemperature(one.highTemp)),
            };
            if (next != null)
            {
                if (def.Overheatable)
                {
                    facts.Add(Compared(PcSelectionText.OverheatsAt, null, now, next, one => GameUtil.GetFormattedTemperature(def.OverheatTemperature + Overheat(one))));
                }
                page.Facts(facts, true);
                return;
            }
            if (DlcManager.FeatureRadiationEnabled())
            {
                facts.Add(new PcPage.Fact(PcSelectionText.BlocksRadiation, () => target == null ? string.Empty : GameUtil.GetFormattedPercent(GameUtil.GetRadiationAbsorptionPercentage(Grid.PosToCell(target)) * 100f)));
            }
            if (target.TryGetComponent(out DecorProvider decor))
            {
                facts.Add(Decor(decor));
            }
            if (target.TryGetComponent(out BuildingComplete complete) && complete.creationTime > 0f)
            {
                facts.Add(new PcPage.Fact(PcSelectionText.Built, () => complete == null ? string.Empty : string.Format(PcSelectionText.CyclesAgo, Mathf.RoundToInt((GameClock.Instance.GetTime() - complete.creationTime) / 600f))));
            }
            page.Facts(facts, false);
        }

        public static PcPage.Fact Decor(DecorProvider decor)
        {
            return new PcPage.Fact(PcSelectionText.Decor, () => decor == null ? string.Empty : GameUtil.AddPositiveSign(GameUtil.GetFormattedInt(decor.decor.GetTotalValue()), decor.decor.GetTotalValue() > 0f),
                string.Format(PcSelectionText.DecorReach, decor.decorRadius.GetTotalValue()));
        }

        /// <summary>A fact of the material, with the other's after it where that differs.</summary>
        private static PcPage.Fact Compared(string name, string gameName, Element now, Element next, Func<Element, string> value)
        {
            string a = value(now), b = next != null ? value(next) : a;
            string shown = a == b ? a : string.Format("<color=#{0}>{1} ></color> {2}", ColorUtility.ToHtmlStringRGB(T.T2), a, b);
            return new PcPage.Fact(name, () => shown, gameName != null ? PcGamePanel.NameOf(UiText.Plain(gameName)) : null);
        }

        private static void Choices(PcPage page, GameObject target, BuildingDef def, Element now, System.Action redraw)
        {
            Recipe.Ingredient need = def.CraftRecipe.Ingredients[0];
            WorldInventory stock = target.GetMyWorld().worldInventory;
            bool free = DebugHandler.InstantBuildMode || Game.Instance.SandboxModeActive;
            Func<Tag, float> amount = tag => stock.GetAmount(tag, true);
            if (picked.IsValid)
            {
                bool can = free || amount(picked) >= need.amount;
                string name = UiText.Plain(picked.ProperName()), mass = GameUtil.GetFormattedMass(need.amount);
                page.Space(8f);
                page.Button(can ? string.Format(PcSelectionText.ChangeTo, name, mass) : string.Format(PcSelectionText.OnlyOf, name, GameUtil.GetFormattedMass(amount(picked)), mass), null, can, () =>
                {
                    target.GetComponent<Reconstructable>().RequestReconstruct(picked);
                    Reset();
                    redraw();
                }, true);
            }
            page.Space(8f);
            foreach (Tag tag in MaterialSelector.GetValidMaterials(need.tag, true).Where(tag => tag != now.tag && (amount(tag) > 0f || DiscoveredResources.Instance.IsDiscovered(tag))).OrderByDescending(tag => amount(tag) >= need.amount)
                .ThenBy(tag => UiText.Plain(tag.ProperName())))
            {
                Tag one = tag;
                Element element = ElementLoader.GetElement(one);
                bool enough = free || amount(one) >= need.amount;
                Tuple<Sprite, Color> picture = Def.GetUISprite(one);
                string about = element == null ? null : def.Overheatable ? string.Format(PcSelectionText.OverheatsAtValue, GameUtil.GetFormattedTemperature(def.OverheatTemperature + Overheat(element)))
                    : string.Format(PcSelectionText.ConductivityValue, Conductivity(element, def));
                page.Thing(picture?.first, picture?.second, UiText.Plain(one.ProperName()), about == null ? (Func<string>)null : () => about, () => amount(one) > 0f ? GameUtil.GetFormattedMass(amount(one)) : (string)PcSelectionText.None,
                    null, () => enough ? T.T0 : T.Att, () =>
                    {
                        picked = one;
                        redraw();
                    }, false, true, picked == one, !enough);
            }
        }
    }
}
