// AutoSuitDelivery probe. args:
//  "state"            every dock on the active world: outfit, waiting, configured, wantsSuit, autoRequested, chore, status
//  "empty:<cell>"     takes the suit out of that dock (drops it on the floor next to it), as if a Duplicant had taken it
//  "wait:<cell>:<s>"  unpause, wait up to s real seconds for an automatic request on that dock, then for a suit to arrive
//  "marker:<cell>"    checkpoint autoDeliver + user menu buttons
//  "press:<cell>:<text>" press the user-menu button with that text on the building at cell
using System.Collections;
using System.Linq;
using System.Text;
using GravitasToolkit.Features;
using UnityEngine;

namespace ToolkitTests
{
    public static class AutoSuitTest
    {
        public static string Dock(SuitLocker l)
        {
            var d = l.GetComponent<AutoSuitDock>();
            var smi = l.smi;
            var o = l.GetStoredOutfit();
            return "cell=" + Grid.PosToCell(l) + " outfit=" + (o != null ? o.name : "-") + " waiting=" + smi.sm.isWaitingForSuit.Get(smi) +
                   " configured=" + smi.sm.isConfigured.Get(smi) + " state=" + smi.GetCurrentState().name +
                   (d == null ? " (no AutoSuitDock)" : " wants=" + d.wantsSuit + " auto=" + d.autoRequested + " chore=" + d.HasAutoRequest + " emptySince=" + d.emptySince) +
                   " status=[" + string.Join("; ", Kit.StatusItems(l.gameObject).ToArray()) + "]";
        }

