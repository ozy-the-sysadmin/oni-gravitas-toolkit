using System;
using System.Collections.Generic;
using Database;
using Klei.AI;
using GravitasToolkit.Core;
using STRINGS;
using UnityEngine;
using T = GravitasToolkit.Features.AchievementTrackerText;

namespace GravitasToolkit.Features
{
    internal enum AchievementState
    {
        InProgress,
        Earned,
        Failed,
        Unavailable,
    }

    /// <summary>One line of an achievement's progress: a requirement, or a detail under one.</summary>
    internal sealed class ProgressLine
    {
        public const int StatusNone = 0;
        public const int StatusDone = 1;
        public const int StatusFailed = 2;

        public int Status;
        public string Text;
        /// <summary>The text in a list laid out in columns, where the requirement above already says what it is (a critter's name), or null.</summary>
        public string Short;
        public bool HasNumbers;
        public float Current;
        public float Target;
        /// <summary>A line under a requirement (one critter, one Duplicant, one generator): never the HUD line.</summary>
        public bool Detail;
        /// <summary>A condition to keep rather than a goal to reach ("before cycle 100", "no farm plots"): not counted as progress.</summary>
        public bool Constraint;
        public bool Deadline;
        public int CyclesLeft;

        public float Fraction
        {
            get
            {
                if (Status == StatusDone)
                {
                    return 1f;
                }
                return HasNumbers && Target > 0f ? Mathf.Clamp01(Current / Target) : 0f;
            }
        }

        public void Reset()
        {
            Status = StatusNone;
            Text = string.Empty;
            Short = null;
            HasNumbers = false;
            Current = 0f;
            Target = 0f;
            Detail = false;
            Constraint = false;
            Deadline = false;
            CyclesLeft = 0;
        }
    }

    /// <summary>What the tracker shows about one achievement. Recomputed while in progress; frozen once settled.</summary>
    internal sealed class AchievementInfo
    {
        public readonly ColonyAchievement Achievement;
        public readonly int DbIndex;
        public readonly Sprite Icon;
        public AchievementState State;
        public string UnavailableReason;
        public float Fraction;
        public readonly List<ProgressLine> Lines = new List<ProgressLine>();
        public int LineCount;
        /// <summary>Bumped whenever the lines are recomputed, so the UI redraws only what changed.</summary>
        public int Version;
        internal bool Settled;
        internal bool AvailabilityChecked;
        internal int Stamp = -1;

        public AchievementInfo(ColonyAchievement achievement, int dbIndex)
        {
            Achievement = achievement;
            DbIndex = dbIndex;
            Icon = AchievementProgress.IconFor(achievement);
        }

        public string Id => Achievement.Id;

        public ProgressLine Line(int index) => Lines[index];

        internal ProgressLine NextLine()
        {
            if (LineCount == Lines.Count)
            {
                Lines.Add(new ProgressLine());
            }
            ProgressLine line = Lines[LineCount++];
            line.Reset();
            return line;
        }

        /// <summary>The line the HUD shows: for a failed achievement the failing requirement, otherwise the least advanced goal.</summary>
        public ProgressLine MainLine()
        {
            ProgressLine best = null;
            for (int i = 0; i < LineCount; i++)
            {
                ProgressLine line = Lines[i];
                if (line.Detail)
                {
                    continue;
                }
                if (State == AchievementState.Failed)
                {
                    if (line.Status == ProgressLine.StatusFailed)
                    {
                        return line;
                    }
                    continue;
                }
                if (line.Status != ProgressLine.StatusNone || line.Deadline)
                {
                    continue;
                }
                if (best == null
                    || (line.HasNumbers && !best.HasNumbers)
                    || (line.HasNumbers == best.HasNumbers && line.Fraction < best.Fraction))
                {
                    best = line;
                }
            }
            if (best == null && State != AchievementState.Failed && LineCount > 0)
            {
                best = Lines[0];
            }
            return best;
        }

        /// <summary>The deadline still running, if any ("Cycles remaining" of an eat-by-cycle-100 achievement).</summary>
        public ProgressLine DeadlineLine()
        {
            for (int i = 0; i < LineCount; i++)
            {
                if (Lines[i].Deadline && Lines[i].Status != ProgressLine.StatusFailed)
                {
                    return Lines[i];
                }
            }
            return null;
        }
    }

