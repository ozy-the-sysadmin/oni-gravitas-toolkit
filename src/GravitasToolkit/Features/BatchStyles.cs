using System;
using System.Collections;
using System.Collections.Generic;
using Database;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Applies a building's blueprint (cosmetic skin) to many buildings of the same type at once.
    ///
    /// The details panel's Blueprint tab (CosmeticsPanel) already lets the player pick a skin for the selected
    /// building, and since U60 its "Copy Blueprint" button starts a drag tool (CopyCosmeticsTool) that copies it
    /// onto an area. This feature adds a row of two buttons under that one:
    ///  - "Apply to All (n)": every building of the same type on the selected building's asteroid.
    ///  - "Apply to Room (n)": those in the same room (greyed out when the building is not in a room).
    /// n counts the buildings whose skin would change. Construction sites of the type are included: their
    /// skin is the one the finished building gets (Constructable.FinishConstruction passes it on).
    ///
    /// The source is the selected building's current skin, which the tab sets as soon as a skin is clicked;
    /// it is applied only if the player owns it (or it is the default look). The result is ordinary game state
    /// (BuildingFacade.currentFacade, saved by the game), so nothing of the mod is in the save.
    /// Large batches are confirmed first and are applied over several frames.
    /// </summary>
    [FeatureInfo(FeatureCategory.Buildings, "sprite:SupplyClosetIcons_Blueprint|sprite:icon_inventory_buildings", IdeaBy = "TetsuRemo", IdeaMod = "Batch Modify Styles")]
    internal sealed class BatchStyles : Feature
    {
        private static LocString AllLabel = "Apply to All ({0})";
        private static LocString RoomLabel = "Apply to Room ({0})";
        private static LocString AllTooltip = "Give every {0} on this asteroid the {1} blueprint, construction sites included.\n\n{2}";
        private static LocString RoomTooltip = "Give every {0} in this {1} the {2} blueprint, construction sites included.\n\n{3}";
        private static LocString NoRoomTooltip = "This building is not inside a room.";
        private static LocString CountText = "{0} would change.";
        private static LocString NoneText = "All of them already use it.";
        private static LocString LockedTooltip = "This blueprint is not unlocked, so it cannot be applied to other buildings.";
        private static LocString ConfirmTitle = "Apply Blueprint";
        private static LocString ConfirmText = "Give {0} buildings ({1}) the {2} blueprint?";
        internal static LocString DoneText = "{0} restyled";
        private static LocString DefaultSkinName = "default";

        /// <summary>A batch of this size or more asks first; it overwrites skins chosen one by one.</summary>
        private const int ConfirmAtCount = 50;

        /// <summary>Buildings restyled per frame: each swap rebuilds that building's anims once.</summary>
        internal const int PerFrame = 60;

        internal const string DefaultFacadeId = "DEFAULT_FACADE";
        private const string RowName = "GravitasToolkitBatchStyles";

        private static BatchStyles instance;

        /// <summary>The confirm dialog shows its Cancel button only when given a cancel action.</summary>
        private static readonly System.Action CancelNothing = () => { };

        /// <summary>The row added to each CosmeticsPanel instance (the details panel has one).</summary>
        private readonly Dictionary<CosmeticsPanel, Row> rows = new Dictionary<CosmeticsPanel, Row>();

        private readonly List<BuildingFacade> scratch = new List<BuildingFacade>();

        /// <summary>Bumped by every new batch, so an older batch still running stops instead of fighting it.</summary>
        private int batchGeneration;

        private sealed class Row
        {
            public GameObject root;
            public KButton all;
            public LocText allText;
            public ToolTip allTip;
            public KButton room;
            public LocText roomText;
            public ToolTip roomTip;
        }

        public BatchStyles()
        {
            instance = this;
        }

        public override string Id => "BatchStyles";

        public override string[] ConflictingMods => new[] { "BatchModifyStyles" };

        public override bool IsWanted(Options options) => options.BatchStyles;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(CosmeticsPanel), nameof(CosmeticsPanel.Refresh)),
                nameof(CosmeticsPanel_Refresh_Postfix), "CosmeticsPanel.Refresh");
        }

        protected override void OnActiveChanged()
        {
            if (Active)
            {
                return;
            }
            // Hide the rows at once; a Refresh (any selection) shows them again once the option is back on.
            foreach (KeyValuePair<CosmeticsPanel, Row> pair in rows)
            {
                if (pair.Value.root != null)
                {
                    pair.Value.root.SetActive(false);
                }
            }
        }

        // ---- Patch ----------------------------------------------------------------------------------

        private static void CosmeticsPanel_Refresh_Postfix(CosmeticsPanel __instance)
        {
            try
            {
                instance.OnPanelRefresh(__instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("BatchStyles.CosmeticsPanel.Refresh", e);
            }
        }

        private void OnPanelRefresh(CosmeticsPanel panel)
        {
            if (panel == null)
            {
                return;
            }
            rows.TryGetValue(panel, out Row row);
            BuildingFacade source = TargetFacade(panel);
            if (!Active || source == null)
            {
                if (row != null && row.root != null)
                {
                    row.root.SetActive(false);
                }
                return;
            }
            if (row == null || row.root == null)
            {
                row = CreateRow(panel);
                if (row == null)
                {
                    return;
                }
                rows[panel] = row;
            }
            row.root.SetActive(true);
            UpdateRow(row, source);
        }

        /// <summary>The selected building's facade when it is a building whose type offers skins, else null.</summary>
        private static BuildingFacade TargetFacade(CosmeticsPanel panel)
        {
            GameObject target = panel.selectedTarget;
            if (target == null || target.GetComponent<MinionIdentity>() != null)
            {
                return null;
            }
            BuildingFacade facade = target.GetComponent<BuildingFacade>();
            Building building = target.GetComponent<Building>();
            if (facade == null || building == null || building.Def == null || building.Def.AvailableFacades == null
                || building.Def.AvailableFacades.Count == 0)
            {
                return null;
            }
            return facade;
        }

        // ---- The row of buttons ---------------------------------------------------------------------

        /// <summary>
        /// Two copies of the panel's own "Copy Blueprint" button, side by side, right under it. When that button
        /// already sits in a horizontal row (with the Rotate button), the new row goes under that row and copies its
        /// layout; otherwise it goes right after the button.
        /// </summary>
        private Row CreateRow(CosmeticsPanel panel)
        {
            KButton template = panel.copyButton;
            if (template == null || template.transform.parent == null)
            {
                return null;
            }
            Transform buttonParent = template.transform.parent;
            HorizontalLayoutGroup parentRow = buttonParent.GetComponent<HorizontalLayoutGroup>();
            Transform host = parentRow != null && buttonParent.parent != null ? buttonParent.parent : buttonParent;
            Transform after = host == buttonParent ? template.transform : buttonParent;

            GameObject root = new GameObject(RowName, typeof(RectTransform));
            root.transform.SetParent(host, false);
            root.transform.SetSiblingIndex(after.GetSiblingIndex() + 1);
            HorizontalLayoutGroup layout = root.AddComponent<HorizontalLayoutGroup>();
            if (host != buttonParent)
            {
                layout.spacing = parentRow.spacing;
                layout.padding = new RectOffset(parentRow.padding.left, parentRow.padding.right,
                    parentRow.padding.top, parentRow.padding.bottom);
                layout.childAlignment = parentRow.childAlignment;
            }
            else
            {
                layout.spacing = 4f;
                layout.childAlignment = TextAnchor.MiddleCenter;
            }
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            LayoutElement rowLayout = root.AddComponent<LayoutElement>();
            rowLayout.flexibleWidth = 1f;
            float height = template.GetComponent<RectTransform>().rect.height;
            LayoutElement templateLayout = template.GetComponent<LayoutElement>();
            if (templateLayout != null)
            {
                height = Mathf.Max(height, templateLayout.minHeight, templateLayout.preferredHeight);
            }
            if (height > 0f)
            {
                rowLayout.minHeight = height;
                rowLayout.preferredHeight = height;
            }

            Row row = new Row { root = root };
            row.all = CloneButton(template, root, out row.allText, out row.allTip);
            row.room = CloneButton(template, root, out row.roomText, out row.roomTip);
            row.all.onClick += () => OnClick(panel, roomOnly: false);
            row.room.onClick += () => OnClick(panel, roomOnly: true);
            return row;
        }

        private static KButton CloneButton(KButton template, GameObject parent, out LocText text, out ToolTip tip)
        {
            GameObject go = Util.KInstantiateUI(template.gameObject, parent, force_active: true);
            KButton button = go.GetComponent<KButton>();
            button.ClearOnClick();
            button.ClearOnPointerEvents();
            LayoutElement layout = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
            layout.flexibleWidth = 1f;
            layout.minWidth = 0f;
            text = go.GetComponentInChildren<LocText>(true);
            if (text != null)
            {
                // A localisation key would put "Copy Blueprint" back when the text object is re-enabled.
                text.key = string.Empty;
                // Half-width buttons: a four-digit count would wrap onto a second line that the button clips.
                text.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                text.enableAutoSizing = true;
                text.fontSizeMax = text.fontSize;
                text.fontSizeMin = Mathf.Max(8f, text.fontSize * 0.7f);
            }
            tip = go.GetComponent<ToolTip>() ?? go.AddComponent<ToolTip>();
            tip.UseFixedStringKey = false;
            tip.SizingSetting = ToolTip.ToolTipSizeSetting.MaxWidthWrapContent;
            tip.WrapWidth = 360f;
            return button;
        }

        private void UpdateRow(Row row, BuildingFacade source)
        {
            string facadeId = Normalize(source.CurrentFacade);
            bool usable = IsUsable(facadeId);
            Building building = source.GetComponent<Building>();
            string typeName = building.Def.Name;
            string skinName = SkinName(facadeId, building.Def);

            int allCount = Collect(source, null, facadeId, null);
            SetButton(row.all, row.allText, row.allTip, string.Format(AllLabel, allCount), usable && allCount > 0,
                usable ? string.Format(AllTooltip, typeName, skinName, CountLine(allCount)) : LockedTooltip);

            Room room = RoomOf(source.gameObject);
            if (room == null)
            {
                SetButton(row.room, row.roomText, row.roomTip, string.Format(RoomLabel, 0), false, NoRoomTooltip);
                return;
            }
            int roomCount = Collect(source, room.cavity, facadeId, null);
            SetButton(row.room, row.roomText, row.roomTip, string.Format(RoomLabel, roomCount), usable && roomCount > 0,
                usable ? string.Format(RoomTooltip, typeName, room.GetProperName(), skinName, CountLine(roomCount)) : LockedTooltip);
        }

        private static string CountLine(int count)
        {
            return count > 0 ? string.Format(CountText, count) : NoneText;
        }

        private static void SetButton(KButton button, LocText text, ToolTip tip, string label, bool interactable, string tooltip)
        {
            if (text != null)
            {
                text.SetText(label);
            }
            button.isInteractable = interactable;
            tip.SetSimpleTooltip(tooltip);
        }

        // ---- Applying -------------------------------------------------------------------------------

        private void OnClick(CosmeticsPanel panel, bool roomOnly)
        {
            try
            {
                if (!Active || panel == null)
                {
                    return;
                }
                BuildingFacade source = TargetFacade(panel);
                if (source == null)
                {
                    return;
                }
                string facadeId = Normalize(source.CurrentFacade);
                if (!IsUsable(facadeId))
                {
                    return;
                }
                CavityInfo cavity = null;
                if (roomOnly)
                {
                    Room room = RoomOf(source.gameObject);
                    if (room == null)
                    {
                        return;
                    }
                    cavity = room.cavity;
                }
                List<BuildingFacade> targets = new List<BuildingFacade>();
                Collect(source, cavity, facadeId, targets);
                if (targets.Count == 0)
                {
                    return;
                }
                Building building = source.GetComponent<Building>();
                if (targets.Count < ConfirmAtCount)
                {
                    StartBatch(panel, source, facadeId, targets);
                    return;
                }
                GameObject parent = GameScreenManager.Instance != null ? GameScreenManager.Instance.ssOverlayCanvas : null;
                if (parent == null)
                {
                    StartBatch(panel, source, facadeId, targets);
                    return;
                }
                ConfirmDialogScreen dialog = Util.KInstantiateUI<ConfirmDialogScreen>(
                    ScreenPrefabs.Instance.ConfirmDialogScreen.gameObject, parent, force_active: true);
                dialog.PopupConfirmDialog(
                    string.Format(ConfirmText, targets.Count, building.Def.Name, SkinName(facadeId, building.Def)),
                    () => StartBatch(panel, source, facadeId, targets), CancelNothing, title_text: ConfirmTitle);
            }
            catch (Exception e)
            {
                Log.WarnOnce("BatchStyles.OnClick", e);
            }
        }

        private void StartBatch(CosmeticsPanel panel, BuildingFacade source, string facadeId, List<BuildingFacade> targets)
        {
            if (!Active)
            {
                return;
            }
            batchGeneration++;
            Ticker.Run(ApplyBatch(batchGeneration, panel, source, facadeId, targets));
        }

        private IEnumerator ApplyBatch(int generation, CosmeticsPanel panel, BuildingFacade source, string facadeId,
            List<BuildingFacade> targets)
        {
            BuildingFacadeResource resource = facadeId == DefaultFacadeId ? null : Db.GetBuildingFacades().TryGet(facadeId);
            int changed = 0;
            int index = 0;
            while (index < targets.Count)
            {
                if (generation != batchGeneration || !Active)
                {
                    yield break;
                }
                int end = Math.Min(index + PerFrame, targets.Count);
                for (; index < end; index++)
                {
                    if (ApplyOne(targets[index], facadeId, resource))
                    {
                        changed++;
                    }
                }
                if (index < targets.Count)
                {
                    yield return null;
                }
            }
            Finish(panel, source, facadeId, changed);
        }

        internal static bool ApplyOne(BuildingFacade target, string facadeId, BuildingFacadeResource resource)
        {
            try
            {
                // The building may have been finished, deconstructed or restyled since the click.
                if (target == null || Normalize(target.CurrentFacade) == facadeId)
                {
                    return false;
                }
                // No animate-in: dozens at once would each play the unlock sound; one sound plays at the end.
                if (resource == null)
                {
                    target.ApplyDefaultFacade();
                }
                else
                {
                    target.ApplyBuildingFacade(resource);
                }
                return true;
            }
            catch (Exception e)
            {
                Log.WarnOnce("BatchStyles.Apply", e);
                return false;
            }
        }

        private void Finish(CosmeticsPanel panel, BuildingFacade source, string facadeId, int changed)
        {
            try
            {
                if (changed > 0 && source != null)
                {
                    PlayRestyleSound(facadeId);
                    if (PopFXManager.Instance != null)
                    {
                        PopFXManager.Instance.SpawnFX(PopFXManager.Instance.sprite_Building,
                            string.Format(DoneText, changed), source.transform);
                    }
                }
                // Update the counts if the tab still shows the same building.
                if (panel != null && source != null && panel.selectedTarget == source.gameObject && panel.isActiveAndEnabled)
                {
                    panel.Refresh();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("BatchStyles.Finish", e);
            }
        }

        /// <summary>The sound the Blueprint tab plays when a skin is applied, once for a whole batch.</summary>
        internal static void PlayRestyleSound(string facadeId)
        {
            PermitResource permit = facadeId == DefaultFacadeId ? null : Db.Get().Permits.TryGet(facadeId);
            KFMOD.PlayUISoundWithParameter(
                GlobalAssets.GetSound(KleiInventoryScreen.GetFacadeItemSoundName(permit) + "_Click"), "Unlocked", 1f);
        }

        // ---- Finding the buildings ------------------------------------------------------------------

        /// <summary>
        /// Counts (and, with a list, collects) the other buildings and construction sites of the source's type on
        /// its asteroid, or inside one cavity, whose skin differs from facadeId. The game's save registry is keyed by
        /// prefab tag, so this visits only buildings of that type.
        /// </summary>
        private int Collect(BuildingFacade source, CavityInfo cavity, string facadeId, List<BuildingFacade> into)
        {
            Building building = source.GetComponent<Building>();
            BuildingDef def = building.Def;
            if (!def.AvailableFacades.Contains(facadeId) && facadeId != DefaultFacadeId)
            {
                return 0;
            }
            int worldId = source.gameObject.GetMyWorldId();
            int count = 0;
            count += CollectTag(def.Tag, def, source, worldId, cavity, facadeId, into);
            count += CollectTag(TagManager.Create(def.PrefabID + "UnderConstruction"), def, source, worldId, cavity, facadeId, into);
            return count;
        }

        private int CollectTag(Tag tag, BuildingDef def, BuildingFacade source, int worldId, CavityInfo cavity,
            string facadeId, List<BuildingFacade> into)
        {
            if (SaveLoader.Instance == null || SaveLoader.Instance.saveManager == null)
            {
                return 0;
            }
            if (!SaveLoader.Instance.saveManager.GetLists().TryGetValue(tag, out List<SaveLoadRoot> roots) || roots == null)
            {
                return 0;
            }
            RoomProber prober = cavity != null && Game.Instance != null ? Game.Instance.roomProber : null;
            if (cavity != null && prober == null)
            {
                return 0;
            }
            int count = 0;
            scratch.Clear();
            foreach (SaveLoadRoot root in roots)
            {
                if (root == null)
                {
                    continue;
                }
                BuildingFacade facade = root.GetComponent<BuildingFacade>();
                if (facade == null || facade == source || Normalize(facade.CurrentFacade) == facadeId)
                {
                    continue;
                }
                Building other = root.GetComponent<Building>();
                if (other == null || other.Def != def)
                {
                    continue;
                }
                GameObject go = root.gameObject;
                if (go.GetMyWorldId() != worldId)
                {
                    continue;
                }
                if (cavity != null && prober.GetCavityForCell(Grid.PosToCell(go)) != cavity)
                {
                    continue;
                }
                count++;
                scratch.Add(facade);
            }
            if (into != null)
            {
                into.AddRange(scratch);
            }
            scratch.Clear();
            return count;
        }

        private static Room RoomOf(GameObject go)
        {
            if (Game.Instance == null || Game.Instance.roomProber == null)
            {
                return null;
            }
            Room room = Game.Instance.roomProber.GetRoomOfGameObject(go);
            return room != null && room.cavity != null ? room : null;
        }

        // ---- Skins ----------------------------------------------------------------------------------

        /// <summary>The game writes no facade, "" or "DEFAULT_FACADE" for the default look.</summary>
        internal static string Normalize(string facadeId)
        {
            return string.IsNullOrEmpty(facadeId) ? DefaultFacadeId : facadeId;
        }

        /// <summary>The default look always; a skin only if it exists and the player owns it.</summary>
        internal static bool IsUsable(string facadeId)
        {
            if (facadeId == DefaultFacadeId)
            {
                return true;
            }
            BuildingFacadeResource resource = Db.GetBuildingFacades().TryGet(facadeId);
            return resource != null && resource.IsUnlocked();
        }

        /// <summary>The name the Blueprint tab shows for a skin (CosmeticsPanel.Refresh does the same lookup).</summary>
        private static string SkinName(string facadeId, BuildingDef def)
        {
            if (facadeId != DefaultFacadeId)
            {
                BuildingFacadeResource resource = Db.GetBuildingFacades().TryGet(facadeId);
                if (resource != null)
                {
                    return resource.Name;
                }
            }
            string id = def.PrefabID.ToUpperInvariant();
            if (Strings.TryGet("STRINGS.BUILDINGS.PREFABS." + id + ".FACADES.DEFAULT_" + id + ".NAME", out StringEntry entry)
                && entry != null)
            {
                return entry.String;
            }
            return DefaultSkinName;
        }
    }
}
