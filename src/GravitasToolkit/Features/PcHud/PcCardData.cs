using System.Collections.Generic;
using GravitasToolkit.Features.Blueprints;
using GravitasToolkit.Features.SteamDeck;
using OniKit.Ui;
using STRINGS;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>The figures the building card shows for a material; <see cref="Name"/> is the sort by name.</summary>
    internal enum PcStat
    {
        Name,
        Conductivity,
        HeatCapacity,
        Melt,
        Absorption,
        Overheat,
        Blocks,
        Stock,
    }

    /// <summary>One line of the card's Takes / Does / Around it columns.</summary>
    internal sealed class PcCardFact
    {
        public string Key;
        public string Value;
        public string Tip;
        public Sprite Icon;
        public Color Tint = Color.white;

        /// <summary>0 plain, 1 good (accent green), 2 costly (attention).</summary>
        public int Tone;

        /// <summary>A product of the building's converter: the column is called Makes when every line is one.</summary>
        public bool Product;
    }

    /// <summary>A material the game offers for one ingredient, with what the card needs to show and sort it.</summary>
    internal sealed class PcCardMaterial
    {
        public Tag Tag;
        public string Name;
        public Element Element;
        public Sprite Icon;
        public Color Tint;
        public float Stock;
        /// <summary>The stock covers the amount to build. A short one may still be picked (Plan without materials).</summary>
        public bool Enough;
    }

    /// <summary>
    /// What the building card reads about a building, once per building in hand: name, category and size, its one-line
    /// effect, the Takes / Does / Around it lines (the game's own requirement and effect descriptors, as its build menu
    /// lists them, and its converters' inputs and outputs), and which material stats matter for it (lit on the card):
    /// the overheat temperature for a building that overheats; conductivity and heat capacity, with equal weight, for one
    /// made to move heat (Tempshift Plate, Metal Tile, insulated or radiant pieces); radiation blocking for a tile or a
    /// door when radiation exists (Spaced Out). Also the number formats the card shares.
    /// </summary>
    internal sealed class PcCardData
    {
        private const int MaxFactRows = 4;
        private const float BuiltTileBlocking = 0.8f;
        private const float DoorBaseBlocking = 0.3f;
        private const float DoorMassBlocking = 0.7f;
        private const float DoorReferenceMass = 2000f;

        public BuildingDef Def;
        public string Name;
        public string Effect;

        /// <summary>The first sentence of a description: the card shows one line, two at most.</summary>
        private static string FirstSentence(string text)
        {
            text = text.Trim();
            foreach (string end in new[] { ". ", "! ", "? " })
            {
                int i = text.IndexOf(end, System.StringComparison.Ordinal);
                if (i > 0)
                {
                    text = text.Substring(0, i + 1);
                }
            }
            return text;
        }
        public string Category;
        public readonly List<PcCardFact> Takes = new List<PcCardFact>();
        public readonly List<PcCardFact> Outs = new List<PcCardFact>();
        public readonly List<PcCardFact> Around = new List<PcCardFact>();
        public readonly List<PcStat> Lit = new List<PcStat>();

        /// <summary>Radiation exists in this game (Spaced Out): the absorption row shows.</summary>
        public bool Radiation;

        /// <summary>The building blocks radiation as a solid cell (tiles, doors) and radiation exists.</summary>
        public bool Blocker;
        private bool door;

        /// <summary>Every line of the Does column is a product of the building.</summary>
        public bool Makes => Outs.Count > 0 && Outs.TrueForAll(f => f.Product);

        public int FactRows => Mathf.Max(1, Mathf.Max(Takes.Count, Mathf.Max(Outs.Count, Around.Count)));

        public static PcCardData For(BuildingDef def)
        {
            var data = new PcCardData
            {
                Def = def,
                Name = UI.StripLinkFormatting(def.Name),
                Effect = FirstSentence(UiText.Plain(UI.StripLinkFormatting(def.Effect)).Replace('\n', ' ')),
                Radiation = DlcManager.FeatureRadiationEnabled(),
            };
            data.door = def.BuildingComplete != null && def.BuildingComplete.GetComponent<Door>() != null;
            data.Blocker = data.Radiation && (def.IsFoundation || data.door);
            string size = string.Format(PcCardText.Size, def.WidthInCells, def.HeightInCells);
            string category = CategoryOf(def);
            data.Category = string.IsNullOrEmpty(category) ? size : string.Format(PcCardText.CategorySize, category, size);
            data.ReadFacts();
            data.ReadLit();
            return data;
        }

        private static string CategoryOf(BuildingDef def)
        {
            foreach (PlanScreen.PlanInfo info in TUNING.BUILDINGS.PLANORDER)
            {
                foreach (KeyValuePair<string, string> entry in info.buildingAndSubcategoryData)
                {
                    if (entry.Key == def.PrefabID)
                    {
                        string key = "STRINGS.UI.BUILDCATEGORIES." + HashCache.Get().Get(info.category).ToUpperInvariant() + ".NAME";
                        return Strings.TryGet(key, out StringEntry name) ? UI.StripLinkFormatting(name.String) : null;
                    }
                }
            }
            return null;
        }

        private void ReadLit()
        {
            if (Def.Overheatable)
            {
                Lit.Add(PcStat.Overheat);
            }
            else if (DeckMaterialCard.HeatMovers.Contains(Def.PrefabID) || !Mathf.Approximately(Def.ThermalConductivity, 1f))
            {
                Lit.Add(PcStat.Conductivity);
                Lit.Add(PcStat.HeatCapacity);
            }
            if (Blocker)
            {
                Lit.Add(PcStat.Blocks);
            }
        }

        // ---- Takes / Does / Around it ----

        /// <summary>
        /// The facts in the mock's words, from the building's own parts first (power, pipes, inputs and products,
        /// cooling, beds, runspeed, heat, decor, radiation); then any other game descriptor that carries a number
        /// (another mod's effects), so nothing measurable is lost. Descriptors without a figure ("Auto Inputs",
        /// "Enable/Disable", pipe names) are left out.
        /// </summary>
        private void ReadFacts()
        {
            GameObject go = Def.BuildingComplete;
            if (go == null)
            {
                return;
            }
            var requirements = new List<Descriptor>();
            var effects = new List<Descriptor>();
            GameUtil.DescribedConverterCache cache = GameUtil.DescribedConverterCache.New();
            try
            {
                GameUtil.PartitionBuildingDescriptors(go, false, ref cache, requirements, effects, out _);
            }
            finally
            {
                cache.Recycle();
            }
            var known = new HashSet<string>
            {
                KeyOf(UI.BUILDINGEFFECTS.REQUIRESPOWER), KeyOf(UI.BUILDINGEFFECTS.ENERGYCONSUMED),
                KeyOf(UI.BUILDINGEFFECTS.ENERGYGENERATED), KeyOf(UI.BUILDINGEFFECTS.HEATGENERATED),
                KeyOf(UI.BUILDINGEFFECTS.OVERHEAT_TEMP), KeyOf(UI.BUILDINGEFFECTS.MINIMUM_TEMP),
                KeyOf(UI.BUILDINGEFFECTS.GASCOOLING), KeyOf(UI.BUILDINGEFFECTS.LIQUIDCOOLING),
                KeyOf(UI.BUILDINGEFFECTS.DUPLICANTMOVEMENTBOOST), KeyOf(UI.BUILDINGEFFECTS.DECORPROVIDED),
            };

            // Takes.
            if (Def.RequiresPowerInput)
            {
                Add(Takes, Named(PcCardText.Power, GameUtil.GetFormattedWattage(Def.EnergyConsumptionWhenActive), "overlay_power", 0));
            }
            foreach (ElementConverter converter in go.GetComponents<ElementConverter>())
            {
                if (converter.consumedElements != null)
                {
                    foreach (ElementConverter.ConsumedElement input in converter.consumedElements)
                    {
                        Add(Takes, Element(input.Tag, input.MassConsumptionRate, 0, false));
                    }
                }
                if (converter.outputElements != null)
                {
                    foreach (ElementConverter.OutputElement output in converter.outputElements)
                    {
                        if (output.massGenerationRate > 0f)
                        {
                            Add(Outs, Element(output.elementHash.CreateTag(), output.massGenerationRate, 1, true));
                        }
                    }
                }
            }
            if (go.TryGetComponent(out EnergyGenerator generator) && generator.formula.inputs != null)
            {
                foreach (EnergyGenerator.InputItem input in generator.formula.inputs)
                {
                    Add(Takes, Element(input.tag, input.consumptionRate, 0, false));
                }
            }
            if (Def.GeneratorWattageRating > 0f)
            {
                PcCardFact power = Named(PcCardText.Power, GameUtil.GetFormattedWattage(Def.GeneratorWattageRating), "overlay_power", 1);
                power.Product = true;
                Add(Outs, power);
            }
            if (generator != null && generator.formula.outputs != null)
            {
                foreach (EnergyGenerator.OutputItem output in generator.formula.outputs)
                {
                    Add(Outs, Element(output.element.CreateTag(), output.creationRate, 1, true));
                }
            }
            if (Takes.Count == 0 || (Takes.Count == 1 && Def.RequiresPowerInput))
            {
                // No input named: the pipes say how it is fed (one line for intake and output of the same kind).
                Pipe(Def.InputConduitType);
                if (Def.OutputConduitType != Def.InputConduitType)
                {
                    Pipe(Def.OutputConduitType);
                }
            }

            // Does.
            if (go.TryGetComponent(out AirConditioner conditioner))
            {
                string by = GameUtil.GetFormattedTemperature(Mathf.Abs(conditioner.temperatureDelta), GameUtil.TimeSlice.None,
                    GameUtil.TemperatureInterpretation.Relative);
                LocString key = conditioner.temperatureDelta < 0f
                    ? (conditioner.isLiquidConditioner ? PcCardText.CoolsLiquid : PcCardText.CoolsGas)
                    : (conditioner.isLiquidConditioner ? PcCardText.HeatsLiquid : PcCardText.HeatsGas);
                Add(Outs, Named(key, by, "overlay_temperature", conditioner.temperatureDelta < 0f ? 1 : 2));
            }
            if (go.GetComponent<Bed>() != null)
            {
                Add(Outs, Named(PcCardText.Sleeps, PcCardText.OneDuplicant, null, 0));
            }
            if (go.TryGetComponent(out SimCellOccupier occupier) && !Mathf.Approximately(occupier.movementSpeedMultiplier, 1f))
            {
                float change = (occupier.movementSpeedMultiplier - 1f) * 100f;
                Add(Outs, Named(PcCardText.Runspeed, GameUtil.AddPositiveSign(GameUtil.GetFormattedPercent(change), change > 0f),
                    null, change > 0f ? 1 : 2));
            }

            // Around it.
            foreach (Descriptor d in effects)
            {
                PcCardFact fact = Fact(d, true);
                if (fact.Key == KeyOf(UI.BUILDINGEFFECTS.HEATGENERATED) && HeatRate(fact.Value, out float kdtu))
                {
                    var heat = Named(PcCardText.Heat, Signed(kdtu) + UI.UNITSUFFIXES.HEAT.KDTU_S, "overlay_temperature", kdtu > 0f ? 2 : 1);
                    heat.Tip = fact.Tip;
                    Add(Around, heat);
                    break;
                }
            }
            if (Def.BaseDecor != 0f)
            {
                Add(Around, Named(string.Format(Def.BaseDecorRadius == 1 ? PcCardText.ReachOne : PcCardText.Reach, PcCardText.Decor, Def.BaseDecorRadius),
                    GameUtil.AddPositiveSign(GameUtil.GetFormattedInt(Def.BaseDecor), Def.BaseDecor > 0f), "overlay_decor",
                    Def.BaseDecor > 0f ? 1 : 2));
            }
            if (Radiation && go.TryGetComponent(out RadiationEmitter emitter) && emitter.emitRads > 0f)
            {
                Add(Around, Named(PcCardText.RadiationOut, GameUtil.GetFormattedRads(emitter.emitRads, GameUtil.TimeSlice.PerCycle),
                    "overlay_radiation", 2));
            }

            // Anything else measurable the game (or another mod) describes.
            var shown = new HashSet<string>();
            foreach (List<PcCardFact> list in new[] { Takes, Outs, Around })
            {
                foreach (PcCardFact f in list)
                {
                    shown.Add(f.Key);
                }
            }
            foreach (Descriptor d in requirements)
            {
                Extra(Takes, Fact(d, false), known, shown);
            }
            foreach (Descriptor d in effects)
            {
                Extra(Outs, Fact(d, true), known, shown);
            }
        }

        private static void Extra(List<PcCardFact> list, PcCardFact fact, HashSet<string> known, HashSet<string> shown)
        {
            if (fact == null || known.Contains(fact.Key) || shown.Contains(fact.Key) || !HasDigit(fact.Key + fact.Value))
            {
                return;
            }
            shown.Add(fact.Key);
            Add(list, fact);
        }

        private static bool HasDigit(string text)
        {
            foreach (char c in text)
            {
                if (char.IsDigit(c))
                {
                    return true;
                }
            }
            return false;
        }

        private void Pipe(ConduitType type)
        {
            switch (type)
            {
                case ConduitType.Liquid:
                    Add(Takes, Named(PcCardText.LiquidPipe, string.Empty, "overlay_liquidvent", 0));
                    break;
                case ConduitType.Gas:
                    Add(Takes, Named(PcCardText.GasPipe, string.Empty, "overlay_gasvent", 0));
                    break;
                case ConduitType.Solid:
                    Add(Takes, Named(PcCardText.Conveyor, string.Empty, "overlay_conveyor", 0));
                    break;
            }
        }

        private static PcCardFact Named(string key, string value, string sprite, int tone)
        {
            return new PcCardFact { Key = key, Value = value, Tone = tone, Icon = sprite != null ? Assets.GetSprite(sprite) : null };
        }

        /// <summary>The game's heat line in kDTU per second ("+585.06 kDTU (Approximate Value)", "+1,250 DTU/s").</summary>
        private static bool HeatRate(string value, out float kdtu)
        {
            kdtu = 0f;
            var digits = new System.Text.StringBuilder();
            bool started = false;
            foreach (char c in value)
            {
                if (char.IsDigit(c) || c == '.' || (c == '-' && !started) || c == '−')
                {
                    digits.Append(c == '−' ? '-' : c);
                    started = true;
                }
                else if (c == ',' && started)
                {
                    continue;
                }
                else if (started)
                {
                    break;
                }
            }
            if (!float.TryParse(digits.ToString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out kdtu))
            {
                return false;
            }
            if (value.IndexOf(UI.UNITSUFFIXES.HEAT.KDTU.ToString().Trim(), System.StringComparison.Ordinal) < 0)
            {
                kdtu /= 1000f;
            }
            return true;
        }

        private static string Signed(float value)
        {
            string number = Mathf.Abs(value) >= 10f ? GameUtil.GetFormattedInt(value) : value.ToString("0.##", System.Globalization.CultureInfo.CurrentCulture);
            return value > 0f ? "+" + number : number;
        }

        private static void Add(List<PcCardFact> list, PcCardFact fact)
        {
            if (fact != null && list.Count < MaxFactRows && !string.IsNullOrEmpty(fact.Key))
            {
                list.Add(fact);
            }
        }

        private static PcCardFact Element(Tag tag, float rate, int tone, bool product)
        {
            var fact = new PcCardFact
            {
                Key = tag.ProperNameStripLink(),
                // Short, as in the mock ("888 g/s"); the per-cycle figure would not fit a third of the card.
                Value = GameUtil.GetFormattedMass(rate, GameUtil.TimeSlice.None,
                    rate >= 0.9995f ? GameUtil.MetricMassFormat.Kilogram : GameUtil.MetricMassFormat.UseThreshold) + UI.UNITSUFFIXES.PERSECOND,
                Tone = tone,
                Product = product,
            };
            fact.Icon = DeckMaterialCard.Icon(tag, out fact.Tint);
            return fact;
        }

        /// <summary>A descriptor as key and value ("Power: 1.2 kW"), its tooltip kept; an icon for the usual networks.</summary>
        private static PcCardFact Fact(Descriptor d, bool effect)
        {
            string raw = d.text ?? string.Empty;
            Split(raw, out string key, out string value);
            var fact = new PcCardFact
            {
                Key = key,
                Value = value,
                Tip = UiText.Plain(UI.StripLinkFormatting(d.tooltipText ?? string.Empty)),
                Tone = !effect || value.Length == 0 ? 0 : value[0] == '+' ? 1 : value[0] == '-' || value[0] == '−' ? 2 : 0,
            };
            fact.Icon = NetworkIcon(raw);
            return fact;
        }

        private static Sprite NetworkIcon(string raw)
        {
            string name = raw.Contains("\"POWER\"") ? "overlay_power"
                : raw.Contains("\"LIQUIDPIPING\"") ? "overlay_liquidvent"
                : raw.Contains("\"GASPIPING\"") ? "overlay_gasvent"
                : raw.Contains("\"SOLIDTRANSPORT\"") || raw.Contains("\"SOLIDCONVEYOR\"") ? "overlay_conveyor"
                : raw.Contains("\"LOGIC\"") ? "overlay_logic"
                : null;
            return name != null ? Assets.GetSprite(name) : null;
        }

        /// <summary>The words before the colon of a game descriptor ("Heat" of "Heat: +{0}/s").</summary>
        private static string KeyOf(string format)
        {
            Split(format, out string key, out _);
            return key;
        }

        private static void Split(string text, out string key, out string value)
        {
            string plain = UiText.Plain(UI.StripLinkFormatting(text)).Trim().TrimStart('•', ' ');
            int paren = plain.IndexOf(" (", System.StringComparison.Ordinal);
            if (paren > 0 && plain.EndsWith(")", System.StringComparison.Ordinal))
            {
                plain = plain.Substring(0, paren);
            }
            int colon = plain.LastIndexOf(": ", System.StringComparison.Ordinal);
            if (colon > 0)
            {
                key = plain.Substring(0, colon).Trim();
                value = plain.Substring(colon + 2).Trim();
            }
            else
            {
                key = plain;
                value = string.Empty;
            }
        }

        // ---- Materials ----

        /// <summary>The materials one ingredient's selector offers, in the game's order.</summary>
        public static List<PcCardMaterial> Materials(MaterialSelector selector)
        {
            var list = new List<PcCardMaterial>();
            foreach (Tag tag in DeckPlacing.Candidates(selector))
            {
                var m = new PcCardMaterial
                {
                    Tag = tag,
                    Name = tag.ProperNameStripLink(),
                    Element = ElementLoader.GetElement(tag),
                    Stock = BlueprintGame.Stock(tag),
                };
                m.Enough = InStock(selector, m.Stock);
                m.Icon = DeckMaterialCard.Icon(tag, out m.Tint);
                list.Add(m);
            }
            return list;
        }

        /// <summary>
        /// Whether a stock covers what the ingredient takes. Not MaterialSelector.IsEnoughMass, which says what can be
        /// picked: with Plan without materials that is every discovered material.
        /// </summary>
        public static bool InStock(MaterialSelector selector, float stock) =>
            stock >= selector.activeMass || DebugHandler.InstantBuildMode || Game.Instance.SandboxModeActive;

        /// <summary>A stat's value for sorting (higher sorts first; NaN when the material has none).</summary>
        public float Number(PcStat stat, PcCardMaterial m)
        {
            Element e = m.Element;
            switch (stat)
            {
                case PcStat.Stock: return m.Stock;
                case PcStat.Conductivity:
                    // Insulating pieces want the lowest conductivity first.
                    return e == null ? float.NaN : DeckMaterialCard.Conductivity(Def, e) * (Def.ThermalConductivity < 1f ? -1f : 1f);
                case PcStat.HeatCapacity: return e == null ? float.NaN : e.specificHeatCapacity;
                case PcStat.Melt: return e == null ? float.NaN : DeckMaterialCard.Melting(e);
                case PcStat.Absorption: return e == null ? float.NaN : e.radiationAbsorptionFactor;
                case PcStat.Overheat: return e == null || !Def.Overheatable ? float.NaN : DeckMaterialCard.Overheat(Def, e);
                case PcStat.Blocks: return e == null ? float.NaN : Blocking(e);
                default: return 0f;
            }
        }

        /// <summary>What the built piece blocks of the radiation through its cell (the game's absorption rule, 0-1).</summary>
        private float Blocking(Element e)
        {
            if (!door)
            {
                return Mathf.Clamp01(e.radiationAbsorptionFactor * BuiltTileBlocking);
            }
            float mass = 0f;
            foreach (float m in Def.Mass)
            {
                mass += m;
            }
            float perCell = mass / Mathf.Max(1, Def.WidthInCells * Def.HeightInCells);
            return Mathf.Clamp01(e.radiationAbsorptionFactor * (DoorBaseBlocking + DoorMassBlocking * perCell / DoorReferenceMass));
        }

        /// <summary>A stat as number and unit; false when the material has none ("never" for overheat, a dash otherwise).</summary>
        public bool Format(PcStat stat, PcCardMaterial m, out string value, out string unit)
        {
            unit = string.Empty;
            value = null;
            if (stat == PcStat.Stock)
            {
                value = Amount(m.Tag, m.Stock, out unit);
                return true;
            }
            float n = Number(stat, m);
            if (float.IsNaN(n) || m.Element == null)
            {
                value = stat == PcStat.Overheat || stat == PcStat.Melt ? (string)PcCardText.Never : "—";
                return false;
            }
            switch (stat)
            {
                case PcStat.Conductivity:
                    value = MaterialProperties.FormatSmall(GameUtil.GetDisplayThermalConductivity(Mathf.Abs(n)));
                    break;
                case PcStat.HeatCapacity:
                    value = GameUtil.GetDisplaySHC(n).ToString("0.000");
                    break;
                case PcStat.Melt:
                case PcStat.Overheat:
                    value = GameUtil.GetConvertedTemperature(n).ToString("N0");
                    unit = GameUtil.GetTemperatureUnitSuffix();
                    break;
                case PcStat.Absorption:
                    value = n.ToString("0.00");
                    break;
                case PcStat.Blocks:
                    value = (n * 100f).ToString("N0");
                    unit = "%";
                    break;
            }
            return true;
        }

        /// <summary>As the game counts the material: pieces (a gasket), without a unit, or a mass.</summary>
        public static string Amount(Tag tag, float amount, out string unit)
        {
            if (GameTags.DisplayAsUnits.Contains(tag))
            {
                unit = string.Empty;
                return Mathf.Max(0f, amount).ToString("N0");
            }
            return Mass(amount, out unit);
        }

        public static string Amount(Tag tag, float amount)
        {
            string value = Amount(tag, amount, out string unit);
            return unit.Length > 0 ? value + " " + unit : value;
        }

        /// <summary>A mass as number and unit: kilograms under a tonne, else tonnes with one decimal.</summary>
        public static string Mass(float kg, out string unit)
        {
            if (kg >= 1000f)
            {
                unit = UI.UNITSUFFIXES.MASS.TONNE.ToString().Trim();
                return (kg / 1000f).ToString("N1");
            }
            unit = UI.UNITSUFFIXES.MASS.KILOGRAM.ToString().Trim();
            return Mathf.Max(0f, kg).ToString("N0");
        }

        public static string StatName(PcStat stat)
        {
            switch (stat)
            {
                case PcStat.Conductivity: return PcCardText.Conductivity;
                case PcStat.HeatCapacity: return PcCardText.HeatCapacity;
                case PcStat.Melt: return PcCardText.MeltsAt;
                case PcStat.Absorption: return PcCardText.RadAbsorption;
                case PcStat.Overheat: return PcCardText.OverheatsAt;
                case PcStat.Blocks: return PcCardText.BlocksRadiation;
                case PcStat.Stock: return PcCardText.InStore;
                default: return PcCardText.SortName;
            }
        }
    }
}