    /// <summary>
    /// Reads the colony's achievement progress for display, without changing it.
    ///
    /// Earned and failed come only from the game's own record (<see cref="ColonyAchievementStatus"/>), which the
    /// game's tracker keeps up to date one achievement per frame. Requirement texts come from the requirement's
    /// own GetProgress, as the game's colony summary shows them. Requirement.Success() is called only for
    /// achievements with several requirements, to tick the ones already met, as the game's summary does; all such
    /// requirements are cheap. For a single requirement the achievement's own status says whether it is met, so
    /// the costly checks (revealed map, buildings outside the start biome, automation) never run here; their
    /// GetProgress reads values the tracker cached. Nothing here calls UpdateAchievement or
    /// ColonyAchievementTracker.IsAchievementUnlocked (which updates).
    /// </summary>
    internal static class AchievementProgress
    {
        private static readonly List<AchievementInfo> all = new List<AchievementInfo>();
        private static readonly Dictionary<string, AchievementInfo> byId = new Dictionary<string, AchievementInfo>();
        private static ColonyAchievementTracker builtFor;
        private static int stamp;

        // The sprites of the game's own colony summary requirement lines.
        private static bool spritesLooked;
        private static Sprite successSprite;
        private static Sprite failureSprite;

        public static Sprite SuccessSprite
        {
            get
            {
                LookUpSprites();
                return successSprite;
            }
        }

        public static Sprite FailureSprite
        {
            get
            {
                LookUpSprites();
                return failureSprite;
            }
        }

        public static ColonyAchievementTracker Tracker
        {
            get
            {
                SaveGame save = SaveGame.Instance;
                return save != null ? save.ColonyAchievementTracker : null;
            }
        }

        /// <summary>Forgets everything: a new colony was loaded.</summary>
        public static void Reset()
        {
            all.Clear();
            byId.Clear();
            builtFor = null;
        }

        /// <summary>Starts a refresh pass: each achievement is recomputed at most once per pass.</summary>
        public static void BeginPass()
        {
            stamp++;
        }

        public static List<AchievementInfo> All()
        {
            EnsureBuilt();
            return all;
        }

        public static AchievementInfo Get(string id)
        {
            EnsureBuilt();
            return id != null && byId.TryGetValue(id, out AchievementInfo info) ? info : null;
        }

        private static void EnsureBuilt()
        {
            ColonyAchievementTracker tracker = Tracker;
            if (tracker == null)
            {
                Reset();
                return;
            }
            if (builtFor == tracker && all.Count > 0)
            {
                return;
            }
            Reset();
            builtFor = tracker;
            List<ColonyAchievement> resources = Db.Get().ColonyAchievements.resources;
            for (int i = 0; i < resources.Count; i++)
            {
                ColonyAchievement achievement = resources[i];
                if (achievement == null || byId.ContainsKey(achievement.Id))
                {
                    continue;
                }
                AchievementInfo info = new AchievementInfo(achievement, i);
                all.Add(info);
                byId.Add(achievement.Id, info);
            }
        }

        /// <summary>The game's reason platform achievements cannot unlock in this colony, or null (same test as the colony summary).</summary>
        public static string PlatformBlockReason()
        {
            if (SaveGame.Instance == null || Game.Instance == null)
            {
                return null;
            }
            if (SaveGame.Instance.sandboxEnabled)
            {
                return T.ReasonSandbox;
            }
            if (Game.Instance.debugWasUsed)
            {
                return T.ReasonDebug;
            }
            if (DebugHandler.InstantBuildMode)
            {
                return T.ReasonInstantBuild;
            }
            return null;
        }

        internal static Sprite IconFor(ColonyAchievement achievement)
        {
            // The colony summary's own choice: the icon, else a sprite named like the achievement, else a tick.
            Sprite sprite = string.IsNullOrEmpty(achievement.icon) ? null : Assets.GetSprite(achievement.icon);
            if (sprite == null)
            {
                sprite = Assets.GetSprite(achievement.Name);
            }
            if (sprite == null)
            {
                sprite = Assets.GetSprite("check");
            }
            return sprite;
        }

