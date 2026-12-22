using System;
using System.Collections.Generic;
using System.IO;
using Database;
using HarmonyLib;
using GravitasToolkit.Core;
using STRINGS;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// An Exercise shift for the Schedule screen, and the Gym room it is spent in (GymRoom.cs). During the shift a
    /// Duplicant trains on a free Manual Generator in a Gym until the shift ends, whatever the batteries' charge; with
    /// no free, reachable Gym generator the shift is a Work shift.
    ///
    /// How it fits the game's schedule system (U60):
    /// - A new ScheduleBlockType "Exercise" and a ScheduleGroup allowing {Exercise, Work}. The type is needed: the
    ///   game finds a block's group from its allowed types (Schedule.Tick, ScheduleBlockButton.SetBlockTypes), so a
    ///   group allowing only Work would be taken for Work. Allowing Work is the fallback: the Exercise errand is
    ///   PriorityClass.high, so it comes before Work errands exactly as the game's recreation errands do in Downtime,
    ///   and a Duplicant who cannot get one simply works. Eat and Hygiene are not allowed, as in a Work shift; personal
    ///   emergencies, red alert and top-priority errands pass as in any shift. The group's default length is 0, so the
    ///   default, new and Bionic schedules (built from ScheduleGroups.allGroups) are unchanged, and Downtime morale
    ///   (RecreationTimeMonitor counts the Recreation group id only) does not count Exercise.
    /// - A ChoreType "Exercise" in the Recreation chore group (not player-prioritisable, like Relax), so job
    ///   permissions do not block it; the errand is a WorkChore on the generator (see ExerciseStation).
    ///
    /// Save safety: ScheduleBlock saves its group id, and loading a block whose id the game does not know is not
    /// safe (ScheduleBlock.allowed_types calls ScheduleGroups.Get, which logs Debug.LogError, the crash screen, and
    /// returns null; ScheduleManager.OnSpawn then throws on it, and Schedule.Tick every in-game hour). So the save
    /// never holds it: while the save body is written (SaveLoader.PrepSaveFile to Game.Save) Exercise blocks are Work blocks and
    /// GymScheduleData (on the SaveGame object) lists them; a prefix on ScheduleManager.OnSpawn turns them back.
    /// Without the mod the save loads with those hours as Work hours.
    ///
    /// Everything that changes the game is registered at start-up only when this option was on; otherwise a save's
    /// GymScheduleData is only kept, unread, so a colony's Exercise hours come back later.
    /// </summary>
    [FeatureInfo(FeatureCategory.Rooms, "sprite:mod_athletics|sprite:icon_category_morale|building:ManualGenerator", Tags = FeatureTags.SavedWithColony | FeatureTags.ChangesBalance | FeatureTags.AddsContent, Summary = "Adds a Gym room and an Exercise shift to the Schedule.", Stage = FeatureStage.Beta)]
    internal sealed partial class GymSchedule : Feature
    {
        // ---- Player-facing text ---------------------------------------------------------------------
        internal static LocString ExerciseName = "Exercise";
        private static LocString BlockTypeDescription = "Training on a Manual Generator in a Gym";
        private static LocString GroupDescription = "During Exercise shifts my Duplicants train on the Manual Generators in a Gym until the shift ends, gaining Athletics. The power they make goes to the circuit as usual, and is lost if its batteries are full.\n\nA Duplicant who finds no Gym, no free Manual Generator in one, or none they can reach, works instead, as in a Work shift.\n\nExercise is not Downtime and does not raise Morale.";
        /// <summary>{0}: the shift's name, as a keyword.</summary>
        private static LocString NotificationTooltipFormat = "During {0} shifts my Duplicants train on Manual Generators in a Gym, or work when none is free.";
        private static LocString NoGymLine = "No Manual Generator stands in a Gym yet: Exercise shifts are Work shifts until one does.";
        private static LocString GymCountLine = "Manual Generators in Gyms: {0}";
        private static LocString OffLine = "Exercise shifts are turned off in the mod options: this shift is a Work shift.";
        private static LocString ChoreName = "Exercise";
        private static LocString ChoreStatus = "Exercising";
        private static LocString ChoreTooltip = "This Duplicant is training on a Manual Generator in a Gym";
        private static LocString InGymDescription = "Must be in a Gym";
        private static LocString FreeDescription = "Another Duplicant is using this Manual Generator";
        internal static LocString ChoreCancelReason = "No longer in a Gym";

        // ---- Ids and tuning ---------------------------------------------------------------------------
        private const string BlockTypeId = "GravitasToolkit_Exercise";
        private const string GroupId = "GravitasToolkit_ExerciseTime";
        private const string ChoreTypeId = "GravitasToolkit_Exercise";
        private const string PaintButtonName = "PaintButtonGravitasToolkitExercise";
        /// <summary>Violet: apart from Bathtime blue 5A8DAF, Work orange FFA649, Downtime green 70DFAD and Bedtime navy 273469.</summary>
        private static readonly Color ExerciseColor = new Color(0.69f, 0.49f, 0.85f);

        private static GymSchedule instance;
        /// <summary>The option was on when the feature was installed (start-up).</summary>
        private static bool wantedAtLoad;

        internal static ScheduleBlockType ExerciseBlockType;
        internal static ScheduleGroup ExerciseGroup;
        internal static ChoreType ExerciseChoreType;

        private static StatusItem exercisingStatus;

        /// <summary>A Duplicant's status while running an Exercise errand's wheel; made on first use, after a translation has loaded.</summary>
        internal static StatusItem ExercisingStatus => exercisingStatus ?? (exercisingStatus = new StatusItem("GravitasToolkit_Exercising",
            ChoreStatus, ChoreTooltip, "", StatusItem.IconType.Info, NotificationType.Neutral, false, OverlayModes.None.ID));

        /// <summary>Whether the Exercise blocks' tooltips were last written for an offered shift.</summary>
        private static bool blocksDrawnOffered;

        /// <summary>The Exercise blocks turned into Work blocks for the save being written.</summary>
        private static readonly List<ScheduleBlock> swappedForSave = new List<ScheduleBlock>();

        /// <summary>Made on each use, so its description is read after a translation has loaded.</summary>

        internal static Chore.Precondition InGymPrecondition => new Chore.Precondition
        {
            id = "GravitasToolkit_ExerciseInGym",
            description = InGymDescription,
            fn = (ref Chore.Precondition.Context context, object data) => ((ExerciseStation)data).InGymAndOffered,
            canExecuteOnAnyThread = false,
        };

        /// <summary>On the Exercise errand and on the game's Generate Power errand of a Gym generator: one Duplicant per wheel.</summary>
        /// <summary>Made on each use, so its description is read after a translation has loaded.</summary>
        internal static Chore.Precondition GeneratorFreePrecondition => new Chore.Precondition
        {
            id = "GravitasToolkit_ExerciseGeneratorFree",
            description = FreeDescription,
            fn = (ref Chore.Precondition.Context context, object data) =>
                ((ExerciseStation)data).IsFreeFor(context.chore, context.consumerState.choreDriver, context.consumerState.worker),
            canExecuteOnAnyThread = false,
        };

        public GymSchedule()
        {
            instance = this;
        }

        public override string Id => "GymSchedule";

        public override bool IsWanted(Options options) => options.GymSchedule;

        /// <summary>The Exercise shift exists in this session.</summary>
        internal static bool Registered => ExerciseBlockType != null && ExerciseGroup != null && ExerciseChoreType != null;

        /// <summary>Exercise shifts can be painted and do something: registered, option on, Gym room registered.</summary>
        internal static bool Offered()
        {
            return Registered && instance != null && instance.Active && Gym != null && Gym.enabled;
        }

        protected override void InstallPatches()
        {
            // A colony's Exercise hours are kept while the shift is not offered (only if its save has some).
            KeepWhileOff();

            wantedAtLoad = Wanted;
            if (!wantedAtLoad)
            {
                return;
            }

            ModRooms.Install(this);
            Postfix(AccessTools.Constructor(typeof(RoomTypes), new[] { typeof(ResourceSet) }),
                nameof(RoomTypes_Ctor_Postfix), "RoomTypes(ResourceSet)");

            Postfix(AccessTools.Method(typeof(SaveGame), nameof(SaveGame.OnPrefabInit)),
                nameof(SaveGame_OnPrefabInit_Postfix), "SaveGame.OnPrefabInit");

            Postfix(AccessTools.Constructor(typeof(ScheduleBlockTypes), new[] { typeof(ResourceSet) }),
                nameof(ScheduleBlockTypes_Ctor_Postfix), "ScheduleBlockTypes(ResourceSet)");
            Postfix(AccessTools.Constructor(typeof(ScheduleGroups), new[] { typeof(ResourceSet) }),
                nameof(ScheduleGroups_Ctor_Postfix), "ScheduleGroups(ResourceSet)");
            Postfix(AccessTools.Constructor(typeof(ChoreTypes), new[] { typeof(ResourceSet) }),
                nameof(ChoreTypes_Ctor_Postfix), "ChoreTypes(ResourceSet)");
            Postfix(AccessTools.Method(typeof(ManualGeneratorConfig), nameof(ManualGeneratorConfig.DoPostConfigureComplete)),
                nameof(ManualGeneratorConfig_Postfix), "ManualGeneratorConfig.DoPostConfigureComplete");

            BracketSave(SwapForSave, SwapBackAfterSave);
            Prefix(AccessTools.Method(typeof(ScheduleManager), nameof(ScheduleManager.OnSpawn)),
                nameof(ScheduleManager_OnSpawn_Prefix), "ScheduleManager.OnSpawn");

            Postfix(AccessTools.Method(typeof(ManualGenerator), nameof(ManualGenerator.OnWorkTick)),
                nameof(OnWorkTick_Postfix), "ManualGenerator.OnWorkTick");
            Postfix(AccessTools.Method(typeof(ManualGenerator), nameof(ManualGenerator.EnergySim200ms)),
                nameof(EnergySim200ms_Postfix), "ManualGenerator.EnergySim200ms");

            Postfix(AccessTools.Method(typeof(ScheduleScreenEntry), nameof(ScheduleScreenEntry.Setup)),
                nameof(Entry_Setup_Postfix), "ScheduleScreenEntry.Setup");
            Postfix(AccessTools.Method(typeof(ScheduleScreenEntry), nameof(ScheduleScreenEntry.RefreshStatus)),
                nameof(Entry_RefreshStatus_Postfix), "ScheduleScreenEntry.RefreshStatus");
            Prefix(AccessTools.Method(typeof(ScheduleScreenEntry), nameof(ScheduleScreenEntry.PaintBlock)),
                nameof(Entry_PaintBlock_Prefix), "ScheduleScreenEntry.PaintBlock");
            Postfix(AccessTools.Method(typeof(ScheduleBlockButton), nameof(ScheduleBlockButton.SetBlockTypes)),
                nameof(BlockButton_SetBlockTypes_Postfix), "ScheduleBlockButton.SetBlockTypes");
            Postfix(AccessTools.Method(typeof(ScheduleScreen), nameof(ScheduleScreen.OnShow)),
                nameof(ScheduleScreen_OnShow_Postfix), "ScheduleScreen.OnShow");

            ForgetOnSceneLoad(ForgetColony);
        }

        /// <summary>The list of Exercise hours stays in a save that has one, unread, until the shift is offered again.</summary>
        protected override void KeepWhileOff()
        {
            PrefabComponents.KeepOnSaveGame<GymScheduleData>();
        }

        private static void ForgetColony()
        {
            ExerciseStation.All.Clear();
            ExerciseStation.InGym.Clear();
            GymGenerator.Boosted.Clear();
            RoomBonusBuilding.ForgetColony();
            swappedForSave.Clear();
        }

        protected override void OnActiveChanged()
        {
            // The Gym first: the stations read the rooms.
            ModRooms.RefreshEnabled();
            RefreshStations();
        }

        public override void OnOptionsChanged()
        {
            ModRooms.RefreshEnabled();
            RoomBonusBuilding.RefreshOptionBonuses();
            RefreshStations();
        }

        private static void RefreshStations()
        {
            if (!Registered)
            {
                return;
            }
            foreach (ExerciseStation station in ExerciseStation.All)
            {
                try
                {
                    station.Refresh();
                }
                catch (Exception e)
                {
                    Log.WarnOnce("GymSchedule.Refresh", e);
                }
            }
        }

        // ---- Registration (start-up, only when wanted then) -------------------------------------------

        private static void ScheduleBlockTypes_Ctor_Postfix(ScheduleBlockTypes __instance)
        {
            try
            {
                ExerciseBlockType = null;
                if (!wantedAtLoad)
                {
                    return;
                }
                // The Resource constructor adds it to the set.
                ExerciseBlockType = new ScheduleBlockType(BlockTypeId, __instance, ExerciseName, BlockTypeDescription, ExerciseColor);
            }
            catch (Exception e)
            {
                Log.WarnOnce("GymSchedule.BlockType", e);
            }
        }

        private static void ScheduleGroups_Ctor_Postfix(ScheduleGroups __instance)
        {
            try
            {
                ExerciseGroup = null;
                if (!wantedAtLoad || ExerciseBlockType == null)
                {
                    return;
                }
                // After the constructor's "segments add up to 24" check; 0 segments keeps every default schedule as it was.
                // Alarm like Work: the chime sounds when a Duplicant is called from Downtime or Bedtime to Exercise.
                ExerciseGroup = __instance.Add(GroupId, 0, ExerciseName, GroupDescription, ExerciseColor, string.Format(NotificationTooltipFormat, UI.PRE_KEYWORD + ExerciseName + UI.PST_KEYWORD),
                    new List<ScheduleBlockType> { ExerciseBlockType, Db.Get().ScheduleBlockTypes.Work }, alarm: true);
            }
            catch (Exception e)
            {
                Log.WarnOnce("GymSchedule.Group", e);
            }
        }

        private static void ChoreTypes_Ctor_Postfix(ChoreTypes __instance)
        {
            try
            {
                ExerciseChoreType = null;
                if (!wantedAtLoad)
                {
                    return;
                }
                ChoreType relax = __instance.Relax;
                // Like Relax: Recreation chore group (not player-prioritisable), does not interrupt sleep, same rank.
                ExerciseChoreType = new ChoreType(ChoreTypeId, __instance, new[] { "Recreation" }, "", ChoreName, ChoreStatus, ChoreTooltip,
                    new[] { TagManager.Create("Sleep") }, relax.priority, relax.explicitPriority);
                ExerciseChoreType.interruptPriority = relax.interruptPriority;
            }
            catch (Exception e)
            {
                Log.WarnOnce("GymSchedule.ChoreType", e);
            }
        }

        private static void ManualGeneratorConfig_Postfix(GameObject go)
        {
            try
            {
                if (Registered && go != null)
                {
                    go.AddOrGet<ExerciseStation>();
                }
                if (Gym != null && go != null)
                {
                    go.AddOrGet<GymGenerator>();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("GymSchedule.Prefab", e);
            }
        }

        private static void SaveGame_OnPrefabInit_Postfix(SaveGame __instance)
        {
            try
            {
                __instance.gameObject.AddOrGet<GymScheduleData>();
            }
            catch (Exception e)
            {
                Log.WarnOnce("GymSchedule.SaveGame", e);
            }
        }

        // ---- Save safety ------------------------------------------------------------------------------

        /// <summary>Writes Exercise blocks as Work blocks and lists them in GymScheduleData. Whatever the option: the ids are in memory.</summary>
        private static void SwapForSave()
        {
            if (ExerciseGroup == null || ScheduleManager.Instance == null)
            {
                // Not registered: there is no Exercise block, and the saved list is kept for a later session.
                return;
            }
            try
            {
                ScheduleGroup work = Db.Get().ScheduleGroups.Worktime;
                GymScheduleData data = GymScheduleData.Instance;
                data?.Clear();
                List<Schedule> schedules = ScheduleManager.Instance.GetSchedules();
                List<int> swappedHere = new List<int>();
                for (int i = 0; i < schedules.Count; i++)
                {
                    List<ScheduleBlock> blocks = schedules[i].GetBlocks();
                    swappedHere.Clear();
                    for (int j = 0; j < blocks.Count; j++)
                    {
                        ScheduleBlock block = blocks[j];
                        if (block == null || block.GroupId != ExerciseGroup.Id)
                        {
                            continue;
                        }
                        // Listed before it is changed, so the finalizer puts back whatever was changed.
                        swappedForSave.Add(block);
                        block.GroupId = work.Id;
                        block.name = work.Name;
                        swappedHere.Add(j);
                    }
                    if (swappedHere.Count > 0 && data != null)
                    {
                        string row = Row(blocks);
                        foreach (int j in swappedHere)
                        {
                            data.Add(i, schedules[i].name, j, row);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("GymSchedule.SwapForSave", e);
            }
        }

        /// <summary>A schedule's blocks as one string of group ids, to tell whether the row changed since it was saved.</summary>
        private static string Row(List<ScheduleBlock> blocks)
        {
            System.Text.StringBuilder row = new System.Text.StringBuilder(blocks.Count * 9);
            foreach (ScheduleBlock block in blocks)
            {
                row.Append(block?.GroupId).Append(',');
            }
            return row.ToString();
        }

        private static void SwapBackAfterSave()
        {
            try
            {
                for (int i = 0; i < swappedForSave.Count; i++)
                {
                    swappedForSave[i].GroupId = ExerciseGroup.Id;
                    swappedForSave[i].name = ExerciseGroup.Name;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("GymSchedule.SwapBack", e);
            }
            swappedForSave.Clear();
        }

        /// <summary>Turns the saved Work stand-ins back into Exercise blocks, before the game checks and uses the schedules.</summary>
        private static void ScheduleManager_OnSpawn_Prefix(ScheduleManager __instance)
        {
            try
            {
                GymScheduleData data = GymScheduleData.Instance;
                if (ExerciseGroup == null || data == null || data.Count == 0)
                {
                    return;
                }
                string workId = Db.Get().ScheduleGroups.Worktime.Id;
                List<Schedule> schedules = __instance.GetSchedules();
                string[] rows = new string[schedules.Count];
                for (int k = 0; k < data.Count; k++)
                {
                    data.Get(k, out int s, out string name, out int b, out string row);
                    if (s < 0 || s >= schedules.Count || schedules[s].name != name)
                    {
                        continue;
                    }
                    List<ScheduleBlock> blocks = schedules[s].GetBlocks();
                    // The row must be as saved: a block repainted while the option was off may be back on Work.
                    if (row != null && row != (rows[s] ?? (rows[s] = Row(blocks))))
                    {
                        continue;
                    }
                    // Only a block still on Work: anything else was repainted while the mod or option was off.
                    if (b >= 0 && b < blocks.Count && blocks[b] != null && blocks[b].GroupId == workId)
                    {
                        blocks[b].GroupId = ExerciseGroup.Id;
                        blocks[b].name = ExerciseGroup.Name;
                    }
                }
                data.Clear();
            }
            catch (Exception e)
            {
                Log.WarnOnce("GymSchedule.Restore", e);
            }
        }

        // ---- The wheel ---------------------------------------------------------------------------------

        /// <summary>
        /// The Gym's Athletics bonus; and the game ends a run once the batteries are full, while an Exercise run lasts
        /// until the shift ends.
        /// </summary>
        private static void OnWorkTick_Postfix(ManualGenerator __instance, WorkerBase worker, float dt, ref bool __result)
        {
            if (ExerciseStation.InGym.Count == 0 && GymGenerator.Boosted.Count == 0)
            {
                return;
            }
            try
            {
                AddGymExperience(__instance, worker, dt);
                if (ExerciseStation.InGym.TryGetValue(__instance, out ExerciseStation station)
                    && station.IsExercising(worker, out bool keepGoing))
                {
                    __result = !keepGoing;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("GymSchedule.WorkTick", e);
            }
        }

        private static void EnergySim200ms_Postfix(ManualGenerator __instance)
        {
            if (ExerciseStation.InGym.Count == 0 || !instance.Active)
            {
                return;
            }
            try
            {
                if (__instance.chore != null && ExerciseStation.InGym.TryGetValue(__instance, out ExerciseStation station))
                {
                    station.TagVanillaChore(__instance.chore);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("GymSchedule.EnergySim", e);
            }
        }

        // ---- Schedule screen -------------------------------------------------------------------------

        /// <summary>A fifth paint button, a copy of Work's, placed right after it.</summary>
        private static void Entry_Setup_Postfix(ScheduleScreenEntry __instance)
        {
            try
            {
                if (!Registered || __instance.PaintButtonWorktime == null)
                {
                    return;
                }
                GameObject template = __instance.PaintButtonWorktime;
                Transform parent = template.transform.parent;
                if (parent == null || parent.Find(PaintButtonName) != null)
                {
                    return;
                }
                GameObject button = Util.KInstantiateUI(template, parent.gameObject, force_active: true);
                button.name = PaintButtonName;
                button.transform.SetSiblingIndex(template.transform.GetSiblingIndex() + 1);
                HierarchyReferences refs = button.GetComponent<HierarchyReferences>();
                LocText label = refs != null ? refs.GetReference<LocText>("Label") : null;
                if (label != null)
                {
                    // A localisation key would put "Work" back when the text is re-enabled.
                    label.key = string.Empty;
                }
                __instance.ConfigPaintButton(button, ExerciseGroup, PaintIcon());
                ToolTip tip = button.GetComponent<ToolTip>();
                if (tip == null)
                {
                    tip = button.AddComponent<ToolTip>();
                }
                tip.UseFixedStringKey = false;
                tip.SizingSetting = ToolTip.ToolTipSizeSetting.MaxWidthWrapContent;
                tip.WrapWidth = 360f;
                tip.OnToolTip = PaintButtonTooltip;
                __instance.RefreshPaintButtons();
                button.SetActive(Offered());
            }
            catch (Exception e)
            {
                Log.WarnOnce("GymSchedule.PaintButton", e);
            }
        }

        /// <summary>The Athletics attribute's colour icon (as on bonus events); the Manual Generator if it is missing.</summary>
        private static Sprite PaintIcon()
        {
            string name = Db.Get().Attributes.Athletics.uiFullColourSprite;
            Sprite sprite = string.IsNullOrEmpty(name) ? null : Assets.GetSprite(name);
            if (sprite == null)
            {
                sprite = Def.GetUISprite(Assets.GetPrefab(ManualGeneratorConfig.ID)).first;
            }
            return sprite;
        }

        private static string PaintButtonTooltip()
        {
            string text = string.Format(UI.SCHEDULEGROUPS.TOOLTIP_FORMAT, ExerciseName, GroupDescription);
            int generators = ExerciseStation.InGym.Count;
            return text + "\n\n" + (generators == 0 ? NoGymLine : string.Format(GymCountLine, generators));
        }

        /// <summary>The game would list "No Exercise shifts allotted" as a scheduling issue on every schedule without one.</summary>
        private static void Entry_RefreshStatus_Postfix(ScheduleScreenEntry __instance)
        {
            try
            {
                if (ExerciseBlockType == null || __instance.noteEntryRight == null
                    || !__instance.blockTypeCounts.TryGetValue(ExerciseBlockType.Id, out int count) || count > 0)
                {
                    return;
                }
                ToolTip tip = __instance.noteEntryRight.GetComponent<ToolTip>();
                if (tip == null)
                {
                    return;
                }
                tip.ClearMultiStringTooltip();
                int missing = 0;
                foreach (KeyValuePair<string, int> pair in __instance.blockTypeCounts)
                {
                    if (pair.Value == 0 && pair.Key != ExerciseBlockType.Id)
                    {
                        missing++;
                        tip.AddMultiStringTooltip(string.Format(UI.SCHEDULEGROUPS.NOTIME, Db.Get().ScheduleBlockTypes.Get(pair.Key).Name), null);
                    }
                }
                __instance.noteEntryRight.text = missing > 0 ? string.Format(UI.SCHEDULEGROUPS.MISSINGBLOCKS, missing) : "";
            }
            catch (Exception e)
            {
                Log.WarnOnce("GymSchedule.Status", e);
            }
        }

        /// <summary>No painting with Exercise while it is not offered (a button left selected from before).</summary>
        private static bool Entry_PaintBlock_Prefix(ref bool __result)
        {
            try
            {
                if (ExerciseGroup != null && ScheduleScreen.Instance != null
                    && ScheduleScreen.Instance.SelectedPaint == ExerciseGroup.Id && !Offered())
                {
                    __result = false;
                    return false;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("GymSchedule.Paint", e);
            }
            return true;
        }

        /// <summary>The game's block tooltip is the shift's name only; an Exercise block also says what it does.</summary>
        private static void BlockButton_SetBlockTypes_Postfix(ScheduleBlockButton __instance, List<ScheduleBlockType> blockTypes)
        {
            try
            {
                if (ExerciseBlockType == null || blockTypes == null || !blockTypes.Contains(ExerciseBlockType) || __instance.toolTip == null)
                {
                    return;
                }
                blocksDrawnOffered = Offered();
                string body = blocksDrawnOffered ? GroupDescription : OffLine;
                __instance.toolTip.SetSimpleTooltip(string.Format(UI.SCHEDULEGROUPS.TOOLTIP_FORMAT, ExerciseName, body));
            }
            catch (Exception e)
            {
                Log.WarnOnce("GymSchedule.BlockTooltip", e);
            }
        }

        /// <summary>Shows or hides the Exercise buttons and redraws the blocks when the screen opens, after an option change.</summary>
        private static void ScheduleScreen_OnShow_Postfix(ScheduleScreen __instance, bool show)
        {
            try
            {
                if (!show || ExerciseGroup == null || __instance.scheduleEntries == null)
                {
                    return;
                }
                bool offered = Offered();
                // Blocks are redrawn on every schedule change, the buttons only here: the two can be out of step.
                bool redraw = blocksDrawnOffered != offered;
                foreach (ScheduleScreenEntry entry in __instance.scheduleEntries)
                {
                    if (entry == null)
                    {
                        continue;
                    }
                    if (entry.paintButtons.TryGetValue(ExerciseGroup.Id, out GameObject button) && button != null && button.activeSelf != offered)
                    {
                        button.SetActive(offered);
                    }
                    if (redraw)
                    {
                        entry.OnScheduleChanged(entry.schedule);
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("GymSchedule.ScreenShow", e);
            }
        }
    }
}
