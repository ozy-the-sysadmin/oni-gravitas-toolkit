using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Database;
using HarmonyLib;
using GravitasToolkit.Core;
using OniKit.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.RandomLooks
{
    /// <summary>
    /// The Randomise Looks tool: a drag tool in the game's tool bar (after its small tools, no hotkey) that gives every
    /// finished building in the area whose type has two or more usable looks a random look other than its current one;
    /// the default look counts as one, unless the player leaves it out. Usable looks are what the Blueprint tab offers (owned, or all base-game ones under
    /// All skins). Pieces the game joins (drywall, mouldings, farm tiles, wires) change per connected group, the whole
    /// group even past the area (the drag tints those outside parts), or each on its own when the player prefers that. Filter: All, Backwall, Buildings (wires and
    /// automation only under All). The result pops up as "N restyled"; an "Undo (N)" button at the foot of the tool's
    /// filter list puts the last drag back, until the next drag or leaving the colony (not saved).
    ///
    /// Looks are the game's own data (BuildingFacade.currentFacade), so nothing of the mod is saved. Names are the
    /// game's: applying a look renames the building to it unless the player named it (BuildingFacade.ChangeBuilding).
    /// The tool's button is added in ToolMenu.CreateBasicTools whatever the option says (the tool bar is built once per
    /// colony) and is hidden while the feature is off. Large drags are applied over several frames.
    /// </summary>
    [FeatureInfo(FeatureCategory.Buildings, "sprite:icon_archetype_random|sprite:SupplyClosetIcons_Blueprint")]
    internal sealed class RandomLooksFeature : Feature
    {
        internal static LocString ToolNameText = "Randomise Looks";
        private static LocString ToolTooltip = "Drag over buildings to give each a random look you can use.";
        internal static LocString HoverCount = "{0} to restyle";
        internal static LocString HoverOutside = "+{0} outside";
        private static LocString UndoLabel = "Undo ({0})";
        internal static LocString UndoTooltip = "Put back the looks the last drag changed.";

        private const string Icon = "icon_archetype_random";
        private const string UndoName = "GravitasToolkitRandomLooksUndo";

        /// <summary>The game staggers its two rows of small tools by this much when their count is even (ToolMenu.InstantiateCollectionsUI).</summary>
        private const int RowStagger = 26;

        private static RandomLooksFeature instance;

        private static ToolMenu.ToolCollection collection;

        /// <summary>Where the collection was taken out of the tool rows for one ToolMenu.OnKeyDown, or -1.</summary>
        private static int keyDownIndex = -1;
        private static UiButton undoButton;

        /// <summary>One look change: the building and the look it gets.</summary>
        private struct Change
        {
            public BuildingFacade Facade;
            public string Id;
            public BuildingFacadeResource Resource;
        }

        /// <summary>Changes still to apply (a few per frame) and the looks the last drag replaced.</summary>
        private static readonly List<Change> queue = new List<Change>();
        private static int queueIndex;
        private static readonly List<Change> undo = new List<Change>();

        /// <summary>Bumped when the queue is flushed or the colony is left, so a running batch stops.</summary>
        private static int generation;

        public RandomLooksFeature()
        {
            instance = this;
        }

        internal static bool IsActive => instance != null && instance.Active;

        public override string Id => "RandomLooks";

        public override bool IsWanted(Options options) => options.RandomLooks;

        protected override void InstallPatches()
        {
            ForgetOnSceneLoad(Forget);
            Postfix(AccessTools.Method(typeof(ToolMenu), nameof(ToolMenu.CreateBasicTools)), nameof(CreateBasicTools_Postfix), "ToolMenu.CreateBasicTools");
            Postfix(AccessTools.Method(typeof(ToolMenu), nameof(ToolMenu.OnSpawn)), nameof(ToolMenu_OnSpawn_Postfix), "ToolMenu.OnSpawn");
            Prefix(AccessTools.Method(typeof(PlayerController), nameof(PlayerController.OnPrefabInit)), nameof(PlayerController_OnPrefabInit_Prefix), "PlayerController.OnPrefabInit");
            MethodBase keyDown = AccessTools.Method(typeof(ToolMenu), nameof(ToolMenu.OnKeyDown));
            Prefix(keyDown, nameof(ToolMenu_OnKeyDown_Prefix), "ToolMenu.OnKeyDown");
            Finalizer(keyDown, nameof(ToolMenu_OnKeyDown_Finalizer), "ToolMenu.OnKeyDown");
        }

        protected override void OnActiveChanged()
        {
            if (!Active)
            {
                if (RandomLooksTool.IsActiveTool && ToolMenu.Instance != null)
                {
                    ToolMenu.Instance.ClearSelection();
                }
                Flush();
                undo.Clear();
            }
            ShowToolButton();
            RefreshUndoButton();
        }

        private static void Forget()
        {
            generation++;
            queue.Clear();
            queueIndex = 0;
            undo.Clear();
            collection = null;
            undoButton = null;
            RandomLooksTool.Forget();
        }

        // ---- Patches --------------------------------------------------------------------------------

        private static void CreateBasicTools_Postfix(ToolMenu __instance)
        {
            try
            {
                collection = ToolMenu.CreateToolCollection(ToolNameText, Icon, global::Action.NumActions, RandomLooksTool.ToolName, ToolTooltip, largeIcon: false);
                __instance.basicTools.Add(collection);
            }
            catch (Exception e)
            {
                collection = null;
                Log.WarnOnce("RandomLooks.CreateBasicTools", e);
            }
        }

        private static void ToolMenu_OnSpawn_Postfix(ToolMenu __instance)
        {
            try
            {
                if (Game.Instance != null)
                {
                    Game.Instance.Subscribe((int)GameHashes.ActiveToolChanged, OnActiveToolChanged);
                }
                ShowToolButton();
            }
            catch (Exception e)
            {
                Log.WarnOnce("RandomLooks.ToolMenu.OnSpawn", e);
            }
        }

        /// <summary>
        /// The tool has no hotkey (Action.NumActions, as the game's collections without one). ToolMenu.OnKeyDown reads
        /// every tool's hotkey through KButtonEvent.IsAction, whose flag array ends before NumActions, so the collection
        /// sits out of the rows while the game reads keys.
        /// </summary>
        private static void ToolMenu_OnKeyDown_Prefix(ToolMenu __instance)
        {
            try
            {
                keyDownIndex = collection != null ? __instance.basicTools.IndexOf(collection) : -1;
                if (keyDownIndex >= 0)
                {
                    __instance.basicTools.RemoveAt(keyDownIndex);
                }
            }
            catch (Exception e)
            {
                keyDownIndex = -1;
                Log.WarnOnce("RandomLooks.ToolMenu.OnKeyDown", e);
            }
        }

        private static void ToolMenu_OnKeyDown_Finalizer(ToolMenu __instance)
        {
            try
            {
                if (keyDownIndex >= 0 && collection != null && !__instance.basicTools.Contains(collection))
                {
                    __instance.basicTools.Insert(Math.Min(keyDownIndex, __instance.basicTools.Count), collection);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RandomLooks.ToolMenu.OnKeyDown.Restore", e);
            }
            keyDownIndex = -1;
        }

        /// <summary>The tool is added whatever the option says (tools are created once per colony load); it is only
        /// reached through its button, which is hidden while the feature is off.</summary>
        private static void PlayerController_OnPrefabInit_Prefix(PlayerController __instance)
        {
            try
            {
                RandomLooksTool.Register(__instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("RandomLooks.RegisterTool", e);
            }
        }

        private static void OnActiveToolChanged(object data)
        {
            try
            {
                RefreshUndoButton();
            }
            catch (Exception e)
            {
                Log.WarnOnce("RandomLooks.ActiveToolChanged", e);
            }
        }

        // ---- The tool bar button --------------------------------------------------------------------

        /// <summary>Shows the button while the feature is on, and staggers the two rows of small tools as the game does
        /// for the number of them shown.</summary>
        private static void ShowToolButton()
        {
            ToolMenu menu = ToolMenu.Instance;
            if (collection == null || collection.toggle == null || menu == null)
            {
                return;
            }
            bool show = IsActive;
            if (collection.toggle.activeSelf != show)
            {
                collection.toggle.SetActive(show);
            }
            Transform row = collection.toggle.transform.parent;
            Transform rows = row != null ? row.parent : null;
            if (rows == null || rows.childCount != 2)
            {
                return;
            }
            int shown = 0;
            foreach (ToolMenu.ToolCollection other in menu.basicTools)
            {
                if (!other.largeIcon && other.toggle != null && other.toggle.activeSelf)
                {
                    shown++;
                }
            }
            // The bottom row is made first, the top row second (ToolMenu.InstantiateCollectionsUI).
            HorizontalLayoutGroup bottom = rows.GetChild(0).GetComponent<HorizontalLayoutGroup>();
            HorizontalLayoutGroup top = rows.GetChild(1).GetComponent<HorizontalLayoutGroup>();
            if (bottom == null || top == null)
            {
                return;
            }
            int stagger = shown > 0 && shown % 2 == 0 ? RowStagger : 0;
            bottom.padding.left = stagger;
            top.padding.right = stagger;
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)rows);
        }

        // ---- Applying -------------------------------------------------------------------------------

        /// <summary>Gives each planned group a random usable look other than its current one; the old looks become the undo.</summary>
        internal static void Apply(RandomLooksTool tool, Vector3 popAt)
        {
            if (!IsActive || tool.Groups.Count == 0)
            {
                return;
            }
            Flush();
            List<Change> changes = new List<Change>();
            List<Change> previous = new List<Change>();
            foreach (RandomLooksTool.Group group in tool.Groups)
            {
                List<string> looks = tool.Looks(group.Def);
                string pick = Pick(looks, group.Current);
                BuildingFacadeResource resource = pick == BatchStyles.DefaultFacadeId ? null : Db.GetBuildingFacades().TryGet(pick);
                if (pick == null || (resource == null && pick != BatchStyles.DefaultFacadeId))
                {
                    continue;
                }
                for (int i = group.Start; i < group.Start + group.Count; i++)
                {
                    BuildingFacade facade = tool.Pieces[i];
                    string current = BatchStyles.Normalize(facade.CurrentFacade);
                    if (current == pick)
                    {
                        continue;
                    }
                    changes.Add(new Change { Facade = facade, Id = pick, Resource = resource });
                    previous.Add(new Change
                    {
                        Facade = facade,
                        Id = current,
                        Resource = current == BatchStyles.DefaultFacadeId ? null : Db.GetBuildingFacades().TryGet(current),
                    });
                }
            }
            if (changes.Count == 0)
            {
                return;
            }
            undo.Clear();
            undo.AddRange(previous);
            Run(changes);
            BatchStyles.PlayRestyleSound(BatchStyles.DefaultFacadeId);
            if (PopFXManager.Instance != null)
            {
                PopFXManager.Instance.SpawnFX(PopFXManager.Instance.sprite_Building, string.Format(BatchStyles.DoneText, changes.Count), null, popAt);
            }
            RefreshUndoButton();
        }

        /// <summary>A random entry of <paramref name="looks"/> other than <paramref name="current"/>; null when there is none.</summary>
        private static string Pick(List<string> looks, string current)
        {
            int skip = looks.IndexOf(current);
            int count = skip >= 0 ? looks.Count - 1 : looks.Count;
            if (count <= 0)
            {
                return null;
            }
            int index = UnityEngine.Random.Range(0, count);
            if (skip >= 0 && index >= skip)
            {
                index++;
            }
            return looks[index];
        }

        internal static void OnUndo()
        {
            try
            {
                if (!IsActive || undo.Count == 0)
                {
                    return;
                }
                Flush();
                List<Change> changes = new List<Change>(undo);
                undo.Clear();
                Run(changes);
                BatchStyles.PlayRestyleSound(BatchStyles.DefaultFacadeId);
                RefreshUndoButton();
            }
            catch (Exception e)
            {
                Log.WarnOnce("RandomLooks.Undo", e);
            }
        }

        private static void Run(List<Change> changes)
        {
            queue.Clear();
            queue.AddRange(changes);
            queueIndex = 0;
            generation++;
            Ticker.Run(Drain(generation));
        }

        /// <summary>Applies the queue, <see cref="BatchStyles.PerFrame"/> changes a frame (each rebuilds a building's anims).</summary>
        private static IEnumerator Drain(int mine)
        {
            while (mine == generation && queueIndex < queue.Count)
            {
                Step(BatchStyles.PerFrame);
                if (queueIndex < queue.Count)
                {
                    yield return null;
                }
            }
        }

        /// <summary>Applies what is left of the queue at once (a new drag or an undo comes before the last one is done).</summary>
        private static void Flush()
        {
            generation++;
            Step(int.MaxValue);
            queue.Clear();
            queueIndex = 0;
        }

        private static void Step(int count)
        {
            int end = (int)Math.Min((long)queueIndex + count, queue.Count);
            for (; queueIndex < end; queueIndex++)
            {
                Change change = queue[queueIndex];
                // BatchStyles.ApplyOne skips a building gone or already showing the look.
                BatchStyles.ApplyOne(change.Facade, change.Id, change.Resource);
            }
        }

        // ---- Undo button ----------------------------------------------------------------------------

        private static bool CanUndo => IsActive && undo.Count > 0 && RandomLooksTool.IsActiveTool;

        /// <summary>For an interface that draws the filter list itself; null: nothing to undo.</summary>
        internal static string UndoText => CanUndo ? string.Format(UndoLabel, undo.Count) : null;

        /// <summary>Shown at the foot of the tool's filter list while the tool is in hand and a drag can be undone.</summary>
        internal static void RefreshUndoButton()
        {
            bool show = CanUndo;
            if (!show)
            {
                if (undoButton != null)
                {
                    undoButton.gameObject.SetActive(false);
                }
                return;
            }
            if (undoButton == null && !CreateUndoButton())
            {
                return;
            }
            undoButton.gameObject.SetActive(true);
            undoButton.transform.SetAsLastSibling();
            UiKit.SetText(undoButton.Label, string.Format(UndoLabel, undo.Count));
        }

        private static bool CreateUndoButton()
        {
            ToolParameterMenu menu = ToolMenu.Instance != null ? ToolMenu.Instance.toolParameterMenu : null;
            if (menu == null || menu.content == null)
            {
                return false;
            }
            undoButton = UiButton.Create(menu.content.transform, UndoName, string.Format(UndoLabel, undo.Count), null, 0f, 0f, 160f, 28f,
                OnUndo, UndoTooltip);
            LayoutElement layout = undoButton.gameObject.AddComponent<LayoutElement>();
            layout.minHeight = layout.preferredHeight = 28f;
            layout.flexibleWidth = 1f;
            return true;
        }
    }
}
