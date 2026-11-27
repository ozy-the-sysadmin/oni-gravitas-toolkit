using System.Collections.Generic;
using GravitasToolkit.Core;
using Klei.AI;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The germ type list on a germ sensor, below the threshold: one checkbox row per Db.Get().Diseases entry, ticked
    /// when counted. The row of the germs at the sensor shows their count, refreshed once a second while selected.
    /// </summary>
    internal sealed class GermSensorSideScreen : TagListSideScreen
    {
        private const float RefreshSeconds = 1f;

        private GermSensorExclusions target;
        private float nextRefresh;
        private int shownIdx = -1;
        private int shownCount = -1;

        /// <summary>Adds the screen to the details panel. Called from a postfix on DetailsScreen.OnPrefabInit.</summary>
        public static void AddTo(DetailsScreen details)
        {
            Clone<GermSensorSideScreen>(details, "GermSensorFilter", "germ sensors get no germ type list", explanation: false);
        }

        /// <summary>Shows or hides the screen on the selected sensor after the option changed.</summary>
        internal static void RefreshDetails()
        {
            DetailsScreen details = DetailsScreen.Instance;
            if (details != null && details.target != null && GermSensorFilter.IsGermSensor(details.target))
            {
                details.Refresh(details.target);
            }
        }

        public override bool IsValidForTarget(GameObject candidate) =>
            GermSensorFilter.IsActive && candidate != null && candidate.GetComponent<GermSensorExclusions>() != null
            && GermSensorFilter.IsGermSensor(candidate);

        public override string GetTitle() => GermSensorFilter.ListTitle;

        // Below the threshold screen, which keeps the tab's title.
        public override int GetSideScreenSortOrder() => -10;

        public override void SetTarget(GameObject candidate)
        {
            base.SetTarget(candidate);
            try
            {
                target = candidate != null ? candidate.GetComponent<GermSensorExclusions>() : null;
                BuildRows();
                shownIdx = -1;
                shownCount = -1;
                Refresh();
            }
            catch (System.Exception e)
            {
                Log.WarnOnce("GermSensorFilter.SideScreen", e);
            }
        }

        public override void ClearTarget()
        {
            target = null;
            base.ClearTarget();
        }

        /// <summary>One row per germ type in the database; rebuilt only if the database has a different set.</summary>
        private void BuildRows()
        {
            Database.Diseases diseases = Db.Get().Diseases;
            if (rows.Count == diseases.Count)
            {
                bool same = true;
                for (int i = 0; i < rows.Count && same; i++)
                {
                    same = rows[i].Key.Name == diseases[i].Id;
                }
                if (same)
                {
                    return;
                }
            }
            ClearRows();
            Sprite swatch = Assets.instance.LegendColourBox;
            for (int i = 0; i < diseases.Count; i++)
            {
                Disease disease = diseases[i];
                HierarchyReferences refs = AddRow(new Tag(disease.Id), true, swatch, GermSensorFilter.GermColour(disease));
                ToolTip tip = refs.GetReference<MultiToggle>("Toggle").gameObject.AddOrGet<ToolTip>();
                tip.UseFixedStringKey = false;
            }
        }

        protected override void OnRowClicked(Tag germ)
        {
            try
            {
                if (target != null)
                {
                    HashedString id = new HashedString(germ.Name);
                    target.Set(id, !target.Excludes(id));
                }
                shownIdx = -1;
                Refresh();
            }
            catch (System.Exception e)
            {
                Log.WarnOnce("GermSensorFilter.SideScreen.Click", e);
            }
        }

        private void Update()
        {
            if (target == null || Time.unscaledTime < nextRefresh)
            {
                return;
            }
            try
            {
                Refresh();
            }
            catch (System.Exception e)
            {
                Log.WarnOnce("GermSensorFilter.SideScreen.Update", e);
            }
        }

        private void Refresh()
        {
            nextRefresh = Time.unscaledTime + RefreshSeconds;
            if (target == null)
            {
                return;
            }
            GermSensorFilter.Reading(target.gameObject, out int presentIdx, out int presentCount);
            if (presentIdx == shownIdx && presentCount == shownCount)
            {
                return;
            }
            shownIdx = presentIdx;
            shownCount = presentCount;
            Database.Diseases diseases = Db.Get().Diseases;
            int counted = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                Disease disease = diseases[i];
                bool on = !target.Excludes(disease.IdHash);
                if (on)
                {
                    counted++;
                }
                HierarchyReferences refs = rows[i].Value.GetComponent<HierarchyReferences>();
                string name = GermSensorFilter.GermName(disease);
                SetFixedText(refs.GetReference<LocText>("Label"), i == presentIdx && presentCount > 0
                    ? string.Format(GermSensorFilter.RowReading, name, presentCount.ToString("N0", System.Globalization.CultureInfo.CurrentCulture))
                    : name);
                MultiToggle toggle = refs.GetReference<MultiToggle>("Toggle");
                toggle.ChangeState(on ? 1 : 0);
                ToolTip tip = toggle.GetComponent<ToolTip>();
                if (tip != null)
                {
                    tip.SetSimpleTooltip(on ? (string)GermSensorFilter.CountedTooltip : GermSensorFilter.IgnoredTooltip);
                }
            }
            if (emptyContainer != null)
            {
                emptyContainer.SetActive(false);
            }
            listContainer.SetActive(true);
            string header = string.Format(GermSensorFilter.ListHeader, counted, rows.Count);
            SetHeader(header, header);
        }
    }
}
