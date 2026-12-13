using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Tells the player when a Pip plants a seed, with a native notification that moves the camera to the
    /// new plant and selects it when clicked.
    ///
    /// Every Pip morph (Pip, Cuddle Pip, and the DLC's aquatic Pip that also plants on backwalls) plants
    /// through SeedPlantingStates: the "planting" state's exit handler PlantComplete either deposits the
    /// seed into a free farm plot (PlantablePlot.ForceDeposit, after which plot.Occupant is the plant) or
    /// calls PlantableSeed.TryPlant, which creates the plant with GameUtil.KInstantiate and returns nothing.
    /// TryPlant has no other caller in the game. To get that plant the call to KInstantiate inside TryPlant
    /// is redirected to <see cref="InstantiatePlant"/>, which records the result while PlantComplete runs.
    /// (Patching the small KInstantiate overload itself could be bypassed by Mono inlining it.)
    ///
    /// The notification uses the game's grouping: NotificationScreen merges notifications with the same
    /// title into one entry with a count, and each click goes to the next one in the group. Clear-on-click
    /// removes the one just visited, so repeated clicks visit every plant once. The game's expiry is
    /// "unscaled unpaused seconds since Notification.Time > NotificationScreen.lifetime"; Time is moved so
    /// the notice lasts <see cref="NoticeSeconds"/> whatever the prefab's lifetime is.
    ///
    /// Nothing is saved: notifications are not serialized (Notifier is SkipSaveFileSerialization).
    /// </summary>
    [FeatureInfo(FeatureCategory.Information, "building:Squirrel|sprite:overlay_farming", IdeaBy = "Sgt_Imalas", IdeaMod = "Pip Planting Notification")]
    internal sealed class PipPlantNotice : Feature
    {
        private static LocString Title = "Pip Planted a Seed";
        private static LocString TooltipHeader = "A Pip planted:";
        private static LocString TooltipLine = "\n    • {0}";
        private static LocString TooltipLineOnWorld = "\n    • {0} on {1}";
        private static LocString TooltipCount = " ({0})";
        private static LocString TooltipMore = "\n    • and {0} more";
        private static LocString TooltipFooter = "\n\nClick to go to each new plant in turn.";

        // A minute of unpaused play: long enough to notice at 3x speed, short enough that a busy ranch
        // does not keep a permanent entry. A Pip tries to plant at most every 60-300 s of game time.
        private const float NoticeSeconds = 60f;

        // Distinct plant/asteroid lines shown in the tooltip before "and N more".
        private const int MaxTooltipLines = 12;

        private static PipPlantNotice instance;

        private static readonly Predicate<Notification> IsGone = n => n == null || n.Notifier == null;

        // Set only while SeedPlantingStates.PlantComplete runs (main thread).
        private static bool capturing;
        private static GameObject spawned;
        private static PlantablePlot watchedPlot;
        private static GameObject occupantBefore;

        /// <summary>Notifications this feature posted that may still be on screen.</summary>
        private readonly List<Notification> posted = new List<Notification>();

        /// <summary>Tooltip data of one notification.</summary>
        private sealed class Planting
        {
            public readonly GameObject Plant;
            public readonly string Name;
            public readonly string World;

            public Planting(GameObject plant, string name, string world)
            {
                Plant = plant;
                Name = name;
                World = world;
            }

            // The live name, so a mutant shows its variety name once it has spawned.
            public string CurrentName => Plant != null ? Plant.GetProperName() : Name;
        }

        public PipPlantNotice()
        {
            instance = this;
        }

        public override string Id => "PipPlantNotice";

        public override string[] ConflictingMods => new[] { "PipPlantNotify" };

        public override bool IsWanted(Options options) => options.PipPlantNotice;

        protected override void InstallPatches()
        {
            MethodBase plantComplete = AccessTools.Method(typeof(SeedPlantingStates), nameof(SeedPlantingStates.PlantComplete));
            Prefix(plantComplete, nameof(PlantComplete_Prefix), "SeedPlantingStates.PlantComplete");
            Finalizer(plantComplete, nameof(PlantComplete_Finalizer), "SeedPlantingStates.PlantComplete");
            Transpiler(AccessTools.Method(typeof(PlantableSeed), nameof(PlantableSeed.TryPlant)),
                nameof(TryPlant_Transpiler), "PlantableSeed.TryPlant");
        }

        protected override void OnActiveChanged()
        {
            if (!Active)
            {
                foreach (Notification notification in posted)
                {
                    if (notification != null && notification.Notifier != null)
                    {
                        notification.Clear();
                    }
                }
                posted.Clear();
            }
        }

        /// <summary>Replaces TryPlant's call to GameUtil.KInstantiate(GameObject, Vector3, SceneLayer, string, int).</summary>
        private static IEnumerable<CodeInstruction> TryPlant_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo original = AccessTools.Method(typeof(GameUtil), nameof(GameUtil.KInstantiate),
                new[] { typeof(GameObject), typeof(Vector3), typeof(Grid.SceneLayer), typeof(string), typeof(int) });
            MethodInfo replacement = AccessTools.Method(typeof(PipPlantNotice), nameof(InstantiatePlant));
            if (original == null || replacement == null)
            {
                throw new InvalidOperationException("KInstantiate overload or replacement not found");
            }
            List<CodeInstruction> code = new List<CodeInstruction>(instructions);
            int replaced = 0;
            foreach (CodeInstruction instruction in code)
            {
                if (instruction.Calls(original))
                {
                    instruction.opcode = System.Reflection.Emit.OpCodes.Call;
                    instruction.operand = replacement;
                    replaced++;
                }
            }
            if (replaced != 1)
            {
                throw new InvalidOperationException("expected one KInstantiate call in TryPlant, found " + replaced);
            }
            return code;
        }

        /// <summary>Same as the call it replaces; also records the plant while a Pip is planting.</summary>
        public static GameObject InstantiatePlant(GameObject original, Vector3 position, Grid.SceneLayer sceneLayer, string name, int gameLayer)
        {
            GameObject result = GameUtil.KInstantiate(original, position, sceneLayer, name, gameLayer);
            if (capturing)
            {
                spawned = result;
            }
            return result;
        }

        private static void PlantComplete_Prefix(SeedPlantingStates.Instance smi)
        {
            capturing = false;
            spawned = null;
            watchedPlot = null;
            occupantBefore = null;
            try
            {
                if (!instance.Active || smi == null || smi.targetSeed == null)
                {
                    return;
                }
                PlantableSeed seed = smi.targetSeed.GetComponent<PlantableSeed>();
                if (seed == null)
                {
                    return;
                }
                // Same test PlantComplete makes; it only reads the grid. A plot means ForceDeposit, not TryPlant.
                if (SeedPlantingStates.CheckValidPlotCell(smi, seed, smi.targetDirtPlotCell, out PlantablePlot plot) && plot != null)
                {
                    watchedPlot = plot;
                    occupantBefore = plot.Occupant;
                }
                capturing = true;
            }
            catch (Exception e)
            {
                capturing = false;
                Log.WarnOnce("PipPlantNotice.PlantComplete.Prefix", e);
            }
        }

        // A finalizer, so the capture is switched off even if the original throws (void: the exception is kept).
        private static void PlantComplete_Finalizer(Exception __exception)
        {
            bool wasCapturing = capturing;
            GameObject plant = spawned;
            PlantablePlot plot = watchedPlot;
            GameObject before = occupantBefore;
            capturing = false;
            spawned = null;
            watchedPlot = null;
            occupantBefore = null;
            if (!wasCapturing || __exception != null)
            {
                return;
            }
            try
            {
                if (plant == null && plot != null && plot.Occupant != null && plot.Occupant != before)
                {
                    plant = plot.Occupant;
                }
                if (plant != null && instance.Active)
                {
                    instance.Post(plant);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PipPlantNotice.PlantComplete.Finalizer", e);
            }
        }

        private void Post(GameObject plant)
        {
            // The planting state also exits when a colony is torn down; Notifier.Add does not check the manager.
            if (Game.IsQuitting() || NotificationManager.Instance == null)
            {
                return;
            }
            int cell = Grid.PosToCell(plant);
            // A Pip working in the fog of war: the player could not see the plant the notice would show.
            if (!Grid.IsValidCell(cell) || !Grid.IsVisible(cell))
            {
                return;
            }
            Notifier notifier = plant.GetComponent<Notifier>();
            if (notifier == null)
            {
                notifier = plant.AddOrGet<Notifier>();
            }
            Planting planting = new Planting(plant, plant.GetProperName(), WorldName(Grid.WorldIdx[cell]));
            Notification notification = new Notification(Title, NotificationType.Good, Tooltip, planting,
                expires: true, delay: 0f, custom_click_callback: null, custom_click_data: null,
                click_focus: plant.transform, volume_attenuation: true, clear_on_click: true);
            notification.playSound = Options.Instance.PipPlantNoticeSound;
            notifier.Add(notification);
            if (notification.Notifier == null)
            {
                // Notifications are disabled (debug setting) or there is no screen manager.
                return;
            }
            NotificationScreen screen = NotificationScreen.Instance;
            if (screen != null)
            {
                notification.Time += NoticeSeconds - screen.lifetime;
            }
            posted.RemoveAll(IsGone);
            posted.Add(notification);
        }

        private static string WorldName(int worldId)
        {
            if (!DlcManager.FeatureClusterSpaceEnabled() || ClusterManager.Instance == null)
            {
                return null;
            }
            WorldContainer world = ClusterManager.Instance.GetWorld(worldId);
            ClusterGridEntity entity = world != null ? world.GetComponent<ClusterGridEntity>() : null;
            return entity != null ? entity.Name : null;
        }

        /// <summary>
        /// The game calls the first notification's tooltip with the whole same-title group, or with a null
        /// list from the alert bar; other mods could post under the same title.
        /// </summary>
        private static string Tooltip(List<Notification> group, object data)
        {
            List<string> lines = new List<string>();
            List<int> counts = new List<int>();
            if (group == null)
            {
                AddLine(data as Planting, lines, counts);
            }
            else
            {
                foreach (Notification notification in group)
                {
                    AddLine(notification?.tooltipData as Planting, lines, counts);
                }
            }
            StringBuilder text = new StringBuilder(TooltipHeader);
            int shown = Math.Min(lines.Count, MaxTooltipLines);
            for (int i = 0; i < shown; i++)
            {
                text.Append(lines[i]);
                if (counts[i] > 1)
                {
                    text.AppendFormat(TooltipCount, counts[i]);
                }
            }
            if (lines.Count > shown)
            {
                int more = 0;
                for (int i = shown; i < counts.Count; i++)
                {
                    more += counts[i];
                }
                text.AppendFormat(TooltipMore, more);
            }
            text.Append(TooltipFooter);
            return text.ToString();
        }

        private static void AddLine(Planting planting, List<string> lines, List<int> counts)
        {
            if (planting == null)
            {
                return;
            }
            string line = string.IsNullOrEmpty(planting.World)
                ? string.Format(TooltipLine, planting.CurrentName)
                : string.Format(TooltipLineOnWorld, planting.CurrentName, planting.World);
            int index = lines.IndexOf(line);
            if (index >= 0)
            {
                counts[index]++;
            }
            else
            {
                lines.Add(line);
                counts.Add(1);
            }
        }
    }
}
