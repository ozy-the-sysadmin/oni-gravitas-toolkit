using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using GravitasToolkit.Features;
using KMod;
using HarmonyLib;
using Directory = System.IO.Directory;

namespace OniTests
{
    /// <summary>
    /// ModCleanup on fake Workshop entries in the run home's mod list (ids Steam has no subscription for), plus one real
    /// subscription that must stay. Background only: it writes the run home's mods.json.
    /// </summary>
    public static class ModCleanupTest
    {
        private const string Stale = "1000000001", Pending = "1000000002", Loaded = "1000000003", Locked = "1000000004";

        private static Mod Add(Manager manager, string id, Mod.Status status)
        {
            Mod mod = new Mod
            {
                label = new Label { distribution_platform = Label.DistributionPlatform.Steam, id = id, title = "Cleanup test " + id, version = 1 },
                status = status,
                enabledForDlc = new List<string>(),
                staticID = "CleanupTest" + id,
                title = "Cleanup test " + id,
            };
            Directory.CreateDirectory(mod.label.install_path);
            File.WriteAllText(Path.Combine(mod.label.install_path, "mod.yaml"), "title: test\n");
            mod.SetEnabledForActiveDlc(true);
            manager.mods.Add(mod);
            return mod;
        }

        private static bool Listed(Manager manager, string id) => manager.mods.Exists(m => m.label.id == id);

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("ModCleanup", output);
            Manager manager = Global.Instance.modManager;
            r.Check(SteamManager.Initialized, "Steam is running");
            bool wasOn = GravitasToolkit.Core.Options.Instance.ModCleanup;
            if (!Kit.Feature("ModCleanup").Active)
            {
                GravitasToolkit.Core.Options.Instance.ModCleanup = true;
                GravitasToolkit.Core.FeatureRegistry.ApplyOptions();
            }
            r.Check(Kit.Feature("ModCleanup").Active, "feature active");
            string mj = Path.Combine(Manager.GetDirectory(), "mods.json");
            r.Check(mj.Replace('\\', '/').Contains("/.oniprobe/"), "working in a run home", mj);
            if (!mj.Replace('\\', '/').Contains("/.oniprobe/"))
            {
                r.Summary();
                yield break;
            }

            // A real subscription (if the account has any) must stay.
            string keep = null;
            List<string> subs = ModCleanup.SubscribedIds();
            output.AppendLine("  Steam client: " + subs.Count + " subscriptions");
            foreach (string sub in subs)
            {
                r.Check(ModCleanup.Subscribed(sub) == true, "item state agrees: subscribed", sub);
            }
            {
                foreach (string id in subs)
                {
                    // An id with no entry and no folder of its own in the run home: nothing real is touched.
                    if (!Listed(manager, id) && !Directory.Exists(Path.Combine(Manager.GetDirectory(), "Steam", id)))
                    {
                        keep = id;
                        break;
                    }
                }
            }
            Mod kept = keep == null ? null : Add(manager, keep, Mod.Status.Installed);

            Mod stale = Add(manager, Stale, Mod.Status.Installed);
            Mod pending = Add(manager, Pending, Mod.Status.UninstallPending);
            Mod loaded = Add(manager, Loaded, Mod.Status.Installed);
            loaded.loaded_content = Content.DLL;
            Mod locked = Add(manager, Locked, Mod.Status.Installed);
            FileStream hold = new FileStream(Path.Combine(locked.label.install_path, "mod.yaml"), FileMode.Open, FileAccess.Read, FileShare.None);
            try
            {
                ModCleanup.Run(quitting: false);
                yield return null;
                r.Check(!Listed(manager, Stale), "unsubscribed, not loaded: removed from the list");
                r.Check(!Directory.Exists(stale.label.install_path), "unsubscribed, not loaded: folder deleted");
                r.Check(!Listed(manager, Pending), "stuck pending uninstall: removed");
                r.Check(Listed(manager, Loaded), "loaded: kept");
                r.Equal(Mod.Status.Installed, loaded.status, "loaded: never marked here (only the game's own unsubscribe does)");
                r.Check(loaded.IsEnabledForActiveDlc(), "loaded: never switched off here");
                r.Check(!Listed(manager, Locked), "folder cannot be deleted: entry removed anyway");
                r.Check(Directory.Exists(locked.label.install_path), "locked folder still there (set-up)");
                if (kept != null)
                {
                    r.Check(Listed(manager, keep), "subscribed mod kept", keep);
                    r.Check(kept.IsEnabledForActiveDlc(), "subscribed mod still enabled");
                }
                else
                {
                    output.AppendLine("  (no subscription on this account to check that one stays)");
                }
                string saved = File.ReadAllText(mj);
                r.Check(!saved.Contains(Stale) && !saved.Contains(Pending) && !saved.Contains(Locked), "mods.json saved without the removed entries");
            }
            finally
            {
                hold.Dispose();
            }

            ModCleanup.Run(quitting: false);
            r.Check(!Directory.Exists(locked.label.install_path), "leftover folder deleted on a later run");