        private static void LookUpSprites()
        {
            if (spritesLooked)
            {
                return;
            }
            spritesLooked = true;
            try
            {
                ScreenPrefabs prefabs = ScreenPrefabs.Instance;
                RetiredColonyInfoScreen screen = prefabs != null ? prefabs.RetiredColonyInfoScreen : null;
                GameObject widgetPrefab = screen != null ? screen.achievementsPrefab : null;
                AchievementWidget widget = widgetPrefab != null ? widgetPrefab.GetComponent<AchievementWidget>() : null;
                if (widget != null)
                {
                    successSprite = widget.statusSuccessIcon;
                    failureSprite = widget.statusFailureIcon;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("AchievementTracker.Sprites", e);
            }
            if (successSprite == null)
            {
                successSprite = Assets.GetSprite("check");
            }
            if (failureSprite == null)
            {
                failureSprite = Assets.GetSprite("icon_action_cancel");
            }
        }

        // ---- Evaluation ----------------------------------------------------------------------------

        /// <summary>Brings one achievement up to date, at most once per pass; settled achievements are computed once.</summary>
        public static void Update(AchievementInfo info)
        {
            if (info.Stamp == stamp)
            {
                return;
            }
            info.Stamp = stamp;
            ColonyAchievementTracker tracker = Tracker;
            if (tracker == null)
            {
                return;
            }
            if (!info.AvailabilityChecked)
            {
                info.AvailabilityChecked = true;
                info.UnavailableReason = Availability(info.Achievement);
            }
            ColonyAchievementStatus status = null;
            string reason = info.UnavailableReason;
            if (reason == null && (!tracker.achievements.TryGetValue(info.Id, out status) || status == null))
            {
                reason = T.UnavailableUntracked;
            }
            AchievementState state;
            if (reason != null)
            {
                state = AchievementState.Unavailable;
            }
            else if (status.success)
            {
                state = AchievementState.Earned;
            }
            else if (status.failed)
            {
                state = AchievementState.Failed;
            }
            else
            {
                state = AchievementState.InProgress;
            }
            if (info.Settled && state == info.State)
            {
                return;
            }
            info.State = state;
            info.LineCount = 0;
            if (state != AchievementState.Unavailable)
            {
                BuildLines(info, tracker, state);
            }
            info.Fraction = state == AchievementState.Earned ? 1f : ComputeFraction(info);
            info.Settled = state != AchievementState.InProgress;
            info.Version++;
        }

        /// <summary>Why this colony cannot earn it at all, as the colony summary decides what to list; null if it can.</summary>
        private static string Availability(ColonyAchievement achievement)
        {
            if (achievement.Disabled)
            {
                return T.UnavailableDisabled;
            }
            if (!DlcManager.IsCorrectDlcSubscribed(achievement) || !Game.IsCorrectDlcActiveForCurrentSave(achievement))
            {
                string dlc = achievement.dlcIdFrom;
                if (!DlcManager.IsDlcId(dlc) && achievement.requiredDlcIds != null && achievement.requiredDlcIds.Length > 0)
                {
                    dlc = achievement.requiredDlcIds[0];
                }
                return DlcManager.IsDlcId(dlc)
                    ? string.Format(T.UnavailableDlcFormat, DlcManager.GetDlcTitleNoFormatting(dlc))
                    : T.UnavailableContent;
            }
            if (!achievement.IsValidForSave())
            {
                return T.UnavailableCluster;
            }
            return null;
        }

        private static float ComputeFraction(AchievementInfo info)
        {
            float sum = 0f;
            int count = 0;
            for (int i = 0; i < info.LineCount; i++)
            {
                ProgressLine line = info.Lines[i];
                if (line.Detail || line.Constraint || line.Deadline)
                {
                    continue;
                }
                sum += line.Fraction;
                count++;
            }
            return count > 0 ? sum / count : 0f;
        }

        private static void BuildLines(AchievementInfo info, ColonyAchievementTracker tracker, AchievementState state)
        {
            List<ColonyAchievementRequirement> requirements = info.Achievement.requirementChecklist;
            if (requirements == null)
            {
                return;
            }
            bool earned = state == AchievementState.Earned;
            // A single requirement is met exactly when the achievement is: no need to run its check.
            bool evaluate = !earned && requirements.Count > 1;
            foreach (ColonyAchievementRequirement requirement in requirements)
            {
                if (requirement == null)
                {
                    continue;
                }
                int start = info.LineCount;
                try
                {
                    AddRequirement(info, tracker, requirement, earned, evaluate);
                }
                catch (Exception e)
                {
                    Log.WarnOnce("AchievementTracker.Requirement." + requirement.GetType().Name, e);
                    info.LineCount = start;
                    ProgressLine line = info.NextLine();
                    line.Text = FallbackText(info, requirement);
                    line.Status = earned ? ProgressLine.StatusDone : ProgressLine.StatusNone;
                }
            }
        }

        private static void AddRequirement(AchievementInfo info, ColonyAchievementTracker tracker, ColonyAchievementRequirement requirement,
            bool earned, bool evaluate)
        {
            bool done = earned || (evaluate && requirement.Success());
            bool failed = !earned && requirement.Fail();
            int status = failed ? ProgressLine.StatusFailed : done ? ProgressLine.StatusDone : ProgressLine.StatusNone;

            // The colony summary draws these requirements itself; their GetProgress is empty or too vague.
            switch (requirement)
            {
                case CritterTypesWithTraits critters:
                    AddCritters(info, critters, earned, status);
                    return;
                case DupesCompleteChoreInExoSuitForCycles exosuits:
                    AddExosuits(info, tracker, exosuits, done, status);
                    return;
                case DupesVsSolidTransferArmFetch arms:
                    AddArms(info, tracker, arms, done, status);
                    return;
                case ProduceXEngeryWithoutUsingYList energy:
                    AddEnergy(info, energy, done);
                    return;
                case MinimumMorale morale:
                    AddMorale(info, morale, done, status);
                    return;
                case SurviveARocketWithMinimumMorale rocket:
                    AddRocket(info, tracker, rocket, done, status);
                    return;
            }

            ProgressLine line = info.NextLine();
            line.Status = status;
            line.Text = Clean(requirement.GetProgress(done));
            if (requirement is CoolBuildingToXKelvin && BuildingComplete.MinKelvinSeen > 1000000f)
            {
                // Nothing measured yet: the game would print float.MaxValue.
                line.Text = T.ColdestNone;
            }
            if (string.IsNullOrEmpty(line.Text))
            {
                line.Text = FallbackText(info, requirement);
            }
            line.Constraint = requirement is BeforeCycleNumber || requirement is NoFarmables || requirement is NoDuplicantsCanDie;
            if (requirement is BeforeCycleNumber before)
            {
                line.Deadline = true;
                line.CyclesLeft = Mathf.Max(before.cycleNumber - GameClock.Instance.GetCycle(), 0);
                return;
            }
            if (TryGetNumbers(requirement, tracker, out float current, out float target) && target > 0f)
            {
                line.HasNumbers = true;
                line.Current = done ? target : current;
                line.Target = target;
            }
        }

        private static string FallbackText(AchievementInfo info, ColonyAchievementRequirement requirement)
        {
            try
            {
                if (requirement is VictoryColonyAchievementRequirement victory)
                {
                    string name = victory.Name();
                    if (!string.IsNullOrEmpty(name))
                    {
                        return Clean(name);
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("AchievementTracker.Name." + requirement.GetType().Name, e);
            }
            return Clean(info.Achievement.description);
        }

        private static string Clean(string text)
        {
            return string.IsNullOrEmpty(text) ? string.Empty : text.Trim();
        }

        private static void AddCritters(AchievementInfo info, CritterTypesWithTraits critters, bool earned, int status)
        {
            // critterTypesToCheck is refreshed by the game's own Success() pass (UpdateSavedState).
            ProgressLine main = info.NextLine();
            main.Status = status;
            int tamed = 0;
            int total = 0;
            foreach (KeyValuePair<Tag, bool> pair in critters.critterTypesToCheck)
            {
                total++;
                bool done = earned || pair.Value;
                if (done)
                {
                    tamed++;
                }
                ProgressLine line = info.NextLine();
                line.Detail = true;
                line.Status = done ? ProgressLine.StatusDone : ProgressLine.StatusNone;
                string name = GameTagExtensions.ProperName(pair.Key.Name);
                line.Text = string.Format(COLONY_ACHIEVEMENTS.MISC_REQUIREMENTS.STATUS.TAME_A_CRITTER, name);
                line.Short = name;
            }
            int needed = critters.allRequired ? total : Math.Min(1, total);
            tamed = Math.Min(tamed, needed);
            main.Text = string.Format(T.CrittersTamedFormat, tamed, needed);
            main.HasNumbers = needed > 0;
            main.Current = tamed;
            main.Target = needed;
        }

        private static void AddExosuits(AchievementInfo info, ColonyAchievementTracker tracker, DupesCompleteChoreInExoSuitForCycles exosuits,
            bool done, int status)
        {
            ProgressLine main = info.NextLine();
            main.Status = status;
            int streak = done ? exosuits.numCycles : exosuits.currentCycleStreak;
            main.Text = string.Format(COLONY_ACHIEVEMENTS.MISC_REQUIREMENTS.STATUS.EXOSUIT_CYCLES, streak, exosuits.numCycles);
            main.HasNumbers = exosuits.numCycles > 0;
            main.Current = streak;
            main.Target = exosuits.numCycles;
            if (done)
            {
                return;
            }
            int live = Components.LiveMinionIdentities.Count;
            int suited = exosuits.GetNumberOfDupesForCycle(GameClock.Instance.GetCycle());
            ProgressLine today = info.NextLine();
            today.Detail = true;
            if (suited >= live)
            {
                suited = live;
                today.Status = ProgressLine.StatusDone;
            }
            today.Text = string.Format(COLONY_ACHIEVEMENTS.MISC_REQUIREMENTS.STATUS.EXOSUIT_THIS_CYCLE, suited, live);
            today.HasNumbers = live > 0;
            today.Current = suited;
            today.Target = live;
        }

        private static void AddArms(AchievementInfo info, ColonyAchievementTracker tracker, DupesVsSolidTransferArmFetch arms, bool done, int status)
        {
            ProgressLine main = info.NextLine();
            main.Status = status;
            int cycles = done ? arms.numCycles : arms.currentCycleCount;
            main.Text = string.Format(COLONY_ACHIEVEMENTS.MISC_REQUIREMENTS.STATUS.ARM_PERFORMANCE, cycles, arms.numCycles);
            main.HasNumbers = arms.numCycles > 0;
            main.Current = cycles;
            main.Target = arms.numCycles;
            if (done)
            {
                return;
            }
            int cycle = GameClock.Instance.GetCycle();
            tracker.fetchDupeChoreDeliveries.TryGetValue(cycle, out int byDuplicants);
            tracker.fetchAutomatedChoreDeliveries.TryGetValue(cycle, out int bySweepers);
            ProgressLine today = info.NextLine();
            today.Detail = true;
            today.Status = byDuplicants < bySweepers * arms.percentage ? ProgressLine.StatusDone : ProgressLine.StatusNone;
            today.Text = string.Format(COLONY_ACHIEVEMENTS.MISC_REQUIREMENTS.STATUS.ARM_VS_DUPE_FETCHES, "SolidTransferArm", bySweepers, byDuplicants);
        }

        private static void AddEnergy(AchievementInfo info, ProduceXEngeryWithoutUsingYList energy, bool done)
        {
            ProgressLine main = info.NextLine();
            main.Status = done ? ProgressLine.StatusDone : ProgressLine.StatusNone;
            float produced = energy.GetProductionAmount(done);
            float needed = energy.amountToProduce * 1000f;
            main.Text = string.Format(COLONY_ACHIEVEMENTS.MISC_REQUIREMENTS.STATUS.GENERATE_POWER,
                GameUtil.GetFormattedRoundedJoules(produced), GameUtil.GetFormattedRoundedJoules(needed));
            main.HasNumbers = needed > 0f;
            main.Current = produced;
            main.Target = needed;
            Dictionary<Tag, float> used = Game.Instance.savedInfo.powerCreatedbyGeneratorType;
            foreach (Tag generator in energy.disallowedBuildings)
            {
                BuildingDef def = Assets.GetBuildingDef(generator.Name);
                if (def == null)
                {
                    continue;
                }
                ProgressLine line = info.NextLine();
                line.Detail = true;
                line.Constraint = true;
                line.Status = used != null && used.ContainsKey(generator) ? ProgressLine.StatusFailed : ProgressLine.StatusDone;
                line.Text = string.Format(COLONY_ACHIEVEMENTS.MISC_REQUIREMENTS.STATUS.NO_BUILDING, def.Name);
            }
        }

        private static void AddMorale(AchievementInfo info, MinimumMorale morale, bool done, int status)
        {
            ProgressLine main = info.NextLine();
            main.Status = status;
            main.Text = Clean(morale.Description());
            if (done)
            {
                return;
            }
            int meeting = 0;
            int total = 0;
            Klei.AI.Attribute qualityOfLife = Db.Get().Attributes.QualityOfLife;
            foreach (MinionAssignablesProxy proxy in Components.MinionAssignablesProxy)
            {
                GameObject target = proxy != null ? proxy.GetTargetGameObject() : null;
                if (target == null || target.HasTag(GameTags.Dead))
                {
                    continue;
                }
                MinionModifiers modifiers = target.GetComponent<MinionModifiers>();
                AttributeInstance value = modifiers != null ? qualityOfLife.Lookup(modifiers) : null;
                if (value == null)
                {
                    continue;
                }
                total++;
                if (value.GetTotalValue() >= morale.minimumMorale)
                {
                    meeting++;
                    continue;
                }
                // Only those below the mark: they are what the player has to fix.
                ProgressLine line = info.NextLine();
                line.Detail = true;
                line.Text = string.Format(COLONY_ACHIEVEMENTS.MISC_REQUIREMENTS.STATUS.MORALE, target.GetProperName(), value.GetTotalDisplayValue());
            }
            main.Text = string.Format(T.MoraleCountFormat, main.Text, meeting, total);
            main.HasNumbers = total > 0;
            main.Current = meeting;
            main.Target = total;
        }

        private static void AddRocket(AchievementInfo info, ColonyAchievementTracker tracker, SurviveARocketWithMinimumMorale rocket, bool done, int status)
        {
            ProgressLine main = info.NextLine();
            main.Status = status;
            if (done)
            {
                main.Text = Clean(rocket.GetProgress(true));
                return;
            }
            int best = -1;
            int bestValue = 0;
            foreach (KeyValuePair<int, int> pair in tracker.cyclesRocketDupeMoraleAboveRequirement)
            {
                if (pair.Value > bestValue || best < 0)
                {
                    if (ClusterManager.Instance.GetWorld(pair.Key) != null)
                    {
                        best = pair.Key;
                        bestValue = pair.Value;
                    }
                }
            }
            main.HasNumbers = rocket.numberOfCycles > 0;
            main.Current = bestValue;
            main.Target = rocket.numberOfCycles;
            if (best < 0)
            {
                main.Text = string.Format(T.RocketNoneFormat, rocket.minimumMorale, rocket.numberOfCycles);
                return;
            }
            main.Text = string.Format(COLONY_ACHIEVEMENTS.MISC_REQUIREMENTS.STATUS.SURVIVE_SPACE, rocket.minimumMorale, bestValue, rocket.numberOfCycles,
                ClusterManager.Instance.GetWorld(best).GetProperName());
            foreach (KeyValuePair<int, int> pair in tracker.cyclesRocketDupeMoraleAboveRequirement)
            {
                WorldContainer world = pair.Key != best ? ClusterManager.Instance.GetWorld(pair.Key) : null;
                if (world == null)
                {
                    continue;
                }
                ProgressLine line = info.NextLine();
                line.Detail = true;
                line.Text = string.Format(COLONY_ACHIEVEMENTS.MISC_REQUIREMENTS.STATUS.SURVIVE_SPACE, rocket.minimumMorale, pair.Value, rocket.numberOfCycles,
                    world.GetProperName());
                line.HasNumbers = rocket.numberOfCycles > 0;
                line.Current = pair.Value;
                line.Target = rocket.numberOfCycles;
            }
        }

        /// <summary>
        /// The numbers behind a requirement's progress text, read from the same data its GetProgress reads, for the
        /// bar and the sort. False for requirements without a count.
        /// </summary>
        private static bool TryGetNumbers(ColonyAchievementRequirement requirement, ColonyAchievementTracker tracker, out float current, out float target)
        {
            current = 0f;
            target = 0f;
            switch (requirement)
            {
                case CycleNumber cycle:
                    current = GameClock.Instance.GetCycle() + 1;
                    target = cycle.cycleNumber;
                    return true;
                case FractionalCycleNumber fractional:
                    current = GameClock.Instance.GetCycle() + GameClock.Instance.GetCurrentCycleAsPercentage();
                    target = fractional.fractionalCycleNumber;
                    return true;
                case NumberOfDupes dupes:
                    current = Components.LiveMinionIdentities.Count;
                    target = dupes.numDupes;
                    return true;
                case BuildNRoomTypes rooms:
                    current = CountRooms(rooms.roomType);
                    target = rooms.numToCreate;
                    return true;
                case EquipNDupes equip:
                    current = CountEquipped(equip.equipmentSlot);
                    target = equip.numToEquip;
                    return true;
                case EatXCalories calories:
                    current = RationTracker.Get().GetAmountConsumed() / 1000f;
                    target = calories.numCalories;
                    return true;
                case EatXCaloriesFromY fromFood:
                    current = RationTracker.Get().GetAmountConsumedForIDs(fromFood.fromFoodType) / 1000f;
                    target = fromFood.numCalories;
                    return true;
                case TravelXUsingTransitTubes tubes:
                    current = TubeDistance(tubes.navType);
                    target = tubes.distanceToTravel;
                    return true;
                case VentXKG vent:
                    current = VentedMass(vent.element);
                    target = vent.kilogramsToVent;
                    return true;
                case CreaturePoopKGProduction poop:
                    Game.Instance.savedInfo.creaturePoopAmount.TryGetValue(poop.poopElement, out current);
                    target = poop.amountToPoop;
                    return true;
                case ResearchComplete _:
                    foreach (Tech tech in Db.Get().Techs.resources)
                    {
                        target++;
                        if (tech.IsComplete())
                        {
                            current++;
                        }
                    }
                    return true;
                case RevealAsteriod reveal:
                    // Cached by the game's tracker when it last ran the check.
                    current = reveal.amountRevealed;
                    target = reveal.percentToReveal;
                    return true;
                case TuneUpGenerator tuneUp:
                    // Cached by the game's tracker when it last ran the check.
                    current = tuneUp.choresCompleted;
                    target = tuneUp.numChoreseToComplete;
                    return true;
                case HarvestAmountFromSpacePOI harvest:
                    current = tracker.totalMaterialsHarvestFromPOI;
                    target = harvest.amountToHarvest;
                    return true;
                case RadBoltTravelDistance radbolts:
                    current = tracker.radBoltTravelDistance;
                    target = radbolts.travelDistance;
                    return true;
                case RunReactorForXDays reactor:
                    foreach (Reactor item in Components.NuclearReactors.Items)
                    {
                        if (item != null && item.numCyclesRunning > current)
                        {
                            current = item.numCyclesRunning;
                        }
                    }
                    target = reactor.numCycles;
                    return true;
                case LandOnAllWorlds _:
                    foreach (WorldContainer world in ClusterManager.Instance.WorldContainers)
                    {
                        if (world.IsModuleInterior)
                        {
                            continue;
                        }
                        target++;
                        if (world.IsDupeVisited || world.IsRoverVisted)
                        {
                            current++;
                        }
                    }
                    return true;
                case CollectedArtifacts _:
                    if (ArtifactSelector.Instance == null)
                    {
                        return false;
                    }
                    current = ArtifactSelector.Instance.AnalyzedArtifactCount;
                    target = CollectedArtifacts.REQUIRED_ARTIFACT_COUNT;
                    return true;
                case CollectedSpaceArtifacts _:
                    if (ArtifactSelector.Instance == null)
                    {
                        return false;
                    }
                    current = ArtifactSelector.Instance.AnalyzedSpaceArtifactCount;
                    target = CollectedSpaceArtifacts.REQUIRED_ARTIFACT_COUNT;
                    return true;
                case EstablishColonies colonies:
                    current = colonies.GetColonyCount();
                    target = EstablishColonies.BASE_COUNT;
                    return true;
                case AtLeastOneBuildingForEachDupe beds:
                    if (beds.validBuildingTypes.Contains("FlushToilet"))
                    {
                        // The toilet half is one-or-none.
                        return false;
                    }
                    foreach (IBasicBuilding building in Components.BasicBuildings.Items)
                    {
                        KPrefabID id = building.transform.GetComponent<KPrefabID>();
                        if (id != null && beds.validBuildingTypes.Contains(id.PrefabTag))
                        {
                            current++;
                        }
                    }
                    target = Components.LiveMinionIdentities.Count;
                    return true;
                case SurvivedPrehistoricAsteroidImpact survived:
                    if (tracker.largeImpactorLandedCycle >= 0)
                    {
                        current = Mathf.Clamp(GameClock.Instance.GetCycle() - tracker.largeImpactorLandedCycle, 0, survived.requiredCyclesAfterImpact);
                    }
                    target = survived.requiredCyclesAfterImpact;
                    return true;
                case DefeatPrehistoricAsteroid _:
                    return ImpactorDamage(out current, out target);
            }
            return false;
        }

        private static int CountRooms(RoomType type)
        {
            int count = 0;
            foreach (Room room in Game.Instance.roomProber.rooms)
            {
                if (room.roomType == type)
                {
                    count++;
                }
            }
            return count;
        }

        private static int CountEquipped(AssignableSlot slot)
        {
            int count = 0;
            foreach (MinionIdentity minion in Components.MinionIdentities.Items)
            {
                Equipment equipment = minion != null ? minion.GetEquipment() : null;
                if (equipment != null && equipment.IsSlotOccupied(slot))
                {
                    count++;
                }
            }
            return count;
        }

        private static int TubeDistance(NavType navType)
        {
            int total = 0;
            foreach (MinionIdentity minion in Components.MinionIdentities.Items)
            {
                Navigator navigator = minion != null ? minion.GetComponent<Navigator>() : null;
                if (navigator != null && navigator.distanceTravelledByNavType.TryGetValue(navType, out int distance))
                {
                    total += distance;
                }
            }
            return total;
        }

        private static float VentedMass(SimHashes element)
        {
            float total = 0f;
            foreach (UtilityNetwork network in Conduit.GetNetworkManager(ConduitType.Gas).GetNetworks())
            {
                if (!(network is FlowUtilityNetwork flow))
                {
                    continue;
                }
                foreach (FlowUtilityNetwork.IItem sink in flow.sinks)
                {
                    Vent vent = sink.GameObject != null ? sink.GameObject.GetComponent<Vent>() : null;
                    if (vent != null)
                    {
                        total += vent.GetVentedMass(element);
                    }
                }
            }
            return total;
        }

        /// <summary>Damage done to Demolior and its health, as the requirement's own text reads them.</summary>
        private static bool ImpactorDamage(out float damage, out float health)
        {
            damage = 0f;
            health = 0f;
            GameplayEventManager events = GameplayEventManager.Instance;
            if (events == null)
            {
                return false;
            }
            GameplayEventInstance instance = events.GetGameplayEventInstance(Db.Get().GameplayEvents.LargeImpactor.Id);
            if (instance == null || !(instance.smi is LargeImpactorEvent.StatesInstance smi) || smi.impactorInstance == null)
            {
                return false;
            }
            LargeImpactorStatus.Instance impactor = smi.impactorInstance.GetSMI<LargeImpactorStatus.Instance>();
            if (impactor == null)
            {
                return false;
            }
            health = impactor.def.MAX_HEALTH;
            damage = health - impactor.Health;
            return health > 0f;
        }
    }
}
