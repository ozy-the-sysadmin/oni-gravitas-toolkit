using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The Booster list in a robot's Config tab: one checkbox row per booster that does something for this
    /// robot, with the number lying in storage on its asteroid; checking one chooses it, unchecking clears it.
    /// Built on a copy of the game's FlatTagFilterSideScreen prefab (as FilterableCompostSideScreen is), so
    /// rows, icons and checkboxes are the game's own. One instance serves as both the prefab and the instance
    /// of its SideScreenRef.
    /// </summary>
    internal sealed class RobotBoosterSideScreen : SideScreenContent
    {
        // Names in the Config tab body (DetailsScreen prefab, U60): the "no configuration" screen and its text block.
        private const string NoConfigReference = "NoConfigMessage";
        private const string NoConfigBlockName = "Container";
        private const float BlockSpacing = 4f;
        private const float TooltipWidth = 360f;

        private static RobotBoosterSideScreen instance;

        private GameObject rowPrefab;
        private GameObject listContainer;
        private GameObject emptyContainer;
        private LocText headerText;
        private LocText fallbackHeader;

        private RobotBoosterSlot slot;
        private string[] builtFor;
        private readonly List<KeyValuePair<Tag, GameObject>> rows = new List<KeyValuePair<Tag, GameObject>>();

        /// <summary>Adds the screen to the details panel. Called from a postfix on DetailsScreen.OnPrefabInit.</summary>
        public static void AddTo(DetailsScreen details)
        {
            List<DetailsScreen.SideScreenRef> refs = details.sideScreens;
            if (refs == null)
            {
                return;
            }
            FlatTagFilterSideScreen template = null;
            foreach (DetailsScreen.SideScreenRef entry in refs)
            {
                if (entry != null && entry.screenPrefab != null && entry.screenPrefab.GetType() == typeof(FlatTagFilterSideScreen))
                {
                    template = (FlatTagFilterSideScreen)entry.screenPrefab;
                    break;
                }
            }
            DetailsScreen.SidescreenTab tab = details.GetTabOfType(DetailsScreen.SidescreenTabTypes.Config);
            if (template == null || tab == null || tab.bodyInstance == null)
            {
                Log.Warn("RobotBoosters: the game's tag filter side screen was not found; robots get no booster list.");
                return;
            }

            // Clone under an inactive parent so the vanilla script never wakes up, swap it for ours, then
            // move the clone into the Config tab, inactive until the details panel shows it.
            GameObject holder = new GameObject("GravitasToolkitCloneHolder");
            holder.SetActive(false);
            GameObject clone = Object.Instantiate(template.gameObject, holder.transform, false);
            clone.name = nameof(RobotBoosterSideScreen);
            FlatTagFilterSideScreen old = clone.GetComponent<FlatTagFilterSideScreen>();
            RobotBoosterSideScreen screen = clone.AddComponent<RobotBoosterSideScreen>();
            screen.rowPrefab = old.rowPrefab;
            screen.listContainer = old.listContainer;
            screen.emptyContainer = old.noDiscoveredTagsContainer;
            screen.ContentContainer = old.ContentContainer;
            LocText headerLabel = old.headerLabel;
            Object.DestroyImmediate(old);
            clone.SetActive(false);
            BuildHeader(tab, clone, screen, headerLabel);
            clone.transform.SetParent(tab.bodyInstance.transform, false);
            Object.Destroy(holder);

            if (screen.rowPrefab == null || screen.listContainer == null)
            {
                Log.Warn("RobotBoosters: the tag filter side screen has changed shape; robots get no booster list.");
                Object.Destroy(clone);
                return;
            }
            instance = screen;
            refs.Add(new DetailsScreen.SideScreenRef
            {
                name = nameof(RobotBoosterSideScreen),
                screenPrefab = screen,
                screenInstance = screen,
                offset = Vector2.zero,
                tab = DetailsScreen.SidescreenTabTypes.Config,
            });
        }

        /// <summary>
        /// The copy's own header bar holds one 24 px line, and the Config tab already shows the title above;
        /// the explanation and the slot's state go in a copy of the tab's "no configuration" text block
        /// instead (the game's white panel, which wraps), as FilterableCompostSideScreen does.
        /// </summary>
        private static void BuildHeader(DetailsScreen.SidescreenTab tab, GameObject root, RobotBoosterSideScreen screen, LocText headerLabel)
        {
            GameObject content = screen.ContentContainer;
            GameObject titleBox = headerLabel != null && headerLabel.transform.parent != null
                && headerLabel.transform.parent.gameObject != root ? headerLabel.transform.parent.gameObject : null;

            HierarchyReferences bodyRefs = tab.bodyInstance.GetComponent<HierarchyReferences>();
            Component noConfig = bodyRefs != null && bodyRefs.HasReference(NoConfigReference) ? bodyRefs.GetReference(NoConfigReference) : null;
            Transform template = noConfig != null ? noConfig.transform.Find(NoConfigBlockName) : null;
            if (template == null || template.GetComponentInChildren<LocText>(true) == null || content == null)
            {
                // Without the game's text block, the copy's bar shows the state in one line.
                Log.Warn("RobotBoosters: the side screen text block was not found; the booster list shows a short header instead.");
                screen.fallbackHeader = headerLabel;
                return;
            }

            GameObject block = Object.Instantiate(template.gameObject, root.transform, false);
            block.name = "Explanation";
            block.SetActive(true);
            block.transform.SetSiblingIndex(content.transform.GetSiblingIndex());
            block.AddOrGet<LayoutElement>().flexibleWidth = 1f;
            screen.headerText = block.GetComponentInChildren<LocText>(true);
            SetFixedText(screen.headerText, RobotBoosters.ScreenHeader);

            if (titleBox != null)
            {
                titleBox.SetActive(false);
            }
            VerticalLayoutGroup layout = root.GetComponent<VerticalLayoutGroup>();
            if (layout != null)
            {
                layout.spacing = BlockSpacing;
            }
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
            foreach (KeyValuePair<Tag, GameObject> row in rows)
            {
                Util.KDestroyGameObject(row.Value);
            }
            rows.Clear();
            builtFor = boosters;
            foreach (string id in boosters)
            {
                BoosterEffect effect = RobotBoosters.GetEffect(new Tag(id));
                if (effect == null)
                {
                    continue;
                }
                // The row prefab is inactive; the game's own screen activates its rows in Refresh.
                GameObject row = Util.KInstantiateUI(rowPrefab, listContainer, force_active: true);
                row.name = id;
                HierarchyReferences refs = row.GetComponent<HierarchyReferences>();
                var sprite = Def.GetUISprite(effect.Id);
                Image icon = refs.GetReference<Image>("Icon");
                icon.sprite = sprite.first;
                icon.color = sprite.second;
                MultiToggle toggle = refs.GetReference<MultiToggle>("Toggle");
                Tag captured = effect.Id;
                toggle.onClick = () => OnRowClicked(captured);
                ToolTip tip = toggle.gameObject.AddOrGet<ToolTip>();
                tip.UseFixedStringKey = false;
                tip.SizingSetting = ToolTip.ToolTipSizeSetting.MaxWidthWrapContent;
                tip.WrapWidth = TooltipWidth;
                rows.Add(new KeyValuePair<Tag, GameObject>(effect.Id, row));
            }
        }

        private void OnRowClicked(Tag booster)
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
            if (headerText != null)
            {
                SetFixedText(headerText, RobotBoosters.ScreenHeader + "\n\n" + state);
            }
            else
            {
                SetFixedText(fallbackHeader, state);
            }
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

        /// <summary>
        /// Sets a label's text and clears its string key: rows may be made before they wake up, and a
        /// LocText's Awake replaces the text with its key's string.
        /// </summary>
        private static void SetFixedText(LocText label, string text)
        {
            if (label != null)
            {
                label.key = "";
                label.SetText(text);
            }
        }
    }
}