            ModCleanup.Run(quitting: true);
            r.Check(Listed(manager, Loaded), "loaded, not marked by the game: kept when the game quits");
            loaded.status = Mod.Status.UninstallPending;
            loaded.SetEnabledForActiveDlc(false);
            ModCleanup.Run(quitting: false);
            r.Check(Listed(manager, Loaded), "loaded, marked by the game: kept while running");
            ModCleanup.Run(quitting: true);
            r.Check(!Listed(manager, Loaded), "loaded, marked by the game: removed when the game quits");

            // Pending reinstalls whose file is an older upload's.
            string uploads = Path.Combine(Manager.GetDirectory(), "cleanup-test-uploads");
            Directory.CreateDirectory(uploads);
            string current = Path.Combine(uploads, "222_legacy.bin");
            File.WriteAllText(current, "zip");
            Mod gone = Add(manager, Stale, Mod.Status.ReinstallPending);
            gone.reinstall_path = Path.Combine(uploads, "111_legacy.bin");
            Mod present = Add(manager, Pending, Mod.Status.ReinstallPending);
            present.reinstall_path = current;
            Mod folderItem = Add(manager, Locked, Mod.Status.ReinstallPending);
            folderItem.reinstall_path = folderItem.label.install_path;
            int moved = ModCleanup.RepairReinstallPaths(manager);
            r.Equal(1, moved, "one path moved to the current upload");
            r.Equal(ModCleanup.KeptCopy(Stale), gone.reinstall_path, "reinstall from a missing file: the folder's only file, kept as a copy");
            r.Check(File.Exists(ModCleanup.KeptCopy(Stale)) && File.ReadAllText(ModCleanup.KeptCopy(Stale)) == "zip", "copy holds the current upload");
            r.Equal(ModCleanup.KeptCopy(Pending), present.reinstall_path, "reinstall from an existing file: kept as a copy");
            r.Equal(folderItem.label.install_path, folderItem.reinstall_path, "reinstall from a folder: unchanged");

            // Mod Updater's case: its download is deleted after the game was told to reinstall from it.
            string download = Path.Combine(uploads, Pending + ".zip");
            File.WriteAllText(download, "updater");
            present.reinstall_path = download;
            manager.Save();
            File.Delete(download);
            r.Equal(ModCleanup.KeptCopy(Pending), present.reinstall_path, "the game's own save keeps a copy");
            r.Check(File.Exists(present.reinstall_path) && File.ReadAllText(present.reinstall_path) == "updater",
                "download deleted afterwards: the reinstall file is still there");
            manager.Save();
            r.Equal("updater", File.ReadAllText(present.reinstall_path), "a later save leaves the copy as it is");

            // After the game used them (it clears the paths at start), the copies go.
            ModCleanup.Run(quitting: false);
            r.Check(File.Exists(ModCleanup.KeptCopy(Pending)), "copy still named: kept");
            gone.reinstall_path = null;
            present.reinstall_path = null;
            ModCleanup.Run(quitting: false);
            r.Check(!File.Exists(ModCleanup.KeptCopy(Stale)) && !File.Exists(ModCleanup.KeptCopy(Pending)), "used copies deleted");

            // With Steam's details (a real single-file subscription): the current upload's file wins over an old one still there.
            bool ruleChecked = false;
            foreach (string id in subs)
            {
                string name = ModCleanup.CurrentUploadName(ulong.Parse(id));
                if (name == null)
                {
                    continue;
                }
                string both = Path.Combine(uploads, id);
                Directory.CreateDirectory(both);
                string old = Path.Combine(both, "111_legacy.bin");
                File.WriteAllText(old, "old");
                r.Check(ModCleanup.CurrentUploadFile(id, both, old) == null, "current upload not downloaded yet: no change", id);
                File.WriteAllText(Path.Combine(both, name), "zip");
                r.Check(ModCleanup.CurrentUploadFile(id, both, old) == Path.Combine(both, name), "old upload's file still there: the current upload's file wins", id + " " + name);
                ruleChecked = true;
                break;
            }
            if (!ruleChecked)
            {
                // A run home loads no Workshop mod, so Steam's item details are only there in a player's own game.
                output.AppendLine("  (no Steam item details in this game: current-upload rule not checked)");
            }
            manager.mods.RemoveAll(m => m.title.StartsWith("Cleanup test", StringComparison.Ordinal));
            Directory.Delete(uploads, true);
            foreach (Mod made in new[] { gone, present, folderItem })
            {
                if (made != null && Directory.Exists(made.label.install_path))
                {
                    Directory.Delete(made.label.install_path, true);
                }
            }

            // Restore: the fake subscribed entry and anything left.
            foreach (string id in new[] { keep, Stale, Pending, Loaded, Locked })
            {
                if (id != null)
                {
                    manager.mods.RemoveAll(m => m.label.id == id && m.title.StartsWith("Cleanup test", StringComparison.Ordinal));
                }
            }
            if (kept != null && Directory.Exists(kept.label.install_path))
            {
                Directory.Delete(kept.label.install_path, true);
            }
            manager.Save();
            if (!wasOn)
            {
                GravitasToolkit.Core.Options.Instance.ModCleanup = false;
                GravitasToolkit.Core.FeatureRegistry.ApplyOptions();
            }
            r.Summary();
        }
    }
}
