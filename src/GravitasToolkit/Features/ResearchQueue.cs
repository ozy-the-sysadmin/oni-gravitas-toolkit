using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// A colony queue of research targets, researched one after another even in different branches.
    ///
    /// The game keeps one target and its missing prerequisites (<c>Research.queuedTech</c>, sorted by tier).
    /// This feature keeps an ordered list of targets (<see cref="ResearchQueueData"/>) whose first entry is
    /// always the game's own target, and leaves the game's queue exactly as vanilla would have it for that
    /// target. When the game's queue runs empty (its target is done, <c>Research.GetNextTech</c>), the next
    /// listed target becomes the game's target. Stations therefore only ever work on what vanilla would work
    /// on for the current target: one that lacks the research type it needs idles, as in vanilla, and nothing
    /// is skipped ahead.
    ///
    /// In the Research screen, while something is being researched, a click on a technology that is not queued adds it
    /// as a target after everything queued (Shift+click too; the game's click replaced the target, which now takes
    /// cancelling the current one first). With nothing being researched, and in debug instant-build mode, the click is
    /// the game's. Clicking a queued technology cancels it and every target that needs it; prerequisites needed only by cancelled targets drop out because the visible
    /// order is derived from the targets, while targets sharing them keep them. Each queued technology shows
    /// its position in a numbered badge, and its name tooltip says how to cancel or queue. The side panel lists the
    /// queue in the same order (<c>ResearchQueuePanel.cs</c>; <c>ResearchQueueWindow.cs</c> for the PC interface's window), where rows are moved by drag or buttons
    /// (<c>ResearchQueueRows.cs</c>, <c>ResearchQueueMove.cs</c>); a move writes every row into the list.
    ///
    /// Nothing runs per frame. The screen is refreshed when the queue changes while it is shown, or when it is
    /// next opened.
    /// </summary>
    [FeatureInfo(FeatureCategory.Interface, "sprite:codexIconResearch", Tags = FeatureTags.SavedWithColony, Summary = "In the Research screen, click technologies to queue them, with their missing prerequisites, in any branch of the tree.", IdeaBy = "Peter Han", IdeaMod = "Research Queue")]
    internal sealed partial class ResearchQueue : Feature
    {
        private static LocString QueuedTooltip = "<b>Research queue:</b> {0} of {1}\nClick to cancel it, with any queued research that needs it.";
        private static LocString AddHintTooltip = "Click to research it after everything already queued.";

        private const string BadgeName = "GravitasToolkitResearchQueueBadge";
        private const float BadgeHeight = 28f;
        private const float BadgeDigitWidth = 9f;
        private const float BadgePadding = 14f;
        private const float BadgeFontSize = 16f;

        private static ResearchQueue instance;

        /// <summary>
        /// Set when the queue changed while the Research screen was hidden, or the option was turned off with badges
        /// drawn: refresh it when it is next shown. Never set while the option is off from the start, so the game's
        /// screen is then left entirely to the game.
        /// </summary>
        private static bool screenDirty;

        // The order the queued technologies will be researched in, and each one's 1-based position.
        // Rebuilt on demand; every use is on the main thread and finishes before returning.
        private static readonly List<Tech> order = new List<Tech>();
        private static readonly Dictionary<Tech, int> positions = new Dictionary<Tech, int>();
        private static readonly List<Tech> pendingScratch = new List<Tech>();
        private static readonly HashSet<Tech> visitScratch = new HashSet<Tech>();

        public ResearchQueue()
        {
            instance = this;
        }

        public override string Id => "ResearchQueue";

        public override string[] ConflictingMods => new[] { "PeterHan.ResearchQueue" };

        public override bool IsWanted(Options options) => options.ResearchQueue;

        protected override void InstallPatches()
        {
            PrefabComponents.KeepOnSaveGame<ResearchQueueData>();
            Postfix(AccessTools.Method(typeof(SaveGame), nameof(SaveGame.OnPrefabInit)),
                nameof(SaveGame_OnPrefabInit_Postfix), "SaveGame.OnPrefabInit");
            Postfix(AccessTools.Method(typeof(Research), nameof(Research.OnSpawn)),
                nameof(Research_OnSpawn_Postfix), "Research.OnSpawn");
            Prefix(AccessTools.Method(typeof(Research), nameof(Research.GetNextTech)),
                nameof(GetNextTech_Prefix), "Research.GetNextTech");
            Prefix(AccessTools.Method(typeof(ResearchEntry), nameof(ResearchEntry.OnResearchClicked)),
                nameof(OnResearchClicked_Prefix), "ResearchEntry.OnResearchClicked");
            Prefix(AccessTools.Method(typeof(ResearchEntry), nameof(ResearchEntry.OnResearchCanceled)),
                nameof(OnResearchCanceled_Prefix), "ResearchEntry.OnResearchCanceled");
            Postfix(AccessTools.Method(typeof(ResearchScreen), nameof(ResearchScreen.OnActiveResearchChanged)),
                nameof(OnActiveResearchChanged_Postfix), "ResearchScreen.OnActiveResearchChanged");
            Postfix(AccessTools.Method(typeof(ResearchScreen), nameof(ResearchScreen.OnShow), new[] { typeof(bool) }),
                nameof(ResearchScreen_OnShow_Postfix), "ResearchScreen.OnShow");
            Postfix(AccessTools.Method(typeof(ResearchScreenSideBar), nameof(ResearchScreenSideBar.RefreshWidgets)),
                nameof(RefreshWidgets_Postfix), "ResearchScreenSideBar.RefreshWidgets");
            Postfix(AccessTools.Method(typeof(ResearchScreenSideBar), nameof(ResearchScreenSideBar.SetTextFilter)),
                nameof(SetTextFilter_Postfix), "ResearchScreenSideBar.SetTextFilter");
            Prefix(AccessTools.Method(typeof(ResearchScreen), nameof(ResearchScreen.OnKeyDown), new[] { typeof(KButtonEvent) }),
                nameof(ResearchScreen_OnKeyDown_Prefix), "ResearchScreen.OnKeyDown");
            Prefix(AccessTools.Method(typeof(ResearchScreen), nameof(ResearchScreen.OnKeyUp), new[] { typeof(KButtonEvent) }),
                nameof(ResearchScreen_OnKeyUp_Prefix), "ResearchScreen.OnKeyUp");
        }

        protected override void OnActiveChanged()
        {
            if (Research.Instance == null)
            {
                return;
            }
            if (Active)
            {
                if (SaveGame.Instance != null)
                {
                    SaveGame.Instance.gameObject.AddOrGet<ResearchQueueData>();
                }
                // Resume the queue where it stands; anything researched meanwhile is dropped.
                Sync(resume: true);
            }
            screenDirty = true;
            RefreshScreen();
        }

        // ---- Queue logic ------------------------------------------------------------------------

        /// <summary>
        /// Brings the target list in line with the game: drops researched or unknown targets, and puts the game's
        /// target first (it may have been set by something other than this feature). With <paramref name="resume"/>,
        /// an idle game is given the first listed target.
        /// </summary>
        private static void Sync(bool resume)
        {
            Research research = Research.Instance;
            ResearchQueueData data = ResearchQueueData.Instance;
            if (research == null || data == null)
            {
                return;
            }
            List<string> ids = data.TargetIds;
            DropDoneTargets(data);
            Tech current = research.GetTargetResearch()?.tech;
            if (current != null)
            {
                int index = ids.IndexOf(current.Id);
                if (index != 0)
                {
                    if (index > 0)
                    {
                        ids.RemoveAt(index);
                    }
                    ids.Insert(0, current.Id);
                }
            }
            else if (resume && ids.Count > 0)
            {
                research.SetActiveResearch(Db.Get().Techs.Get(ids[0]), clearQueue: true);
            }
        }

        /// <summary>Drops researched, unknown and repeated targets from the list.</summary>
        private static void DropDoneTargets(ResearchQueueData data)
        {
            List<string> ids = data.TargetIds;
            visitScratch.Clear();
            for (int i = 0; i < ids.Count; i++)
            {
                Tech tech = Db.Get().Techs.TryGet(ids[i]);
                if (tech == null || tech.IsComplete() || !visitScratch.Add(tech))
                {
                    ids.RemoveAt(i);
                    i--;
                }
            }
            visitScratch.Clear();
            data.PruneNeeded();
        }

        /// <summary>A click: adds a target after everything queued. False when the game has no target (the game's click then applies).</summary>
        private static bool TryAddTarget(Tech tech)
        {
            Research research = Research.Instance;
            ResearchQueueData data = ResearchQueueData.Instance;
            if (research == null || data == null)
            {
                return false;
            }
            Sync(resume: false);
            if (research.GetTargetResearch() == null)
            {
                return false;
            }
            BuildOrder();
            if (!tech.IsComplete() && !positions.ContainsKey(tech))
            {
                data.TargetIds.Add(tech.Id);
            }
            RefreshScreen();
            return true;
        }

        /// <summary>
        /// Cancels a queued technology: every target that is it or needs it leaves the list, and so does every row that
        /// was there only because a cancelled one needed it. When the game's own target goes, the next remaining
        /// target takes its place.
        /// </summary>
        private static void Cancel(Tech tech)
        {
            Research research = Research.Instance;
            ResearchQueueData data = ResearchQueueData.Instance;
            if (research == null || data == null)
            {
                return;
            }
            Sync(resume: false);
            List<string> ids = data.TargetIds;
            string first = ids.Count > 0 ? ids[0] : null;
            for (int i = ids.Count - 1; i >= 0; i--)
            {
                Tech target = Db.Get().Techs.TryGet(ids[i]);
                if (target != null && (target == tech || Requires(target, tech)))
                {
                    ids.RemoveAt(i);
                }
            }
            // From the end: what needs a row comes after it, so it is settled first.
            for (int i = ids.Count - 1; i >= 0; i--)
            {
                if (data.IsNeeded(ids[i]) && !NeededByAnother(ids, i))
                {
                    ids.RemoveAt(i);
                }
            }
            data.PruneNeeded();
            if (ids.Count > 0 ? ids[0] == first : first == null)
            {
                RefreshScreen();
                return;
            }
            // Refreshes the screen through ResearchScreen.OnActiveResearchChanged.
            research.SetActiveResearch(ids.Count > 0 ? Db.Get().Techs.Get(ids[0]) : null, clearQueue: true);
        }

        private static bool NeededByAnother(List<string> ids, int index)
        {
            Tech tech = Db.Get().Techs.TryGet(ids[index]);
            if (tech == null)
            {
                return false;
            }
            for (int j = 0; j < ids.Count; j++)
            {
                Tech other = j != index ? Db.Get().Techs.TryGet(ids[j]) : null;
                if (other != null && Requires(other, tech))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>True if <paramref name="prerequisite"/> is somewhere below <paramref name="tech"/> in the tree.</summary>
        private static bool Requires(Tech tech, Tech prerequisite)
        {
            visitScratch.Clear();
            bool found = RequiresRecursive(tech, prerequisite);
            visitScratch.Clear();
            return found;
        }

        private static bool RequiresRecursive(Tech tech, Tech prerequisite)
        {
            foreach (Tech required in tech.requiredTech)
            {
                if (required == prerequisite)
                {
                    return true;
                }
                if (visitScratch.Add(required) && RequiresRecursive(required, prerequisite))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Fills <see cref="order"/> and <see cref="positions"/>: the game's queue as it stands (it is researched in
        /// that order), then for each later target the technologies it still lacks, by tier as the game would sort
        /// them once it becomes the target. With the feature off, only the game's queue.
        /// </summary>
        private static void BuildOrder()
        {
            order.Clear();
            positions.Clear();
            Research research = Research.Instance;
            if (research == null)
            {
                return;
            }
            foreach (TechInstance queued in research.queuedTech)
            {
                if (queued != null && queued.tech != null && !queued.IsComplete())
                {
                    Append(queued.tech);
                }
            }
            ResearchQueueData data = ResearchQueueData.Instance;
            if (!instance.Active || data == null)
            {
                return;
            }
            foreach (string id in data.TargetIds)
            {
                Tech target = Db.Get().Techs.TryGet(id);
                if (target == null || positions.ContainsKey(target))
                {
                    continue;
                }
                pendingScratch.Clear();
                visitScratch.Clear();
                CollectMissing(target);
                // Stable insertion sort by tier: the lists are short.
                for (int i = 1; i < pendingScratch.Count; i++)
                {
                    Tech item = pendingScratch[i];
                    int j = i - 1;
                    while (j >= 0 && pendingScratch[j].tier > item.tier)
                    {
                        pendingScratch[j + 1] = pendingScratch[j];
                        j--;
                    }
                    pendingScratch[j + 1] = item;
                }
                foreach (Tech tech in pendingScratch)
                {
                    Append(tech);
                }
            }
            pendingScratch.Clear();
            visitScratch.Clear();
        }

        private static void CollectMissing(Tech tech)
        {
            if (!visitScratch.Add(tech) || positions.ContainsKey(tech) || tech.IsComplete())
            {
                return;
            }
            foreach (Tech required in tech.requiredTech)
            {
                CollectMissing(required);
            }
            pendingScratch.Add(tech);
        }

        private static void Append(Tech tech)
        {
            if (!positions.ContainsKey(tech))
            {
                order.Add(tech);
                positions.Add(tech, order.Count);
            }
        }

        // ---- Research screen --------------------------------------------------------------------

        private static ResearchScreen GetScreen()
        {
            return ManagementMenu.Instance != null ? ManagementMenu.Instance.researchScreen : null;
        }

        /// <summary>
        /// Redraws every entry's queued state, badge and tooltip line. Only while the screen is shown; otherwise
        /// the work waits for the next time it opens.
        /// </summary>
        private static void RefreshScreen()
        {
            ResearchScreen screen = GetScreen();
            if (screen == null || screen.entryMap == null || Research.Instance == null)
            {
                return;
            }
            if (!screen.IsScreenActive())
            {
                screenDirty = true;
                return;
            }
            screenDirty = false;
            BuildOrder();
            bool active = instance.Active;
            UpdateSidePanel(screen, active);
            foreach (KeyValuePair<Tech, ResearchEntry> pair in screen.entryMap)
            {
                ResearchEntry entry = pair.Value;
                if (entry == null || entry.targetTech == null)
                {
                    continue;
                }
                positions.TryGetValue(pair.Key, out int position);
                // Vanilla only ever selects; it deselects by walking the old queue. Setting every entry keeps
                // targets beyond the game's queue selected and their clicks wired to cancel.
                entry.QueueStateChanged(position > 0);
                SetBadge(entry.transform, active ? position : 0);
                SetTooltip(entry, pair.Key, active, position, order.Count);
            }
            // The screen deselects the tree of this tech when its own target changes.
            screen.currentResearch = Research.Instance.GetTargetResearch()?.tech;
            if (screen.sideBar != null)
            {
                screen.sideBar.RefreshWidgets();
            }
        }

        private static void CancelAll()
        {
            try
            {
                ResearchQueueData.Instance?.Clear();
                // Refreshes the screen through ResearchScreen.OnActiveResearchChanged.
                Research.Instance?.SetActiveResearch(null);
            }
            catch (Exception e)
            {
                Log.WarnOnce("ResearchQueue.CancelAll", e);
            }
        }

        private static void SetTooltip(ResearchEntry entry, Tech tech, bool active, int position, int count)
        {
            ToolTip tooltip = entry.researchName != null ? entry.researchName.GetComponent<ToolTip>() : null;
            if (tooltip == null || tooltip.multiStringCount == 0)
            {
                return;
            }
            // The first string is the game's own text, set once in ResearchEntry.SetTech; drop any line added before.
            if (tooltip.multiStringCount > 1)
            {
                string original = tooltip.GetMultiString(0);
                TextStyleSetting style = tooltip.GetStyleSetting(0);
                tooltip.ClearMultiStringTooltip();
                tooltip.AddMultiStringTooltip(original, style);
            }
            if (!active || tech.IsComplete())
            {
                return;
            }
            if (position == 0 && count == 0)
            {
                // Nothing queued: the click starts researching it, as in the game.
                return;
            }
            string line = position > 0 ? string.Format(QueuedTooltip, position, count) : AddHintTooltip;
            tooltip.AddMultiStringTooltip("\n" + line, PluginAssets.Instance.defaultTextStyleSetting);
        }

        /// <summary>Shows a numbered badge centred on the entry's top-right corner, or hides it when number is 0.</summary>
        private static void SetBadge(Transform parent, int number)
        {
            RectTransform badge = QueueBadge.Set(parent, BadgeName, number, Vector2.one, new Vector2(0.5f, 0.5f), BadgeHeight, BadgeFontSize);
            if (badge != null)
            {
                badge.sizeDelta = new Vector2(Mathf.Max(BadgeHeight, BadgePadding + BadgeDigitWidth * number.ToString().Length), BadgeHeight);
            }
        }

        // ---- Patches ----------------------------------------------------------------------------

        private static void SaveGame_OnPrefabInit_Postfix(SaveGame __instance)
        {
            try
            {
                // Only while the option is on; off, a colony keeps it only if its save has it (KeepOnSaveGame).
                if (instance.Active)
                {
                    __instance.gameObject.AddOrGet<ResearchQueueData>();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ResearchQueue.SaveGame.OnPrefabInit", e);
            }
        }

        // A frame later, so the load has finished whichever object Research and the list live on.
        private static void Research_OnSpawn_Postfix(Research __instance)
        {
            try
            {
                // A new colony has a new Research screen: it needs the badges drawn only when the option is on.
                screenDirty = instance.Active;
                if (instance.Active)
                {
                    Ticker.Run(SyncAfterLoad(__instance));
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ResearchQueue.Research.OnSpawn", e);
            }
        }

        private static System.Collections.IEnumerator SyncAfterLoad(Research research)
        {
            yield return null;
            try
            {
                if (instance.Active && research != null && Research.Instance == research)
                {
                    Sync(resume: true);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ResearchQueue.SyncAfterLoad", e);
            }
        }

        // The game's queue runs empty only when its target is done: the next listed target takes over in this call. Not
        // after it: the game sets no research first, which makes each station end its work (ResearchCenter.
        // UpdateWorkingState) while its Duplicant's errand stays valid once the next target makes the station operational
        // again, so the Duplicant stands frozen there, working at nothing, until another errand takes it away.
        private static bool GetNextTech_Prefix(Research __instance)
        {
            try
            {
                ResearchQueueData data = ResearchQueueData.Instance;
                if (!instance.Active || data == null || __instance.queuedTech.Count > 1)
                {
                    return true;
                }
                DropDoneTargets(data);
                if (data.TargetIds.Count == 0)
                {
                    return true;
                }
                __instance.SetActiveResearch(Db.Get().Techs.Get(data.TargetIds[0]), clearQueue: true);
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("ResearchQueue.GetNextTech", e);
                return true;
            }
        }

        private static bool OnResearchClicked_Prefix(ResearchEntry __instance)
        {
            try
            {
                Tech tech = __instance.targetTech;
                ResearchQueueData data = ResearchQueueData.Instance;
                if (!instance.Active || tech == null || data == null)
                {
                    return true;
                }
                if (!DebugHandler.InstantBuildMode && TryAddTarget(tech))
                {
                    return false;
                }
                // Nothing researched yet, or instant build: the game's click, which replaces the whole queue.
                data.Clear();
                data.TargetIds.Add(tech.Id);
                return true;
            }
            catch (Exception e)
            {
                Log.WarnOnce("ResearchQueue.OnResearchClicked", e);
                return true;
            }
        }

        private static bool OnResearchCanceled_Prefix(ResearchEntry __instance)
        {
            try
            {
                Tech tech = __instance.targetTech;
                if (!instance.Active || tech == null || ResearchQueueData.Instance == null || Research.Instance == null)
                {
                    return true;
                }
                if (!tech.IsComplete())
                {
                    Cancel(tech);
                }
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("ResearchQueue.OnResearchCanceled", e);
                return true;
            }
        }

        private static void OnActiveResearchChanged_Postfix()
        {
            try
            {
                if (instance.Active)
                {
                    RefreshScreen();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ResearchQueue.OnActiveResearchChanged", e);
            }
        }

        private static void ResearchScreen_OnShow_Postfix(bool show)
        {
            try
            {
                if (show && (instance.Active || screenDirty))
                {
                    RefreshScreen();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ResearchQueue.ResearchScreen.OnShow", e);
            }
        }

        // Esc or a right-click while a queue row is dragged puts the row back; neither closes the screen then.
        private static bool ResearchScreen_OnKeyDown_Prefix(KButtonEvent e)
        {
            try
            {
                if (!instance.Active || e.Consumed)
                {
                    return true;
                }
                if ((Dragging || DragCancelledThisFrame) && e.TryConsume(Action.Escape))
                {
                    CancelDrag();
                    return false;
                }
                if (Dragging && e.IsAction(Action.MouseRight))
                {
                    CancelDragByKey(rightClick: true);
                }
                return true;
            }
            catch (Exception ex)
            {
                Log.WarnOnce("ResearchQueue.ResearchScreen.OnKeyDown", ex);
                return true;
            }
        }

        private static bool ResearchScreen_OnKeyUp_Prefix(KButtonEvent e)
        {
            try
            {
                if (swallowRightUp && !e.Consumed && e.TryConsume(Action.MouseRight))
                {
                    swallowRightUp = false;
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                Log.WarnOnce("ResearchQueue.ResearchScreen.OnKeyUp", ex);
                return true;
            }
        }

        // The side bar's project list marks queued technologies; mark the later targets' ones too.
        private static void RefreshWidgets_Postfix(ResearchScreenSideBar __instance)
        {
            try
            {
                if (!instance.Active || __instance.projectTechs == null || ResearchQueueData.Instance == null
                    || ResearchQueueData.Instance.TargetIds.Count < 2)
                {
                    return;
                }
                BuildOrder();
                foreach (KeyValuePair<string, GameObject> pair in __instance.projectTechs)
                {
                    Tech tech = Db.Get().Techs.TryGet(pair.Key);
                    if (tech != null && pair.Value != null && positions.ContainsKey(tech))
                    {
                        MultiToggle toggle = pair.Value.GetComponent<MultiToggle>();
                        if (toggle != null)
                        {
                            toggle.ChangeState(1);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ResearchQueue.RefreshWidgets", e);
            }
        }
    }
}
