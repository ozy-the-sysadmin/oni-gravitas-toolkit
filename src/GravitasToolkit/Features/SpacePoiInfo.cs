using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Spaced Out: adds the hidden figures of a space point of interest to its "Point of Interest" section.
    ///
    /// The game's SpacePOISimpleInfoPanel shows a harvestable POI's remaining mass and each element's share,
    /// and an artifact POI's availability or time left. It keeps quiet about the maximum mass, the refill
    /// rate, the time until full and the mass of each element. This feature adds those as rows of the same
    /// kind (SimpleInfoScreen.iconLabelRow) in the same section, plus the full recharge time of an artifact.
    ///
    /// Rockets parked at the POI with a drillcone (ResourceHarvestModule) take their drilling rate each (a
    /// Gravitas Drillcone and Space traits included),
    /// continuously, while the refill comes as one step at each new cycle. When such rockets are there, a
    /// "Rocket Harvest" row shows what they take per cycle and the time row counts with both: "Full In" if
    /// the refill outpaces them, "Empty In" otherwise. A drillcone counts while its rocket is in flight at
    /// the POI and has diamond, also while the POI is empty (it resumes at the next refill). The rockets are
    /// found in ClusterGrid.cellContents of the POI's hex, so only the few entities on that hex are looked at.
    ///
    /// It runs as a postfix of the panel's Refresh, which the game calls on selection and every 4 s
    /// (SimpleInfoScreen.Sim4000ms); texts are rebuilt only when the numbers change. A POI can only be
    /// selected once its hex is revealed; the rows are also withheld while the hex is not revealed.
    /// </summary>
    [FeatureInfo(FeatureCategory.Information, "sprite:ic_artifacts", Dlc = FeatureDlc.SpacedOut, Summary = "Shows more about a space point of interest: its maximum mass, refill rate, time until full and the mass of each element.", IdeaBy = "That Arousing Platypus Elder God", IdeaMod = "Space POI Additional Info")]
    internal sealed class SpacePoiInfo : Feature
    {
        private static LocString MaxMassLabel = "Maximum Mass";
        private static LocString MaxMassTooltip = "The most mass this point of interest holds. It refills up to this amount.";
        private static LocString RefillLabel = "Refill Rate";
        private static LocString RefillTooltip = "Mass that returns at the start of each cycle until the point of interest is full again.";
        private static LocString FullInLabel = "Full In";
        private static LocString FullInTooltip = "Time until the point of interest is full again, at the current refill and harvest rates.";
        private static LocString EmptyInLabel = "Empty In";
        private static LocString EmptyInTooltip = "Time until the rockets drilling here empty the point of interest, at the current refill and harvest rates.";
        private static LocString HarvestLabel = "Rocket Harvest";
        private static LocString HarvestTooltip = "Mass that the rockets drilling here take each cycle, while they have diamond.";
        private static LocString HarvestValue = "-{0}";
        private static LocString FullValue = "Full";
        private static LocString EmptyValue = "Empty";
        private static LocString NeverValue = "Never";
        private static LocString ElementValue = "{0} ({1})";
        private static LocString ElementTooltip = "{0}\nAvailable now: {1}\nWhen full: {2}\nRefill: {3}";
        // Short enough to leave room for the value in the details panel ("Artifact Recharge Time" ran into it).
        private static LocString ArtifactRechargeLabel = "Artifact Recharge";
        private static LocString ArtifactRechargeTooltip = "Time for a new artifact to appear once the last one has been collected.";

        private static SpacePoiInfo instance;

        /// <summary>One added row of the game's icon/name/value template.</summary>
        private sealed class Row
        {
            public GameObject go;
            public LocText label;
            public LocText value;
            public string text;
            public string labelText;

            public void SetLabel(string newLabel, string tooltip)
            {
                if (!ReferenceEquals(labelText, newLabel))
                {
                    labelText = newLabel;
                    label.text = newLabel;
                    go.GetComponent<ToolTip>().SetSimpleTooltip(tooltip);
                }
            }

            public void Set(string newText)
            {
                if (!ReferenceEquals(text, newText))
                {
                    text = newText;
                    value.text = newText;
                }
            }
        }

        private struct ElementEntry
        {
            public Tag tag;
            public string valueText;
            public string tooltip;
        }

        // The game panel the rows below belong to; a new one comes with each new SimpleInfoScreen (colony load).
        private SpacePOISimpleInfoPanel owner;
        private CollapsibleDetailContentPanel lastPanel;
        private GameObject lastTarget;

        private Row maxRow;
        private Row refillRow;
        private Row harvestRow;
        private Row fullRow;
        private Row artifactRow;

        // Vanilla element rows that received a tooltip from this feature, to clear when the feature goes off.
        private readonly List<GameObject> tooltipped = new List<GameObject>();

        // Harvestable cache: rebuilt only when one of these changes.
        private int harvestId;
        private float harvestCapacity = -1f;
        private float harvestMax = -1f;
        private float harvestRecharge = -1f;
        private float harvestDrain = -1f;
        private int fullMinutes = -1;
        private bool fullEmptying;
        private string maxText;
        private string refillText;
        private string drainText;
        private string fullText;
        private readonly List<ElementEntry> elements = new List<ElementEntry>(8);

        // Artifact cache.
        private int artifactId;
        private float artifactRecharge = -1f;
        private string artifactText;

        public SpacePoiInfo()
        {
            instance = this;
        }

        public override string Id => "SpacePoiInfo";

        public override string[] ConflictingMods => new[] { "Digzol.SpacePOIExtraInfo" };

        public override bool IsWanted(Options options) => options.SpacePoiInfo;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(SpacePOISimpleInfoPanel), nameof(SpacePOISimpleInfoPanel.Refresh),
                    new[] { typeof(CollapsibleDetailContentPanel), typeof(GameObject) }),
                nameof(Refresh_Postfix), "SpacePOISimpleInfoPanel.Refresh");
        }

        protected override void OnActiveChanged()
        {
            // Redraw the open panel now instead of at the next 4 s refresh, so the toggle shows at once.
            if (owner != null && lastPanel != null && lastTarget != null)
            {
                owner.Refresh(lastPanel, lastTarget);
            }
        }

        private static void Refresh_Postfix(SpacePOISimpleInfoPanel __instance, CollapsibleDetailContentPanel spacePOIPanel,
            GameObject selectedTarget)
        {
            try
            {
                instance.OnRefresh(__instance, spacePOIPanel, selectedTarget);
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpacePoiInfo.Refresh", e);
            }
        }

        private void OnRefresh(SpacePOISimpleInfoPanel panel, CollapsibleDetailContentPanel section, GameObject target)
        {
            if (!ReferenceEquals(owner, panel))
            {
                // Rows of a previous screen went with it.
                owner = panel;
                maxRow = refillRow = harvestRow = fullRow = artifactRow = null;
                tooltipped.Clear();
                harvestId = artifactId = 0;
            }
            lastPanel = section;
            lastTarget = target;

            HarvestablePOIStates.Instance harvestable = null;
            ArtifactPOIStates.Instance artifact = null;
            if (Active && target != null && section != null && DlcManager.IsExpansion1Active() && IsRevealed(target))
            {
                HarvestablePOIClusterGridEntity entity = target.GetComponent<HarvestablePOIClusterGridEntity>();
                if (entity != null)
                {
                    harvestable = entity.GetSMI<HarvestablePOIStates.Instance>();
                }
                ArtifactPOIConfigurator artifactConfigurator = target.GetComponent<ArtifactPOIConfigurator>();
                if (artifactConfigurator != null)
                {
                    artifact = artifactConfigurator.GetSMI<ArtifactPOIStates.Instance>();
                }
            }

            if (harvestable != null && harvestable.configuration != null && panel.massHeader != null)
            {
                ShowHarvestable(panel, section, harvestable, target.GetComponent<ClusterGridEntity>(), target.GetInstanceID());
            }
            else
            {
                Hide(maxRow);
                Hide(refillRow);
                Hide(harvestRow);
                Hide(fullRow);
                ClearElementTooltips();
            }

            if (artifact != null && artifact.configuration != null && !artifact.configuration.DestroyOnHarvest()
                && panel.artifactRow != null && panel.artifactRow.activeSelf)
            {
                ShowArtifact(panel, section, artifact, target.GetInstanceID());
            }
            else
            {
                Hide(artifactRow);
            }
        }

        private static bool IsRevealed(GameObject target)
        {
            ClusterGridEntity entity = target.GetComponent<ClusterGridEntity>();
            return entity != null && ClusterGrid.Instance != null && ClusterGrid.Instance.IsCellVisible(entity.Location);
        }

        private void ShowHarvestable(SpacePOISimpleInfoPanel panel, CollapsibleDetailContentPanel section,
            HarvestablePOIStates.Instance harvestable, ClusterGridEntity poi, int id)
        {
            HarvestablePOIConfigurator.HarvestablePOIInstanceConfiguration config = harvestable.configuration;
            // A drill tick can take the POI slightly below zero (ResourceHarvestModule.HarvestFromPOI).
            float capacity = Mathf.Max(0f, harvestable.poiCapacity);
            float max = config.GetMaxCapacity();
            float recharge = config.GetRechargeTime();
            Dictionary<SimHashes, float> weights = config.GetElementsWithWeights();
            if (weights == null || max <= 0f || recharge <= 0f)
            {
                return;
            }

            // The POI gains max * 600 / recharge at each new cycle (HarvestablePOIStates: RechargePOI(600) on NewDay).
            float perCycle = max * Constants.SECONDS_PER_CYCLE / recharge;
            float drain = DrainPerSecond(poi);
            float untilNextCycle = Constants.SECONDS_PER_CYCLE;
            if (GameClock.Instance != null)
            {
                untilNextCycle -= GameClock.Instance.GetTimeSinceStartOfCycle();
            }
            bool emptying = false;
            float seconds = drain > 0f
                ? TimeWithHarvest(capacity, max, perCycle, drain, untilNextCycle, out emptying)
                : TimeToFull(capacity, max, perCycle, untilNextCycle);
            // Past a billion minutes (or infinity: refill and harvest balance) the time reads "Never".
            int minutes = seconds <= 0f ? 0 : seconds >= 6e10f ? int.MaxValue : Mathf.CeilToInt(seconds / 60f);

            if (id != harvestId || capacity != harvestCapacity || max != harvestMax || recharge != harvestRecharge
                || drain != harvestDrain)
            {
                harvestId = id;
                harvestCapacity = capacity;
                harvestMax = max;
                harvestRecharge = recharge;
                harvestDrain = drain;
                RebuildHarvestTexts(weights, capacity, max, perCycle);
                drainText = drain > 0f
                    ? string.Format(HarvestValue, PerCycleOnly(drain * Constants.SECONDS_PER_CYCLE))
                    : null;
                fullMinutes = -1;
            }
            if (minutes != fullMinutes || emptying != fullEmptying)
            {
                fullMinutes = minutes;
                fullEmptying = emptying;
                if (minutes == 0)
                {
                    fullText = emptying ? EmptyValue : FullValue;
                }
                else if (minutes == int.MaxValue)
                {
                    fullText = NeverValue;
                }
                else
                {
                    fullText = GameUtil.GetFormattedCycles(seconds, "F1", forceCycles: true);
                }
            }

            GameObject template = panel.simpleInfoRoot.iconLabelRow;
            Transform content = section.Content;
            int index = panel.massHeader.transform.GetSiblingIndex();
            maxRow = Show(maxRow, template, content, MaxMassLabel, MaxMassTooltip, ++index);
            refillRow = Show(refillRow, template, content, RefillLabel, RefillTooltip, ++index);
            if (drainText != null)
            {
                harvestRow = Show(harvestRow, template, content, HarvestLabel, HarvestTooltip, ++index);
                harvestRow.Set(drainText);
            }
            else
            {
                Hide(harvestRow);
            }
            fullRow = Show(fullRow, template, content, FullInLabel, FullInTooltip, ++index);
            if (fullEmptying)
            {
                fullRow.SetLabel(EmptyInLabel, EmptyInTooltip);
            }
            else
            {
                fullRow.SetLabel(FullInLabel, FullInTooltip);
            }
            maxRow.Set(maxText);
            refillRow.Set(refillText);
            fullRow.Set(fullText);

            // The game rewrites its element rows on every refresh, so the texts are put back every time.
            Dictionary<Tag, GameObject> rows = panel.elementRows;
            for (int i = 0; i < elements.Count; i++)
            {
                ElementEntry entry = elements[i];
                if (!rows.TryGetValue(entry.tag, out GameObject row) || row == null)
                {
                    continue;
                }
                HierarchyReferences refs = row.GetComponent<HierarchyReferences>();
                if (refs != null)
                {
                    refs.GetReference<LocText>("ValueLabel").text = entry.valueText;
                }
                ToolTip tip = row.AddOrGet<ToolTip>();
                if (tip.multiStringCount != 1 || !ReferenceEquals(tip.GetMultiString(0), entry.tooltip))
                {
                    tip.SetSimpleTooltip(entry.tooltip);
                }
                if (!tooltipped.Contains(row))
                {
                    tooltipped.Add(row);
                }
            }
        }

        /// <summary>
        /// Kg per second taken by the drillcones of rockets parked at <paramref name="poi"/>: each takes its real rate
        /// (Space.RocketParts.HarvestPerSecond: a Gravitas Drillcone and the space traits included) while its rocket is in
        /// flight there and holds diamond.
        /// </summary>
        private static float DrainPerSecond(ClusterGridEntity poi)
        {
            if (poi == null || ClusterGrid.Instance == null
                || !ClusterGrid.Instance.cellContents.TryGetValue(poi.Location, out List<ClusterGridEntity> entities))
            {
                return 0f;
            }
            float drain = 0f;
            for (int i = 0; i < entities.Count; i++)
            {
                if (!(entities[i] is Clustercraft craft) || craft.Status != Clustercraft.CraftStatus.InFlight
                    || craft.IsFlightInProgress() || craft.ModuleInterface == null)
                {
                    continue;
                }
                IList<Ref<RocketModuleCluster>> modules = craft.ModuleInterface.ClusterModules;
                for (int m = 0; m < modules.Count; m++)
                {
                    RocketModuleCluster module = modules[m].Get();
                    ResourceHarvestModule.StatesInstance drill = module != null ? module.GetSMI<ResourceHarvestModule.StatesInstance>() : null;
                    if (drill != null && drill.IsInsideState(drill.sm.not_grounded) && drill.HasAnyAmountOfDiamond())
                    {
                        drain += Space.RocketParts.HarvestPerSecond(drill);
                    }
                }
            }
            return drain;
        }

        /// <summary>Seconds until full with no rocket drilling: the refill steps in at each new cycle.</summary>
        private static float TimeToFull(float capacity, float max, float perCycle, float untilNextCycle)
        {
            if (capacity >= max)
            {
                return 0f;
            }
            int cycles = Mathf.CeilToInt((max - capacity) / perCycle - 0.0001f);
            return Mathf.Max(0, cycles - 1) * Constants.SECONDS_PER_CYCLE + untilNextCycle;
        }

        /// <summary>
        /// Seconds until full (refill per cycle above the harvest) or empty (<paramref name="emptying"/>), with
        /// rockets taking <paramref name="drain"/> kg/s continuously and the refill coming at each new cycle.
        /// Infinity when the two balance. Drilling stops at zero, so the mass never goes below it.
        /// </summary>
        private static float TimeWithHarvest(float capacity, float max, float perCycle, float drain, float untilNextCycle,
            out bool emptying)
        {
            const float Cycle = Constants.SECONDS_PER_CYCLE;
            float drainPerCycle = drain * Cycle;
            float gain = perCycle - drainPerCycle;
            emptying = gain <= 0f;
            if (emptying)
            {
                if (capacity <= 0f)
                {
                    return 0f;
                }
                if (capacity <= drain * untilNextCycle)
                {
                    return capacity / drain;
                }
                // Mass just after the next refill; from there it loses -gain per cycle.
                float atRefill = Mathf.Min(max, capacity - drain * untilNextCycle + perCycle);
                if (gain > -0.001f)
                {
                    return atRefill <= drainPerCycle ? untilNextCycle + atRefill / drain : float.PositiveInfinity;
                }
                int cycles = Mathf.Max(0, Mathf.CeilToInt((atRefill - drainPerCycle) / -gain - 0.0001f));
                return untilNextCycle + cycles * Cycle + (atRefill + cycles * gain) / drain;
            }
            if (capacity >= max)
            {
                return 0f;
            }
            // Full only at a refill: the first one brings it to first, each later one adds gain.
            float first = Mathf.Max(0f, capacity - drain * untilNextCycle) + perCycle;
            if (first >= max)
            {
                return untilNextCycle;
            }
            int more = Mathf.CeilToInt((max - first) / gain - 0.0001f);
            return untilNextCycle + more * Cycle;
        }

        /// <summary>A per-cycle mass with no per-second part: the row's value column is too narrow for the
        /// two-way rate that Unified rates writes when the mass is formatted with a time slice.</summary>
        private static string PerCycleOnly(float massPerCycle) =>
            GameUtil.AddTimeSliceText(GameUtil.GetFormattedMass(massPerCycle), GameUtil.TimeSlice.PerCycle);

        private void RebuildHarvestTexts(Dictionary<SimHashes, float> weights, float capacity, float max, float perCycle)
        {
            maxText = GameUtil.GetFormattedMass(max);
            refillText = PerCycleOnly(perCycle);

            float total = 0f;
            foreach (KeyValuePair<SimHashes, float> pair in weights)
            {
                total += pair.Value;
            }
            elements.Clear();
            if (total <= 0f)
            {
                return;
            }
            foreach (KeyValuePair<SimHashes, float> pair in weights)
            {
                // A drillcone takes each element in proportion to its weight (ResourceHarvestModule).
                float share = pair.Value / total;
                Element element = ElementLoader.FindElementByHash(pair.Key);
                string name = element != null ? element.name : pair.Key.ToString();
                string massNow = GameUtil.GetFormattedMass(capacity * share);
                elements.Add(new ElementEntry
                {
                    tag = pair.Key.CreateTag(),
                    valueText = string.Format(ElementValue, GameUtil.GetFormattedPercent(share * 100f), massNow),
                    tooltip = string.Format(ElementTooltip, name, massNow, GameUtil.GetFormattedMass(max * share),
                        GameUtil.GetFormattedMass(perCycle * share / Constants.SECONDS_PER_CYCLE, GameUtil.TimeSlice.PerCycle)),
                });
            }
        }

        private void ShowArtifact(SpacePOISimpleInfoPanel panel, CollapsibleDetailContentPanel section,
            ArtifactPOIStates.Instance artifact, int id)
        {
            float recharge = artifact.configuration.GetRechargeTime();
            if (id != artifactId || recharge != artifactRecharge)
            {
                artifactId = id;
                artifactRecharge = recharge;
                artifactText = GameUtil.GetFormattedCycles(recharge, "F1", forceCycles: true);
            }
            // The game moves its artifact row to the end on each refresh; this row follows it.
            artifactRow = Show(artifactRow, panel.simpleInfoRoot.iconLabelRow, section.Content, ArtifactRechargeLabel,
                ArtifactRechargeTooltip, -1);
            artifactRow.Set(artifactText);
        }

        /// <summary>Creates the row on first use, activates it and puts it at <paramref name="index"/> (-1: last).</summary>
        private static Row Show(Row row, GameObject template, Transform content, string label, string tooltip, int index)
        {
            if (row == null || row.go == null)
            {
                GameObject go = Util.KInstantiateUI(template, content.gameObject, force_active: true);
                HierarchyReferences refs = go.GetComponent<HierarchyReferences>();
                // Keep the icon's space so the labels line up with the game's rows, but draw nothing there.
                refs.GetReference<Image>("Icon").color = Color.clear;
                refs.GetReference<LocText>("NameLabel").text = label;
                LocText value = refs.GetReference<LocText>("ValueLabel");
                value.alignment = TextAlignmentOptions.MidlineRight;
                go.AddOrGet<ToolTip>().SetSimpleTooltip(tooltip);
                row = new Row { go = go, label = refs.GetReference<LocText>("NameLabel"), labelText = label, value = value };
            }
            if (!row.go.activeSelf)
            {
                row.go.SetActive(true);
            }
            if (index < 0)
            {
                row.go.transform.SetAsLastSibling();
            }
            else if (row.go.transform.GetSiblingIndex() != index)
            {
                row.go.transform.SetSiblingIndex(index);
            }
            return row;
        }

        private static void Hide(Row row)
        {
            if (row != null && row.go != null && row.go.activeSelf)
            {
                row.go.SetActive(false);
            }
        }

        private void ClearElementTooltips()
        {
            for (int i = 0; i < tooltipped.Count; i++)
            {
                GameObject row = tooltipped[i];
                if (row != null)
                {
                    ToolTip tip = row.GetComponent<ToolTip>();
                    if (tip != null)
                    {
                        tip.ClearMultiStringTooltip();
                    }
                }
            }
            tooltipped.Clear();
        }
    }
}