        static UserMenuScreen Menu() => Object.FindObjectsByType<UserMenuScreen>(FindObjectsSortMode.None).First(m => m.isActiveAndEnabled);
        static GameObject At(int cell) => Grid.Objects[cell, (int)ObjectLayer.Building];

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("AutoSuit " + arg, output);
            string[] a = arg.Split(':');
            if (a[0] == "state")
            {
                foreach (var l in Object.FindObjectsByType<SuitLocker>(FindObjectsSortMode.None).Where(x => x.GetMyWorldId() == Kit.ActiveWorld).OrderBy(x => Grid.PosToCell(x)))
                    r.Info(Dock(l));
            }
            else if (a[0] == "empty")
            {
                var l = At(int.Parse(a[1])).GetComponent<SuitLocker>();
                var o = l.GetStoredOutfit();
                if (r.Require(o != null, "dock has a suit"))
                {
                    l.GetComponent<Storage>().Drop(o.gameObject, true);
                    o.transform.SetPosition(Grid.CellToPosCBC(Grid.CellAbove(Grid.PosToCell(l)), Grid.SceneLayer.Ore));
                }
                yield return Kit.Frames(3);
                r.Info(Dock(l));
            }
            else if (a[0] == "wait")
            {
                var l = At(int.Parse(a[1])).GetComponent<SuitLocker>();
                var d = l.GetComponent<AutoSuitDock>();
                Kit.Unpause();
                SpeedControlScreen.Instance.SetSpeed(2);
                bool[] ok = { false };
                float t0 = GameClock.Instance.GetTime();
                yield return Kit.Until(() => d.HasAutoRequest || l.GetStoredOutfit() != null, float.Parse(a[2]), ok);
                r.Check(d.HasAutoRequest, "automatic request opened", "after " + (GameClock.Instance.GetTime() - t0).ToString("F0") + " game s; " + Dock(l));
                yield return Kit.Until(() => l.GetStoredOutfit() != null, float.Parse(a[2]), ok);
                r.Check(l.GetStoredOutfit() != null, "a suit arrived", "after " + (GameClock.Instance.GetTime() - t0).ToString("F0") + " game s; " + Dock(l));
                Kit.Pause();
            }
            else if (a[0] == "dropoff")
            {
                // A suited Duplicant returns their suit to a dock with an automatic request (SuitMarker's path).
                var l = At(int.Parse(a[1])).GetComponent<SuitLocker>();
                var d = l.GetComponent<AutoSuitDock>();
                r.Info(Dock(l));
                r.Check(d.HasAutoRequest, "dock has an automatic request");
                r.Check(l.CanDropOffSuit(), "CanDropOffSuit while auto-requesting");
                MinionIdentity suited = Kit.Dupes().FirstOrDefault(m => m.GetMyWorldId() == l.GetMyWorldId() &&
                    m.GetEquipment().GetSlot(Db.Get().AssignableSlots.Suit).assignable is Equippable e && e.GetComponent<KPrefabID>().HasTag(l.OutfitTags[0]));
                if (r.Require(suited != null, "a Duplicant wearing that suit kind"))
                {
                    r.Info("returning suit of " + suited.GetProperName());
                    l.UnequipFrom(suited.GetEquipment());
                    yield return Kit.Frames(3);
                    r.Check(l.GetStoredOutfit() != null, "suit docked", Dock(l));
                    r.Check(!d.HasAutoRequest, "automatic request ended");
                }
            }
            else if (a[0] == "spawn")
            {
                int cell = Kit.FindPlaceableCell("SuitLocker", Kit.CameraCell(), 30);
                var go = Kit.SpawnBuilding("SuitLocker", cell, out string fail);
                if (r.Require(go != null, "spawned dock", fail))
                {
                    yield return Kit.Frames(5);
                    var l = go.GetComponent<SuitLocker>();
                    r.Info("spawned at " + cell + ": " + Dock(l));
                    Kit.Unpause();
                    bool[] ok = { false };
                    yield return Kit.Until(() => l.GetComponent<AutoSuitDock>().HasAutoRequest, 15f, ok);
                    Kit.Pause();
                    r.Check(ok[0], "new dock without checkpoint asks at once", Dock(l));
                }
            }
            else if (a[0] == "copy")
            {
                int c1 = Kit.FindPlaceableCell("SuitMarker", Kit.CameraCell(), 30);
                var m1 = Kit.SpawnBuilding("SuitMarker", c1, out string f1);
                int c2 = Kit.FindPlaceableCell("SuitMarker", Kit.CameraCell(), 30);
                var m2 = Kit.SpawnBuilding("SuitMarker", c2, out string f2);
                if (r.Require(m1 != null && m2 != null, "spawned two checkpoints", f1 + " " + f2))
                {
                    yield return Kit.Frames(3);
                    m1.GetComponent<AutoSuitCheckpoint>().autoDeliver = false;
                    var s = m1.GetComponent<CopyBuildingSettings>();
                    r.Info("copy group on instance: " + s.copyGroupTag + " / target " + m2.GetComponent<CopyBuildingSettings>().copyGroupTag);
                    bool applied = CopyBuildingSettings.ApplyCopy(m2.GetComponent<KPrefabID>(), m1, m1.GetComponent<KPrefabID>(), s);
                    r.Check(applied, "ApplyCopy accepted");
                    r.Check(!m2.GetComponent<AutoSuitCheckpoint>().autoDeliver, "copied Stop Auto-Delivery");
                    m1.GetComponent<KSelectable>().gameObject.Trigger((int)GameHashes.Died);
                    Util.KDestroyGameObject(m1);
                    Util.KDestroyGameObject(m2);
                }
            }
            else if (a[0] == "marker")
            {
                var m = At(int.Parse(a[1]));
                var c = m.GetComponent<AutoSuitCheckpoint>();
                r.Info("autoDeliver=" + (c != null ? c.autoDeliver.ToString() : "no comp") + " copy=" + (m.GetComponent<CopyBuildingSettings>() != null));
                Kit.Deselect(); yield return Kit.Frames(3); Kit.Select(m);
                yield return Kit.Frames(5);
                r.Info("buttons: " + string.Join(" | ", Menu().buttonInfos.Select(b => b.text).ToArray()));
            }
            else if (a[0] == "press")
            {
                var go = At(int.Parse(a[1]));
                Kit.Select(go);
                yield return Kit.Frames(3);
                var b = Menu().buttonInfos.FirstOrDefault(x => x.text == a[2]);
                if (r.Require(b != null, "button " + a[2]))
                {
                    b.onClick();
                    yield return Kit.Frames(3);
                }
                r.Info("buttons now: " + string.Join(" | ", Menu().buttonInfos.Select(x => x.text).ToArray()));
            }
            r.Summary();
        }
    }
}


