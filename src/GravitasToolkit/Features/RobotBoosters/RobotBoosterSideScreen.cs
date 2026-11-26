using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The Booster list in a robot's Config tab: one checkbox row per booster that does something for this
    /// robot, with the number lying in storage on its asteroid; checking one chooses it, unchecking clears it.
    /// The header says what the slot holds or waits for.
    /// </summary>
    internal sealed class RobotBoosterSideScreen : TagListSideScreen
    {
        private const float TooltipWidth = 360f;

        private static RobotBoosterSideScreen instance;

        private RobotBoosterSlot slot;
        private string[] builtFor;

        /// <summary>Adds the screen to the details panel. Called from a postfix on DetailsScreen.OnPrefabInit.</summary>
        public static void AddTo(DetailsScreen details)
        {
            instance = Clone<RobotBoosterSideScreen>(details, "RobotBoosters", "robots get no booster list");
        }

        /// <summary>Shows or hides the screen on the selected robot after the option changed.</summary>
        internal static void RefreshDetails()
        {
            DetailsScreen details = DetailsScreen.Instance;
            if (details != null && details.target != null && details.target.GetComponent<RobotBoosterSlot>() != null)
            {
                details.Refresh(details.target);
            }
        }

        internal static void RefreshIfShowing(RobotBoosterSlot changed)
        {
            RobotBoosterSideScreen screen = instance;
            if (screen != null && screen.slot == changed && screen.gameObject.activeInHierarchy)
            {
                screen.Refresh();
            }
        }

        public override bool IsValidForTarget(GameObject target)
        {
            RobotBoosterSlot candidate = target != null ? target.GetComponent<RobotBoosterSlot>() : null;
            return candidate != null && candidate.Offered && !candidate.IsDead;
        }

        public override string GetTitle() => RobotBoosters.ScreenTitle;

        // Below the robot's own settings (the Flydo's Power Bank filter), which keep the tab's title.
        public override int GetSideScreenSortOrder() => -10;

        public override void SetTarget(GameObject target)
        {
            base.SetTarget(target);
            try
            {
                slot = target != null ? target.GetComponent<RobotBoosterSlot>() : null;
                BuildRows();
                Refresh();
            }
            catch (System.Exception e)
            {
                Log.WarnOnce("RobotBoosters.SideScreen", e);
            }
        }

        public override void ClearTarget()
        {
            slot = null;
            base.ClearTarget();
        }

        /// <summary>Rows for this kind of robot; kept while the next selected robot takes the same boosters.</summary>
        private void BuildRows()
        {
            string[] boosters = slot != null ? RobotBoosters.BoostersFor(slot.PrefabID()) : null;
            if (boosters == null || boosters == builtFor)
            {
                return;
            }
            ClearRows();
            builtFor = boosters;
            foreach (string id in boosters)
            {
                BoosterEffect effect = RobotBoosters.GetEffect(new Tag(id));
                if (effect == null)
                {
                    continue;
                }
                // The row prefab is inactive; the game's own screen activates its rows in Refresh.
                HierarchyReferences refs = AddRow(effect.Id, forceActive: true);
                ToolTip tip = refs.GetReference<MultiToggle>("Toggle").gameObject.AddOrGet<ToolTip>();
                tip.UseFixedStringKey = false;
                tip.SizingSetting = ToolTip.ToolTipSizeSetting.MaxWidthWrapContent;
                tip.WrapWidth = TooltipWidth;
            }
        }

        protected override void OnRowClicked(Tag booster)
        {
            try
            {
                if (slot != null)
                {
                    slot.Choose(booster);
                }
                Refresh();
            }
            catch (System.Exception e)
            {
                Log.WarnOnce("RobotBoosters.SideScreen.Click", e);
            }
        }

        private void Refresh()
        {
            if (slot == null)
            {
                return;
            }
            WorldContainer world = ClusterManager.Instance != null ? ClusterManager.Instance.GetWorld(slot.gameObject.GetMyWorldId()) : null;
            foreach (KeyValuePair<Tag, GameObject> row in rows)
            {
                BoosterEffect effect = RobotBoosters.GetEffect(row.Key);
                HierarchyReferences refs = row.Value.GetComponent<HierarchyReferences>();
                SetFixedText(refs.GetReference<LocText>("Label"), string.Format(RobotBoosters.RowLabel, effect.Name, CountAvailable(world, row.Key)));
                MultiToggle toggle = refs.GetReference<MultiToggle>("Toggle");
                toggle.ChangeState(slot.chosen == row.Key ? 1 : 0);
                ToolTip tip = toggle.GetComponent<ToolTip>();
                if (tip != null)
                {
                    tip.SetSimpleTooltip(RobotBoosters.RowEffectHeader + "\n" + effect.Describe(slot.gameObject));
                }
            }
            if (emptyContainer != null)
            {
                emptyContainer.SetActive(false);
            }
            listContainer.SetActive(true);
            string state = StateText();
            SetHeader(RobotBoosters.ScreenHeader + "\n\n" + state, state);
        }

        private string StateText()
        {
            GameObject installed = slot.Installed;
            if (installed != null)
            {
                BoosterEffect effect = RobotBoosters.GetEffect(installed.PrefabID());
                return string.Format(RobotBoosters.ScreenInstalled, effect != null ? effect.Name : installed.PrefabID().ProperNameStripLink());
            }
            if (slot.chosen.IsValid)
            {
                BoosterEffect effect = RobotBoosters.GetEffect(slot.chosen);
                if (effect != null)
                {
                    return string.Format(RobotBoosters.ScreenAwaiting, effect.Name);
                }
            }
            return RobotBoosters.ScreenNone;
        }

        /// <summary>Boosters of this kind a Duplicant could fetch on the robot's asteroid, leaving out those assigned to a Bionic.</summary>
        private static int CountAvailable(WorldContainer world, Tag booster)
        {
            if (world == null || world.worldInventory == null)
            {
                return 0;
            }
            ICollection<Pickupable> items = world.worldInventory.GetPickupables(booster);
            if (items == null)
            {
                return 0;
            }
            int count = 0;
            foreach (Pickupable item in items)
            {
                if (item != null && !item.KPrefabID.HasTag(GameTags.Assigned))
                {
                    count++;
                }
            }
            return count;
        }
    }
}
