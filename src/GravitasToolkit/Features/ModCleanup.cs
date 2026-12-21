using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using GravitasToolkit.Core;
using KMod;
using Steamworks;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// A Workshop mod the player is no longer subscribed to always leaves the game's mod list.
    ///
    /// The game removes an unsubscribed mod only when its uninstall succeeds: the mod's code must not be loaded and its
    /// copy in mods\Steam\&lt;id&gt; must be deleted (KMod.Mod.Uninstall). A mod whose code was loaded is marked
    /// UninstallPending and retried at the next start, before mods load (KMod.Manager.Load); when the folder cannot be
    /// deleted then either, the entry stays pending for good, listed, unremovable from the Mods screen (the Workshop
    /// button no longer applies, the player being unsubscribed).
    ///
    /// Here, each time Steam reports subscriptions (KMod.Steam.UpdateMods), and when the game quits: a Steam entry is
    /// ended only when Steam is signed in and both its subscription list and the item's own state leave it out. Steam
    /// answers "not subscribed" for a while when the account is busy elsewhere (seen on the Steam Deck while the PC
    /// used the account), so a mod whose code is loaded is never switched off here: only the game's own unsubscribe
    /// does that (it marks the entry UninstallPending), and such an entry is removed when the game quits. An entry
    /// whose code is not loaded is removed with its folder. A folder that cannot be deleted never keeps an entry: the
    /// entry goes, and the folder, now a mods\Steam folder with no entry and no subscription, is retried each time.
    ///
    /// Also, each time the game writes its mod list (KMod.Manager.Save): a Workshop mod waiting to be reinstalled at
    /// the next start keeps the path of the file to install (KMod.Mod.reinstall_path). Steam stores a single-file
    /// item as &lt;content handle&gt;_legacy.bin, a new name with each upload; a path to an older upload's file (seen
    /// on the Steam Deck, with an update tool rewriting the item) makes the next start switch the mod off or ask for
    /// a restart again. Such a path is pointed at the file Steam has for the item's current upload. Once Steam has
    /// finished writing that file (the game names it as soon as Steam announces the upload; another tool's file at
    /// once), it is copied to mods\&lt;id&gt;.reinstall.gravitastoolkit.zip and the path pointed at the copy: the
    /// given file can still vanish before the next start (Steam's next upload; Mod Updater deletes its own download, mods\&lt;id&gt;.zip, as soon
    /// as Steam reports the item), and the game would then switch the mod off. A copy no pending reinstall names (the
    /// game used it) is deleted each time this runs. Steam's file not yet finished, the path stays on it; this runs
    /// again each time Steam reports subscriptions and when the game quits.
    ///
    /// Steam can drop a still-subscribed item for a moment ("Get details for item failed" then "removing unknown item"
    /// in workshop_log.txt, seen on the Steam Deck right after uploads). The game takes that for an unsubscribe
    /// (KMod.Manager.Unsubscribe): it switches the mod off, marks it UninstallPending when its code is loaded, deletes
    /// it at the next start and adds it back as a new mod, switched off. So an unsubscribe of an item Steam still lists
    /// (either answer) is ignored here, and when the game writes its mod list, an UninstallPending Steam entry that
    /// Steam lists again, folder still present, is put back to Installed with the on/off state it had before; the same
    /// each time Steam reports subscriptions and when the game quits, before the next start would delete it.
    ///
    /// An update notice (KMod.Manager.Update) for the upload a working entry already has installed is ignored: Mod
    /// Updater repeats it at each start while Steam keeps the item's old file (Steam does not replace it while the game
    /// runs), and each one asks for a restart, for good. A pending reinstall whose file keeps an older upload's name but
    /// was written after the upload (Mod Updater's copy over it) is kept as a copy at once, since Steam deletes that file
    /// when it replaces it once the game is closed.
    ///
    /// Nothing outside the game's mods folder is touched: folders are deleted only when named by a Workshop item number
    /// directly in mods\Steam, files only when they are this feature's own copies.
    /// Off: the game's own behaviour.
    /// </summary>
    [FeatureInfo(FeatureCategory.Interface, "sprite:icon_action_cancel|sprite:iconWarning",
        Summary = "Workshop mods you unsubscribe from always leave the Mods screen.", Stage = FeatureStage.Beta)]
    internal sealed class ModCleanup : Feature
    {
        private static ModCleanup instance;
        private static bool quitHooked;

        /// <summary>On/off for the active DLC of the Steam entries the game unsubscribed this run, by item id.</summary>
        private static readonly Dictionary<string, bool> enabledBeforeUnsubscribe = new Dictionary<string, bool>();

        public ModCleanup()
        {
            instance = this;
        }

        public override string Id => "ModCleanup";

        public override bool IsWanted(Options options) => options.ModCleanup;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(Steam), nameof(Steam.UpdateMods)), nameof(UpdateMods_Postfix), "KMod.Steam.UpdateMods");
            Prefix(AccessTools.Method(typeof(Manager), nameof(Manager.Save)), nameof(Save_Prefix), "KMod.Manager.Save");
            Prefix(AccessTools.Method(typeof(Manager), nameof(Manager.Unsubscribe)), nameof(Unsubscribe_Prefix), "KMod.Manager.Unsubscribe");
            Prefix(AccessTools.Method(typeof(Manager), nameof(Manager.Update), new[] { typeof(Mod), typeof(object) }), nameof(Update_Prefix), "KMod.Manager.Update");
            if (!quitHooked)
            {
                quitHooked = true;
                UnityEngine.Application.quitting += OnQuitting;
            }
        }

        protected override void OnActiveChanged()
        {
            if (Active)
            {
                Run(quitting: false);
            }
        }

        private static void UpdateMods_Postfix()
        {
            try
            {
                if (instance != null && instance.Active)
                {
                    Run(quitting: false);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ModCleanup.UpdateMods", e);
            }
        }

        private static void Save_Prefix(Manager __instance)
        {
            try
            {
                if (instance != null && instance.Active)
                {
                    KeepStillSubscribed(__instance);
                    RepairReinstallPaths(__instance);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ModCleanup.Save", e);
            }
        }

        private static bool Unsubscribe_Prefix(Manager __instance, Label label)
        {
            try
            {
                if (instance == null || !instance.Active || label.distribution_platform != Label.DistributionPlatform.Steam)
                {
                    return true;
                }
                Mod mod = __instance.mods.Find(m => m.label.Match(label));
                if (mod == null)
                {
                    return true;
                }
                if (StillSubscribed(label.id))
                {
                    Log.Info("mod cleanup: kept '" + mod.title + "' (" + label.id + "): Steam reported it gone but still lists it");
                    return false;
                }
                enabledBeforeUnsubscribe[label.id] = mod.IsEnabledForActiveDlc();
            }
            catch (Exception e)
            {
                Log.WarnOnce("ModCleanup.Unsubscribe", e);
            }
            return true;
        }

        /// <summary>
        /// Skips an update notice for the upload a working entry already has installed. The game itself sends one only
        /// for a newer upload (SteamUGCService.NeedsUpdate); Mod Updater sends it again at each start while Steam has
        /// not replaced the item's file, which Steam does not do while the game runs, and each notice asks for a restart.
        /// </summary>
        private static bool Update_Prefix(Manager __instance, Mod mod)
        {
            try
            {
                if (instance == null || !instance.Active || mod == null || mod.status == Mod.Status.Corrupted ||
                    mod.label.distribution_platform != Label.DistributionPlatform.Steam)
                {
                    return true;
                }
                Mod current = __instance.mods.Find(m => m.label.Match(mod.label));
                if (current == null || current.status != Mod.Status.Installed || current.label.version != mod.label.version ||
                    !string.IsNullOrEmpty(current.reinstall_path) || !System.IO.Directory.Exists(current.label.install_path))
                {
                    return true;
                }
                Log.Info("mod cleanup: ignored an update notice for '" + current.title + "' (" + current.label.id +
                    "): that upload is already installed");
                mod.file_source?.Dispose();
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("ModCleanup.Update", e);
            }
            return true;
        }

        /// <summary>Steam is signed in and lists the item, by its subscription list or by the item's own state.</summary>
        private static bool StillSubscribed(string id)
        {
            if (!SteamManager.Initialized || !SteamUser.BLoggedOn())
            {
                return false;
            }
            return Subscribed(id) == true || SubscribedIds().Contains(id);
        }

        /// <summary>
        /// Puts back to Installed every UninstallPending Steam entry that Steam lists again and whose folder is still
        /// there, with the on/off state it had before the game unsubscribed it; returns how many.
        /// </summary>
        internal static int KeepStillSubscribed(Manager manager)
        {
            int kept = 0;
            foreach (Mod mod in manager.mods)
            {
                if (mod.label.distribution_platform != Label.DistributionPlatform.Steam || mod.status != Mod.Status.UninstallPending ||
                    !System.IO.Directory.Exists(mod.label.install_path) || !StillSubscribed(mod.label.id))
                {
                    continue;
                }
                mod.status = Mod.Status.Installed;
                if (enabledBeforeUnsubscribe.TryGetValue(mod.label.id, out bool enabled))
                {
                    mod.SetEnabledForActiveDlc(enabled);
                    enabledBeforeUnsubscribe.Remove(mod.label.id);
                }
                kept++;
                Log.Info("mod cleanup: kept '" + mod.title + "' (" + mod.label.id + "): Steam lists it again, so it is not uninstalled");
            }
            return kept;
        }

        private static void OnQuitting()
        {
            try
            {
                if (instance != null && instance.Active)
                {
                    Run(quitting: true);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ModCleanup.Quit", e);
            }
        }

        /// <summary>The Workshop items the Steam client says the player is subscribed to (empty when Steam is not running).</summary>
        internal static List<string> SubscribedIds()
        {
            List<string> ids = new List<string>();
            if (!SteamManager.Initialized)
            {
                return ids;
            }
            uint count = SteamUGC.GetNumSubscribedItems();
            PublishedFileId_t[] items = new PublishedFileId_t[count];
            count = SteamUGC.GetSubscribedItems(items, count);
            for (int i = 0; i < count; i++)
            {
                ids.Add(items[i].m_PublishedFileId.ToString());
            }
            return ids;
        }

        /// <summary>The Steam client's answer for an item, or null when Steam is not running.</summary>
        internal static bool? Subscribed(string id)
        {
            if (!SteamManager.Initialized || !ulong.TryParse(id, out ulong n))
            {
                return null;
            }
            uint state = SteamUGC.GetItemState(new PublishedFileId_t(n));
            return (state & (uint)EItemState.k_EItemStateSubscribed) != 0;
        }

        /// <summary>
        /// The subscriptions, when Steam can be trusted with them: running, signed in, and listing at least one item (a
        /// list entry exists only for an item once subscribed). Null otherwise: nothing is ended then.
        /// </summary>
        private static HashSet<string> KnownSubscriptions()
        {
            if (!SteamManager.Initialized || !SteamUser.BLoggedOn())
            {
                return null;
            }
            List<string> ids = SubscribedIds();
            return ids.Count > 0 ? new HashSet<string>(ids) : null;
        }

        /// <summary>Not subscribed by both of Steam's answers: the subscription list and the item's own state.</summary>
        private static bool Unsubscribed(HashSet<string> subscriptions, string id) =>
            !subscriptions.Contains(id) && Subscribed(id) == false;

        /// <summary>Ends every stale Steam entry it can; with <paramref name="quitting"/>, loaded ones the game marked too.</summary>
        internal static int Run(bool quitting)
        {
            Manager manager = Global.Instance?.modManager;
            if (manager == null)
            {
                return 0;
            }
            DeleteUsedCopies(manager);
            bool changed = KeepStillSubscribed(manager) > 0;
            changed |= RepairReinstallPaths(manager) > 0;
            HashSet<string> subscriptions = KnownSubscriptions();
            if (subscriptions == null)
            {
                if (changed)
                {
                    manager.Save();
                }
                return 0;
            }
            int removed = 0;
            for (int i = manager.mods.Count - 1; i >= 0; i--)
            {
                Mod mod = manager.mods[i];
                if (mod.label.distribution_platform != Label.DistributionPlatform.Steam ||
                    !Unsubscribed(subscriptions, mod.label.id))
                {
                    continue;
                }
                if (mod.loaded_content != 0 && (!quitting || mod.status != Mod.Status.UninstallPending))
                {
                    // Running code: the game's own unsubscribe switches it off and marks it; it goes when the game quits.
                    continue;
                }
                bool deleted = DeleteFolder(mod.label.install_path);
                manager.mods.RemoveAt(i);
                changed = true;
                removed++;
                Log.Info("mod cleanup: removed '" + mod.title + "' (" + mod.label.id + ") from the mod list" +
                    (deleted ? "" : "; its folder could not be deleted yet and is retried later: " + mod.label.install_path));
            }
            removed += DeleteOrphanFolders(manager, subscriptions);
            if (changed)
            {
                manager.Save();
            }
            return removed;
        }

        /// <summary>
        /// Points every pending Workshop reinstall at the file of the item's current upload, then at a copy of it kept in
        /// the mods folder (<see cref="KeptCopy"/>): Steam's own file only once Steam has finished writing it, any other
        /// file (an update tool's download) at once; returns how many paths changed.
        /// </summary>
        internal static int RepairReinstallPaths(Manager manager)
        {
            int changed = 0;
            foreach (Mod mod in manager.mods)
            {
                string path = mod.reinstall_path;
                if (mod.label.distribution_platform != Label.DistributionPlatform.Steam || string.IsNullOrEmpty(path) ||
                    System.IO.Directory.Exists(path))
                {
                    continue;
                }
                string kept = KeptCopy(mod.label.id);
                if (string.Equals(path, kept, StringComparison.Ordinal))
                {
                    continue;
                }
                string current = CurrentUploadFile(mod.label.id, Path.GetDirectoryName(path), path);
                if (current != null && !string.Equals(current, path, StringComparison.Ordinal))
                {
                    Log.Info("mod cleanup: '" + mod.title + "' (" + mod.label.id + ") is reinstalled from " + Path.GetFileName(current) +
                        ", the current upload, not " + Path.GetFileName(path));
                    path = current;
                    mod.reinstall_path = current;
                    changed++;
                }
                // The game names Steam's file as soon as Steam announces an upload, and Steam can still be writing it then
                // (seen on the Steam Deck: a copy taken one second early held the previous upload, installed at the next
                // start as the new one). Until Steam is done the path stays on Steam's file, read as it is at the next start.
                if (path.EndsWith(SteamFileSuffix, StringComparison.Ordinal) && !SteamFinished(mod, path) && !HoldsUpload(mod, path))
                {
                    continue;
                }
                if (Keep(path, kept))
                {
                    Log.Info("mod cleanup: '" + mod.title + "' (" + mod.label.id + ") is reinstalled at the next start from a copy of " +
                        Path.GetFileName(path) + " that no other program deletes");
                    mod.reinstall_path = kept;
                    changed++;
                }
            }
            return changed;
        }

        /// <summary>Steam's name ending for a single-file item's upload.</summary>
        private const string SteamFileSuffix = "_legacy.bin";

        /// <summary>
        /// Steam has finished writing <paramref name="file"/> for the mod's upload: the item installed, nothing to
        /// download, its install that file, and that install not older than the upload the game recorded for the mod
        /// (KMod.Steam.MakeMod records it checking neither).
        /// </summary>
        private static bool SteamFinished(Mod mod, string file)
        {
            if (!SteamManager.Initialized || !ulong.TryParse(mod.label.id, out ulong n))
            {
                return false;
            }
            PublishedFileId_t id = new PublishedFileId_t(n);
            uint state = SteamUGC.GetItemState(id);
            const uint busy = (uint)(EItemState.k_EItemStateNeedsUpdate | EItemState.k_EItemStateDownloading | EItemState.k_EItemStateDownloadPending);
            return (state & (uint)EItemState.k_EItemStateInstalled) != 0 && (state & busy) == 0 &&
                SteamUGC.GetItemInstallInfo(id, out ulong _, out string installed, 1024u, out uint uploaded) &&
                uploaded >= mod.label.version && string.Equals(Path.GetFullPath(installed), Path.GetFullPath(file), StringComparison.Ordinal);
        }

        /// <summary>
        /// <paramref name="file"/>, under an older upload's name, already holds the mod's upload: Steam is not downloading
        /// the item, and the file was last written at or after that upload and not in the last seconds. Mod Updater
        /// copies its own download of a new upload over Steam's file of the previous one, then reports the update; Steam
        /// replaces that file under the new upload's name only once the game is closed, deleting the old one.
        /// </summary>
        private static bool HoldsUpload(Mod mod, string file)
        {
            if (!SteamManager.Initialized || !ulong.TryParse(mod.label.id, out ulong n) || mod.label.version <= 0 || !File.Exists(file))
            {
                return false;
            }
            const uint busy = (uint)(EItemState.k_EItemStateDownloading | EItemState.k_EItemStateDownloadPending);
            if ((SteamUGC.GetItemState(new PublishedFileId_t(n)) & busy) != 0)
            {
                return false;
            }
            global::System.DateTime written = File.GetLastWriteTimeUtc(file);
            global::System.DateTime uploaded = global::System.DateTimeOffset.FromUnixTimeSeconds(mod.label.version).UtcDateTime;
            return written >= uploaded && written <= global::System.DateTime.UtcNow.AddSeconds(-SettledSeconds);
        }

        /// <summary>How long a file must have been left alone before it is taken as written in full.</summary>
        private const int SettledSeconds = 5;

        /// <summary>
        /// Where a pending reinstall's file is copied. The file the game is given can be deleted before the next start
        /// (Steam replaces an item's file with each upload; Mod Updater deletes its download, mods\&lt;id&gt;.zip, once
        /// Steam reports the item), and the game then switches the mod off (KMod.Manager.LoadModDBAndInitialize).
        /// </summary>
        internal static string KeptCopy(string id) => Path.Combine(Manager.GetDirectory(), id + KeptSuffix);

        private const string KeptSuffix = ".reinstall.gravitastoolkit.zip";

        /// <summary>Copies <paramref name="file"/> to <paramref name="kept"/>; false when it is missing or cannot be copied.</summary>
        private static bool Keep(string file, string kept)
        {
            if (!File.Exists(file))
            {
                return false;
            }
            string temp = kept + ".tmp";
            try
            {
                File.Copy(file, temp, true);
                if (File.Exists(kept))
                {
                    File.Delete(kept);
                }
                File.Move(temp, kept);
                return true;
            }
            catch (IOException e)
            {
                Log.WarnOnce("ModCleanup.Keep", e);
            }
            catch (UnauthorizedAccessException e)
            {
                Log.WarnOnce("ModCleanup.Keep", e);
            }
            return false;
        }

        /// <summary>Deletes the kept copies no pending reinstall names any more (the game used them at this start).</summary>
        internal static int DeleteUsedCopies(Manager manager)
        {
            string root = Manager.GetDirectory();
            if (!System.IO.Directory.Exists(root))
            {
                return 0;
            }
            int n = 0;
            foreach (string file in System.IO.Directory.GetFiles(root, "*" + KeptSuffix + "*"))
            {
                if (manager.mods.Exists(m => string.Equals(m.reinstall_path, file, StringComparison.Ordinal)))
                {
                    continue;
                }
                try
                {
                    File.Delete(file);
                    n++;
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
            return n;
        }

        /// <summary>
        /// The file Steam keeps for a single-file item's current upload in <paramref name="folder"/>; null when unknown
        /// or absent. Without Steam's details for the item: the folder's only file, when <paramref name="given"/> is gone.
        /// </summary>
        internal static string CurrentUploadFile(string id, string folder, string given)
        {
            if (string.IsNullOrEmpty(folder) || !System.IO.Directory.Exists(folder) || !ulong.TryParse(id, out ulong n))
            {
                return null;
            }
            string name = CurrentUploadName(n);
            if (name != null)
            {
                string file = Path.Combine(folder, name);
                return File.Exists(file) ? file : null;
            }
            if (File.Exists(given))
            {
                return null;
            }
            string[] files = System.IO.Directory.GetFiles(folder);
            return files.Length == 1 ? files[0] : null;
        }

        /// <summary>The name Steam gives a single-file item's current upload, from the item's details; null when not known.</summary>
        internal static string CurrentUploadName(ulong id)
        {
            SteamUGCService.Mod steamMod = SteamUGCService.Instance != null ? SteamUGCService.Instance.FindMod(new PublishedFileId_t(id)) : null;
            return steamMod != null && steamMod.fileContentHandle != UGCHandle_t.Invalid && steamMod.fileContentHandle.m_UGCHandle != 0
                ? steamMod.fileContentHandle.m_UGCHandle + SteamFileSuffix
                : null;
        }

        /// <summary>mods\Steam folders with no list entry and no subscription: what a failed deletion left.</summary>
        private static int DeleteOrphanFolders(Manager manager, HashSet<string> subscriptions)
        {
            string root = Path.Combine(Manager.GetDirectory(), "Steam");
            if (!System.IO.Directory.Exists(root))
            {
                return 0;
            }
            HashSet<string> listed = new HashSet<string>();
            foreach (Mod mod in manager.mods)
            {
                if (mod.label.distribution_platform == Label.DistributionPlatform.Steam)
                {
                    listed.Add(mod.label.id);
                }
            }
            int n = 0;
            foreach (string folder in System.IO.Directory.GetDirectories(root))
            {
                string id = Path.GetFileName(folder);
                if (!listed.Contains(id) && Unsubscribed(subscriptions, id) && DeleteFolder(folder))
                {
                    n++;
                    Log.Info("mod cleanup: deleted the leftover folder of unsubscribed mod " + id);
                }
            }
            return n;
        }

        /// <summary>A folder named by a Workshop item number, directly in the game's mods\Steam folder: the only kind deleted.</summary>
        internal static bool IsWorkshopModFolder(string path)
        {
            string full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string root = Path.GetFullPath(Path.Combine(Manager.GetDirectory(), "Steam")).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string name = Path.GetFileName(full);
            return string.Equals(Path.GetDirectoryName(full), root, StringComparison.OrdinalIgnoreCase) &&
                name.Length > 0 && ulong.TryParse(name, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out _);
        }

        /// <summary>Deletes a folder, read-only files included; true when it is gone. Never shows the game's IO dialog.</summary>
        private static bool DeleteFolder(string path)
        {
            if (string.IsNullOrEmpty(path) || !System.IO.Directory.Exists(path))
            {
                return true;
            }
            if (!IsWorkshopModFolder(path))
            {
                Log.Info("mod cleanup: left alone " + path + ", not a Workshop mod's folder in the game's mods folder");
                return false;
            }
            try
            {
                foreach (string file in System.IO.Directory.GetFiles(path, "*", SearchOption.AllDirectories))
                {
                    File.SetAttributes(file, FileAttributes.Normal);
                }
                System.IO.Directory.Delete(path, true);
                return true;
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }
    }
}
