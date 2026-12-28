using System;
using System.Collections.Generic;
using System.Linq;
using OniKit.Ui;
using STRINGS;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>The Settings tab: one thing chosen from a list (an egg, a filter, a geyser, what a Duplicant wears).</summary>
    internal static class PcSettingsPicks
    {
        private static PcTheme T => PcTheme.Current;

        /// <summary>Another object is selected.</summary>
        public static void Reset()
        {
            PcPickList.Reset();
            PcOwnables.Reset();
            PcPerks.Reset();
        }

        /// <summary>Draws a setting; false when it is not one of these.</summary>
        public static bool Draw(PcPage page, SideScreenContent screen, GameObject target, System.Action redraw)
        {
            switch (screen)
            {
                case PlanterSideScreen _: return false;
                case ReceptacleSideScreen receptacle: return PcReceptacle.Draw(page, receptacle, redraw);
                case SingleItemSelectionSideScreenBase items: return PcFilterLists.Draw(page, items, redraw);
                case FlatTagFilterSideScreen flat: return PcFilterLists.Draw(page, flat, redraw);
                case OwnablesSidescreen ownables: return PcOwnables.Draw(page, ownables, redraw);
                case BionicSideScreen bionic: return PcOwnables.Draw(page, bionic, redraw);
                case GeoTunerSideScreen geo: DrawGeysers(page, geo, redraw); return true;
                case ArtifactAnalysisSideScreen artifacts: DrawArtifacts(page, artifacts, redraw); return true;
                case DispenserSideScreen dispenser: DrawDispenser(page, dispenser.targetDispenser, redraw); return true;
                case FewOptionSideScreen few: DrawOptions(page, few, redraw); return true;
                case SuitLockerSideScreen dock: DrawDock(page, dock, redraw); return true;
                case ConfigureConsumerSideScreen consumer: DrawConsumer(page, consumer, redraw); return true;
                case LureSideScreen lure: DrawBaits(page, lure, redraw); return true;
                case MissileSelectionSideScreen missiles: DrawMissiles(page, missiles, redraw); return true;
                case GeneShufflerSideScreen shuffler: DrawShuffler(page, shuffler, redraw); return true;
                case GeneticAnalysisStationSideScreen genetics: DrawSeeds(page, genetics, redraw); return true;
                case RelatedEntitiesSideScreen related: DrawRelated(page, related); return true;
                case MonumentSideScreen monument: DrawMonument(page, monument, redraw); return true;
                default: return false;
            }
        }

        /// <summary>A number that changes when the card must be drawn again for this setting; 0 for one of another kind.</summary>
        public static int Shape(SideScreenContent screen, GameObject target)
        {
            switch (screen)
            {
                case PlanterSideScreen _: return 0;
                case ReceptacleSideScreen receptacle: return PcReceptacle.Shape(receptacle);
                case SingleItemSelectionSideScreenBase items: return PcFilterLists.Shape(items);
                case FlatTagFilterSideScreen flat: return PcFilterLists.Shape(flat);
                case OwnablesSidescreen ownables: return PcOwnables.Shape(ownables);
                case BionicSideScreen bionic: return PcOwnables.Shape(bionic);
                case GeoTunerSideScreen geo: return ShapeOf(geo);
                case ArtifactAnalysisSideScreen _: return ArtifactSelector.Instance.GetAnalyzedArtifactIDs().Count;
                case DispenserSideScreen dispenser: return dispenser.targetDispenser.SelectedItem().GetHash() + (dispenser.targetDispenser.HasOpenChore() ? 1 : 0);
                case FewOptionSideScreen few: return few.targetFewOptions.GetSelectedOption().GetHash();
                case SuitLockerSideScreen dock: return ShapeOf(dock);
                case ConfigureConsumerSideScreen consumer: return consumer.targetProducer.GetSelectedOption()?.GetID().GetHash() ?? 0;
                case LureSideScreen lure: return lure.target_lure.activeBaitSetting.GetHash();
                case MissileSelectionSideScreen missiles: return missiles.rows.Keys.Aggregate(1, (n, tag) => n * 31 + tag.GetHash() + (missiles.targetMissileLauncher.AmmunitionIsAllowed(tag) ? 1 : 0));
                case GeneShufflerSideScreen shuffler:
                    shuffler.Refresh();
                    return shuffler.contents.activeSelf ? shuffler.label.text.GetHashCode() : 1;
                case GeneticAnalysisStationSideScreen genetics: return Seeds().Aggregate(1, (n, seed) => n * 31 + seed.GetHash() + (genetics.target.GetSeedForbidden(seed) ? 1 : 0));
                case RelatedEntitiesSideScreen related: return related.targetRelatedEntitiesComponent.GetRelatedEntities().Aggregate(1, (n, one) => n * 31 + (one != null ? one.GetInstanceID() : 0));
                case MonumentSideScreen monument: return monument.target.chosenState?.GetHashCode() ?? 0;
                default: return 0;
            }
        }

        // ---- Geotuner ----

        /// <summary>The game's limit of Geotuners on one geyser (GeoTunerSideScreen).</summary>
        private const int MostTuners = 5;

        /// <summary>The geysers in the order of the game's rows, after its "none": the analyzed ones, then those in sight.</summary>
        private static List<Geyser> Geysers(GeoTuner.Instance tuner)
        {
            List<Geyser> all = Components.Geysers.GetItems(tuner.GetMyWorldId());
            return all.Where(Studied).Concat(all.Where(one => !Studied(one) && Grid.Visible[Grid.PosToCell(one)] > 0 && one.GetComponent<Uncoverable>().IsUncovered)).ToList();
        }

        private static bool Studied(Geyser geyser) => geyser.GetComponent<Studyable>().Studied;

        /// <summary>How many Geotuners are set to a geyser, or still work on it.</summary>
        private static int Tuners(GeoTuner.Instance tuner, Geyser geyser)
        {
            return Components.GeoTuners.GetItems(tuner.GetMyWorldId()).Count(one => one.GetFutureGeyser() == geyser || one.GetAssignedGeyser() == geyser);
        }

        private static int ShapeOf(GeoTunerSideScreen screen)
        {
            GeoTuner.Instance tuner = screen.targetGeotuner;
            Geyser future = tuner.GetFutureGeyser();
            int n = (future != null ? future.GetInstanceID() : 1) * 31 + (tuner.GetAssignedGeyser() != future ? 1 : 0);
            foreach (Geyser geyser in Geysers(tuner))
            {
                n = (n * 31 + geyser.GetInstanceID()) * 31 + Tuners(tuner, geyser) * 2 + (Studied(geyser) ? 1 : 0);
            }
            return n;
        }

        private static void DrawGeysers(PcPage page, GeoTunerSideScreen screen, System.Action redraw)
        {
            GeoTuner.Instance tuner = screen.targetGeotuner;
            screen.RefreshOptions();
            Geyser future = tuner.GetFutureGeyser();
            bool waits = tuner.GetAssignedGeyser() != future;
            page.Section(PcPicksText.Geyser);
            page.Thing(null, null, PcPicksText.Nothing, waits && future == null ? () => PcSelectionText.WaitingWorker : (Func<string>)null, null, click: () => Choose(null), line: true, choice: future == null, bare: true);
            int at = 1;
            foreach (Geyser geyser in Geysers(tuner))
            {
                Geyser one = geyser;
                bool studied = Studied(one), on = one == future;
                int tuners = Tuners(tuner, one);
                bool can = studied && (on || tuners < MostTuners);
                // The no-break hyphen of a geyser's number is not in the font: the name would end before it.
                string small = !studied ? PcPicksText.NotAnalysed : on && waits ? PcSelectionText.WaitingWorker : Tuning(tuner, one);
                RectTransform row = page.Thing(Def.GetUISprite(one.gameObject).first, null, UiText.Plain(one.GetProperName()).Replace('\u2011', '-'), () => small, null, click: can ? () => Choose(one) : (System.Action)null, choice: on, dim: !can);
                PcMirror.Tip(row.gameObject, screen.rowContainer.GetChild(at++).GetComponentInChildren<ToolTip>());
                PcPickList.ShowButton(row, one.gameObject, tuners > 0 ? string.Format(PcSelectionText.OfTotal, tuners, MostTuners) : null);
            }

            void Choose(Geyser geyser)
            {
                if (geyser != tuner.GetFutureGeyser())
                {
                    tuner.AssignFutureGeyser(geyser);
                }
                redraw();
            }
        }

        /// <summary>What one Geotuner warms a geyser by and what it uses for it; the row's tooltip has the rest.</summary>
        private static string Tuning(GeoTuner.Instance tuner, Geyser geyser)
        {
            GeoTunerConfig.GeotunedGeyserSettings settings = tuner.def.GetSettingsForGeyser(geyser);
            float degrees = settings.template.temperatureModifier * (Geyser.temperatureModificationMethod == Geyser.ModificationMethod.Percentages ? geyser.configuration.geyserType.temperature : 1f);
            string warmer = GameUtil.GetFormattedTemperature(degrees, GameUtil.TimeSlice.None, GameUtil.TemperatureInterpretation.Relative);
            return string.Format(PcPicksText.TuningGives, degrees > 0f ? "+" + warmer : warmer, settings.material.ProperNameStripLink());
        }

        // ---- Artifacts ----

        private static void DrawArtifacts(PcPage page, ArtifactAnalysisSideScreen screen, System.Action redraw)
        {
            List<string> known = ArtifactSelector.Instance.GetAnalyzedArtifactIDs();
            if (known.Count == 0)
            {
                page.Section(null);
                PcKit.Tip(page.Row(UI.UISIDESCREENS.ARTIFACTANALYSISSIDESCREEN.NO_ARTIFACTS_DISCOVERED, null, ink: T.T2).gameObject, UI.UISIDESCREENS.ARTIFACTANALYSISSIDESCREEN.NO_ARTIFACTS_DISCOVERED_TOOLTIP);
                return;
            }
            string count = known.Count.ToString();
            page.Section(PcPicksText.AnalysedArtifacts, () => count);
            List<PcPickList.Item> items = known.Select(id => Assets.GetPrefab(id)).Select(artifact => new PcPickList.Item
            {
                Picture = Def.GetUISprite(artifact, artifact.PrefabID().Name),
                Name = UiText.Plain(artifact.GetProperName()),
                Click = () => screen.OpenEvent(artifact),
            }).ToList();
            PcPickList.Draw(page, null, new List<PcPickList.Group> { new PcPickList.Group { Items = items } }, PcPicksText.FindItem, redraw, false);
        }

        // ---- One of a few ----

        private static void DrawDispenser(PcPage page, IDispenser dispenser, System.Action redraw)
        {
            List<Tag> items = dispenser.DispensedItems();
            page.Section(null);
            foreach (Tag item in items)
            {
                Tag tag = item;
                Tuple<Sprite, Color> picture = Def.GetUISprite(tag);
                bool ordered = dispenser.HasOpenChore() && tag == dispenser.SelectedItem();
                page.Thing(picture.first, picture.second, UiText.Plain(tag.ProperName()), ordered ? () => PcSelectionText.WaitingWorker : (Func<string>)null, null, click: items.Count > 1 ? () =>
                {
                    dispenser.SelectItem(tag);
                    redraw();
                } : (System.Action)null, line: true, choice: items.Count > 1 ? tag == dispenser.SelectedItem() : (bool?)null);
            }
            page.Space(8f);
            bool open = dispenser.HasOpenChore();
            page.Button(open ? UI.UISIDESCREENS.DISPENSERSIDESCREEN.BUTTON_CANCEL : UI.UISIDESCREENS.DISPENSERSIDESCREEN.BUTTON_DISPENSE, null, true, () =>
            {
                if (open)
                {
                    dispenser.OnCancelDispense();
                }
                else
                {
                    dispenser.OnOrderDispense();
                }
                redraw();
            }, !open);
        }

        private static void DrawOptions(PcPage page, FewOptionSideScreen screen, System.Action redraw)
        {
            FewOptionSideScreen.IFewOptionSideScreen of = screen.targetFewOptions;
            page.Section(null);
            foreach (FewOptionSideScreen.IFewOptionSideScreen.Option option in of.GetOptions())
            {
                FewOptionSideScreen.IFewOptionSideScreen.Option one = option;
                page.Thing(one.iconSpriteColorTuple?.first, one.iconSpriteColorTuple?.second, UiText.Plain(one.labelText), null, null, click: () =>
                {
                    of.OnOptionSelected(one);
                    redraw();
                }, choice: one.tag == of.GetSelectedOption(), tip: one.tooltipText);
            }
        }

        private static void DrawConsumer(PcPage page, ConfigureConsumerSideScreen screen, System.Action redraw)
        {
            IConfigurableConsumerOption now = screen.targetProducer.GetSelectedOption();
            page.Section(null);
            foreach (IConfigurableConsumerOption option in screen.targetProducer.GetSettingOptions())
            {
                IConfigurableConsumerOption one = option;
                bool on = one == now;
                page.Thing(one.GetIcon(), null, UiText.Plain(one.GetName()), null, null, click: on ? (System.Action)null : () =>
                {
                    screen.SelectOption(one);
                    redraw();
                }, choice: on, tip: one.GetDetailedDescription());
                if (on)
                {
                    page.Space(4f);
                    page.Paragraph(UiText.Plain(one.GetDetailedDescription()), T.T2, 15f);
                    page.Space(6f);
                }
            }
        }

        private static void DrawBaits(PcPage page, LureSideScreen screen, System.Action redraw)
        {
            CreatureLure lure = screen.target_lure;
            page.Section(screen.GetTitle());
            page.Thing(null, null, PcPicksText.Nothing, null, null, click: () => Choose(Tag.Invalid), choice: !lure.activeBaitSetting.IsValid, bare: true);
            foreach (Tag bait in lure.baitTypes)
            {
                Tag tag = bait;
                string attracts = UiText.Plain(string.Format(UI.UISIDESCREENS.LURE.ATTRACTS, tag.ProperName(), screen.baitAttractionStrings.TryGetValue(tag, out string who) ? who : string.Empty));
                page.Thing(Def.GetUISprite(tag).first, Def.GetUISprite(tag).second, tag.ProperNameStripLink(), () => attracts, () => PcSettings.Amount(tag), null, () => T.T2, () => Choose(tag), choice: tag == lure.activeBaitSetting);
            }

            void Choose(Tag tag)
            {
                // The game's click on the chosen one takes it back.
                if (tag != lure.activeBaitSetting)
                {
                    screen.SelectToggle(tag.IsValid ? tag : lure.activeBaitSetting);
                }
                redraw();
            }
        }

        private static void DrawMissiles(PcPage page, MissileSelectionSideScreen screen, System.Action redraw)
        {
            page.Section(UI.UISIDESCREENS.MISSILESELECTIONSIDESCREEN.HEADER);
            foreach (Tag missile in screen.rows.Keys)
            {
                Tag tag = missile;
                Tuple<Sprite, Color> picture = Def.GetUISprite(tag);
                page.Thing(picture.first, picture.second, tag.ProperNameStripLink(), null, () => PcSettings.Amount(tag), null, () => T.T2, () =>
                {
                    screen.rows[tag].GetComponent<HierarchyReferences>().GetReference<MultiToggle>("Toggle").onClick();
                    redraw();
                }, choice: screen.targetMissileLauncher.AmmunitionIsAllowed(tag), several: true);
            }
        }

        // ---- Suit docks ----

        private static int ShapeOf(SuitLockerSideScreen screen)
        {
            KPrefabID suit = screen.suitLocker.GetStoredOutfit();
            return ((suit != null ? suit.GetInstanceID() : 1) * 31 + (Configured(screen) ? 1 : 0)) * 31 + Words(screen.regularConfigRequestSuitButton).GetHashCode();
        }

        private static bool Configured(SuitLockerSideScreen screen) => screen.suitLocker.smi.sm.isConfigured.Get(screen.suitLocker.smi);

        private static string Words(KButton button) => UiText.Plain(button.GetComponentInChildren<LocText>(true).text);

        /// <summary>The suit in the dock and its state, and what can be done now; the words and rules of the buttons are the game's, or of whatever changes them.</summary>
        private static void DrawDock(PcPage page, SuitLockerSideScreen screen, System.Action redraw)
        {
            screen.Update();
            SuitLocker dock = screen.suitLocker;
            KPrefabID suit = dock.GetStoredOutfit();
            page.Section(null);
            RectTransform row = page.Thing(suit != null ? Def.GetUISprite(suit.gameObject).first : null, null, suit != null ? UiText.Plain(suit.GetProperName()) : PcPicksText.NoSuit,
                () => dock != null ? Status(dock) : string.Empty, null, bare: suit == null);
            PcMirror.Tip(row.gameObject, screen.regularConfigLabel.GetComponentInChildren<ToolTip>(true));
            page.Space(8f);
            if (!Configured(screen))
            {
                Press(screen.initialConfigRequestSuitButton, true);
                Press(screen.initialConfigNoSuitButton, false);
            }
            else
            {
                Press(suit == null ? screen.regularConfigRequestSuitButton : screen.regularConfigDropSuitButton, false);
            }

            void Press(KButton button, bool main)
            {
                RectTransform own = (RectTransform)page.Button(Words(button), null, button.isInteractable, () =>
                {
                    button.SignalClick(KKeyCode.Mouse0);
                    screen.Update();
                    redraw();
                }, main).transform;
                PcMirror.Tip(own.gameObject, button.GetComponentInChildren<ToolTip>(true));
            }
        }

        private static string Status(SuitLocker dock)
        {
            StatusItemGroup.Entry status = dock.GetComponent<KSelectable>().GetStatusItem(Db.Get().StatusItemCategories.Main);
            return status.item != null ? UiText.Plain(status.item.GetName(status.data)) : string.Empty;
        }

        // ---- Stations ----

        /// <summary>The Neural Vacillator: nothing to say while it waits for someone.</summary>
        private static void DrawShuffler(PcPage page, GeneShufflerSideScreen screen, System.Action redraw)
        {
            screen.Refresh();
            if (!screen.contents.activeSelf)
            {
                return;
            }
            page.Section(null);
            page.Paragraph(UiText.Plain(screen.label.text));
            if (screen.button.gameObject.activeSelf)
            {
                page.Space(8f);
                page.Button(UiText.Plain(screen.buttonLabel.text), null, true, () =>
                {
                    screen.OnButtonClick();
                    redraw();
                }, !screen.target.RechargeRequested);
            }
        }

        /// <summary>The seeds the game lists: found, of a plant with a mutation found.</summary>
        private static IEnumerable<Tag> Seeds()
        {
            PlantSubSpeciesCatalog catalog = PlantSubSpeciesCatalog.Instance;
            foreach (Tag plant in catalog.GetAllDiscoveredSpecies())
            {
                GameObject prefab = catalog.GetAllSubSpeciesForSpecies(plant).Count > 1 ? Assets.GetPrefab(plant) : null;
                if (prefab != null && prefab.TryGetComponent(out SeedProducer producer) && DiscoveredResources.Instance.IsDiscovered(producer.seedInfo.seedId))
                {
                    yield return producer.seedInfo.seedId;
                }
            }
        }

        private static void DrawSeeds(PcPage page, GeneticAnalysisStationSideScreen screen, System.Action redraw)
        {
            List<Tag> seeds = Seeds().OrderBy(seed => seed.ProperNameStripLink()).ToList();
            if (seeds.Count == 0)
            {
                page.Section(null);
                page.Paragraph(UI.UISIDESCREENS.GENETICANALYSISSIDESCREEN.NONE_DISCOVERED, T.T2);
                return;
            }
            page.Section(PcPicksText.Analyses);
            foreach (Tag seed in seeds)
            {
                Tag tag = seed;
                bool on = !screen.target.GetSeedForbidden(tag);
                page.Thing(Def.GetUISprite(tag).first, null, tag.ProperNameStripLink(), null, null, click: () =>
                {
                    screen.target.SetSeedForbidden(tag, on);
                    redraw();
                }, choice: on, several: true);
            }
        }

        private static void DrawMonument(PcPage page, MonumentSideScreen screen, System.Action redraw)
        {
            MonumentPart part = screen.target;
            page.Section(null);
            page.Button(PcPicksText.Rotate, null, true, () => screen.flipButton.SignalClick(KKeyCode.Mouse0));
            if (screen.debugVictoryButton.gameObject.activeSelf)
            {
                page.Button(Words(screen.debugVictoryButton), null, true, () => screen.debugVictoryButton.SignalClick(KKeyCode.Mouse0));
            }
            page.Space(8f);
            List<PcPickList.Item> looks = Db.GetMonumentParts().GetParts(part.part).Select(look => new PcPickList.Item
            {
                Picture = new Tuple<Sprite, Color>(Def.GetUISpriteFromMultiObjectAnim(look.AnimFile, look.State, centered: false, look.SymbolName), Color.white),
                Name = UiText.Plain(look.Name),
                On = look.Id == part.chosenState,
                Tip = look.Description,
                Click = () =>
                {
                    part.SetState(look.Id);
                    redraw();
                },
            }).ToList();
            PcPickList.Draw(page, null, new List<PcPickList.Group> { new PcPickList.Group { Items = looks } }, PcPicksText.FindItem, redraw);
        }

        private static void DrawRelated(PcPage page, RelatedEntitiesSideScreen screen)
        {
            page.Section(screen.GetTitle());
            foreach (KSelectable entity in screen.targetRelatedEntitiesComponent.GetRelatedEntities())
            {
                KSelectable one = entity;
                bool here = SelectTool.Instance.selected == one;
                page.Thing(Def.GetUISprite(one.gameObject).first, null, UiText.Plain(one.GetProperName()), () =>
                {
                    StatusItemGroup.Entry status = one != null ? one.GetStatusItem(Db.Get().StatusItemCategories.Main) : default;
                    return status.data != null ? UiText.Plain(status.item.GetName(status.data)) : string.Empty;
                }, null, click: here ? (System.Action)null : () => SelectTool.Instance.SelectAndFocus(one.transform.position, one), opens: !here);
            }
        }
    }
}
