using System;
using System.Collections.Generic;
using System.Linq;
using Database;
using OniKit.Ui;
using STRINGS;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// What there is to know of a building, on its first page or, where a long list fills that one, under Details: its plan with what it uses and makes now, against what it can, and why it gets too little
    /// (<see cref="PcPlan"/>), its limits and effects, and its material. What the game or another mod says beyond that follows as lines (<see cref="Rest"/>).
    /// </summary>
    internal static class PcDetails
    {
        /// <summary>A rate this close to the full one is the full one: the game's is an average over seconds.</summary>
        private const float Full = 0.97f;

        private const float Near = 15f;

        /// <summary>The lines of the game's Properties the page has in its own way, by the id the game gives them.</summary>
        private static readonly HashSet<string> ownLines = new HashSet<string>
        {
            "element_name", "element_mass", "element_age", "uptime_name", "temperature", "disease", "shc", "tc", "insulated", "melting_point", "radiationabsorption", "Decor", "DecorRadius",
        };

        /// <summary>Statuses that say what the rows say.</summary>
        private static readonly HashSet<string> ownStates = new HashSet<string>
        {
            "ElementConverterInput", "ElementConverterOutput", "ElementConsumer", "EmittingElement", "EmittingOxygenAvg", "EmittingGasAvg", "EmittingLiquidAvg", "Wattage", "JoulesAvailable", "Working", "OperatingEnergy", "STEAMTURBINE_ACTIVE", "TURBINE_ACTIVE_WATTAGE", "SolarPanelWattage", "ModuleSolarPanelWattage", "SteamTurbineWattage", "Normal", "WireCircuitStatus", "WireMaxWattageStatus", "WireNominal",
        };

        /// <summary>Names of the game's effects the rows have; filled as they are drawn.</summary>
        private static readonly HashSet<string> told = new HashSet<string>();

        private static PcTheme T => PcTheme.Current;

        public static bool Serves(GameObject target) => target.TryGetComponent(out BuildingComplete _);

        /// <summary>Whether a status of the game is in the rows already.</summary>
        public static bool Tells(GameObject target, StatusItem item) => ownStates.Contains(item.Id) || HasState(target) && !PcProduction.Serves(target) && Halts(target, item) || item.Id == "StorageLocker" && target.TryGetComponent(out Reservoir _);

        // ---- Its state, under the name ----

        /// <summary>A building that turns one thing into another says whether it does; production buildings have their own (<see cref="PcProduction.State"/>).</summary>
        public static bool HasState(GameObject target)
        {
            return Serves(target) && target.TryGetComponent(out Operational _)
                && (target.TryGetComponent(out ElementConverter _) || target.TryGetComponent(out EnergyConsumer _) || target.TryGetComponent(out Generator generator) && !(generator is PowerTransformer));
        }

        /// <summary>The status that says why it is stopped, where the game does not call that a problem: automation, or the player.</summary>
        private static bool Halt(GameObject target, out StatusItemGroup.Entry why)
        {
            StatusItemGroup group = target.TryGetComponent(out KSelectable selectable) ? selectable.GetStatusItemGroup() : null;
            for (int i = 0; group != null && i < group.Count; i++)
            {
                why = group[i];
                if (Halts(target, why.item))
                {
                    return true;
                }
            }
            why = default;
            return false;
        }

        private static bool Halts(GameObject target, StatusItem item)
        {
            return item == Db.Get().BuildingStatusItems.BuildingDisabled
                || item.Id == "LogicOperationalInfo" && target.TryGetComponent(out Operational operational) && !operational.GetFlag(LogicOperationalController.LogicOperationalFlag);
        }

        public static string State(GameObject target, out Color colour)
        {
            Operational operational = target != null ? target.GetComponent<Operational>() : null;
            if (operational != null && operational.IsActive)
            {
                colour = T.Good;
                return PcSelectionText.Working;
            }
            if (operational != null && !operational.IsOperational)
            {
                colour = T.Bad;
                return Halt(target, out StatusItemGroup.Entry why) ? string.Format(PcSelectionText.Subtitle, PcSelectionText.Stopped, UiText.Plain(why.GetName())) : (string)PcSelectionText.Stopped;
            }
            colour = T.T2;
            return PcSelectionText.Idle;
        }

        // ---- The page ----

        /// <summary>What goes in and out, above the list that fills the first page.</summary>
        public static void DrawShort(PcPage page, GameObject target, System.Action redraw)
        {
            told.Clear();
            PcPlan plan = new PcPlan();
            Uses(plan, target, redraw);
            Makes(plan, target, redraw);
            plan.DrawShort(page);
        }

        /// <param name="settings">Draws what there is to do and set here: under the plan, above it where nothing flows. Null under Details.</param>
        /// <param name="others">Draws what the game's Status panel has beyond this, before the material.</param>
        public static void Draw(PcPage page, GameObject target, System.Action redraw, System.Action settings, System.Action others)
        {
            told.Clear();
            PcPlan plan = new PcPlan();
            List<PcPlan.Tile> tiles = new List<PcPlan.Tile>();
            Inside(plan, target);
            Uses(plan, target, redraw);
            Makes(plan, target, redraw);
            Limits(tiles, target);
            foreach (LocString line in new[]
            {
                UI.BUILDINGEFFECTS.DECORPROVIDED, UI.BUILDINGEFFECTS.REQUIRESLIQUIDINPUT, UI.BUILDINGEFFECTS.REQUIRESLIQUIDOUTPUT, UI.BUILDINGEFFECTS.REQUIRESLIQUIDOUTPUTS, UI.BUILDINGEFFECTS.REQUIRESGASINPUT,
                UI.BUILDINGEFFECTS.REQUIRESGASOUTPUT, UI.BUILDINGEFFECTS.REQUIRESGASOUTPUTS, UI.BUILDINGEFFECTS.REQUIRESPOWERGENERATOR,
            })
            {
                told.Add(PcGamePanel.NameOf(UiText.Plain(line)));
            }
            Known(target);
            Ports(target, told);
            SimpleInfoScreen info = PcGamePanel.Panel<SimpleInfoScreen>(PcGamePanel.Info);
            HashSet<string> written = new HashSet<string>();
            List<LocText> needs = Lines(info.requirementsPanel, told, written), effects = Lines(info.effectsPanel, told, written);
            // Where nothing flows, what it needs or does stands beside it instead.
            bool still = plan.In.Count + plan.Out.Count == 0;
            if (still)
            {
                plan.In.AddRange(Taken(needs).Select(PcPlan.FlowOf));
            }
            if (plan.Out.Count == 0)
            {
                plan.Out.AddRange(Taken(effects).Select(PcPlan.FlowOf));
                if (still && plan.Out.Count < MostLines && target.TryGetComponent(out DecorProvider decor) && decor.decor.GetTotalValue() > 0f)
                {
                    PcPage.Fact fact = PcMaterialFacts.Decor(decor);
                    plan.Out.Add(new PcPlan.Flow { Icon = Assets.GetSprite("overlay_decor"), Name = fact.Name, Value = fact.Value, Small = () => fact.Tip });
                }
            }
            if (still)
            {
                settings?.Invoke();
            }
            plan.Draw(page, target);
            if (!still)
            {
                settings?.Invoke();
            }
            tiles.AddRange(needs.Concat(effects).Select(PcPlan.TileOf));
            if (tiles.Count > 0)
            {
                page.Space(plan.In.Count + plan.Out.Count > 0 && (still || settings == null) ? 10f : 14f);
                PcPlan.Tiles(page, tiles);
            }
            Rest(page, target, ownLines, null);
            others();
            PcMaterialFacts.Draw(page, target, redraw);
        }

        private const int MostLines = 4;

        /// <summary>The first lines, taken out of the list.</summary>
        private static List<LocText> Taken(List<LocText> lines)
        {
            List<LocText> first = lines.Take(MostLines).ToList();
            lines.RemoveRange(0, first.Count);
            return first;
        }

        /// <summary>The names of its automation ports: the automation overlay shows them on the building.</summary>
        public static void Ports(GameObject building, HashSet<string> names)
        {
            if (!building.TryGetComponent(out LogicPorts ports))
            {
                return;
            }
            names.Add(UiText.Plain(UI.LOGIC_PORTS.INPUT_PORTS).Trim());
            names.Add(UiText.Plain(UI.LOGIC_PORTS.OUTPUT_PORTS).Trim());
            foreach (LogicPorts.Port port in (ports.inputPortInfo ?? Array.Empty<LogicPorts.Port>()).Concat(ports.outputPortInfo ?? Array.Empty<LogicPorts.Port>()))
            {
                names.Add(PcGamePanel.NameOf(UiText.Plain(port.description).Trim()));
            }
        }

        /// <summary>Lines of the game that another part of the card tells.</summary>
        private static void Known(GameObject target)
        {
            if (target.TryGetComponent(out Reservoir _))
            {
                Tell(UI.BUILDINGEFFECTS.STORAGECAPACITY);
            }
            if (target.TryGetComponent(out Battery _))
            {
                Tell(UI.BUILDINGEFFECTS.BATTERYCAPACITY);
            }
            if (target.TryGetComponent(out Wire _))
            {
                Tell(UI.BUILDINGEFFECTS.MAX_WATTAGE);
            }
            // Its status names the skill.
            BuildingStatusItems states = Db.Get().BuildingStatusItems;
            if (target.TryGetComponent(out KSelectable selectable) && (selectable.HasStatusItem(states.RequiresSkillPerk) || selectable.HasStatusItem(states.ColonyLacksRequiredSkillPerk) || selectable.HasStatusItem(states.ClusterColonyLacksRequiredSkillPerk)))
            {
                Tell(UI.BUILDINGEFFECTS.REQUIRESMANUALOPERATION);
                Tell(UI.BUILDINGEFFECTS.REQUIRESSKILLEDOPERATION);
            }
            // Its Settings have the recipes.
            if (PcProduction.Serves(target))
            {
                foreach (ComplexRecipe recipe in target.GetComponent<ComplexFabricator>().GetRecipes())
                {
                    told.Add(UiText.Plain(recipe.GetUIName(false)));
                    foreach (ComplexRecipe.RecipeElement result in recipe.results)
                    {
                        told.Add(UiText.Plain(result.material.ProperName()));
                    }
                }
            }
        }

        private static void Tell(string line) => told.Add(PcGamePanel.NameOf(UiText.Plain(line)));

        /// <summary>A section is written with its first row.</summary>
        private sealed class Block
        {
            private readonly PcPage page;
            private readonly string caption;
            private bool open;

            public Block(PcPage page, string caption)
            {
                this.page = page;
                this.caption = caption;
            }

            public PcPage Page
            {
                get
                {
                    if (!open)
                    {
                        open = true;
                        page.Section(caption);
                    }
                    return page;
                }
            }
        }

        public static Sprite Clock => Assets.GetSprite("icon_clock");

        /// <summary>A value with quieter words after it.</summary>
        public static string Dim(string now, string rest) => string.Format("{0} <color=#{1}>{2}</color>", now, ColorUtility.ToHtmlStringRGB(T.T2), rest);

        public static string Of(string now, string full) => Dim(now, string.Format(PcSelectionText.OfFull, full));

        /// <summary>"620 of 1000 g/s", or the one value where they are the same.</summary>
        public static string Part(float now, float full, Func<float, string> text)
        {
            string all = text(full);
            return Mathf.Abs(now) >= Mathf.Abs(full) * Full ? text(Mathf.Abs(now) > Mathf.Abs(full) ? now : full) : Of(Short(text(now), all), all);
        }

        /// <summary>What a generator gives now.</summary>
        public static float Watt(Generator generator) => generator is SteamTurbine turbine ? turbine.CurrentWattage : generator.IsProducingPower() ? generator.WattageRating : 0f;

        private static string Rate(float now, float full) => Part(now, full, rate => PerSecond(rate));

        public static string PerSecond(float rate) => UnifiedRates.OneWay(() => GameUtil.GetFormattedMass(rate, GameUtil.TimeSlice.PerSecond));

        public static string PerCycle(float rate) => UnifiedRates.OneWay(() => GameUtil.GetFormattedMass(rate, GameUtil.TimeSlice.PerCycle));

        /// <summary>The first of two values without its unit where both have the same.</summary>
        public static string Short(string now, string all)
        {
            int a = now.LastIndexOf(' '), b = all.LastIndexOf(' ');
            return a > 0 && b > 0 && now.Substring(a) == all.Substring(b) ? now.Substring(0, a) : now.StartsWith("0 ", StringComparison.Ordinal) ? "0" : now;
        }

        private static string Watts(float now, float full) => Part(now, full, watts => GameUtil.GetFormattedWattage(watts));

        /// <param name="supply">What it has of it or lacks, for something that goes in; in <paramref name="colour"/> when it is trouble.</param>
        /// <param name="leaves">A third line, for something that comes out.</param>
        private static PcPlan.Flow Thing(Tag tag, Func<string> value, float full, Storage storage = null, Func<string> supply = null, Func<Color> colour = null, Func<string> leaves = null)
        {
            // A group of materials (filtration medium) has no picture: the one inside, else the first there is.
            GameObject one = ElementLoader.GetElement(tag) != null || Assets.TryGetPrefab(tag) != null ? null
                : (storage != null ? storage.items.Find(item => item != null && item.HasTag(tag)) : null) ?? Assets.GetPrefabsWithTag(tag).FirstOrDefault();
            Tuple<Sprite, Color> picture = one != null ? Def.GetUISprite(one) : Def.GetUISprite(tag);
            string name = UiText.Plain(tag.ProperName());
            told.Add(name);
            told.Add(UiText.Plain(string.Format(UI.BUILDINGEFFECTS.REQUIRESELEMENT, name)));
            return new PcPlan.Flow
            {
                Icon = picture?.first, Tint = picture?.second ?? Color.white, Name = name, Value = value, Small = supply ?? (string.IsNullOrEmpty(leaves?.Invoke()) ? null : leaves), SmallColour = colour,
                Tip = () => string.Join("\n", new[] { name, PerCycle(full), supply?.Invoke() ?? leaves?.Invoke() }.Where(line => !string.IsNullOrEmpty(line))),
            };
        }

        private static bool Runs(GameObject target) => target != null && target.TryGetComponent(out Operational operational) && operational.IsActive;

        private static float Mass(Storage storage, Tag tag, out float temperature)
        {
            float mass = 0f, heat = 0f;
            foreach (GameObject item in storage.items)
            {
                if (item != null && item.HasTag(tag) && item.TryGetComponent(out PrimaryElement element))
                {
                    mass += element.Mass;
                    heat += element.Mass * element.Temperature;
                }
            }
            temperature = mass > 0f ? heat / mass : 0f;
            return mass;
        }

        /// <summary>Under an ingredient: why there is too little of it, else what is inside.</summary>
        private static string Supply(GameObject target, Tag tag, Storage storage, float needed, float rate, out Color colour)
        {
            colour = T.T2;
            if (storage == null)
            {
                return string.Empty;
            }
            float inside = Mass(storage, tag, out float temperature);
            if (inside < needed)
            {
                PcInside.Item wrong = PcInside.Items(target).Find(item => item.Unwanted);
                if (wrong != null)
                {
                    colour = T.Bad;
                    return string.Format(PcSelectionText.InTheWay, wrong.Name);
                }
                colour = T.Att;
                return rate > 0f ? PcSelectionText.TooLittle : PcSelectionText.NoneInside;
            }
            return string.Format(PcSelectionText.InsideAt, GameUtil.GetFormattedMass(inside), GameUtil.GetFormattedTemperature(temperature));
        }

        /// <summary>What it cannot use, and what a reservoir holds.</summary>
        private static void Inside(PcPlan plan, GameObject target)
        {
            bool store = target.TryGetComponent(out Reservoir reservoir);
            foreach (PcInside.Item item in PcInside.Items(target))
            {
                if (!item.Unwanted && !store)
                {
                    continue;
                }
                Tag tag = item.Tag;
                bool unwanted = item.Unwanted;
                Func<PcInside.Item> now = () => target == null ? item : PcInside.Items(target).Find(one => one.Tag == tag) ?? item;
                Tuple<Sprite, Color> picture = Def.GetUISprite(tag);
                plan.In.Add(new PcPlan.Flow
                {
                    Icon = picture?.first, Tint = picture?.second ?? Color.white, Name = item.Name, Value = () => store ? Part(now().Mass, reservoir.storage.capacityKg, mass => GameUtil.GetFormattedMass(mass)) : now().AmountText,
                    Small = () => unwanted ? PcSelectionText.NotUsed : GameUtil.GetFormattedTemperature(now().Temperature), SmallColour = () => unwanted ? T.Bad : T.T2, Tip = () => now().Tip,
                });
            }
        }

        private static void Uses(PcPlan plan, GameObject target, System.Action redraw)
        {
            HashSet<Tag> drawn = new HashSet<Tag>();
            bool several = target.GetComponents<ElementConverter>().Length > 1;
            foreach (ElementConverter converter in target.GetComponents<ElementConverter>())
            {
                for (int i = 0; converter.consumedElements != null && i < converter.consumedElements.Length; i++)
                {
                    ElementConverter of = converter;
                    int at = i;
                    Tag tag = of.consumedElements[at].Tag;
                    if (!drawn.Add(tag))
                    {
                        continue;
                    }
                    Color colour = T.T2;
                    // With several conversions each takes something else: the one it does without is no trouble.
                    plan.In.Add(Thing(tag, () => of == null ? string.Empty : Rate(of.consumedElements[at].Rate, of.GetMassConsumptionRateWithModifiers(of.consumedElements[at])), of.GetMassConsumptionRateWithModifiers(of.consumedElements[at]), of.storage,
                        () => of == null ? string.Empty : Supply(target, tag, of.storage, of.GetMassConsumptionRateWithModifiers(of.consumedElements[at]), of.consumedElements[at].Rate, out colour), () => several && colour == T.Att ? T.T2 : colour));
                }
            }
            if (target.TryGetComponent(out EnergyGenerator generator) && generator.formula.inputs != null)
            {
                foreach (EnergyGenerator.InputItem input in generator.formula.inputs)
                {
                    if (!drawn.Add(input.tag))
                    {
                        continue;
                    }
                    Color colour = T.T2;
                    plan.In.Add(Thing(input.tag, () => Rate(Runs(target) ? input.consumptionRate : 0f, input.consumptionRate), input.consumptionRate, generator.storage,
                        () => generator == null ? string.Empty : Supply(target, input.tag, generator.storage, input.consumptionRate * 0.2f, 0f, out colour), () => colour));
                }
            }
            if (target.TryGetComponent(out SteamTurbine turbine))
            {
                PcPlan.Flow steam = Thing(ElementLoader.FindElementByHash(turbine.srcElem).tag, () => string.Format(PcSelectionText.UpTo, PerSecond(turbine.pumpKGRate)), turbine.pumpKGRate);
                steam.Small = () => turbine == null ? string.Empty : string.Format(PcSelectionText.InletsOpen, turbine.TotalInputs - turbine.BlockedInputs, turbine.TotalInputs);
                steam.SmallColour = () => turbine != null && turbine.BlockedInputs > 0 ? T.Att : T.T2;
                plan.In.Add(steam);
            }
            foreach (ElementConsumer consumer in target.GetComponents<ElementConsumer>())
            {
                if (consumer.configuration != ElementConsumer.Configuration.Element && consumer.showDescriptor)
                {
                    // A pump.
                    ElementConsumer of = consumer;
                    bool gas = of.configuration == ElementConsumer.Configuration.AllGas;
                    string kind = UiText.Plain(gas ? ELEMENTS.STATE.GAS : ELEMENTS.STATE.LIQUID);
                    told.Add(kind);
                    told.Add(UiText.Plain(string.Format(UI.BUILDINGEFFECTS.REQUIRESELEMENT, kind)));
                    plan.In.Add(new PcPlan.Flow { Icon = Assets.GetSprite(gas ? "overlay_gasvent" : "overlay_liquidvent"), Name = kind, Value = () => of == null ? string.Empty : PerSecond(of.AverageConsumeRate), Small = () => of == null ? string.Empty : string.Format(PcSelectionText.OfFull, PerSecond(of.consumptionRate)), Tip = () => PerCycle(of.consumptionRate) });
                }
                if (!consumer.showInStatusPanel || consumer.configuration != ElementConsumer.Configuration.Element)
                {
                    continue;
                }
                Element element = ElementLoader.FindElementByHash(consumer.elementToConsume);
                if (element != null && element.id != SimHashes.Vacuum && drawn.Add(element.tag))
                {
                    ElementConsumer of = consumer;
                    plan.In.Add(Thing(element.tag, () => of == null ? string.Empty : Rate(of.AverageConsumeRate, of.consumptionRate), of.consumptionRate));
                }
            }
            if (target.TryGetComponent(out EnergyConsumer power) && power.WattsNeededWhenActive > 0f)
            {
                plan.In.Add(Power(target, () => power == null ? string.Empty : Watts(power.WattsUsed, power.WattsNeededWhenActive), redraw));
            }
        }

        /// <summary>The row that opens the circuit.</summary>
        private static PcPlan.Flow Power(GameObject target, Func<string> value, System.Action redraw)
        {
            told.Add(PcGamePanel.NameOf(UiText.Plain(UI.BUILDINGEFFECTS.REQUIRESPOWER)));
            Color colour = T.T2;
            return new PcPlan.Flow
            {
                Icon = Assets.GetSprite("overlay_power"), Name = PcSelectionText.Power, Value = value, Small = PcCircuit.Trouble(target) ? () => PcCircuit.Summary(target, out colour) : (Func<string>)null, SmallColour = () => colour, Tip = () => PcCircuit.Summary(target, out _),
                Click = PcCircuit.Of(target) == ushort.MaxValue ? null : (System.Action)(() =>
                {
                    PcCircuit.Open = !PcCircuit.Open;
                    redraw();
                }),
            };
        }

        private static void Makes(PcPlan plan, GameObject target, System.Action redraw)
        {
            bool carries = target.TryGetComponent(out Wire _) || target.TryGetComponent(out WireUtilityNetworkLink _);
            ElementConverter[] converters = target.GetComponents<ElementConverter>();
            HashSet<Tag> drawn = new HashSet<Tag>();
            foreach (ElementConverter converter in converters)
            {
                for (int i = 0; converter.outputElements != null && i < converter.outputElements.Length; i++)
                {
                    if (converter.outputElements[i].massGenerationRate <= 0f)
                    {
                        continue;
                    }
                    ElementConverter of = converter;
                    int at = i;
                    Tag tag = ElementLoader.FindElementByHash(of.outputElements[at].elementHash).tag;
                    if (!drawn.Add(tag))
                    {
                        continue;
                    }
                    plan.Out.Add(Thing(tag, () => of == null ? string.Empty : Made(converters, of.outputElements[at].elementHash), of.GetMassGenerationRateWithModifiers(of.outputElements[at]), leaves: () => of == null ? string.Empty : Leaves(of, at, tag)));
                }
            }
            if (target.TryGetComponent(out EnergyGenerator burner) && burner.formula.outputs != null)
            {
                foreach (EnergyGenerator.OutputItem output in burner.formula.outputs)
                {
                    plan.Out.Add(Thing(ElementLoader.FindElementByHash(output.element).tag, () => Rate(Runs(target) ? output.creationRate : 0f, output.creationRate), output.creationRate));
                }
            }
            foreach (BuildingElementEmitter emitter in target.GetComponents<BuildingElementEmitter>())
            {
                BuildingElementEmitter of = emitter;
                if (of.EmitRate > 0f)
                {
                    plan.Out.Add(Thing(ElementLoader.FindElementByHash(of.Element).tag, () => of == null ? string.Empty : Rate(of.AverageEmitRate, of.EmitRate), of.EmitRate));
                }
            }
            if (target.TryGetComponent(out SteamTurbine turbine))
            {
                plan.Out.Add(Thing(ElementLoader.FindElementByHash(turbine.destElem).tag, () => string.Format(PcSelectionText.UpTo, PerSecond(turbine.pumpKGRate)), turbine.pumpKGRate, leaves: () => GameUtil.GetFormattedTemperature(turbine.outputElementTemperature)));
            }
            if (target.TryGetComponent(out Generator generator))
            {
                plan.Out.Add(Power(target, () => generator == null ? string.Empty : Watts(Watt(generator), generator.WattageRating), redraw));
            }
            else if (target.TryGetComponent(out Battery battery))
            {
                plan.Out.Add(Power(target, () => battery == null ? string.Empty : Part(battery.JoulesAvailable, battery.Capacity, joules => GameUtil.GetFormattedJoules(joules)), redraw));
            }
            else if (carries)
            {
                PcPlan.Flow load = Power(target, () => PcCircuit.Load(target), redraw);
                load.Small = null;
                plan.Out.Add(load);
            }
            Heat(plan, target);
        }

        /// <summary>How much of a product all conversions make, of what the running one can, else the largest.</summary>
        private static string Made(ElementConverter[] converters, SimHashes product)
        {
            float now = 0f, running = 0f, largest = 0f;
            foreach (ElementConverter converter in converters)
            {
                for (int i = 0; converter != null && converter.outputElements != null && i < converter.outputElements.Length; i++)
                {
                    if (converter.outputElements[i].elementHash != product)
                    {
                        continue;
                    }
                    float rate = converter.outputElements[i].Rate, full = converter.GetMassGenerationRateWithModifiers(converter.outputElements[i]);
                    now += rate;
                    running += rate > 0f ? full : 0f;
                    largest = Mathf.Max(largest, full);
                }
            }
            return Rate(now, running > 0f ? running : largest);
        }

        /// <summary>Under a product: how much waits inside, else how hot it comes out.</summary>
        private static string Leaves(ElementConverter of, int at, Tag tag)
        {
            ElementConverter.OutputElement output = of.outputElements[at];
            float inside = output.storeOutput && of.storage != null ? Mass(of.storage, tag, out float temperature) : temperature = 0f;
            if (inside > 0f)
            {
                return string.Format(PcSelectionText.InsideAt, GameUtil.GetFormattedMass(inside), GameUtil.GetFormattedTemperature(temperature));
            }
            return output.minOutputTemperature > 0f && !output.useEntityTemperature ? string.Format(PcSelectionText.OrHotter, GameUtil.GetFormattedTemperature(output.minOutputTemperature)) : string.Empty;
        }

        private static void Heat(PcPlan plan, GameObject target)
        {
            BuildingDef def = target.GetComponent<Building>().Def;
            float full = def.ExhaustKilowattsWhenActive + def.SelfHeatKilowattsWhenActive;
            HandleVector<int>.Handle handle = GameComps.StructureTemperatures.GetHandle(target);
            if (!handle.IsValid() || full == 0f && Kilowatts(handle) == 0f)
            {
                return;
            }
            told.Add(PcGamePanel.NameOf(UiText.Plain(UI.BUILDINGEFFECTS.HEATGENERATED)));
            Func<string> made = () =>
            {
                if (target == null)
                {
                    return string.Empty;
                }
                // The game keeps the last sum of a building that stopped.
                float now = target.TryGetComponent(out Operational operational) && !operational.IsActive ? 0f : Kilowatts(handle);
                return Part(now, full, kilowatts => GameUtil.GetFormattedHeatEnergyRate(Rounded(kilowatts * 1000f)));
            };
            plan.Out.Add(new PcPlan.Flow { Icon = Assets.GetSprite("overlay_temperature"), Name = PcSelectionText.Heat, Value = made });
        }

        /// <summary>Four digits: the game writes heat with every decimal it has.</summary>
        private static float Rounded(float value)
        {
            if (value == 0f)
            {
                return 0f;
            }
            double unit = Math.Pow(10d, Math.Floor(Math.Log10(Math.Abs(value))) - 3d);
            return (float)(Math.Round(value / unit) * unit);
        }

        private static float Kilowatts(HandleVector<int>.Handle handle) => GameComps.StructureTemperatures.GetPayload(handle).TotalEnergyProducedKW;

        private static void Limits(List<PcPlan.Tile> tiles, GameObject target)
        {
            if (target.TryGetComponent(out Overheatable hot) && target.GetComponent<Building>().Def.Overheatable && target.TryGetComponent(out PrimaryElement body))
            {
                told.Add(PcGamePanel.NameOf(UiText.Plain(UI.BUILDINGEFFECTS.OVERHEAT_TEMP)));
                Func<float> left = () => hot == null ? 0f : hot.OverheatTemperature - body.Temperature;
                tiles.Add(new PcPlan.Tile
                {
                    Icon = Assets.GetSprite("overlay_temperature"), Value = () => hot == null ? string.Empty : GameUtil.GetFormattedTemperature(hot.OverheatTemperature), Colour = () => left() < 0f ? T.Bad : left() < Near ? T.Att : T.T0,
                    Name = () => string.Format(PcSelectionText.Subtitle, PcSelectionText.OverheatsAt,
                        string.Format(left() < 0f ? PcSelectionText.DegreesOver : PcSelectionText.DegreesLeft, GameUtil.GetFormattedTemperature(Mathf.Abs(left()), GameUtil.TimeSlice.None, GameUtil.TemperatureInterpretation.Relative))),
                });
            }
            float most = target.TryGetComponent(out Electrolyzer electrolyzer) ? electrolyzer.maxMass : target.TryGetComponent(out RustDeoxidizer rust) ? rust.maxMass : 0f;
            if (most > 0f)
            {
                CellOffset offset = electrolyzer != null ? electrolyzer.emissionOffset : CellOffset.none;
                Func<float> mass = () => target == null ? 0f : Grid.Mass[Grid.OffsetCell(Grid.PosToCell(target.transform.GetPosition()), offset)];
                tiles.Add(new PcPlan.Tile
                {
                    Icon = Assets.GetSprite("overlay_oxygen"), Value = () => GameUtil.GetFormattedMass(mass()), Colour = () => mass() > most ? T.Bad : T.T0,
                    Name = () => string.Format(PcSelectionText.StopsAbove, GameUtil.GetFormattedMass(most)), Tip = () => PcSelectionText.GasPressure,
                });
            }
            if (target.TryGetComponent(out Operational operational) && (target.TryGetComponent(out LogicPorts _) || target.TryGetComponent(out EnergyConsumer _) || target.TryGetComponent(out Battery _)))
            {
                tiles.Add(new PcPlan.Tile
                {
                    Icon = Clock, Value = () => operational == null ? string.Empty : Percent(operational.GetCurrentCycleUptime()),
                    Name = () => operational == null ? string.Empty : string.Format(PcSelectionText.Subtitle, PcSelectionText.Uptime, string.Format(PcSelectionText.UptimeBefore, Percent(operational.GetUptimeOverCycles(5)))),
                    Tip = () => operational == null ? string.Empty : string.Format(PcSelectionText.UptimeLast, Percent(operational.GetLastCycleUptime())),
                });
            }
        }

        private static string Percent(float share) => GameUtil.GetFormattedPercent(Mathf.Round(share * 100f));

        // ---- What else the game says ----

        /// <summary>The game's other properties and effects, those of other mods too, without the lines and names the page has.</summary>
        /// <param name="names">Null: the page has the effects.</param>
        public static void Rest(PcPage page, GameObject target, HashSet<string> lines, HashSet<string> names)
        {
            Block block = new Block(page, names == null ? (string)PcSelectionText.Properties : UI.DETAILTABS.SIMPLEINFO.GROUPNAME_EFFECTS);
            AdditionalDetailsPanel details = PcGamePanel.Panel<AdditionalDetailsPanel>(PcGamePanel.Properties);
            foreach (Transform line in details.detailsPanel.Content)
            {
                if (line.gameObject.activeSelf && !lines.Contains(line.name))
                {
                    PcGamePanel.DrawLine(block.Page, line);
                }
            }
            if (names != null)
            {
                SimpleInfoScreen info = PcGamePanel.Panel<SimpleInfoScreen>(PcGamePanel.Info);
                HashSet<string> written = new HashSet<string>();
                foreach (LocText text in Lines(info.requirementsPanel, names, written).Concat(Lines(info.effectsPanel, names, written)))
                {
                    Line(block.Page, text);
                }
            }
            foreach (CollapsibleDetailContentPanel section in PcGamePanel.Sections(PcGamePanel.Properties))
            {
                if (section != details.detailsPanel && section != details.overviewPanel && section != details.generatorsPanel && section != details.consumersPanel && section != details.batteriesPanel
                    && !(section == details.currentGermsPanel && !HasGerms(target)))
                {
                    PcGamePanel.Draw(page, section);
                }
            }
        }

        /// <summary>The lines of the game's requirements or effects, without headings, the names told already and doubles.</summary>
        public static List<LocText> Lines(CollapsibleDetailContentPanel section, HashSet<string> names, HashSet<string> written)
        {
            List<LocText> lines = new List<LocText>();
            if (section.gameObject.activeSelf)
            {
                foreach (LocText text in section.Content.GetComponentsInChildren<LocText>(false))
                {
                    string plain = Bare(text);
                    if (plain.Length > 0 && !plain.EndsWith(":", StringComparison.Ordinal) && !names.Contains(PcGamePanel.NameOf(plain)) && written.Add(plain))
                    {
                        lines.Add(text);
                    }
                }
            }
            return lines;
        }

        private static void Line(PcPage page, LocText text)
        {
            PcMirror.Tip(PcGamePanel.TextRow(page, Bare(text), () => text != null ? Bare(text) : string.Empty, null).gameObject, text.GetComponentInParent<ToolTip>());
        }

        public static string Bare(LocText text) => UiText.Plain(text.text).Trim().TrimStart('•').Trim();

        private static bool HasGerms(GameObject target)
        {
            return target.TryGetComponent(out PrimaryElement element) ? element.DiseaseCount > 0 : target.TryGetComponent(out CellSelectionObject cell) && cell.diseaseCount > 0;
        }

        /// <summary>The game's sections of its Status panel that a page of ours replaces.</summary>
        public static bool Replaces(SimpleInfoScreen info, CollapsibleDetailContentPanel section, GameObject target)
        {
            return section == info.infoPanel || section == info.requirementsPanel || section == info.effectsPanel || section == info.StoragePanel && (PcInside.Serves(target) || PcSite.Serves(target));
        }

        /// <summary>A number that changes when rows come or go.</summary>
        public static int Shape(GameObject target) => (PcCircuit.Of(target) == ushort.MaxValue ? 0 : 1) + PcCircuit.Shape(target) * 2 + PcMaterialFacts.Shape(target) * 7;
    }
}
