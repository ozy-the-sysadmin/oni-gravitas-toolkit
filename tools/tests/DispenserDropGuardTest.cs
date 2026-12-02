// DispenserDropGuard: with Protect Drops on, items on an Automatic Dispenser's drop cell are refused to its own store
// errand and to storage of the same priority, allowed to higher-priority storage, and allowed again with the button or
// the option off. Then a live run: an open protected dispenser drops its sand and nothing stores it back.
// Sweepy, set down on the drop, leaves it with its dock at the dispenser's priority and sweeps it from a higher one.
// arg: "". Opens a room left of the Printing Pod in the default test save and builds a dispenser, a bin and a Sweepy's
// Dock there (removed afterwards); run it on a freshly loaded save, with -TimeoutSec 320 (about 4 minutes of game).
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GravitasToolkit.Features;
using UnityEngine;

namespace OniTests
{
    public static class DispenserDropGuardTest
    {
        static FetchChore StoreChore(FilteredStorage fs) =>
            fs?.fetchList?.FetchOrders.SelectMany(o => o.Chores).FirstOrDefault(c => c != null);

        static bool Fetchable(Pickupable p, FetchChore c) => c != null && p != null && FetchManager.IsFetchablePickup(p, c, c.destination);

        static void SetPriority(GameObject go, int value) =>
            go.GetComponent<Prioritizable>().SetMasterPriority(new PrioritySetting(PriorityScreen.PriorityClass.basic, value));

        static float SandIn(Storage s) => s == null ? 0f : s.items.Where(i => i != null && i.GetComponent<PrimaryElement>().ElementID == SimHashes.Sand).Sum(i => i.GetComponent<PrimaryElement>().Mass);

        static string Where(GameObject disp, GameObject bin, GameObject dock, Storage dustbin, List<int> zone, out float inZone, out float inDisp, out float inBin, out float swept)
        {
            inDisp = SandIn(disp.GetComponent<Storage>());
            inBin = SandIn(bin.GetComponent<Storage>());
            swept = SandIn(dustbin) + (dock != null ? SandIn(dock.GetComponent<SweepBotStation>().sweepStorage) : 0f);
            float kg = 0f;
            foreach (int c in zone)
            {
                for (var item = Grid.Objects[c, (int)ObjectLayer.Pickupables]?.GetComponent<Pickupable>()?.objectLayerListItem; item != null; item = item.nextItem)
                {
                    var pe = item.gameObject.GetComponent<PrimaryElement>();
                    if (pe != null && pe.ElementID == SimHashes.Sand) kg += pe.Mass;
                }
            }
            inZone = kg;
            return "dispenser " + inDisp.ToString("F1") + " kg, bin " + inBin.ToString("F1") + " kg, Sweepy and dock " + swept.ToString("F1") + " kg, zone " + inZone.ToString("F1") + " kg";
        }

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("DispenserDropGuard", output);
            var feature = Kit.Feature("DispenserDropGuard");
            if (!r.Require(feature != null && feature.Active, "feature active", feature == null ? "missing" : (feature.Broken ? "broken" : "off"))) { r.Summary(); yield break; }

