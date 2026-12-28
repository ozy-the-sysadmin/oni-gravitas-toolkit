using System;
using System.Collections.Generic;
using System.Linq;
using Klei.AI;
using OniKit.Ui;
using STRINGS;
using TMPro;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// What a farm or a planter grows, in place of the game's grid of seeds (PlanterSideScreen): one list with a search, each
    /// plant opening in place with what it gives and needs. The plants that would be too cold or too warm come last, those
    /// that can't be planted now are folded away. The game's own panel stays the one that decides: it holds the picked
    /// plant and mutation, and its button plants, cancels and uproots.
    /// </summary>
    internal static class PcPlanter
    {
        private const float Picture = 40f;
        private const float Left = Picture + 18f;

        /// <summary>What a plant gives and needs, in words.</summary>
        private sealed class Facts
        {
            public string Gives = string.Empty, GivesShort = string.Empty, Uses = string.Empty, UsesShort = string.Empty, Air = string.Empty, Also = string.Empty;
            public bool Branches;
            public float Cycles, Low = float.NegativeInfinity, High = float.PositiveInfinity;
        }

        private static readonly Dictionary<Tag, Facts> known = new Dictionary<Tag, Facts>();

        /// <summary>The plants that can't be planted now are listed.</summary>
        private static bool rest;

        private static GameObject failed;
        private static Tag clicked;
        private static float clickedTop;
        private static float shift;
        private static float openTop, openBottom;
        private static bool opening;

        private static PcTheme T => PcTheme.Current;

        public static void Reset()
        {
            rest = opening = false;
            failed = null;
            clicked = Tag.Invalid;
            shift = 0f;
            known.Clear();
        }

        /// <summary>Something here went wrong; true when the card can be drawn again with the game's panel.</summary>
        public static bool GiveUp(GameObject target)
        {
            if (target == null || target == failed || !target.TryGetComponent(out PlantablePlot _))
            {
                return false;
            }
            Reset();
            failed = target;
            return true;
        }

        /// <summary>The clicked plant stays under the pointer, and comes into view whole.</summary>
        public static void Reveal(UiScroll scroll)
        {
            if (opening)
            {
                scroll.SetOffset(scroll.Offset + shift);
                scroll.Reveal(openTop, Mathf.Min(openBottom, openTop + scroll.ViewHeight));
            }
            opening = false;
            clicked = Tag.Invalid;
            shift = 0f;
        }

        /// <summary>A number that changes when the card must be drawn again.</summary>
        public static int Shape(PlanterSideScreen screen, GameObject target)
        {
            if (target == failed || !Ready(screen, target, out PlantablePlot plot))
            {
                return 0;
            }
            int n = (plot.Occupant != null ? plot.Occupant.GetInstanceID() : 0) + (plot.GetActiveRequest != null ? 1 : 0);
            n = (n * 31 + ButtonText(screen).GetHashCode()) * 31 + (screen.requestSelectedEntityBtn.isInteractable ? 1 : 0);
            if (plot.Occupant != null || plot.GetActiveRequest != null)
            {
                return n;
            }
            n = (n * 31 + Picked(screen).GetHash()) * 31 + screen.selectedDepositObjectAdditionalTag.GetHash();
            float here = Here(plot);
            foreach (ReceptacleSideScreen.SelectableEntity seed in Seeds(screen))
            {
                n = n * 31 + (Plantable(screen, seed) ? 1 : 0) + (Climate(Of(seed), here) + 1) * 2;
            }
            return n;
        }

        public static bool Draw(PcPage page, PlanterSideScreen screen, GameObject target, System.Action redraw)
        {
            if (target == failed || !Ready(screen, target, out PlantablePlot plot))
            {
                return false;
            }
            page.Section(null);
            if (plot.Occupant != null)
            {
                DrawPlanted(page, screen, plot, plot.Occupant.PrefabID(), plot.Occupant, PcSelectionText.Planted, redraw);
            }
            else if (plot.GetActiveRequest != null)
            {
                Tag plant = Assets.GetPrefab(plot.requestedEntityTag).GetComponent<PlantableSeed>().PlantID;
                DrawPlanted(page, screen, plot, plant, null, PcSelectionText.WaitingSeed, redraw);
            }
            else
            {
                DrawList(page, screen, plot, redraw);
            }
            return true;
        }

        // ---- The game's panel ----

        private static bool Ready(PlanterSideScreen screen, GameObject target, out PlantablePlot plot)
        {
            return target.TryGetComponent(out plot) && screen.targetReceptacle == plot && screen.depositObjectMap != null;
        }

        /// <summary>The seeds of the game's grid, in its order.</summary>
        private static IEnumerable<ReceptacleSideScreen.SelectableEntity> Seeds(PlanterSideScreen screen)
        {
            return screen.entityToggles.Where(toggle => toggle.gameObject.activeSelf).Select(toggle => screen.depositObjectMap[toggle]);
        }

        private static Tag Picked(PlanterSideScreen screen)
        {
            return screen.selectedEntityToggle != null && screen.depositObjectMap.TryGetValue(screen.selectedEntityToggle, out ReceptacleSideScreen.SelectableEntity seed) ? seed.tag : Tag.Invalid;
        }

        private static void Pick(PlanterSideScreen screen, Tag seed)
        {
            if (Picked(screen) != seed)
            {
                screen.ToggleClicked(screen.entityToggles.Find(toggle => screen.depositObjectMap[toggle].tag == seed));
                return;
            }
            screen.entityPreviousSelectionMap.Remove(screen.targetReceptacle);
            screen.selectedDepositObjectTag = screen.selectedDepositObjectAdditionalTag = Tag.Invalid;
            screen.targetReceptacle.SetPreview(Tag.Invalid);
            screen.ClearSelection();
            screen.UpdateState(null);
        }

        public static string ButtonText(ReceptacleSideScreen screen) => UiText.Plain(screen.requestSelectedEntityBtn.GetComponentInChildren<LocText>(true).text);

        private static bool Plantable(PlanterSideScreen screen, ReceptacleSideScreen.SelectableEntity seed) => seed.lastAmount > 0f && screen.ValidRotationForDeposit(seed.direction);

        // ---- The list ----

        private static void DrawList(PcPage page, PlanterSideScreen screen, PlantablePlot plot, System.Action redraw)
        {
            string search = PcSettings.DrawSearch(page, PcSelectionText.FindPlant, 0f, redraw);
            float here = Here(plot);
            List<ReceptacleSideScreen.SelectableEntity> seeds = Seeds(screen).Where(seed => search.Length == 0 || Finds(screen, seed, search)).ToList();
            if (seeds.Count == 0)
            {
                page.Paragraph(PcSelectionText.NoPlantFound, T.T2);
                return;
            }
            Tag picked = Picked(screen);
            foreach (ReceptacleSideScreen.SelectableEntity seed in seeds.Where(seed => Plantable(screen, seed)).OrderBy(seed => Climate(Of(seed), here) == 0 ? 0 : 1))
            {
                DrawSeed(page, screen, plot, seed, here, picked, redraw);
            }
            List<ReceptacleSideScreen.SelectableEntity> not = seeds.Where(seed => !Plantable(screen, seed)).ToList();
            if (not.Count == 0)
            {
                return;
            }
            bool open = rest || search.Length > 0 || not.Exists(seed => seed.tag == picked);
            if (search.Length == 0)
            {
                string count = not.Count.ToString();
                RectTransform row = page.Thing(null, null, PcSelectionText.NotPlantable, null, () => count, null, () => T.T2, () =>
                {
                    rest = !open;
                    if (open && not.Exists(seed => seed.tag == picked))
                    {
                        Pick(screen, picked);
                    }
                    redraw();
                }, opens: true, bare: true);
                row.Find("Opens").localEulerAngles = new Vector3(0f, 0f, open ? -90f : 0f);
            }
            foreach (ReceptacleSideScreen.SelectableEntity seed in not.Where(seed => open))
            {
                DrawSeed(page, screen, plot, seed, here, picked, redraw);
            }
        }

        private static bool Finds(PlanterSideScreen screen, ReceptacleSideScreen.SelectableEntity seed, string search)
        {
            Facts facts = Of(seed);
            return new[] { UiText.Plain(screen.GetEntityName(seed.tag)), facts.GivesShort, facts.UsesShort }.Any(text => text.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0);
        }

        private static void DrawSeed(PcPage page, PlanterSideScreen screen, PlantablePlot plot, ReceptacleSideScreen.SelectableEntity seed, float here, Tag picked, System.Action redraw)
        {
            Tag tag = seed.tag;
            bool can = Plantable(screen, seed), open = tag == picked;
            Facts facts = Of(seed);
            int climate = Climate(facts, here);
            string small = !screen.ValidRotationForDeposit(seed.direction) ? Turn(seed.direction)
                : climate != 0 ? string.Format(climate < 0 ? PcSelectionText.TooColdHere : PcSelectionText.TooWarmHere, Range(facts))
                : facts.GivesShort.Length > 0 && facts.UsesShort.Length > 0 ? string.Format(PcSelectionText.Subtitle, facts.GivesShort, facts.UsesShort) : facts.GivesShort + facts.UsesShort;
            float top = page.Y;
            if (clicked == tag)
            {
                shift = top - clickedTop;
            }
            RectTransform box = open ? Box(page) : null;
            page.Thing(screen.GetEntityIcon(tag), null, UiText.Plain(screen.GetEntityName(tag)), () => small, () => Mathf.Max(0f, seed.lastAmount).ToString("0"),
                () => climate != 0 && can ? T.Att : T.T2, () => can ? T.T0 : T.T3, () =>
                {
                    clicked = tag;
                    clickedTop = top;
                    opening = !open;
                    Pick(screen, tag);
                    redraw();
                }, dim: !can, picture: Picture);
            if (!open)
            {
                return;
            }
            Tag plant = seed.asset.GetComponent<PlantableSeed>().PlantID;
            DrawFacts(page, Read(plant, MutationsOf(plant, screen.selectedDepositObjectAdditionalTag)), plot);
            DrawMutations(page, screen, plant, redraw);
            if (can && !screen.requestSelectedEntityBtn.isInteractable)
            {
                page.Paragraph(plot.ValidPlant ? PcSelectionText.NoSuchSeed : PcSelectionText.NoRoomToGrow, T.Att, 15f);
            }
            DrawButton(page, screen, redraw, true);
            Close(page, box, top);
        }

        /// <summary>The farm has its plant, or waits for the seed: only that one is shown.</summary>
        private static void DrawPlanted(PcPage page, PlanterSideScreen screen, PlantablePlot plot, Tag plant, GameObject living, string state, System.Action redraw)
        {
            GameObject prefab = Assets.GetPrefab(plant);
            Tag kind = living == null ? plot.requestedEntityAdditionalFilterTag : living.TryGetComponent(out MutantPlant mutant) ? mutant.SubSpeciesID : Tag.Invalid;
            List<string> mutations = MutationsOf(plant, kind);
            float top = page.Y;
            RectTransform box = Box(page);
            page.Thing(Def.GetUISprite(prefab).first, null, UiText.Plain(prefab.GetProperName()), () => state, null, picture: Picture);
            DrawFacts(page, Read(plant, mutations), plot);
            if (mutations.Count > 0)
            {
                DrawMutation(page, PlantSubSpeciesCatalog.Instance.GetSubSpecies(plant, kind));
            }
            DrawButton(page, screen, redraw, false);
            Close(page, box, top);
        }

        public static RectTransform Box(PcPage page)
        {
            RectTransform box = PcKit.Rect(page.Content, "Open", PcPage.Side - 8f, page.Y, page.Inner + 16f, 10f);
            UiKit.Image(box, PcProduction.Solid(), PcShapes.Fill(T.RadiusS, 0f), true);
            UiKit.Image(UiKit.Fill(box, "Edge"), PcTheme.A(T.Ink, 0.14f), PcShapes.Outline(T.RadiusS, 0f, 1f));
            return box;
        }

        private static void Close(PcPage page, RectTransform box, float top)
        {
            page.Space(2f);
            box.sizeDelta = new Vector2(box.sizeDelta.x, page.Y - top);
            openTop = top;
            openBottom = page.Y;
            page.Space(6f);
        }

        private static void DrawButton(PcPage page, PlanterSideScreen screen, System.Action redraw, bool main)
        {
            page.Space(8f);
            page.Button(ButtonText(screen), null, screen.requestSelectedEntityBtn.isInteractable, () =>
            {
                screen.requestSelectedEntityBtn.SignalClick(KKeyCode.Mouse0);
                redraw();
            }, main);
        }

        private static void DrawFacts(PcPage page, Facts facts, PlantablePlot plot)
        {
            string every = facts.Cycles > 0f ? string.Format(facts.Branches ? PcSelectionText.EveryCyclesBranch : PcSelectionText.EveryCycles, facts.Cycles.ToString("0.#")) : string.Empty;
            Line(page, PcSelectionText.Gives, facts.Gives.Length > 0 && every.Length > 0 ? facts.Gives + " " + PcPage.Tint(every, T.T2) : facts.Gives);
            Line(page, PcSelectionText.UsesPerCycle, facts.Uses);
            if (!float.IsInfinity(facts.Low))
            {
                float here = Here(plot);
                string range = Range(facts);
                Line(page, PcSelectionText.Temperature, float.IsNaN(here) ? range : range + " "
                    + PcPage.Tint(string.Format(PcSelectionText.HereNow, GameUtil.GetFormattedTemperature(here)), Climate(facts, here) == 0 ? T.Good : T.Att));
            }
            Line(page, PcSelectionText.GrowsIn, facts.Air);
            Line(page, PcSelectionText.AlsoNeeds, facts.Also);
        }

        /// <summary>A name and its value, on as many lines as it needs.</summary>
        private static void Line(PcPage page, string name, string value)
        {
            if (value.Length == 0)
            {
                return;
            }
            LocText label = PcKit.Label(page.Content, "Fact", name, PcPage.Side + Left - 8f, page.Y + 3f, 130f, 22f, 15.5f, T.T2);
            float nameW = Mathf.Ceil(PcKit.Width(label, name)) + 12f;
            label.rectTransform.sizeDelta = new Vector2(nameW, 22f);
            float w = page.Inner - Left + 8f - nameW;
            LocText text = PcKit.Label(page.Content, "Value", string.Empty, PcPage.Side + Left - 8f + nameW, page.Y + 3f, w, 22f, 15.5f, T.T0, true, false, TextAlignmentOptions.TopRight);
            text.richText = true;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            UiKit.SetText(text, value);
            float h = Mathf.Ceil(text.GetPreferredValues(value, w, 0f).y);
            text.rectTransform.sizeDelta = new Vector2(w, h);
            page.Space(Mathf.Max(28f, h + 6f));
        }

        // ---- Mutations ----

        private static List<string> MutationsOf(Tag plant, Tag kind)
        {
            return kind.IsValid && Assets.GetPrefab(plant).TryGetComponent(out MutantPlant _) ? PlantSubSpeciesCatalog.Instance.GetSubSpecies(plant, kind).mutationIDs ?? new List<string>() : new List<string>();
        }

        /// <summary>The kinds of this plant found so far, once there is more than the plain one.</summary>
        private static void DrawMutations(PcPage page, PlanterSideScreen screen, Tag plant, System.Action redraw)
        {
            PlantSubSpeciesCatalog catalog = PlantSubSpeciesCatalog.Instance;
            List<PlantSubSpeciesCatalog.SubSpeciesInfo> kinds = DlcManager.FeaturePlantMutationsEnabled() ? catalog.GetAllSubSpeciesForSpecies(plant) : null;
            if (kinds == null || kinds.Count < 2)
            {
                return;
            }
            Dictionary<Tag, float> stock = Stock(screen, kinds);
            page.Every(() => stock = Stock(screen, kinds));
            foreach (PlantSubSpeciesCatalog.SubSpeciesInfo kind in kinds)
            {
                bool identified = kind.IsOriginal || catalog.IsSubSpeciesIdentified(kind.ID);
                page.Thing(null, null, identified ? UiText.Plain(kind.GetMutationsNames()) : (string)CREATURES.PLANT_MUTATIONS.UNIDENTIFIED, null,
                    () => stock[kind.ID].ToString("0"), null, () => T.T2, () =>
                    {
                        screen.selectedSubspecies = kind.ID;
                        screen.UpdateState(null);
                        redraw();
                    }, choice: kind.ID == screen.selectedDepositObjectAdditionalTag, dim: !identified, tip: kind.GetMutationsTooltip(), bare: true);
            }
            PlantSubSpeciesCatalog.SubSpeciesInfo picked = kinds.Find(kind => kind.ID == screen.selectedDepositObjectAdditionalTag);
            if (picked.IsValid && !picked.IsOriginal)
            {
                DrawMutation(page, picked);
            }
        }

        /// <summary>The seeds of each kind within reach, as the game's panel counts them.</summary>
        private static Dictionary<Tag, float> Stock(PlanterSideScreen screen, List<PlantSubSpeciesCatalog.SubSpeciesInfo> kinds)
        {
            Dictionary<Tag, float> stock = kinds.ToDictionary(kind => kind.ID, kind => 0f);
            WorldContainer world = screen.targetReceptacle != null ? screen.targetReceptacle.GetMyWorld() : null;
            Tag seed = Picked(screen);
            if (world == null || !seed.IsValid)
            {
                return stock;
            }
            foreach (Pickupable pile in world.worldInventory.GetPickupables(seed, world.IsModuleInterior) ?? new List<Pickupable>())
            {
                if (pile.TryGetComponent(out MutantPlant mutant) && stock.ContainsKey(mutant.SubSpeciesID))
                {
                    stock[mutant.SubSpeciesID] += Mathf.CeilToInt(pile.TotalAmount);
                }
            }
            return stock;
        }

        private static void DrawMutation(PcPage page, PlantSubSpeciesCatalog.SubSpeciesInfo kind)
        {
            page.Paragraph(UiText.Plain(kind.GetMutationsTooltip()), T.T2, 15f);
        }

        // ---- What a plant gives and needs ----

        private static Facts Of(ReceptacleSideScreen.SelectableEntity seed)
        {
            Tag plant = seed.asset.GetComponent<PlantableSeed>().PlantID;
            if (!known.TryGetValue(plant, out Facts facts))
            {
                known[plant] = facts = Read(plant, new List<string>());
            }
            return facts;
        }

        /// <summary>From the plant's own parts; what others (light, pollination, another mod's needs) say about themselves is taken as the game words it.</summary>
        private static Facts Read(Tag plant, List<string> mutations)
        {
            GameObject go = Assets.GetPrefab(plant);
            if (!go.TryGetComponent(out MutantPlant mutant))
            {
                return Read(go);
            }
            // The game's panel asks the prefab too, dressed up as the mutation.
            List<string> before = mutant.mutationIDs;
            mutant.DummySetSubspecies(mutations);
            try
            {
                return Read(go);
            }
            finally
            {
                mutant.DummySetSubspecies(before);
            }
        }

        private static Facts Read(GameObject go)
        {
            Facts facts = new Facts();
            Modifiers modifiers = go.GetComponent<Modifiers>();
            Database.PlantAttributes attributes = Db.Get().PlantAttributes;
            List<string> gives = new List<string>(), names = new List<string>();
            // Some plants grow their crop on branches, which are plants of their own.
            string branch = go.GetComponent<Crop>() == null ? go.GetDefImplementingInterface<IPlantBranchGrower>()?.GetPlantBranchPrefabName() : null;
            facts.Branches = !string.IsNullOrEmpty(branch);
            GameObject bearer = facts.Branches ? Assets.GetPrefab(branch) : go;
            Modifiers bearing = bearer.GetComponent<Modifiers>();
            if (bearer.TryGetComponent(out Crop crop) && crop.cropVal?.products != null)
            {
                foreach (Crop.CropVal.ProductInfo product in crop.cropVal.products)
                {
                    GameObject made = Assets.TryGetPrefab(product.cropId);
                    if (made == null)
                    {
                        continue;
                    }
                    string name = UiText.Plain(made.GetProperName());
                    string amount = made.TryGetComponent(out Edible food) ? GameUtil.GetFormattedCalories(food.FoodInfo.CaloriesPerUnit * product.quantity * bearing.GetPreModifiedAttributeValue(attributes.YieldFactor))
                        : GameTags.DisplayAsUnits.Contains(product.cropId) ? product.quantity.ToString("0.#") : Mass(product.quantity);
                    gives.Add(string.Format(PcSelectionText.AmountOf, amount, name));
                    names.Add(name);
                }
            }
            if (bearer.TryGetComponent(out Growing _) || facts.Branches)
            {
                facts.Cycles = bearing.GetPreModifiedAttributeValue(Db.Get().Amounts.Maturity.maxAttribute);
            }

            float usage = modifiers.GetPreModifiedAttributeValue(attributes.FertilizerUsageMod);
            List<string> uses = new List<string>(), usesNames = new List<string>();
            foreach (PlantElementAbsorber.ConsumeInfo part in go.GetDef<FertilizationMonitor.Def>()?.consumedElements ?? Array.Empty<PlantElementAbsorber.ConsumeInfo>())
            {
                Use(UiText.Plain(part.tag.ProperName()), part.massConsumptionRate);
            }
            PlantElementAbsorber.ConsumeInfo[] liquids = go.GetDef<IrrigationMonitor.Def>()?.consumedElements;
            if (liquids != null && liquids.Length > 0)
            {
                // One of them is enough.
                Use(liquids.Select(liquid => UiText.Plain(liquid.tag.ProperName())).Aggregate((a, b) => string.Format(PcSelectionText.Or, a, b)), liquids[0].massConsumptionRate);
            }

            void Use(string name, float rate)
            {
                uses.Add(string.Format(PcSelectionText.AmountOf, Mass(rate * usage * Constants.SECONDS_PER_CYCLE), name));
                usesNames.Add(name);
            }

            if (go.TryGetComponent(out TemperatureVulnerable temperature))
            {
                float narrower = (1f - modifiers.GetPreModifiedAttributeValue(attributes.WiltTempRangeMod)) * (temperature.internalTemperatureWarning_High - temperature.internalTemperatureWarning_Low) / 2f;
                facts.Low = temperature.internalTemperatureWarning_Low + narrower;
                facts.High = temperature.internalTemperatureWarning_High - narrower;
            }
            if (go.TryGetComponent(out PressureVulnerable air) && air.safe_atmospheres != null)
            {
                facts.Air = string.Join(", ", air.safe_atmospheres.Select(element => UiText.Plain(element.name)));
            }

            List<string> also = new List<string>();
            foreach (Descriptor line in Others(go))
            {
                string text = UiText.Plain(line.text).Trim();
                if (line.type == Descriptor.DescriptorType.Requirement)
                {
                    also.Add(text);
                }
                else if (line.type == Descriptor.DescriptorType.Effect && crop == null)
                {
                    gives.Add(text);
                    names.Add(text.Split(':')[0]);
                }
            }
            facts.Gives = string.Join(", ", gives);
            facts.GivesShort = string.Join(", ", names);
            facts.Uses = string.Join(", ", uses);
            facts.UsesShort = string.Join(", ", usesNames);
            facts.Also = string.Join(", ", also.Distinct());
            return facts;
        }

        private static string Mass(float kg) => GameUtil.GetFormattedMass(kg, massFormat: kg >= 1f ? GameUtil.MetricMassFormat.Kilogram : GameUtil.MetricMassFormat.UseThreshold);

        /// <summary>The lines of the parts not read above, without decor, spare seeds, radiation, and the gases a plant breathes.</summary>
        private static List<Descriptor> Others(GameObject go)
        {
            List<Descriptor> lines = new List<Descriptor>();
            List<IGameObjectEffectDescriptor> parts = go.GetComponents<IGameObjectEffectDescriptor>().ToList();
            if (go.TryGetComponent(out StateMachineController states))
            {
                states.CollectDescriptorProviders(parts);
            }
            foreach (IGameObjectEffectDescriptor part in parts)
            {
                if (!(part is Crop || part is Growing || part is TemperatureVulnerable || part is PressureVulnerable || part is FertilizationMonitor.Def || part is IrrigationMonitor.Def
                    || part is DecorProvider || part is SeedProducer || part is RadiationVulnerable || part is RadiationVulnerable.Def || part is ElementConsumer || part is ReceptacleMonitor || part is DiseaseDropper.Def))
                {
                    part.CollectDescriptors(go, lines);
                }
            }
            KPrefabID id = go.GetComponent<KPrefabID>();
            lines.AddRange(id.AdditionalRequirements ?? new List<Descriptor>());
            lines.AddRange(id.AdditionalEffects ?? new List<Descriptor>());
            return lines.Where(line => !line.onlyForSimpleInfoScreen && !string.IsNullOrEmpty(line.text)).ToList();
        }

        // ---- The farm's place ----

        /// <summary>The temperature where the plant would stand; NaN in a vacuum.</summary>
        private static float Here(PlantablePlot plot)
        {
            int cell = Grid.PosToCell(plot.transform.GetPosition() + plot.occupyingObjectRelativePosition);
            return Grid.IsValidCell(cell) && Grid.Mass[cell] > 0f ? Grid.Temperature[cell] : float.NaN;
        }

        /// <summary>-1 too cold, 1 too warm, 0 fine or not known.</summary>
        private static int Climate(Facts facts, float here) => here < facts.Low ? -1 : here > facts.High ? 1 : 0;

        private static string Range(Facts facts)
        {
            return string.Format(PcSelectionText.FromTo, GameUtil.GetFormattedTemperature(facts.Low, displayUnits: false), GameUtil.GetFormattedTemperature(facts.High));
        }

        private static string Turn(SingleEntityReceptacle.ReceptacleDirection direction)
        {
            return direction == SingleEntityReceptacle.ReceptacleDirection.Bottom ? PcSelectionText.NeedsDown : direction == SingleEntityReceptacle.ReceptacleDirection.Side ? PcSelectionText.NeedsSide : PcSelectionText.NeedsUp;
        }
    }
}
