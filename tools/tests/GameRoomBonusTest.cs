// MoreRooms, the bonuses in the game's own rooms. Carves a sealed lab of three rooms near the Duplicants:
// a Hospital (Triage Cot, Sick Bay, Outhouse, Mess Table), a Kitchen (Spice Grinder, Electric Grill, Refrigerator) and
// a Greenhouse (Farm Station, a Nosh Sprout). Checks the room types, the cot's Hospital care effect on a patient (and its
// removal when the patient leaves or the option goes off), the doctor and cooking speed boosts and their status items,
// each option switching its bonus at once both ways, and fertilizer lasting 25% longer in the Greenhouse.
// The colony is never saved.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using Klei.AI;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class GameRoomBonusTest
    {
        private const int W = 36, H = 7;
        private static readonly int[][] Interiors = { new[] { 1, 1, 11, 5 }, new[] { 13, 1, 22, 5 }, new[] { 24, 1, 34, 5 } };

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("GameRoomBonus", o);
            Kit.Pause();
            r.Check(Kit.Feature("MoreRooms").Active, "MoreRooms active");
            SetOpt("MoreRoomsHospitalBonus=True", o);
            SetOpt("MoreRoomsKitchenBonus=True", o);
            SetOpt("MoreRoomsGreenhouseBonus=True", o);

            int[] lab = FindLab();
            if (!r.Require(lab != null, "lab place found")) { r.Summary(); yield break; }
            int x0 = lab[0], y0 = lab[1];
            o.Append("  lab at ").Append(x0).Append(',').Append(y0).Append('\n');
            int At(int x, int y) => Grid.XYToCell(x0 + x, y0 + y);
            yield return Carve(x0, y0, W, H, Interiors, new int[1]);

            GameObject cot = Build("MedicalCot", At(2, 1), o, "hospital");
            GameObject sickBay = Build("DoctorStation", At(6, 1), o, "hospital");
            Build("Outhouse", At(9, 1), o, "hospital");
            Build("DiningTable", At(11, 1), o, "hospital");
            Build("SpiceGrinder", At(14, 1), o, "kitchen");
            GameObject grill = Build("CookingStation", At(18, 1), o, "kitchen");
            Build("Refrigerator", At(21, 1), o, "kitchen");
            Build("FarmStation", At(25, 1), o, "greenhouse");
            GameObject plant = Spawn("BeanPlant", At(30, 1), Grid.SceneLayer.BuildingBack);
            yield return RunFor(2f);

            r.Equal("Hospital", RoomOf(cot), "hospital room");
            r.Equal("Kitchen", RoomOf(grill), "kitchen room");
            r.Equal("Farm", RoomOf(Kit.Find("FarmStation").OrderBy(g => Grid.GetCellDistance(Kit.Cell(g), At(25, 1))).First()), "greenhouse room");

            // Doctor and cooking speed
            Workable doctor = sickBay.GetComponent<DoctorStationDoctorWorkable>();
            Workable cook = grill.GetComponent<ComplexFabricatorWorkable>();
            r.Equal("1.25", K(1f + doctor.GetTotalEfficiencyBoost()), "doctor efficiency in a Hospital");
            r.Equal("1.1", K(1f + cook.GetTotalEfficiencyBoost()), "cooking efficiency in a Kitchen");
            r.Check(Kit.StatusItems(sickBay).Any(s => s.Contains("Hospital")), "Sick Bay status", string.Join(" | ", Kit.StatusItems(sickBay)));
            r.Check(Kit.StatusItems(grill).Any(s => s.Contains("Kitchen")), "grill status", string.Join(" | ", Kit.StatusItems(grill)));

            // Hospital care on the cot's patient
            Clinic clinic = cot.GetComponent<Clinic>();
            MinionIdentity patient = Kit.Dupes().FirstOrDefault(m => m.GetComponent<WorkerBase>() != null && !m.HasTag(GameTags.Minions.Models.Bionic));
            if (r.Require(patient != null, "a patient"))
            {
                WorkerBase worker = patient.GetComponent<WorkerBase>();
                Effects effects = patient.GetComponent<Effects>();
                // The game's own OnStartWork needs a Duplicant really working there; the patches are checked as attached,
                // then their bodies are called the way Harmony calls them.
                MethodInfo gameStart = typeof(Clinic).GetMethod("OnStartWork", BindingFlags.Instance | BindingFlags.NonPublic);
                MethodInfo gameStop = typeof(Clinic).GetMethod("OnStopWork", BindingFlags.Instance | BindingFlags.NonPublic);
                r.Check(HarmonyLib.Harmony.GetPatchInfo(gameStart)?.Postfixes.Any(p => p.PatchMethod.Name == "Clinic_OnStartWork_Postfix") == true, "Clinic.OnStartWork patched");
                r.Check(HarmonyLib.Harmony.GetPatchInfo(gameStop)?.Postfixes.Any(p => p.PatchMethod.Name == "Clinic_OnStopWork_Postfix") == true, "Clinic.OnStopWork patched");
                Type moreRooms = typeof(GravitasToolkit.Features.MoreRooms);
                MethodInfo startPost = moreRooms.GetMethod("Clinic_OnStartWork_Postfix", BindingFlags.Static | BindingFlags.NonPublic);
                MethodInfo stopPost = moreRooms.GetMethod("Clinic_OnStopWork_Postfix", BindingFlags.Static | BindingFlags.NonPublic);
                PropertyInfo workerProp = typeof(Workable).GetProperty("worker");
                System.Action startCot = () => { workerProp.SetValue(clinic, worker); startPost.Invoke(null, new object[] { clinic, worker }); };
                System.Action stopCot = () => { stopPost.Invoke(null, new object[] { worker }); workerProp.SetValue(clinic, null); };
                AttributeInstance hp = Db.Get().Amounts.HitPoints.deltaAttribute.Lookup(patient);
                float before = hp.GetTotalValue();
                startCot();
                r.Check(effects.HasEffect("GravitasToolkit_HospitalCare"), "Hospital care while on the cot");
                r.Equal("0.025", K(hp.GetTotalValue() - before), "health per second added");
                stopCot();
                r.Check(!effects.HasEffect("GravitasToolkit_HospitalCare"), "removed when leaving the cot");

                // Live switch while a patient lies there
                startCot();
                SetOpt("MoreRoomsHospitalBonus=False", o);
                r.Check(!effects.HasEffect("GravitasToolkit_HospitalCare"), "option off removes Hospital care");
                r.Equal("1", K(1f + doctor.GetTotalEfficiencyBoost()), "option off: doctor efficiency vanilla");
                r.Check(!Kit.StatusItems(sickBay).Any(s => s.Contains("Hospital")), "option off: no status");
                SetOpt("MoreRoomsHospitalBonus=True", o);
                r.Check(effects.HasEffect("GravitasToolkit_HospitalCare"), "option on gives it back");
                r.Equal("1.25", K(1f + doctor.GetTotalEfficiencyBoost()), "option on: doctor efficiency back");
                stopCot();
                r.Check(!effects.HasEffect("GravitasToolkit_HospitalCare"), "removed again");

                // Fertilizer in the Greenhouse
                Tinkerable tinkerable = plant.GetComponent<Tinkerable>();
                Effects plantEffects = plant.GetComponent<Effects>();
                MethodInfo complete = typeof(Tinkerable).GetMethod("OnCompleteWork", BindingFlags.Instance | BindingFlags.NonPublic);
                if (r.Require(tinkerable != null && plantEffects != null, "Nosh Sprout is tinkerable", plant == null ? "no plant" : string.Join(",", plant.GetComponents<Component>().Select(c => c.GetType().Name))))
                {
                    SetOpt("MoreRoomsGreenhouseBonus=False", o);
                    complete.Invoke(tinkerable, new object[] { worker });
                    float vanilla = plantEffects.Get("FarmTinker")?.timeRemaining ?? 0f;
                    plantEffects.Remove("FarmTinker");
                    SetOpt("MoreRoomsGreenhouseBonus=True", o);
                    complete.Invoke(tinkerable, new object[] { worker });
                    float boosted = plantEffects.Get("FarmTinker")?.timeRemaining ?? 0f;
                    o.Append("  fertilizer ").Append(K(vanilla)).Append(" s -> ").Append(K(boosted)).Append(" s\n");
                    r.Check(vanilla > 0f && Mathf.Abs(boosted / vanilla - 1.25f) < 0.01f, "fertilizer lasts 25% longer");
                }
            }

            // Kitchen switch
            SetOpt("MoreRoomsKitchenBonus=False", o);
            r.Equal("1", K(1f + cook.GetTotalEfficiencyBoost()), "kitchen off: vanilla");
            SetOpt("MoreRoomsKitchenBonus=True", o);
            r.Equal("1.1", K(1f + cook.GetTotalEfficiencyBoost()), "kitchen on again");

            // Whole feature off at run time: every bonus stops
            SetOpt("MoreRooms=False", o);
            r.Equal("1", K(1f + doctor.GetTotalEfficiencyBoost()), "MoreRooms off: doctor vanilla");
            r.Equal("1", K(1f + cook.GetTotalEfficiencyBoost()), "MoreRooms off: cooking vanilla");
            SetOpt("MoreRooms=True", o);
            r.Equal("1.1", K(1f + cook.GetTotalEfficiencyBoost()), "MoreRooms on: cooking back");
            r.Summary();
        }

        private static string RoomOf(GameObject go)
        {
            Room room = go == null ? null : Game.Instance.roomProber.GetRoomOfGameObject(go);
            return room?.roomType?.Id ?? "none";
        }

        private static int[] FindLab()
        {
            MinionIdentity dupe = Kit.Dupes().OrderBy(m => m.GetProperName()).FirstOrDefault();
            if (dupe == null) return null;
            int world = dupe.GetMyWorldId();
            WorldContainer wc = ClusterManager.Instance.GetWorld(world);
            Vector2I c = Grid.PosToXY(dupe.transform.position);
            var spots = new List<Vector2I>();
            for (int y = (int)wc.minimumBounds.y + 4; y <= (int)wc.maximumBounds.y - 4 - H; y += 3)
                for (int x = (int)wc.minimumBounds.x + 4; x <= (int)wc.maximumBounds.x - 4 - W; x += 3)
                    spots.Add(new Vector2I(x, y));
            foreach (Vector2I v in spots.OrderBy(v => Math.Abs(v.x + W / 2 - c.x) + Math.Abs(v.y + H / 2 - c.y)))
                if (Fits(v.x, v.y, world)) return new[] { v.x, v.y };
            return null;
        }

        private static bool Fits(int x0, int y0, int world)
        {
            for (int y = y0 - 1; y < y0 + H + 1; y++)
                for (int x = x0 - 1; x < x0 + W + 1; x++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (!Grid.IsValidCell(cell) || Grid.WorldIdx[cell] != world || Grid.Element[cell].id == SimHashes.Unobtanium) return false;
                    if (Grid.Temperature[cell] > 318f || (Grid.Element[cell].IsLiquid && Grid.Mass[cell] > 50f)) return false;
                    for (int l = 0; l < (int)ObjectLayer.NumLayers; l++)
                        if (Grid.Objects[cell, l] != null) return false;
                }
            return true;
        }
    }
}