            var made = new List<GameObject>();
            var zone = new List<int>();
            Tag sandTag = SimHashes.Sand.CreateTag();
            try
            {
                // Open a room on the left of the Printing Pod's room, on a granite floor, so the Duplicants can reach it.
                var dupe = Kit.Dupes().FirstOrDefault();
                GameObject pod = Kit.FindOne("Headquarters");
                if (!r.Require(dupe != null && pod != null, "a Duplicant and the Printing Pod")) { r.Summary(); yield break; }
                Grid.CellToXY(Grid.PosToCell(pod), out int px, out int dy);
                int lx = px - 5;
                for (int x = lx - 12; x <= px - 2; x++)
                {
                    if (x < lx) SimMessages.ReplaceAndDisplaceElement(Grid.XYToCell(x, dy - 1), SimHashes.Granite, CellEventLogger.Instance.SandBoxTool, 1000f, 293f);
                    for (int y = dy; y <= dy + 2; y++)
                    {
                        int c = Grid.XYToCell(x, y);
                        if (Grid.Objects[c, (int)ObjectLayer.Building] != null) continue;
                        if (x == lx - 12) SimMessages.ReplaceAndDisplaceElement(c, SimHashes.Granite, CellEventLogger.Instance.SandBoxTool, 1000f, 293f);
                        else SimMessages.ReplaceAndDisplaceElement(c, SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1.2f, 293f);
                        Grid.Reveal(c);
                    }
                }
                yield return TestLab.RunFor(1f);
                r.Info("room left wall at x " + lx + ", floor y " + (dy - 1));
                GameObject disp = Kit.SpawnBuilding(ObjectDispenserConfig.ID, Grid.XYToCell(lx - 10, dy), out string df);
                if (!r.Require(disp != null, "dispenser built", df)) { r.Summary(); yield break; }
                made.Add(disp);
                GameObject bin = Kit.SpawnBuilding("StorageLocker", Grid.XYToCell(lx - 6, dy), out string bf);
                if (!r.Require(bin != null, "bin built", bf)) { r.Summary(); yield break; }
                made.Add(bin);
                yield return TestLab.RunFor(1f);
                var od = disp.GetComponent<ObjectDispenser>();
                od.smi.SetSwitchState(false);
                disp.GetComponent<TreeFilterable>().UpdateFilters(new HashSet<Tag> { sandTag });
                bin.GetComponent<TreeFilterable>().UpdateFilters(new HashSet<Tag> { sandTag });
                SetPriority(disp, 5);
                SetPriority(bin, 5);
                var setting = disp.GetComponent<DispenserDropGuardSetting>();
                if (!r.Require(setting != null, "dispenser has the setting component")) { r.Summary(); yield break; }

                DispenserDropGuard.CollectZone(od, zone);
                r.Info("dispenser " + Grid.PosToCell(disp) + " zone " + string.Join(",", zone.Select(c => c.ToString()).ToArray()) + " bin " + Grid.PosToCell(bin));
                if (!r.Require(zone.Count > 0, "a drop zone")) { r.Summary(); yield break; }
                GameObject sandGo = TestLab.SpawnKg(SimHashes.Sand, zone[0], 50f);
                made.Add(sandGo);
                yield return Kit.Frames(10);
                var sand = sandGo.GetComponent<Pickupable>();
                int sandCell = sand.cachedCell;
                r.Info("sand at " + sandCell);
                r.Check(zone.Contains(sandCell), "sand lies in the zone", sandCell.ToString());

                FetchChore dChore = StoreChore(od.filteredStorage);
                FetchChore bChore = StoreChore(bin.GetComponent<StorageLocker>().filteredStorage);
                if (!r.Require(dChore != null && bChore != null, "store errands for sand", "dispenser " + (dChore != null) + " bin " + (bChore != null))) { r.Summary(); yield break; }
                r.Info("chore types: " + dChore.choreType.Id + ", " + bChore.choreType.Id);

                // A pile a Duplicant has already reserved is refused by the game itself: run on a fresh colony.
                r.Info("sand unreserved " + sand.UnreservedFetchAmount + " kg");
                r.Check(Fetchable(sand, dChore), "unprotected: dispenser may store its drop (base game)");
                r.Check(Fetchable(sand, bChore), "unprotected: bin may store it (base game)");
                r.Check(!disp.GetComponent<KSelectable>().HasStatusItem(DispenserDropGuard.ProtectedStatus), "no status while unprotected");

                setting.SetProtect(true);
                r.Check(disp.GetComponent<KSelectable>().HasStatusItem(DispenserDropGuard.ProtectedStatus), "status shown once protected");
                r.Check(zone.All(c => DispenserDropGuard.Zone.ContainsKey(c)), "zone registered");
                r.Check(!Fetchable(sand, dChore), "protected: dispenser refused");
                r.Check(!Fetchable(sand, bChore), "protected: bin at the same priority refused");

                SetPriority(bin, 7);
                yield return Kit.Frames(2);
                r.Info("bin chore priority " + bChore.masterPriority.priority_value + ", dispenser " + disp.GetComponent<Prioritizable>().GetMasterPriority().priority_value);
                r.Check(Fetchable(sand, bChore), "protected: bin at a higher priority allowed");
                r.Check(!Fetchable(sand, dChore), "protected: dispenser still refused");
                SetPriority(bin, 3);
                yield return Kit.Frames(2);
                r.Check(!Fetchable(sand, bChore), "protected: bin at a lower priority refused");

                // Outside the zone nothing changes.
                int outside = Grid.OffsetCell(Grid.PosToCell(bin), 0, 0);
                GameObject farGo = TestLab.SpawnKg(SimHashes.Sand, outside, 20f);
                made.Add(farGo);
                yield return Kit.Frames(10);
                var far = farGo.GetComponent<Pickupable>();
                r.Check(!DispenserDropGuard.Zone.ContainsKey(far.cachedCell), "second pile outside the zone", far.cachedCell.ToString());
                r.Check(Fetchable(far, dChore), "outside the zone: dispenser may store it");

                // Option off: everything as in the base game, the setting kept; on again: protected again.
                TestLab.SetOpt("DispenserDropGuard=false", output);
                yield return Kit.Frames(2);
                r.Check(DispenserDropGuard.Zone.Count == 0, "option off: no zone");
                r.Check(Fetchable(sand, dChore), "option off: dispenser may store its drop");
                r.Check(!disp.GetComponent<KSelectable>().HasStatusItem(DispenserDropGuard.ProtectedStatus), "option off: no status");
                r.Check(setting.protectDrops, "option off: setting kept");
                TestLab.SetOpt("DispenserDropGuard=true", output);
                yield return Kit.Frames(2);
                r.Check(!Fetchable(sand, dChore), "option on again: dispenser refused again");

                // Unprotect with the button.
                setting.SetProtect(false);
                r.Check(Fetchable(sand, dChore), "button off: dispenser may store its drop");
                r.Check(!DispenserDropGuard.Zone.Keys.Any(zone.Contains), "button off: zone released");

                // Live. A Sweepy's Dock beside the bin, its Sweepy made from copper put in its material storage.
                GameObject dock = Kit.SpawnBuilding(SweepBotStationConfig.ID, Grid.XYToCell(lx - 3, dy), out string sf);
                r.Check(dock != null, "dock built", sf);
                Storage dustbin = null;
                if (dock != null)
                {
                    made.Add(dock);
                    var station = dock.GetComponent<SweepBotStation>();
                    station.botMaterialStorage.Store(TestLab.SpawnKg(SimHashes.Copper, Grid.PosToCell(dock), SweepBotConfig.MASS), true);
                    station.MakeNewSweepBot();
                    yield return TestLab.RunFor(4f);
                    GameObject bot = station.sweepBot?.Get()?.gameObject;
                    r.Check(bot != null, "Sweepy made");
                    if (bot != null)
                    {
                        made.Add(bot);
                        dustbin = bot.GetComponents<Storage>()[1];
                        // The dock has no power here: a full battery keeps Sweepy sweeping for the whole test.
                        var battery = Db.Get().Amounts.InternalBattery.Lookup(bot);
                        r.Info("Sweepy battery " + (battery != null ? battery.value.ToString("F0") : "-"));
                        TestLab.Fill(battery, true);
                    }
                    SetPriority(dock, 5);
                }

                // Open and protected: the dispenser drops what it holds and nothing stores it back.
                setting.SetProtect(true);
                SetPriority(bin, 5);
                Util.KDestroyGameObject(farGo);
                disp.GetComponent<Storage>().Store(TestLab.SpawnKg(SimHashes.Sand, Grid.PosToCell(disp), 30f), true);
                od.smi.SetSwitchState(true);
                yield return TestLab.RunFor(90f);
                string where = Where(disp, bin, dock, dustbin, zone, out float inZone, out float inDisp, out float inBin, out float swept);
                r.Info("protected, 90 s: " + where);
                r.Check(inDisp < 0.01f, "open protected dispenser holds nothing");
                r.Check(inBin < 0.01f, "bin at the same priority took nothing");
                r.Check(swept < 0.01f, "Sweepy with its dock at the same priority took nothing");
                r.Check(inZone > 79f, "the sand stays in the zone");

                // Sweepy set down on the drop and made to look for something to sweep there (its "pause" state does that
                // on every cell it reaches): with its dock at the dispenser's priority it leaves the drop; above, it takes it.
                GameObject sweepy = dock != null ? dock.GetComponent<SweepBotStation>().sweepBot?.Get()?.gameObject : null;
                // Between sweeps (unloading, bored, charging) it has no sweeping state: wait for the next one.
                if (sweepy != null)
                {
                    yield return TestLab.RunUntil(() => sweepy.GetSMI<SweepStates.Instance>() != null, 60f, new bool[1]);
                }
                var sweeping = sweepy != null ? sweepy.GetSMI<SweepStates.Instance>() : null;
                r.Info("Sweepy " + (sweepy != null ? "at " + Grid.PosToCell(sweepy) : "missing") + ", sweeping " + (sweeping != null));
                if (r.Require(sweeping != null, "Sweepy is sweeping"))
                {
                    int dropCell = zone[zone.Count - 1];
                    for (int prio = 5; prio <= 7; prio += 2)
                    {
                        SetPriority(dock, prio);
                        sweepy.transform.SetPosition(Grid.CellToPosCBC(dropCell, Grid.SceneLayer.Creatures));
                        sweeping.GoTo(sweeping.sm.pause);
                        yield return Kit.Frames(3);
                        where = Where(disp, bin, dock, dustbin, zone, out inZone, out inDisp, out inBin, out swept);
                        r.Info("Sweepy on the drop, dock at " + prio + ": " + where);
                        if (prio == 5) r.Check(swept < 0.01f, "Sweepy, dock at the same priority: leaves the drop");
                        else r.Check(swept > 0.01f, "Sweepy, dock at a higher priority: sweeps the drop");
                    }
                    SetPriority(dock, 5);
                }

                // Control: unprotected, the drop is stored again (the loop the button stops).
                setting.SetProtect(false);
                float zoneBefore = inZone;
                yield return TestLab.RunFor(90f);
                where = Where(disp, bin, dock, dustbin, zone, out inZone, out inDisp, out inBin, out swept);
                r.Info("unprotected, 90 s: " + where);
                r.Check(inZone < zoneBefore - 0.01f || inDisp > 0.01f, "unprotected: the drop is collected again (base game)");
            }
            finally
            {
                Kit.Pause();
                TestLab.SetOpt("DispenserDropGuard=true", null);
                foreach (GameObject go in made)
                {
                    if (go != null) Util.KDestroyGameObject(go);
                }
                foreach (var go in Kit.Find("Sand").Where(g => g != null && zone.Contains(Grid.PosToCell(g))).ToList())
                {
                    Util.KDestroyGameObject(go);
                }
            }
            r.Summary();
        }
    }
}
