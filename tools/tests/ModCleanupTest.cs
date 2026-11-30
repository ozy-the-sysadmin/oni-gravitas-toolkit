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
                r.Check(Listed(manager, Loaded), "loaded: kept until quit");
                r.Equal(Mod.Status.UninstallPending, loaded.status, "loaded: marked pending");
                r.Check(!loaded.IsEnabledForActiveDlc(), "loaded: switched off");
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

            loaded.loaded_content = 0;
            ModCleanup.Run(quitting: true);
            r.Check(!Listed(manager, Loaded), "loaded: removed when the game quits");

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
            r.Summary();
        }
    }
}
