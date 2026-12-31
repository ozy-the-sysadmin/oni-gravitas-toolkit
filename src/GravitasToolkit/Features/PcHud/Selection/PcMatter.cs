using System;
using System.Collections.Generic;
using Klei.AI;
using OniKit.Ui;
using STRINGS;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>A material by itself: a loose piece, a natural tile, a liquid or a gas. What it gives off, its facts, and what it does as a building material. The game's text about it is under Details.</summary>
    internal static class PcMatter
    {
        /// <summary>Statuses the card says in its own way.</summary>
        private static readonly HashSet<string> ownStates = new HashSet<string>
        {
            "ElementalCategory", "ElementalTemperature", "ElementalMass", "ElementalDisease", "ElementalState", "BackwallMass", "BackwallTemperature", "OreMass", "OreTemp",
            "SublimationEmitting", "SublimationBlocked", "SublimationOverpressure", "EmittingOxygenAvg", "EmittingGasAvg", "EmittingBlockedHighPressure", "EmittingBlockedLowTemperature",
        };

        private static readonly HashSet<string> ownLines = new HashSet<string>
        {
            "element_name", "element_mass", "temperature", "disease", "shc", "tc", "melting_point", "freezepoint", "vapourizationpoint", "dewpoint", "overheat", "radiationabsorption", "Decor", "DecorRadius",
        };

        private static PcTheme T => PcTheme.Current;

        public static Element Of(GameObject target)
        {
            if (target.TryGetComponent(out ICellSelectionProxy cell))
            {
                return cell.Element == null || cell.Element.IsVacuum ? null : cell.Element;
            }
            return target.TryGetComponent(out ElementChunk _) && target.TryGetComponent(out PrimaryElement body) ? body.Element : null;
        }

        public static bool Serves(GameObject target) => Of(target) != null;

        public static bool Tells(StatusItem item) => ownStates.Contains(item.Id);

        /// <summary>Its mass and temperature, also for a cell.</summary>
        public static string Subtitle(GameObject target)
        {
            float mass, temperature;
            if (target.TryGetComponent(out CellSelectionObject cell))
            {
                mass = cell.Mass;
                temperature = cell.temperature;
            }
            else if (target.TryGetComponent(out BackwallSelectionObject wall))
            {
                mass = wall.Mass;
                temperature = wall.temperature;
            }
            else
            {
                PrimaryElement body = target.GetComponent<PrimaryElement>();
                mass = body.Mass;
                temperature = body.Temperature;
            }
            return string.Format(PcSelectionText.Subtitle, GameUtil.GetFormattedMass(mass), GameUtil.GetFormattedTemperature(temperature));
        }

        public static void Draw(PcPage page, GameObject target)
        {
            Element element = Of(target);
            GivesOff(page, target, element);
            page.Section(PcSelectionText.Properties);
            page.Facts(Facts(target, element), false);
            List<PcPage.Fact> uses = new List<PcPage.Fact>();
            HashSet<string> told = new HashSet<string> { PcGamePanel.NameOf(UiText.Plain(UI.BUILDINGEFFECTS.DECORPROVIDED)) };
            foreach (AttributeModifier modifier in element.attributeModifiers)
            {
                bool heat = modifier.AttributeId == Db.Get().BuildingAttributes.OverheatTemperature.Id;
                string name = heat ? (string)PcSelectionText.OverheatsAt : UiText.Plain(modifier.GetName()), value = UiText.Plain(modifier.GetFormattedString());
                Klei.AI.Attribute attribute = Db.Get().BuildingAttributes.TryGet(modifier.AttributeId) ?? Db.Get().Attributes.TryGet(modifier.AttributeId);
                name = heat || attribute == null ? name : UiText.Plain(attribute.Name);
                told.Add(name);
                told.Add(attribute != null ? UiText.Plain(attribute.Name) : name);
                uses.Add(new PcPage.Fact(name, () => value));
            }
            if (uses.Count > 0 && element.IsSolid)
            {
                page.Section(PcSelectionText.AsMaterial);
                page.Facts(uses, false);
            }
            PcDetails.Rest(page, target, ownLines, told);
        }

        /// <summary>The game's text about it.</summary>
        public static void DrawAbout(PcPage page, GameObject target)
        {
            page.Space(14f);
            page.Paragraph(Of(target).Description());
        }

        private static void GivesOff(PcPage page, GameObject target, Element element)
        {
            if (target.TryGetComponent(out Sublimates loose))
            {
                Element gas = ElementLoader.FindElementByHash(loose.info.sublimatedElement);
                Tuple<Sprite, Color> picture = Def.GetUISprite(gas);
                page.Section(PcSelectionText.GivesOff);
                Color colour = T.T2;
                page.Thing(picture?.first, picture?.second, UiText.Plain(gas.name), () =>
                {
                    colour = T.Att;
                    switch (loose == null ? Sublimates.EmitState.Emitting : loose.lastEmitState)
                    {
                        case Sublimates.EmitState.BlockedOnPressure: return PcSelectionText.StoppedPressure;
                        case Sublimates.EmitState.BlockedOnTemperature: return PcSelectionText.StoppedCold;
                        default: return string.Empty;
                    }
                }, () => loose == null ? string.Empty : PcDetails.PerSecond(loose.lastEmitState == Sublimates.EmitState.Emitting ? loose.AvgFlowRate() : 0f), () => colour);
            }
            else if (target.TryGetComponent(out CellSelectionObject cell) && element.sublimateId != 0)
            {
                Element gas = ElementLoader.FindElementByHash(element.sublimateId);
                Tuple<Sprite, Color> picture = Def.GetUISprite(gas);
                page.Section(PcSelectionText.GivesOff);
                page.Thing(picture?.first, picture?.second, UiText.Plain(gas.name), () => cell == null || !Blocked(cell) ? string.Empty : (string)PcSelectionText.StoppedPressure,
                    () => cell == null || Blocked(cell) ? "0" : PcDetails.PerSecond(cell.FlowRate), () => T.Att);
            }
        }

        private static bool Blocked(CellSelectionObject cell)
        {
            return cell.Selectable.HasStatusItem(Db.Get().MiscStatusItems.SublimationBlocked) || cell.Selectable.HasStatusItem(Db.Get().MiscStatusItems.SublimationOverpressure);
        }

        private static List<PcPage.Fact> Facts(GameObject target, Element element)
        {
            List<PcPage.Fact> facts = new List<PcPage.Fact>();
            void Add(string name, string value, string tip = null) => facts.Add(new PcPage.Fact(name, () => value, tip));
            if (element.IsSolid)
            {
                Add(PcSelectionText.MeltsAt, GameUtil.GetFormattedTemperature(element.highTemp));
                string hard = UiText.Plain(GameUtil.GetHardnessString(element, false));
                int bracket = hard.LastIndexOf(" (", StringComparison.Ordinal);
                Add(PcSelectionText.Hardness, bracket > 0 ? hard.Substring(bracket + 2).TrimEnd(')') : hard, hard);
            }
            else
            {
                Add(element.IsLiquid ? PcSelectionText.FreezesAt : PcSelectionText.CondensesAt, GameUtil.GetFormattedTemperature(element.lowTemp));
                if (element.IsLiquid)
                {
                    Add(PcSelectionText.BoilsAt, GameUtil.GetFormattedTemperature(element.highTemp));
                }
            }
            Add(PcSelectionText.HeatCapacity, PcMaterialFacts.Number(GameUtil.GetDisplaySHC(element.specificHeatCapacity)), PcGamePanel.NameOf(UiText.Plain(UI.ELEMENTAL.SHC.NAME)));
            Add(PcSelectionText.Conductivity, PcMaterialFacts.Number(GameUtil.GetDisplayThermalConductivity(element.thermalConductivity)), PcGamePanel.NameOf(UiText.Plain(UI.ELEMENTAL.THERMALCONDUCTIVITY.NAME)));
            if (DlcManager.FeatureRadiationEnabled())
            {
                facts.Add(new PcPage.Fact(PcSelectionText.BlocksRadiation, () => target == null ? string.Empty : GameUtil.GetFormattedPercent(GameUtil.GetRadiationAbsorptionPercentage(Grid.PosToCell(target)) * 100f)));
            }
            if (target.TryGetComponent(out DecorProvider decor))
            {
                facts.Add(PcMaterialFacts.Decor(decor));
            }
            PrimaryElement body = target.GetComponent<PrimaryElement>();
            CellSelectionObject cell = target.GetComponent<CellSelectionObject>();
            if (body != null && body.DiseaseCount > 0 || cell != null && cell.diseaseCount > 0)
            {
                facts.Add(new PcPage.Fact(PcSelectionText.Germs, () => body != null ? UiText.Plain(GameUtil.GetFormattedDiseaseAmount(body.DiseaseCount)) : cell != null ? UiText.Plain(GameUtil.GetFormattedDiseaseAmount(cell.diseaseCount)) : string.Empty));
            }
            return facts;
        }
    }
}
