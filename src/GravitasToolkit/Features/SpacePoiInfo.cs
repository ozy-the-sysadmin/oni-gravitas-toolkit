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
    /// It runs as a postfix of the panel's Refresh, which the game calls on selection and every 4 s
    /// (SimpleInfoScreen.Sim4000ms); texts are rebuilt only when the numbers change. A POI can only be
    /// selected once its hex is revealed; the rows are also withheld while the hex is not revealed.
    /// </summary>
    [FeatureInfo(FeatureCategory.Information, "sprite:ic_artifacts", Dlc = FeatureDlc.SpacedOut, Summary = "Shows more about a space point of interest: its maximum mass, refill rate, time until full and the mass of each element.")]
    internal sealed class SpacePoiInfo : Feature
    {
        // Player-visible text: translatable (Core/StringTables.cs, documentation/translations.md).
        private static LocString MaxMassLabel = "Maximum Mass";
        private static LocString MaxMassTooltip = "The most mass this point of interest holds. It refills up to this amount.";
        private static LocString RefillLabel = "Refill Rate";
        private static LocString RefillTooltip = "Mass that returns at the start of each cycle until the point of interest is full again.";
        private static LocString FullInLabel = "Full In";
        private static LocString FullInTooltip = "Time until the point of interest is full again, if nothing is mined from it meanwhile.";
        private static LocString FullValue = "Full";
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
            public LocText value;
            public string text;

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
        private Row fullRow;
        private Row artifactRow;

        // Vanilla element rows that received a tooltip from this feature, to clear when the feature goes off.
        private readonly List<GameObject> tooltipped = new List<GameObject>();

        // Harvestable cache: rebuilt only when one of these changes.
        private int harvestId;
        private float harvestCapacity = -1f;
        private float harvestMax = -1f;
        private float harvestRecharge = -1f;
        private int fullMinutes = -1;
        private string maxText;
        private string refillText;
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
                maxRow = refillRow = fullRow = artifactRow = null;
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
                ShowHarvestable(panel, section, harvestable, target.GetInstanceID());
            }
            else
            {
                Hide(maxRow);
                Hide(refillRow);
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
            HarvestablePOIStates.Instance harvestable, int id)
        {
            HarvestablePOIConfigurator.HarvestablePOIInstanceConfiguration config = harvestable.configuration;
            float capacity = harvestable.poiCapacity;
            float max = config.GetMaxCapacity();
            float recharge = config.GetRechargeTime();
            Dictionary<SimHashes, float> weights = config.GetElementsWithWeights();
            if (weights == null || max <= 0f || recharge <= 0f)
            {
                return;
            }

            // The POI gains max * 600 / recharge at each new cycle (HarvestablePOIStates: RechargePOI(600) on NewDay).
            float perCycle = max * Constants.SECONDS_PER_CYCLE / recharge;
            float secondsToFull = 0f;
            if (capacity < max)
            {
                int cycles = Mathf.CeilToInt((max - capacity) / perCycle - 0.0001f);
                float untilNextCycle = Constants.SECONDS_PER_CYCLE;
                if (GameClock.Instance != null)
                {
                    untilNextCycle -= GameClock.Instance.GetTimeSinceStartOfCycle();
                }
                secondsToFull = Mathf.Max(0, cycles - 1) * Constants.SECONDS_PER_CYCLE + untilNextCycle;
            }
            int minutes = capacity < max ? Mathf.CeilToInt(secondsToFull / 60f) : 0;

            if (id != harvestId || capacity != harvestCapacity || max != harvestMax || recharge != harvestRecharge)
            {
                harvestId = id;
                harvestCapacity = capacity;
                harvestMax = max;
                harvestRecharge = recharge;
                RebuildHarvestTexts(weights, capacity, max, perCycle);
                fullMinutes = -1;
            }
            if (minutes != fullMinutes)
            {
                fullMinutes = minutes;
                fullText = minutes == 0 ? FullValue : GameUtil.GetFormattedCycles(secondsToFull, "F1", forceCycles: true);
            }

            GameObject template = panel.simpleInfoRoot.iconLabelRow;
            Transform content = section.Content;
            int index = panel.massHeader.transform.GetSiblingIndex();
            maxRow = Show(maxRow, template, content, MaxMassLabel, MaxMassTooltip, ++index);
            refillRow = Show(refillRow, template, content, RefillLabel, RefillTooltip, ++index);
            fullRow = Show(fullRow, template, content, FullInLabel, FullInTooltip, ++index);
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

        private void RebuildHarvestTexts(Dictionary<SimHashes, float> weights, float capacity, float max, float perCycle)
        {
            maxText = GameUtil.GetFormattedMass(max);
            refillText = GameUtil.GetFormattedMass(perCycle / Constants.SECONDS_PER_CYCLE, GameUtil.TimeSlice.PerCycle);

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
                row = new Row { go = go, value = value };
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
