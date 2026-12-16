using System;
using System.Collections.Generic;
using Database;
using HarmonyLib;
using Klei;
using ProcGen;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Shared machinery for <see cref="ScenarioStoryTrait"/>s: set-pieces that only particular clusters
    /// generate, offered as story traits in the game's own story list.
    ///
    /// A story trait is two things: a worldgen <see cref="WorldTrait"/> in SettingsCache's story trait
    /// table (name, icon, template rules) and a <see cref="Story"/> in Db.Stories that points at it by
    /// key. The new-game screen lists Db.Stories; CustomGameSettings turns each Story into a setting;
    /// the chosen keys go to ProcGenGame.Cluster, which places the trait's templates on the first world
    /// (nearest the start first) where they all fit.
    ///
    /// Unlike the game's traits, these can never fail a world generation: they are kept out of the
    /// cluster's must-place list and offered to each world last (to the starting asteroid only for
    /// ScenarioStoryTrait.StartWorldOnly); one that no world takes is left out
    /// and the player gets a notice in the new colony. The screen's random story choice never ticks
    /// them, and the destination summary does not list one where it would not be generated.
    ///
    /// Every feature that offers or uses such traits derives from this class; whichever of them is
    /// installed first installs the patches, once. The patches act per entry, gated on the entry's
    /// own option, so each feature keeps its own toggle.
    ///
    /// A set-piece whose victory the game gates on a cluster tag (ScenarioStoryTrait.AchievementClusterTag)
    /// gets that victory listed in any colony that has its story; the game's tracker completes it anyway.
    ///
    /// Saves: everything placed is the game's own content. A colony keeps a StoryInstance and a world
    /// story-trait id that the game only resolves on demand, so it still loads without the mod.
    /// </summary>
    internal abstract class ScenarioTraitHost : GravitasToolkit.Core.Feature
    {
        private static readonly List<ScenarioStoryTrait> entries = new List<ScenarioStoryTrait>();

        private enum HostState
        {
            NotInstalled,
            Installed,
            Failed,
        }

        private static HostState hostState = HostState.NotInstalled;

        /// <summary>The starting asteroid's settings of the cluster being generated (set on the main thread before the worldgen thread starts).</summary>
        private static volatile WorldGenSettings startSettings;

        /// <summary>The cluster being generated has more than one world, so a game story trait that a start-only trait crowds out can go to another.</summary>
        private static volatile bool startFirst;

        /// <summary>Adds a scenario trait. Call from InstallPatches, before the game loads its settings.</summary>
        protected static void RegisterScenarioTrait(ScenarioStoryTrait entry)
        {
            if (entry == null || entries.Exists(e => e.StoryId == entry.StoryId))
            {
                return;
            }
            entries.Add(entry);
        }

        private static bool IsEnabled(ScenarioStoryTrait entry)
        {
            if (hostState != HostState.Installed)
            {
                return false;
            }
            return entry.OwnerActive != null && entry.OwnerActive();
        }

        private static bool DlcInstalled(ScenarioStoryTrait entry) => DlcManager.IsContentSubscribed(entry.RequiredDlcId);

        private static bool IsScenarioStory(string storyId) => entries.Exists(e => e.StoryId == storyId);

        /// <summary>Installs the shared patches the first time any deriving feature is installed.</summary>
        protected void InstallScenarioHost()
        {
            if (hostState != HostState.NotInstalled)
            {
                return;
            }
            Postfix(AccessTools.Method(typeof(SettingsCache), nameof(SettingsCache.LoadFiles), new[] { typeof(List<YamlIO.Error>) }),
                nameof(Host_SettingsCache_LoadFiles_Postfix), "SettingsCache.LoadFiles");
            Postfix(AccessTools.Method(typeof(Db), nameof(Db.Initialize)),
                nameof(Host_Db_Initialize_Postfix), "Db.Initialize");
            Prefix(AccessTools.Method(typeof(StoryContentPanel), nameof(StoryContentPanel.Init)),
                nameof(Host_StoryContentPanel_Init_Prefix), "StoryContentPanel.Init");
            Postfix(AccessTools.Method(typeof(StoryContentPanel), nameof(StoryContentPanel.GetActiveStories)),
                nameof(Host_StoryContentPanel_GetActiveStories_Postfix), "StoryContentPanel.GetActiveStories");
            Postfix(AccessTools.Method(typeof(StoryContentPanel), nameof(StoryContentPanel.SelectRandomStories)),
                nameof(Host_StoryContentPanel_SelectRandomStories_Postfix), "StoryContentPanel.SelectRandomStories");
            Prefix(AccessTools.Method(typeof(WorldGenSettings), nameof(WorldGenSettings.SetStoryTraitCandidates)),
                nameof(Host_SetStoryTraitCandidates_Prefix), "WorldGenSettings.SetStoryTraitCandidates");
            Prefix(AccessTools.Method(typeof(ProcGenGame.WorldgenMixing), nameof(ProcGenGame.WorldgenMixing.DoSubworldMixing)),
                nameof(Host_DoSubworldMixing_Prefix), "WorldgenMixing.DoSubworldMixing");
            Postfix(AccessTools.Method(typeof(ProcGenGame.WorldgenMixing), nameof(ProcGenGame.WorldgenMixing.DoSubworldMixing)),
                nameof(Host_DoSubworldMixing_Postfix), "WorldgenMixing.DoSubworldMixing");
            Postfix(AccessTools.Method(typeof(ProcGenGame.WorldGen), nameof(ProcGenGame.WorldGen.RenderOffline)),
                nameof(Host_RenderOffline_Postfix), "WorldGen.RenderOffline");
            Postfix(AccessTools.Method(typeof(ProcGenGame.Cluster), nameof(ProcGenGame.Cluster.GenerateClusterWorlds)),
                nameof(Host_GenerateClusterWorlds_Postfix), "Cluster.GenerateClusterWorlds");
            Postfix(AccessTools.Method(typeof(Game), nameof(Game.OnSpawn)),
                nameof(Host_Game_OnSpawn_Postfix), "Game.OnSpawn");
            // Last: it takes the traits out of the game's own "must be placed" list, which is only safe
            // once the patches above that place them and report them are known to be installed.
            Postfix(AccessTools.Constructor(typeof(ProcGenGame.Cluster),
                    new[] { typeof(string), typeof(int), typeof(List<string>), typeof(bool), typeof(bool), typeof(bool) }),
                nameof(Host_Cluster_Ctor_Postfix), "Cluster(string, int, List<string>, bool, bool, bool)");
            hostState = Broken ? HostState.Failed : HostState.Installed;
            if (hostState == HostState.Failed)
            {
                Log.Warn("scenario story traits are off on this game build (installed by '" + Id + "').");
                return;
            }
            // Victories of set-pieces (ScenarioStoryTrait.AchievementClusterTag): parts that can fail alone.
            PatchPartOn(typeof(ScenarioTraitHost), AccessTools.Method(typeof(ColonyAchievement), nameof(ColonyAchievement.IsValidForSave)),
                "ColonyAchievement.IsValidForSave", postfix: nameof(Host_IsValidForSave_Postfix));
            PatchPartOn(typeof(ScenarioTraitHost), AccessTools.Method(typeof(RetiredColonyInfoScreen), "IsAchievementValidForDLCContext"),
                "RetiredColonyInfoScreen.IsAchievementValidForDLCContext", postfix: nameof(Host_IsAchievementValidForDLCContext_Postfix));
        }

        /// <summary>The victory list of the Printing Pod and the achievement trackers: a victory gated on a cluster tag counts where the story brings it.</summary>
        private static void Host_IsValidForSave_Postfix(ColonyAchievement __instance, ref bool __result)
        {
            if (__result || __instance == null)
            {
                return;
            }
            try
            {
                __result = ColonyHasStoryFor(__instance.clusterTag);
            }
            catch (Exception e)
            {
                Log.WarnOnce("ScenarioTraits.IsValidForSave", e);
            }
        }

        /// <summary>The colony summary reads the cluster tags itself: same rule, with the game's own DLC checks.</summary>
        private static void Host_IsAchievementValidForDLCContext_Postfix(IHasDlcRestrictions restrictions, string clusterTag, ref bool __result)
        {
            if (__result || clusterTag == null || SaveLoader.Instance == null)
            {
                return;
            }
            try
            {
                __result = DlcManager.IsCorrectDlcSubscribed(restrictions) && Game.IsCorrectDlcActiveForCurrentSave(restrictions) && ColonyHasStoryFor(clusterTag);
            }
            catch (Exception e)
            {
                Log.WarnOnce("ScenarioTraits.RetiredAchievement", e);
            }
        }

        /// <summary>The loaded colony has a scenario story (option on) whose victory is gated on this cluster tag.</summary>
        private static bool ColonyHasStoryFor(string clusterTag)
        {
            StoryManager stories = StoryManager.Instance;
            if (string.IsNullOrEmpty(clusterTag) || stories == null)
            {
                return false;
            }
            foreach (ScenarioStoryTrait entry in entries)
            {
                if (entry.AchievementClusterTag != clusterTag || !IsEnabled(entry))
                {
                    continue;
                }
                Story story = Db.Get().Stories.TryGet(entry.StoryId);
                if (story != null && stories.GetStoryInstance(story) != null)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Adds the worldgen traits each time the worldgen settings are (re)loaded. Runs on the game's
        /// settings-loading task, not the main thread. Added whenever the DLC is installed, whatever the
        /// option, so a Story registered earlier can always resolve its trait.
        /// </summary>
        private static void Host_SettingsCache_LoadFiles_Postfix()
        {
            foreach (ScenarioStoryTrait entry in entries)
            {
                try
                {
                    if (!DlcInstalled(entry))
                    {
                        continue;
                    }
                    Dictionary<string, WorldTrait> traits = SettingsCache.GetCachedStoryTraitsDictionary();
                    if (traits.ContainsKey(entry.TraitKey))
                    {
                        continue;
                    }
                    WorldTrait trait = ParseTrait(entry);
                    if (trait != null)
                    {
                        trait.filePath = entry.TraitKey;
                        traits[entry.TraitKey] = trait;
                    }
                }
                catch (Exception e)
                {
                    Log.Warn(entry.LogName + ": adding the worldgen story trait failed: " + e);
                }
            }
        }

        private static WorldTrait ParseTrait(ScenarioStoryTrait entry)
        {
            string firstError = null;
            WorldTrait trait = YamlIO.Parse<WorldTrait>(entry.TraitYaml, default(FileHandle), (error, _) =>
            {
                if (firstError == null)
                {
                    firstError = error.message + (error.inner_exception != null ? " " + error.inner_exception.Message : "");
                }
            });
            if (firstError != null || trait == null)
            {
                Log.Warn(entry.LogName + ": the story trait definition did not parse: " + (firstError ?? "no result"));
                return null;
            }
            return trait;
        }

        /// <summary>Registers the Stories, which is what puts the traits in the new-game screen. Read once per game start.</summary>
        private static void Host_Db_Initialize_Postfix(Db __instance)
        {
            foreach (ScenarioStoryTrait entry in entries)
            {
                try
                {
                    if (!IsEnabled(entry) || !DlcInstalled(entry) || __instance.Stories.Exists(entry.StoryId))
                    {
                        continue;
                    }
                    // A modded story gets no settings-coordinate slot.
                    __instance.Stories.AddStoryMod(new Story(entry.StoryId, entry.TraitKey, entry.DisplayOrder));
                    EnsureSprites(entry);
                }
                catch (Exception e)
                {
                    Log.WarnOnce(entry.LogName + ".Db", e);
                }
            }
        }

        /// <summary>The trait's icon names resolve through Assets.Sprites; point them at the game's own art.</summary>
        private static void EnsureSprites(ScenarioStoryTrait entry)
        {
            if (Assets.Sprites == null)
            {
                return;
            }
            HashedString iconKey = new HashedString(entry.IconName);
            if (Assets.Sprites.ContainsKey(iconKey))
            {
                return;
            }
            Sprite sprite = Assets.GetSprite(entry.GameSpriteName);
            if (sprite == null)
            {
                Log.Warn(entry.LogName + ": sprite '" + entry.GameSpriteName + "' not found; the trait has no picture.");
                sprite = Assets.GetSprite("unknown");
                if (sprite == null)
                {
                    return;
                }
            }
            Assets.Sprites[iconKey] = sprite;
            Assets.Sprites[new HashedString(entry.ImageName)] = sprite;
        }

        /// <summary>
        /// Before the story rows are built: make sure the art is there, and withdraw a Story whose
        /// worldgen trait is missing (the screen dereferences it for every row).
        /// </summary>
        private static void Host_StoryContentPanel_Init_Prefix()
        {
            foreach (ScenarioStoryTrait entry in entries)
            {
                try
                {
                    Story story = Db.Get().Stories.TryGet(entry.StoryId);
                    if (story == null)
                    {
                        continue;
                    }
                    if (SettingsCache.GetCachedStoryTraitsDictionary().ContainsKey(entry.TraitKey))
                    {
                        EnsureSprites(entry);
                        continue;
                    }
                    Db.Get().Stories.Remove(story);
                    Log.Warn(entry.LogName + ": worldgen trait missing; the story trait is not offered.");
                }
                catch (Exception e)
                {
                    Log.WarnOnce(entry.LogName + ".Init", e);
                }
            }
        }

        /// <summary>
        /// Keeps the destination summary honest: a trait is not listed where it would not be generated,
        /// and is listed where it will be added without a tick (<see cref="ScenarioStoryTrait.LayoutForces"/>).
        /// </summary>
        private static void Host_StoryContentPanel_GetActiveStories_Postfix(List<string> __result)
        {
            if (__result == null)
            {
                return;
            }
            foreach (ScenarioStoryTrait entry in entries)
            {
                try
                {
                    CustomGameSettings settings = CustomGameSettings.Instance;
                    ClusterLayout layout = settings != null ? settings.GetCurrentClusterLayout() : null;
                    bool usable = IsEnabled(entry) && DlcForNewColony(layout, entry.RequiredDlcId);
                    if (usable && layout != null && entry.LayoutForces != null && Db.Get().Stories.TryGet(entry.StoryId) != null
                        && entry.LayoutForces(layout))
                    {
                        if (!__result.Contains(entry.StoryId))
                        {
                            __result.Add(entry.StoryId);
                        }
                        continue;
                    }
                    if (!__result.Contains(entry.StoryId))
                    {
                        continue;
                    }
                    bool hasIt = layout != null && entry.LayoutHasIt != null && entry.LayoutHasIt(layout);
                    bool removed = layout != null && entry.RemovedFor != null && entry.RemovedFor(layout.filePath);
                    if (!usable || hasIt || removed)
                    {
                        __result.Remove(entry.StoryId);
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce(entry.LogName + ".ActiveStories", e);
                }
            }
        }

        /// <summary>
        /// The random story choice of the new-game screen (on opening and the shuffle button) must never
        /// tick these traits: one is on only when the player ticks it. A pick is swapped for a game
        /// story the shuffle left out, so the count stays what the game intended.
        /// </summary>
        private static void Host_StoryContentPanel_SelectRandomStories_Postfix(StoryContentPanel __instance)
        {
            try
            {
                bool changed = false;
                foreach (ScenarioStoryTrait entry in entries)
                {
                    if (!__instance.storyStates.TryGetValue(entry.StoryId, out StoryContentPanel.StoryState state)
                        || state != StoryContentPanel.StoryState.Guaranteed)
                    {
                        continue;
                    }
                    __instance.SetStoryState(entry.StoryId, StoryContentPanel.StoryState.Forbidden);
                    changed = true;
                    List<string> leftOut = new List<string>();
                    foreach (KeyValuePair<string, StoryContentPanel.StoryState> story in __instance.storyStates)
                    {
                        if (story.Value == StoryContentPanel.StoryState.Forbidden && !IsScenarioStory(story.Key))
                        {
                            leftOut.Add(story.Key);
                        }
                    }
                    if (leftOut.Count > 0)
                    {
                        __instance.SetStoryState(leftOut[UnityEngine.Random.Range(0, leftOut.Count)], StoryContentPanel.StoryState.Guaranteed);
                    }
                }
                if (changed)
                {
                    __instance.RefreshAllStoryStates();
                    __instance.mainScreen.RefreshRowsAndDescriptions();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ScenarioTraits.SelectRandomStories", e);
            }
        }

        /// <summary>
        /// Offers each still-pending trait to each world as it is generated, after every other story trait (the
        /// list is a fresh copy made by the caller for this world). A <see cref="ScenarioStoryTrait.StartWorldOnly"/>
        /// trait is offered to the starting asteroid only, and there before the game's story traits when the cluster
        /// has other worlds for those (the game places a world's story traits in list order, each where the earlier
        /// ones left room); on a single world it stays last, so it never crowds out a game trait, which would fail
        /// the generation.
        /// </summary>
        private static void Host_SetStoryTraitCandidates_Prefix(WorldGenSettings __instance, List<WorldTrait> storyTraits)
        {
            if (storyTraits == null)
            {
                return;
            }
            foreach (ScenarioStoryTrait entry in entries)
            {
                try
                {
                    WorldTrait trait = entry.PendingTrait;
                    if (entry.StartWorldOnly && (startSettings == null || __instance != startSettings))
                    {
                        continue;
                    }
                    if (trait != null && !storyTraits.Contains(trait))
                    {
                        if (entry.StartWorldOnly && startFirst)
                        {
                            storyTraits.Insert(FirstGameTrait(storyTraits), trait);
                            continue;
                        }
                        storyTraits.Add(trait);
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce(entry.LogName + ".Candidates", e);
                }
            }
        }

        /// <summary>Index of the first game story trait in the list (after the scenario traits already put first).</summary>
        private static int FirstGameTrait(List<WorldTrait> storyTraits)
        {
            int i = 0;
            while (i < storyTraits.Count && entries.Exists(e => e.TraitKey == storyTraits[i]?.filePath))
            {
                i++;
            }
            return i;
        }

        private static void Host_DoSubworldMixing_Prefix(ProcGenGame.Cluster cluster) => AroundSubworldMixing(cluster, true);

        private static void Host_DoSubworldMixing_Postfix(ProcGenGame.Cluster cluster) => AroundSubworldMixing(cluster, false);

        private static void AroundSubworldMixing(ProcGenGame.Cluster cluster, bool before)
        {
            if (cluster == null)
            {
                return;
            }
            foreach (ScenarioStoryTrait entry in entries)
            {
                try
                {
                    if (entry.PendingTrait != null)
                    {
                        (before ? entry.BeforeSubworldMixing : entry.AfterSubworldMixing)?.Invoke(cluster);
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce(entry.LogName + ".SubworldMixing", e);
                }
            }
        }

        private static void Host_RenderOffline_Postfix(ref List<WorldTrait> placedStoryTraits)
        {
            if (placedStoryTraits == null)
            {
                return;
            }
            foreach (ScenarioStoryTrait entry in entries)
            {
                try
                {
                    WorldTrait trait = entry.PendingTrait;
                    if (trait != null && placedStoryTraits.Contains(trait))
                    {
                        entry.PendingTrait = null;
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce(entry.LogName + ".RenderOffline", e);
                }
            }
        }

        /// <summary>After all worlds: a trait no world took is left out, and the colony is still generated.</summary>
        private static void Host_GenerateClusterWorlds_Postfix(ProcGenGame.Cluster __instance)
        {
            startSettings = null;
            foreach (ScenarioStoryTrait entry in entries)
            {
                try
                {
                    if (entry.PendingTrait == null)
                    {
                        continue;
                    }
                    entry.PendingTrait = null;
                    if (__instance.Status == ProcGenGame.Cluster.WorldGenStatus.Complete)
                    {
                        entry.NotPlacedNotice = true;
                        Log.Info(entry.LogName + ": the trait fitted on no world of the cluster; the colony is generated without it.");
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce(entry.LogName + ".Generate", e);
                }
            }
        }

        /// <summary>Tells the player, in the colony just generated, which traits were left out.</summary>
        private static void Host_Game_OnSpawn_Postfix()
        {
            foreach (ScenarioStoryTrait entry in entries)
            {
                try
                {
                    bool notice = entry.NotPlacedNotice;
                    entry.NotPlacedNotice = false;
                    if (!notice || SaveLoader.Instance == null || SaveLoader.Instance.loadedFromSave || GameScheduler.Instance == null)
                    {
                        continue;
                    }
                    string title = entry.NotPlacedTitle?.Invoke();
                    string tooltip = entry.NotPlacedTooltip?.Invoke();
                    GameScheduler.Instance.Schedule("GravitasToolkit.NotPlaced." + entry.StoryId, 3f, _ =>
                    {
                        if (NotificationManager.Instance != null)
                        {
                            NotificationManager.Instance.AddNotification(new Notification(title, NotificationType.BadMinor,
                                (notifications, data) => tooltip, expires: false, clear_on_click: true, show_dismiss_button: true));
                        }
                    });
                }
                catch (Exception e)
                {
                    Log.WarnOnce(entry.LogName + ".Notice", e);
                }
            }
        }

        /// <summary>
        /// The authoritative check, after the cluster has resolved its worlds (including world mixing) and
        /// before any world is generated: drop a trait where it must not be placed.
        ///
        /// Each trait is also always taken out of the cluster's unplacedStoryTraits, which the game turns
        /// into a failed world generation ("Story trait failure") when any entry fits no world. It is
        /// offered to each world through SetStoryTraitCandidates instead, so a trait that fits nowhere
        /// is simply left out. It stays in chosenStoryTraitIds, which is only logged; the colony's
        /// stories come from the traits each world actually placed.
        /// </summary>
        private static void Host_Cluster_Ctor_Postfix(ProcGenGame.Cluster __instance)
        {
            startSettings = __instance.currentWorld?.Settings;
            startFirst = __instance.worlds.Count > 1;
            foreach (ScenarioStoryTrait entry in entries)
            {
                entry.PendingTrait = null;
                entry.NotPlacedNotice = false;
                try
                {
                    int index = __instance.unplacedStoryTraits.FindIndex(t => t != null && t.filePath == entry.TraitKey);
                    if (index < 0)
                    {
                        TryForce(entry, __instance);
                        continue;
                    }
                    WorldTrait trait = __instance.unplacedStoryTraits[index];
                    __instance.unplacedStoryTraits.RemoveAt(index);
                    string reason = null;
                    if (!IsEnabled(entry))
                    {
                        reason = "the option is off";
                    }
                    else if (!DlcForNewColony(__instance.clusterLayout, entry.RequiredDlcId))
                    {
                        reason = entry.MissingDlcReason;
                    }
                    else if (entry.RemovedFor != null && entry.RemovedFor(__instance.Id))
                    {
                        reason = "it is removed in Customize Cluster, which wins over the ticked story trait";
                    }
                    else if (entry.ClusterHasIt != null && entry.ClusterHasIt(__instance))
                    {
                        reason = entry.ClusterHasItReason;
                    }
                    if (reason == null)
                    {
                        entry.PendingTrait = trait;
                        Log.Info(entry.LogName + ": offered to the worlds of the cluster.");
                        entry.ApplyToCluster?.Invoke(__instance);
                        continue;
                    }
                    __instance.chosenStoryTraitIds?.Remove(entry.TraitKey);
                    Log.Info(entry.LogName + ": not placed because " + reason + ".");
                }
                catch (Exception e)
                {
                    Log.WarnOnce(entry.LogName + ".Cluster", e);
                }
            }
        }

        /// <summary>
        /// A trait the player did not tick but the cluster needs (ScenarioStoryTrait.ForceFor). Only when
        /// its Db story exists (the new colony maps each placed trait to a Story and throws on a missing
        /// one) and its DLC is in the colony.
        /// </summary>
        private static void TryForce(ScenarioStoryTrait entry, ProcGenGame.Cluster cluster)
        {
            // The trait's own option decides, also when it was turned off after the game started.
            if (!IsEnabled(entry) || entry.ForceFor == null || !entry.ForceFor(cluster))
            {
                return;
            }
            WorldTrait trait = SettingsCache.GetCachedStoryTraitsDictionary().TryGetValue(entry.TraitKey, out WorldTrait found) ? found : null;
            if (trait == null || Db.Get().Stories.TryGet(entry.StoryId) == null || !DlcForNewColony(cluster.clusterLayout, entry.RequiredDlcId))
            {
                Log.Info(entry.LogName + ": the cluster's imperative expects this set-piece, but its story trait is not available; not added.");
                return;
            }
            entry.PendingTrait = trait;
            Log.Info(entry.LogName + ": added because the cluster's imperative expects it and its own asteroid was replaced.");
            entry.ApplyToCluster?.Invoke(cluster);
        }

        /// <summary>Mirrors SaveLoader's choice of a new colony's DLC list: the cluster's required DLC plus the enabled DLC mixing.</summary>
        internal static bool DlcForNewColony(ClusterLayout layout, string dlcId)
        {
            if (layout != null && layout.requiredDlcIds != null && Array.IndexOf(layout.requiredDlcIds, dlcId) >= 0)
            {
                return true;
            }
            CustomGameSettings settings = CustomGameSettings.Instance;
            if (settings == null)
            {
                return DlcManager.IsContentSubscribed(dlcId);
            }
            return settings.GetCurrentDlcMixingIds().Contains(dlcId);
        }
    }
}
