using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using KSerialization;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Lets the player rename an asteroid (Spaced Out) with the pencil of the details screen's title bar, the same
    /// control the game offers for rockets, once the asteroid is selected on the starmap.
    ///
    /// The game keeps an asteroid's name in two places, and every reader goes through one of them:
    ///  - AsteroidGridEntity.Name (m_name, literal text picked at world generation): world selector rows, schedule,
    ///    skills and population tooltips, save-screen tooltip, rocket destination texts...
    ///  - the asteroid's KSelectable name, copied from Name in ClusterGridEntity.OnSpawn: GetProperName() readers
    ///    (starmap label, details title, hover cards, notifications, telephone, this mod's RemoteWork rows...).
    /// The Name getter is patched to return the custom name, and the KSelectable is re-synced whenever the custom
    /// name or the option changes. Rocket interiors have no AsteroidGridEntity, so rockets keep the game's naming.
    ///
    /// The custom name is saved per asteroid in a small component on the Asteroid prefab. Without the mod the
    /// component is skipped on load and m_name, never changed, shows again. With the option off the component
    /// stays inert: the name is kept but not shown.
    /// Two readers use the name as a file name (timelapse screenshots, the retired-colony folder migration); they
    /// keep the game's name so a typed name never ends up in a path.
    /// </summary>
    [FeatureInfo(FeatureCategory.Interface, "sprite:icon_asteroid_type", Tags = FeatureTags.SavedWithColony, Dlc = FeatureDlc.SpacedOut, Summary = "Select an asteroid on the starmap and click the pencil beside its name to rename it.", IdeaBy = "asquared31415", IdeaMod = "Rename Asteroids")]
    internal sealed class RenameAsteroids : Feature
    {
        /// <summary>
        /// The game's own asteroid names run to about 26 characters; the world selector row and the starmap label
        /// are sized for that. 30 leaves a little room without wrapping or overflowing them.
        /// </summary>
        internal const int MaxLength = 30;

        private static RenameAsteroids instance;

        /// <summary>Custom names of the asteroids that have one. Read on every Name call, so kept small and direct.</summary>
        internal static readonly Dictionary<AsteroidGridEntity, string> CustomNames = new Dictionary<AsteroidGridEntity, string>();

        /// <summary>Above zero while a game method that turns the name into a file path runs.</summary>
        private static int useOriginalName;

        /// <summary>The title bar input's own limit, restored when something other than an asteroid is selected.</summary>
        private static int originalCharacterLimit = int.MinValue;

        private static readonly Regex Tags = new Regex("<[^>]*>", RegexOptions.Compiled);
        private static readonly StringBuilder Scratch = new StringBuilder(MaxLength + 8);

        public RenameAsteroids()
        {
            instance = this;
        }

        public override string Id => "RenameAsteroids";

        public override string[] ConflictingMods => new[] { "asquared31415.RenameAsteroids" };

        public override bool IsWanted(Options options) => options.RenameAsteroids;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(AsteroidConfig), nameof(AsteroidConfig.CreatePrefab)),
                nameof(CreatePrefab_Postfix), "AsteroidConfig.CreatePrefab");
            Postfix(AccessTools.PropertyGetter(typeof(AsteroidGridEntity), nameof(AsteroidGridEntity.Name)),
                nameof(Name_Postfix), "AsteroidGridEntity.Name");
            Postfix(AccessTools.Method(typeof(DetailsScreen), nameof(DetailsScreen.UpdateTitle)),
                nameof(UpdateTitle_Postfix), "DetailsScreen.UpdateTitle");
            Prefix(AccessTools.Method(typeof(EditableTitleBar), nameof(EditableTitleBar.OnEndEdit)),
                nameof(OnEndEdit_Prefix), "EditableTitleBar.OnEndEdit");
            Postfix(AccessTools.Method(typeof(DetailsScreen), nameof(DetailsScreen.OnNameChanged)),
                nameof(OnNameChanged_Postfix), "DetailsScreen.OnNameChanged");
            Prefix(AccessTools.Method(typeof(Timelapser), nameof(Timelapser.BuildScreenshotPath)),
                nameof(UseOriginalName_Prefix), "Timelapser.BuildScreenshotPath");
            Finalizer(AccessTools.Method(typeof(Timelapser), nameof(Timelapser.BuildScreenshotPath)),
                nameof(UseOriginalName_Finalizer), "Timelapser.BuildScreenshotPath");
            // RetireColonyUtility.SaveColonySummaryData also turns the name into a folder path (to move
            // screenshots out of a pre-id folder named after the asteroid). It is deliberately not patched:
            // Sanitize keeps custom names path-safe and unable to name an id folder, so the lookup simply
            // finds nothing.
            ForgetOnSceneLoad(CustomNames.Clear);
        }

        // ---- Rules ----------------------------------------------------------------------------------

        /// <summary>
        /// Renaming is offered only where the game shows the asteroid's real name: Spaced Out's starmap, once the
        /// asteroid is fully revealed (a peeked one shows as unknown) or discovered.
        /// </summary>
        private static bool CanRename(GameObject go, out AsteroidNameHolder holder)
        {
            holder = null;
            if (!instance.Active || go == null || !DlcManager.FeatureClusterSpaceEnabled())
            {
                return false;
            }
            holder = go.GetComponent<AsteroidNameHolder>();
            AsteroidGridEntity entity = go.GetComponent<AsteroidGridEntity>();
            WorldContainer world = go.GetComponent<WorldContainer>();
            if (holder == null || entity == null || world == null || world.IsModuleInterior
                || go.GetComponent<UserNameable>() != null || ClusterGrid.Instance == null)
            {
                return false;
            }
            return world.IsDiscovered || ClusterMapScreen.GetRevealLevel(entity) == ClusterRevealLevel.Visible;
        }

        /// <summary>The game uses the name as a folder name next to the colony's per-asteroid screenshot folders, which are named by a number.</summary>
        private static readonly char[] InvalidNameChars = System.IO.Path.GetInvalidFileNameChars();

        private static bool IsAllDigits(string text)
        {
            foreach (char c in text)
            {
                if (c < '0' || c > '9')
                {
                    return false;
                }
            }
            return text.Length > 0;
        }

        /// <summary>
        /// Plain text only: no rich-text tags, control characters or characters a folder name cannot hold, single
        /// spaces, at most MaxLength, no trailing dot. A name made only of digits is refused (empty result).
        /// </summary>
        internal static string Sanitize(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return "";
            }
            string text = Tags.Replace(raw, "");
            Scratch.Length = 0;
            bool space = false;
            foreach (char c in text)
            {
                if ((char.IsControl(c) && !char.IsWhiteSpace(c)) || Array.IndexOf(InvalidNameChars, c) >= 0)
                {
                    continue;
                }
                if (char.IsWhiteSpace(c))
                {
                    space = Scratch.Length > 0;
                    continue;
                }
                if (space)
                {
                    Scratch.Append(' ');
                    space = false;
                }
                Scratch.Append(c);
            }
            int length = Math.Min(Scratch.Length, MaxLength);
            if (length > 0 && length < Scratch.Length && char.IsHighSurrogate(Scratch[length - 1]))
            {
                length--;
            }
            // Windows ignores trailing dots and spaces in a folder name.
            string result = Scratch.ToString(0, length).TrimEnd(' ', '.');
            Scratch.Length = 0;
            return IsAllDigits(result) ? "" : result;
        }

        /// <summary>Pushes the asteroid's current name (custom or the game's) to the places that copy it.</summary>
        internal static void Resync(AsteroidGridEntity entity, bool refreshTitle)
        {
            if (entity == null)
            {
                return;
            }
            string name = entity.Name;
            KSelectable selectable = entity.GetComponent<KSelectable>();
            if (selectable != null)
            {
                selectable.SetName(name);
            }
            if (ClusterNameDisplayScreen.Instance != null)
            {
                ClusterNameDisplayScreen.Instance.UpdateName(entity);
            }
            if (ClusterManager.Instance != null)
            {
                // The world selector refreshes its rows on this event, as it does for a rocket rename.
                ClusterManager.Instance.Trigger((int)GameHashes.WorldRenamed, name);
            }
            if (MeterScreen.Instance != null)
            {
                // The population tooltip names the active asteroid and is rebuilt only when the count changes.
                MeterScreen.Instance.cachedMinionCount = -1;
            }
            // A rename typed in the title bar has already set it; a toggle of the option has not.
            if (refreshTitle && DetailsScreen.Instance != null && DetailsScreen.Instance.target == entity.gameObject)
            {
                DetailsScreen.Instance.UpdateTitle();
            }
        }

        protected override void OnActiveChanged()
        {
            if (Active)
            {
                PrefabComponents.Attach(asteroidPrefabs, AddHolder);
            }
            if (CustomNames.Count == 0)
            {
                return;
            }
            foreach (AsteroidGridEntity entity in new List<AsteroidGridEntity>(CustomNames.Keys))
            {
                Resync(entity, refreshTitle: true);
            }
        }

        // ---- Patches --------------------------------------------------------------------------------

        private static readonly List<Tag> asteroidPrefabs = new List<Tag>();

        private static void AddHolder(GameObject go)
        {
            go.AddOrGet<AsteroidNameHolder>();
        }

        private static void CreatePrefab_Postfix(GameObject __result)
        {
            try
            {
                // Only Spaced Out's starmap offers renaming: the base game's asteroid gets nothing added. Off, only
                // asteroids loaded with a saved name get the holder back (the game's name is shown).
                if (__result != null && DlcManager.FeatureClusterSpaceEnabled())
                {
                    asteroidPrefabs.Add(__result.PrefabID());
                    PrefabComponents.AddOrKeep<AsteroidNameHolder>(__result, instance.Active);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RenameAsteroids.CreatePrefab", e);
            }
        }

        private static void Name_Postfix(AsteroidGridEntity __instance, ref string __result)
        {
            if (CustomNames.Count == 0 || useOriginalName > 0 || !instance.Active)
            {
                return;
            }
            try
            {
                if (CustomNames.TryGetValue(__instance, out string custom))
                {
                    __result = custom;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RenameAsteroids.Name", e);
            }
        }

        private static void UpdateTitle_Postfix(DetailsScreen __instance)
        {
            try
            {
                EditableTitleBar title = __instance.TabTitle;
                if (title == null)
                {
                    return;
                }
                bool asteroid = CanRename(__instance.target, out _);
                if (asteroid)
                {
                    title.SetUserEditable(editable: true);
                }
                SetCharacterLimit(title, asteroid);
            }
            catch (Exception e)
            {
                Log.WarnOnce("RenameAsteroids.UpdateTitle", e);
            }
        }

        private static void SetCharacterLimit(EditableTitleBar title, bool asteroid)
        {
            KInputTextField input = title.inputField;
            if (input == null)
            {
                return;
            }
            if (asteroid)
            {
                if (originalCharacterLimit == int.MinValue)
                {
                    originalCharacterLimit = input.characterLimit;
                }
                input.characterLimit = MaxLength;
            }
            else if (originalCharacterLimit != int.MinValue)
            {
                input.characterLimit = originalCharacterLimit;
                originalCharacterLimit = int.MinValue;
            }
        }

        // The game ignores an empty entry; for an asteroid it means "back to the game's name". The text is also
        // cleaned here so the title bar shows what is stored.
        private static void OnEndEdit_Prefix(EditableTitleBar __instance, ref string finalStr)
        {
            try
            {
                DetailsScreen details = DetailsScreen.Instance;
                if (details == null || details.TabTitle != __instance || !CanRename(details.target, out AsteroidNameHolder holder))
                {
                    return;
                }
                string clean = Sanitize(STRINGS.UI.StripLinkFormatting(finalStr));
                finalStr = clean.Length > 0 ? clean : holder.OriginalName;
            }
            catch (Exception e)
            {
                Log.WarnOnce("RenameAsteroids.OnEndEdit", e);
            }
        }

        private static void OnNameChanged_Postfix(DetailsScreen __instance, string newName)
        {
            try
            {
                if (CanRename(__instance.target, out AsteroidNameHolder holder))
                {
                    holder.SetCustomName(newName);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RenameAsteroids.OnNameChanged", e);
            }
        }

        private static void UseOriginalName_Prefix()
        {
            useOriginalName++;
        }

        private static Exception UseOriginalName_Finalizer(Exception __exception)
        {
            if (useOriginalName > 0)
            {
                useOriginalName--;
            }
            return __exception;
        }
    }

    /// <summary>
    /// Holds an asteroid's custom name in the save. Does nothing by itself; RenameAsteroids reads it.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    internal sealed class AsteroidNameHolder : KMonoBehaviour
    {
        /// <summary>Plain text typed by the player; empty for the game's name.</summary>
        [Serialize]
        private string customName = "";

        private AsteroidGridEntity entity;

        /// <summary>The game's name, read past the patch (m_name is never changed by this mod).</summary>
        public string OriginalName => entity != null ? entity.m_name ?? "" : "";

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            entity = GetComponent<AsteroidGridEntity>();
        }

        // Runs before OnSpawn, so ClusterGridEntity.OnSpawn already copies the custom name into the KSelectable.
        [OnDeserialized]
        private void OnDeserialized()
        {
            // A name saved by an earlier version, or edited in the save, may not be folder-safe.
            customName = RenameAsteroids.Sanitize(customName);
            Register();
        }

        protected override void OnCleanUp()
        {
            if (entity != null)
            {
                RenameAsteroids.CustomNames.Remove(entity);
            }
            base.OnCleanUp();
        }

        public void SetCustomName(string name)
        {
            string clean = RenameAsteroids.Sanitize(name);
            customName = clean == OriginalName ? "" : clean;
            Register();
            RenameAsteroids.Resync(entity, refreshTitle: false);
        }

        private void Register()
        {
            if (entity == null)
            {
                entity = GetComponent<AsteroidGridEntity>();
                if (entity == null)
                {
                    return;
                }
            }
            if (string.IsNullOrEmpty(customName))
            {
                RenameAsteroids.CustomNames.Remove(entity);
            }
            else
            {
                RenameAsteroids.CustomNames[entity] = customName;
            }
        }
    }
}
