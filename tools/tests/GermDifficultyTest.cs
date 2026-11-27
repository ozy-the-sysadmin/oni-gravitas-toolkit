// GermDifficulty: the Germs world setting. Steps (';'-separated) in a colony unless said otherwise:
//   lab            carves a sealed Neutronium lab beside the Printing Pod (origin in germdifficulty.txt): a 3x3 oxygen
//                  chamber, a food chamber, a Duplicant chamber, a one-cell wading pool, a Planter Box with a Bristle
//                  Blossom; moves Duplicants 0 and 2 into their chambers
//   db             the database at each level (rules, Food Poisoning length and stamina), then the colony's own level again
//   level:<L>      sets the colony's level (Default, Hardy, Virulent) in the game's settings and applies it as a load does
//   measure:<L>    sets the level (or "-": keeps what the colony has, for "vanilla after Virulent") and measures in one
//                  280 s run: Slimelung half-life in the oxygen chamber, Food Poisoning doubling time on food spawned
//                  before the level was set, the untreated recovery factor (Minor, Major, doctored), Food Poisoning
//                  length and stamina, a Food Poisoning patient's body (seed, growth, cap, 5 % onto a picked-up item),
//                  wading, and the germs a harvest gets from germy irrigation
//   save:<L>:<n>   sets the level, saves ToolkitTest\<n>.sav and checks whether the save body names the setting
//   loaded:<L>     after a load: the colony's level, the database and the saved entry
//   off:<L>        after a load with the option off at launch: not patched, vanilla rules, the saved entry kept inert
//   menu           pauses and quits to the main menu
//   gen:<L>:<seed> main menu: New Game, the New colony window's set-up with the level and seed, Start
//   wait           waits for Duplicant selection (call again while it generates)
//   embark:<n>     Duplicant selection: save path ToolkitTest\<n>.sav, Embark, waits for the colony and its first save
//   germs:<L>:<n>  in the new colony: level and rules applied; germ totals per type written to <n> in the state folder;
//                  with L not Default, compared with the Default totals written before (gen of the same seed)
//   nc:<scale>     main menu: New colony window, Game settings sheet scrolled to the World group, the Germs "?" pinned
//   game           main menu: the game's own settings screen (New colony's "Use the game's setup screens", Survival,
//                  Spaced Out, Customize), Germs set to Hardy; "gameclose" goes back to the main menu
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using GravitasToolkit.Features;
using GravitasToolkit.Features.NewColony;
using GravitasToolkit.Features.NewColony.Ui;
using GravitasToolkit.Core.Ui;
using Klei.AI;
using Klei.CustomSettings;
using UnityEngine;
using static ToolkitTests.TestLab;

namespace ToolkitTests
{
    public static class GermDifficultyTest
    {
        private const string Id = GermDifficulty.SettingId;
        private const int W = 20, H = 6;
        private static string StateFile => Path.Combine(Kit.StateDir, "germdifficulty.txt");
        private static int labX, labY;

        // Lab-relative places.
        private static int Q(int x, int y) => Grid.XYToCell(labX + x, labY + y);
        private static readonly int[][] Interiors =
        {
            new[] { 1, 1, 3, 3 },    // A: Slimelung half-life
            new[] { 5, 1, 7, 3 },    // B: food
            new[] { 9, 1, 10, 2 },   // C: Food Poisoning patient
            new[] { 12, 1, 12, 2 },  // D: wading pool
            new[] { 14, 1, 17, 3 },  // E: planter
        };

        private static int ChamberA(int i) => Q(1 + i % 3, 1 + i / 3);
        private static int PatientCell => Q(9, 1);
        private static int PoolCell => Q(12, 1);
        private static int PlanterCell => Q(15, 1);

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("GermDifficulty " + arg, output);
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0)
                {
                    continue;
                }
                string[] p = step.Split(':');
                r.Info("> " + step);
                IEnumerator body = null;
                try
                {
                    if (p[0] != "lab" && Game.Instance != null)
                    {
                        ReadLab();
                    }
                    switch (p[0])
                    {
                        case "lab": body = Lab(r); break;
                        case "db": Database(r); break;
                        case "level": SetLevel(r, Parse(p[1])); break;
                        case "measure": body = Measure(r, p[1]); break;
                        case "save": body = Save(r, Parse(p[1]), p[2]); break;
                        case "loaded": Loaded(r, Parse(p[1])); break;
                        case "off": Off(r, Parse(p[1])); break;
                        case "menu":
                            Kit.Pause();
                            PauseScreen.TriggerQuitGame();
                            break;
                        case "gen": body = Gen(r, Parse(p[1]), int.Parse(p[2])); break;
                        case "wait": body = Wait(r); break;
                        case "embark": body = Embark(r, p[1]); break;
                        case "germs": Germs(r, Parse(p[1]), p[2]); break;
                        case "nc": body = NcShot(r, float.Parse(p[1], Inv)); break;
                        case "game": body = GameScreen(r); break;
                        case "gameclose": body = GameClose(r); break;
                        default: r.Check(false, "unknown step " + p[0]); break;
                    }
                }
                catch (Exception e)
                {
                    r.Check(false, step + " threw", e.ToString());
                }
                if (body != null)
                {
                    yield return body;
                }
            }
            r.Summary();
        }

        private static GermLevel Parse(string s) => (GermLevel)Enum.Parse(typeof(GermLevel), s);

        // ---- Level and database -------------------------------------------------------------------

        private static void SetLevel(Report r, GermLevel level)
        {
            CustomGameSettings cgs = CustomGameSettings.Instance;
            cgs.SetQualitySetting(cgs.QualitySettings[Id], level.ToString());
            GermDifficulty.Game_Load_Postfix();
            r.Equal(level, GermDifficulty.Level, "colony level");
        }

        private static float SlimeO2HalfLife() => Db.Get().Diseases.Get("SlimeLung").elemGrowthInfo[ElementLoader.GetElementIndex(SimHashes.Oxygen)].populationHalfLife;
        private static float SlimeO2OverPop() => Db.Get().Diseases.Get("SlimeLung").elemGrowthInfo[ElementLoader.GetElementIndex(SimHashes.Oxygen)].overPopulationHalfLife;
        private static float SlimeWaterHalfLife() => Db.Get().Diseases.Get("SlimeLung").elemGrowthInfo[ElementLoader.GetElementIndex(SimHashes.Water)].populationHalfLife;
        private static float SlimePWaterHalfLife() => Db.Get().Diseases.Get("SlimeLung").elemGrowthInfo[ElementLoader.GetElementIndex(SimHashes.DirtyWater)].populationHalfLife;
        private static float SlimeExposureO2() => Db.Get().Diseases.Get("SlimeLung").elemExposureInfo[ElementLoader.GetElementIndex(SimHashes.Oxygen)].populationHalfLife;
        private static float SlimePO2() => Db.Get().Diseases.Get("SlimeLung").elemGrowthInfo[ElementLoader.GetElementIndex(SimHashes.ContaminatedOxygen)].populationHalfLife;
        private static float SlimeChlorine() => Db.Get().Diseases.Get("SlimeLung").elemGrowthInfo[ElementLoader.GetElementIndex(SimHashes.ChlorineGas)].populationHalfLife;
        private static float FoodEdible()
        {
            foreach (var rule in Db.Get().Diseases.Get("FoodPoisoning").growthRules)
                if (rule is Klei.AI.DiseaseGrowthRules.TagGrowthRule t && t.tag == GameTags.Edible) return t.populationHalfLife.Value;
            return float.NaN;
        }

        private static readonly float[] WantO2 = { 1200f, 3000f, 6000f }, WantLiquid = { 1200f, 2000f, 3000f }, WantExposure = { 3000f, 6000f, 12000f },
            WantEdible = { -12000f, -6000f, -3000f }, WantFoodLength = { 1020f, 1200f, 1500f }, WantStamina = { -30f, -40f, -50f },
            WantMinor = { 1f, 0.5f, 1f / 3f }, WantMajor = { 1f, 0.75f, 2f / 3f }, WantCapPerKg = { 0f, 100f, 400f }, WantShare = { 0f, 0.001f, 0.01f };

        private static void CheckDb(Report r, GermLevel level, string tag)
        {
            int l = (int)level;
            r.Equal(WantO2[l], SlimeO2HalfLife(), tag + " Slimelung in Oxygen half-life");
            r.Equal(10f, SlimeO2OverPop(), tag + " Slimelung in Oxygen overpopulated (unchanged)");
            r.Equal(WantLiquid[l], SlimeWaterHalfLife(), tag + " Slimelung in Water half-life");
            r.Equal(WantLiquid[l], SlimePWaterHalfLife(), tag + " Slimelung in Polluted Water half-life");
            r.Equal(WantExposure[l], SlimeExposureO2(), tag + " Slimelung on a body in Oxygen");
            r.Equal(-300f, SlimePO2(), tag + " Slimelung in Polluted Oxygen (unchanged)");
            r.Equal(10f, SlimeChlorine(), tag + " Slimelung in Chlorine (unchanged)");
            r.Equal(WantEdible[l], FoodEdible(), tag + " Food Poisoning on food");
            Sickness food = Db.Get().Sicknesses.Get("FoodSickness");
            r.Equal(WantFoodLength[l], food.SicknessDuration, tag + " Food Poisoning length");
            AttributeModifier stamina = food.GetSicknessComponent<AttributeModifierSickness>().Modifers.First(m => m.AttributeId == "StaminaDelta");
            r.Near(WantStamina[l], stamina.Value * 600f, 0.01f, tag + " Food Poisoning stamina per cycle");
        }

        private static void Database(Report r)
        {
            GermLevel own = GermDifficulty.Level;
            foreach (GermLevel level in new[] { GermLevel.Hardy, GermLevel.Virulent, GermLevel.Default })
            {
                GermRules.Apply(level);
                CheckDb(r, level, level.ToString() + ":");
            }
            GermRules.Apply(own);
            r.Check(new HashSet<string>(Db.Get().Diseases.resources.Select(d => d.Id)).IsSupersetOf(new[] { "SlimeLung", "FoodPoisoning", "ZombieSpores", "PollenGerms" }), "germs present");
            r.Check(Db.Get().Sicknesses.Get("FoodSickness").GetSicknessComponent<SickBodyGrowth>() != null, "Food Poisoning grows its germ on the sick body");
            r.Check(Db.Get().Sicknesses.Get("SlimeSickness").GetSicknessComponent<SickBodyGrowth>() == null, "Slimelung does not (inhaled)");
            r.Check(Db.Get().Sicknesses.Get("ZombieSickness").GetSicknessComponent<SickBodyGrowth>() == null, "Zombie Spores does not");
            SettingConfig config = CustomGameSettings.Instance.QualitySettings[Id];
            List<string> keys = CustomGameSettings.Instance.QualitySettings.Keys.ToList();
            r.Equal(keys.IndexOf("ImmuneSystem") + 1, keys.IndexOf(Id), "Germs listed right after Disease");
            r.Equal(-1L, config.coordinate_range, "not part of the game's coordinate");
            r.Check(!CustomGameSettings.Instance.CoordinatedQualitySettings.Contains(Id), "not in the coordinated settings");
            r.Check(!CustomGameSettings.Instance.GetSettingsForMetrics().Any(m => m.Name == Id), "not sent with the game's metrics");
            r.Info("help rows: " + string.Join(" | ", GermDifficultyText.HelpRows().Select(row => string.Join(", ", row)).ToArray()));
        }

        // ---- Lab ----------------------------------------------------------------------------------

        private static void ReadLab()
        {
            if (!File.Exists(StateFile)) return;
            string[] t = File.ReadAllText(StateFile).Split(',');
            labX = int.Parse(t[0]);
            labY = int.Parse(t[1]);
        }

        private static IEnumerator Lab(Report r)
        {
            GameObject pod = Kit.FindOne("Headquarters");
            Grid.CellToXY(Grid.PosToCell(pod), out int px, out int py);
            labX = px + 6;
            labY = py + 6;
            File.WriteAllText(StateFile, labX + "," + labY);
            int[] deleted = new int[1];
            yield return Carve(labX, labY, W, H, Interiors, deleted, SimHashes.Unobtanium, backwalls: false);
            r.Info("lab at " + labX + "," + labY + ", deleted " + deleted[0]);
            for (int x = 14; x <= 17; x++)
                for (int y = 1; y <= 3; y++)
                    SimMessages.ReplaceAndDisplaceElement(Q(x, y), SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1.5f, 293f);
            // Air for the Duplicants shut in for the measurements (a Duplicant breathes 0.1 kg a second).
            foreach (int c in new[] { Q(9, 1), Q(10, 1), Q(9, 2), Q(10, 2), Q(12, 2) })
                SimMessages.ReplaceAndDisplaceElement(c, SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 15f, 300f);
            GameObject planter = Build("PlanterBox", PlanterCell, null, "planter");
            yield return RunFor(1f);
            PlantablePlot plot = planter.GetComponent<PlantablePlot>();
            plot.ForceDeposit(Spawn("PrickleFlowerSeed", PlanterCell));
            yield return RunFor(1f);
            r.Check(plot.Occupant != null, "Bristle Blossom planted");
            List<MinionIdentity> dupes = Kit.Dupes();
            r.Require(dupes.Count >= 3, "three Duplicants");
            dupes[0].transform.SetPosition(Grid.CellToPosCBC(PatientCell, Grid.SceneLayer.Move));
            dupes[2].transform.SetPosition(Grid.CellToPosCBC(PoolCell, Grid.SceneLayer.Move));
            CameraController.Instance.SnapTo(new Vector3(labX + W / 2, labY + H / 2, CameraController.Instance.transform.position.z), 12f);
            yield return RunFor(1f);
        }

        // ---- Measurements -------------------------------------------------------------------------

        private static byte Idx(string germ) => Db.Get().Diseases.GetIndex(germ);

        private static long ChamberGerms()
        {
            long n = 0;
            for (int i = 0; i < 9; i++) n += Grid.DiseaseIdx[ChamberA(i)] == Idx("SlimeLung") ? Grid.DiseaseCount[ChamberA(i)] : 0;
            return n;
        }

        /// <summary>FillDupe and a full breath: the measuring chambers are small.</summary>
        private static void Refill(MinionIdentity m)
        {
            FillDupe(m);
            Fill(Db.Get().Amounts.Breath.Lookup(m), true);
        }

        /// <summary>Cures as the game does (the sickness's components undo their effects), not by removing the instance.</summary>
        private static void Cure(Sicknesses sicknesses, string id) => sicknesses.Get(id)?.Cure();

        private static void ClearGerms(PrimaryElement pe)
        {
            if (pe.DiseaseCount > 0) pe.ModifyDiseaseCount(-pe.DiseaseCount, "test");
        }

        private static IEnumerator Measure(Report r, string levelArg)
        {
            List<MinionIdentity> dupes = Kit.Dupes();
            MinionIdentity patient = dupes[0], other = dupes[1], wader = dupes[2];
            byte food = Idx("FoodPoisoning");

            // Food spawned before the level is set: the level must reach germ containers that already exist.
            foreach (GameObject old in Kit.Find("MushBar").Where(g => { Grid.CellToXY(Grid.PosToCell(g), out int gx, out int gy); return gx >= labX + 5 && gx <= labX + 7 && gy >= labY + 1 && gy <= labY + 3; }).ToList()) Util.KDestroyGameObject(old);
            List<PrimaryElement> foods = new List<PrimaryElement>();
            // One item per cell (items in one cell merge), 2 kg each, 900 germs/kg: below the game's overpopulation count
            // for Food Poisoning on items (1,000/kg), above which food germs stop growing in the base game.
            for (int i = 0; i < 3; i++)
            {
                PrimaryElement pe = Spawn("MushBar", Q(5 + i, 1)).GetComponent<PrimaryElement>();
                pe.Units = 2f;
                pe.Temperature = 300f;
                ClearGerms(pe);
                pe.AddDisease(food, 1800, "test");
                foods.Add(pe);
            }
            yield return Kit.Frames(2);

            GermLevel level;
            if (levelArg == "-")
            {
                level = GermDifficulty.Level;
                r.Equal(GermLevel.Default, level, "level kept from the load");
            }
            else
            {
                level = Parse(levelArg);
                SetLevel(r, level);
            }
            int l = (int)level;
            CheckDb(r, level, "db:");

            for (int i = 0; i < 9; i++)
                SimMessages.ReplaceAndDisplaceElement(ChamberA(i), SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 2f, 300f, Idx("SlimeLung"), 5000);

            // Untreated recovery: the speed shown in the status tooltip, against the game's own formula.
            Sicknesses sick = other.GetSicknesses();
            foreach (string id in new[] { "SlimeSickness", "ZombieSickness" }) Cure(sick, id);
            sick.Infect(new SicknessExposureInfo("SlimeSickness", "test"));
            sick.Infect(new SicknessExposureInfo("ZombieSickness", "test"));
            SicknessInstance slime = sick.Get("SlimeSickness"), zombie = sick.Get("ZombieSickness");
            float Vanilla(SicknessInstance si) => Db.Get().Attributes.DiseaseCureSpeed.Lookup(other).GetTotalValue() * si.modifier.cureSpeedBase.Lookup(other).GetTotalValue();
            r.Near(WantMinor[l], slime.TotalCureSpeedMultiplier / Vanilla(slime), 0.001f, "untreated Minor (Slimelung) recovery factor");
            r.Near(WantMajor[l], zombie.TotalCureSpeedMultiplier / Vanilla(zombie), 0.001f, "untreated Major (Zombie Spores) recovery factor");
            AttributeModifier doctored = new AttributeModifier(Db.Get().Attributes.DoctoredLevel.Id, 1f, "test");
            other.GetAttributes().Add(doctored);
            r.Near(1f, slime.TotalCureSpeedMultiplier / Vanilla(slime), 0.001f, "doctored: usual recovery");
            other.GetAttributes().Remove(doctored);
            Cure(sick, "SlimeSickness");
            Cure(sick, "ZombieSickness");

            // The Food Poisoning patient.
            Sicknesses psick = patient.GetSicknesses();
            Cure(psick, "FoodSickness");
            psick.Infect(new SicknessExposureInfo("FoodSickness", "test"));
            PrimaryElement body = patient.GetComponent<PrimaryElement>();
            ClearGerms(body);
            float staminaModifier = 0f;
            Klei.AI.AttributeInstance staminaDelta = Db.Get().Amounts.Stamina.deltaAttribute.Lookup(patient);
            for (int i = 0; i < staminaDelta.Modifiers.Count; i++)
                if (staminaDelta.Modifiers[i].Description == Db.Get().Sicknesses.Get("FoodSickness").Name) staminaModifier += staminaDelta.Modifiers[i].Value * 600f;
            r.Near(WantStamina[l], staminaModifier, 0.01f, "Food Poisoning stamina on the patient per cycle");

            // Wading.
            PrimaryElement wadeBody = wader.GetComponent<PrimaryElement>();
            SimMessages.ReplaceAndDisplaceElement(PoolCell, SimHashes.DirtyWater, CellEventLogger.Instance.SandBoxTool, 100f, 300f, food, 200000);
            ClearGerms(wadeBody);

            // Irrigation: germs per kg in the planter's water, then a harvest.
            GameObject plant = Grid.Objects[PlanterCell, (int)ObjectLayer.Building]?.GetComponent<PlantablePlot>()?.Occupant;
            if (r.Require(plant != null, "plant in the planter"))
            {
                Storage plotStorage = Grid.Objects[PlanterCell, (int)ObjectLayer.Building].GetComponent<Storage>();
                foreach (GameObject item in plotStorage.items.ToList()) if (item != null && item.HasTag(GameTags.Liquid)) { plotStorage.Remove(item); Util.KDestroyGameObject(item); }
                GameObject water = SpawnKg(SimHashes.Water, PlanterCell, 10f);
                water.GetComponent<PrimaryElement>().AddDisease(food, 10000, "test");
                plotStorage.Store(water, true);
                yield return Kit.Frames(2);
                PrimaryElement wpe = plotStorage.items.Where(i => i != null && i.HasTag(GameTags.Liquid)).Select(i => i.GetComponent<PrimaryElement>()).FirstOrDefault();
                float perKg = wpe != null && wpe.DiseaseIdx == food ? wpe.DiseaseCount / wpe.Mass : 0f;
                GameObject fruit = plant.GetComponent<Crop>().SpawnAndGetSomeFruit("PrickleFruit", 1f);
                // Bristle Blossom drinks 20 kg a cycle for 6 cycles: 120 kg a harvest.
                float want = WantShare[l] * perKg * 120f;
                r.Info("irrigation water " + K(perKg) + " germs/kg, harvest " + fruit.GetComponent<PrimaryElement>().DiseaseCount);
                r.Near(want, fruit.GetComponent<PrimaryElement>().DiseaseCount, Math.Max(2f, want * 0.02f), "harvest germs from irrigation (" + WantShare[l] * 100f + " % of " + K(perKg * 120f) + ")");
                Util.KDestroyGameObject(fruit);
            }

            long n0 = ChamberGerms();
            long f0 = foods.Sum(f => (long)f.DiseaseCount);
            float t0 = GameClock.Instance.GetTime();
            Refill(patient);
            Refill(wader);
            int wade0 = wadeBody.DiseaseCount;
            float w0 = GameClock.Instance.GetTime();
            yield return RunFor(8f, 3);
            float cap = WantCapPerKg[l] * body.Mass;
            int wadeGot = wadeBody.DiseaseIdx == food ? wadeBody.DiseaseCount - wade0 : 0;
            float wadeSeconds = GameClock.Instance.GetTime() - w0;
            float wantWade = level == GermLevel.Virulent ? 2000f * wadeSeconds : 0f;
            r.Info("wading: " + wadeGot + " germs in " + K(wadeSeconds) + " s, pool " + Grid.DiseaseCount[PoolCell] + " in " + K(Grid.Mass[PoolCell]) + " kg, wet feet " + wader.GetComponent<Effects>().HasEffect("WetFeet"));
            r.Near(wantWade, wadeGot, Math.Max(10f, wantWade * 0.2f), "wading picks up the pool's germs (1 kg a second)");

            // Seeded to 1,000 on the first 4 s tick, then one tick of growth (x2^(4/300)).
            r.Near(level == GermLevel.Default ? 0f : 1000f, body.DiseaseIdx == food ? body.DiseaseCount : 0, level == GermLevel.Default ? 0f : 15f, "patient's body seeded");
            if (level != GermLevel.Default)
            {
                ClearGerms(body);
                body.AddDisease(food, 2000, "test");
                float g0 = GameClock.Instance.GetTime();
                Refill(patient);
                yield return RunFor(120f, 3);
                float dt = GameClock.Instance.GetTime() - g0;
                float got = body.DiseaseCount;
                r.Info("patient body " + got + " after " + K(dt) + " s");
                r.Near(2000f * Mathf.Pow(2f, dt / 300f), got, 2000f * Mathf.Pow(2f, dt / 300f) * 0.04f, "patient's germs double every 300 s");
                ClearGerms(body);
                body.AddDisease(food, (int)cap - 20, "test");
                Refill(patient);
                yield return RunFor(12f, 3);
                r.Equal((int)cap, body.DiseaseCount, "patient's body capped at " + WantCapPerKg[l] + "/kg");
                PrimaryElement item = Spawn("MushBar", PatientCell).GetComponent<PrimaryElement>();
                ClearGerms(item);
                int before = body.DiseaseCount;
                patient.GetComponent<Storage>().Store(item.gameObject, true);
                r.Equal((int)(before * 0.05f), item.DiseaseCount, "an item picked up by the patient takes 5 %");
                patient.GetComponent<Storage>().Drop(item.gameObject);
                Util.KDestroyGameObject(item.gameObject);
                yield return RunFor(Math.Max(1f, 140f - (GameClock.Instance.GetTime() - t0)), 3);
            }
            else
            {
                yield return RunFor(132f, 3);
                r.Equal(0, body.DiseaseIdx == food ? body.DiseaseCount : 0, "Default: no germs grow on the patient");
            }
            Refill(patient);
            Refill(wader);
            yield return RunFor(Math.Max(1f, 280f - (GameClock.Instance.GetTime() - t0)), 3);
            float span = GameClock.Instance.GetTime() - t0;
            long n1 = ChamberGerms();
            long f1 = foods.Sum(f => (long)f.DiseaseCount);
            float halfLife = span * Mathf.Log(2f) / Mathf.Log((float)n0 / n1);
            float doubling = span * Mathf.Log(2f) / Mathf.Log((float)f1 / f0);
            r.Info("chamber " + n0 + " -> " + n1 + ", food " + f0 + " -> " + f1 + " over " + K(span) + " s");
            r.Near(WantO2[l], halfLife, WantO2[l] * 0.03f, "measured Slimelung half-life in oxygen cells");
            r.Near(-WantEdible[l], doubling, -WantEdible[l] * 0.06f, "measured Food Poisoning doubling time on food");
            Cure(psick, "FoodSickness");
        }

        // ---- Saves ----------------------------------------------------------------------------------

        /// <summary>The save body (after the uncompressed header and directory) holds the setting's id.</summary>
        private static bool SaveNames(string path, string text)
        {
            byte[] file = File.ReadAllBytes(path);
            byte[] needle = Encoding.UTF8.GetBytes(text);
            for (int pos = 16; pos < file.Length - 2; pos++)
            {
                if (file[pos] != 0x78 || (file[pos + 1] != 0x01 && file[pos + 1] != 0x5E && file[pos + 1] != 0x9C && file[pos + 1] != 0xDA)) continue;
                try
                {
                    using (MemoryStream src = new MemoryStream(file, pos + 2, file.Length - pos - 2))
                    using (DeflateStream z = new DeflateStream(src, CompressionMode.Decompress))
                    using (MemoryStream dst = new MemoryStream())
                    {
                        z.CopyTo(dst);
                        if (dst.Length < 100000) continue;
                        byte[] body = dst.ToArray();
                        for (int i = 0; i + needle.Length <= body.Length; i++)
                        {
                            int k = 0;
                            while (k < needle.Length && body[i + k] == needle[k]) k++;
                            if (k == needle.Length) return true;
                        }
                        return false;
                    }
                }
                catch (InvalidDataException)
                {
                }
            }
            throw new InvalidDataException("no compressed body in " + path);
        }

        private static IEnumerator Save(Report r, GermLevel level, string name)
        {
            SetLevel(r, level);
            yield return Kit.Frames(3);
            string path = Kit.SaveDir + name + ".sav";
            SaveLoader.Instance.Save(path, false, false);
            r.Check(File.Exists(path), "saved " + path);
            r.Equal(level != GermLevel.Default, SaveNames(path, Id), "the save names the Germs setting");
            r.Check(CustomGameSettings.Instance.CurrentQualityLevelsBySetting.ContainsKey(Id), "the setting is back in the running game after the save");
        }

        private static void Loaded(Report r, GermLevel level)
        {
            r.Equal(level, GermDifficulty.Level, "level after load");
            CheckDb(r, level, "loaded:");
            CustomGameSettings.Instance.CurrentQualityLevelsBySetting.TryGetValue(Id, out string saved);
            r.Info("saved entry: " + (saved ?? "(none)") + ", mode " + CustomGameSettings.Instance.customGameMode);
        }

        private static void Off(Report r, GermLevel saved)
        {
            r.Check(!Kit.Feature("GermDifficulty").Installed, "option off at launch: not patched");
            r.Check(!CustomGameSettings.Instance.QualitySettings.ContainsKey(Id), "setting not registered");
            r.Equal(GermLevel.Default, GermDifficulty.Level, "level");
            CheckDb(r, GermLevel.Default, "off:");
            CustomGameSettings.Instance.CurrentQualityLevelsBySetting.TryGetValue(Id, out string entry);
            r.Equal(saved.ToString(), entry ?? "(none)", "the saved entry is kept, inert");
        }

        // ---- New colony -------------------------------------------------------------------------------

        private static IColonySetupService S => NewColonyFeature.Service;

        private static IEnumerator Gen(Report r, GermLevel level, int seed)
        {
            if (!r.Require(MainMenu.Instance != null && S != null, "main menu, New colony on")) yield break;
            NcWindow.Current?.Close();
            yield return Kit.Frames(2);
            MainMenu.Instance.NewGame();
            yield return Kit.Frames(3);
            NcWindow win = NcWindow.Current;
            if (!r.Require(win != null, "window open")) yield break;
            ColonySetup setup = S.CreateFromCurrentSettings();
            setup = S.Create(setup.ClusterId, seed, setup);
            setup.GameSettings[Id] = level.ToString();
            win.Replace("germs " + level, setup);
            yield return Kit.Frames(2);
            r.Info("cluster " + setup.ClusterId + " seed " + setup.Seed + " code " + S.ToCode(setup));
            win.StartButton.Press();
            yield return Kit.Frames(5);
            r.Check(UnityEngine.Object.FindObjectOfType<WorldGenScreen>() != null, "world generation started");
        }

        private static IEnumerator Wait(Report r)
        {
            float end = Time.realtimeSinceStartup + 280f;
            while (Time.realtimeSinceStartup < end)
            {
                if (UnityEngine.Object.FindObjectOfType<MinionSelectScreen>() != null)
                {
                    r.Check(true, "Duplicant selection reached");
                    yield break;
                }
                yield return Kit.RealSeconds(1f);
            }
            r.Info("still generating (call wait again)");
        }

        private static IEnumerator Embark(Report r, string name)
        {
            MinionSelectScreen screen = UnityEngine.Object.FindObjectOfType<MinionSelectScreen>();
            if (!r.Require(screen != null, "Duplicant selection")) yield break;
            string path = Kit.SaveDir + name + ".sav";
            if (File.Exists(path)) File.Delete(path);
            SaveLoader.SetActiveSaveFilePath(path);
            screen.OnProceed();
            bool[] ok = { false };
            yield return Kit.Until(() => Game.Instance != null && SaveGame.Instance != null && UnityEngine.Object.FindObjectOfType<MinionSelectScreen>() == null
                && ClusterManager.Instance != null && Kit.Dupes().Count > 0, 120f, ok);
            r.Check(ok[0], "colony started");
            ok[0] = false;
            yield return Kit.Until(() => File.Exists(path), 30f, ok);
            r.Check(ok[0], "the game's first save written");
            yield return Kit.RealSeconds(2f);
            Kit.Pause();
        }

        private static void Germs(Report r, GermLevel level, string name)
        {
            r.Equal(level, GermDifficulty.Level, "new colony's level");
            CheckDb(r, level, "new colony:");
            Dictionary<string, long> totals = new Dictionary<string, long>();
            int world = ClusterManager.Instance.GetStartWorld().id;
            for (int c = 0; c < Grid.CellCount; c++)
            {
                byte idx = Grid.DiseaseIdx[c];
                if (idx == byte.MaxValue || Grid.WorldIdx[c] != world) continue;
                string id = Db.Get().Diseases[idx].Id;
                totals.TryGetValue(id, out long n);
                totals[id] = n + Grid.DiseaseCount[c];
            }
            string line = string.Join(",", totals.OrderBy(kv => kv.Key).Select(kv => kv.Key + "=" + kv.Value).ToArray());
            r.Info("start asteroid germs: " + line);
            File.WriteAllText(Path.Combine(Kit.StateDir, name + ".txt"), line);
            if (level == GermLevel.Default) return;
            string basePath = Path.Combine(Kit.StateDir, "GD_Gen_Default.txt");
            if (!r.Require(File.Exists(basePath), "Default totals of the same seed")) return;
            Dictionary<string, long> before = File.ReadAllText(basePath).Split(',').Where(s => s.Contains('=')).ToDictionary(s => s.Split('=')[0], s => long.Parse(s.Split('=')[1]));
            foreach (string germ in new[] { "SlimeLung", "FoodPoisoning" })
            {
                if (!before.TryGetValue(germ, out long b) || b == 0 || !totals.TryGetValue(germ, out long a)) { r.Info("no " + germ + " to compare"); continue; }
                float ratio = (float)a / b;
                r.Info(germ + " x" + ratio.ToString("0.00", Inv));
                r.AtLeast(GermRules.WorldgenGerms[(int)level] * 0.6f, ratio, germ + " at the start, against Default (biome bands x" + GermRules.WorldgenGerms[(int)level] + ", template cells x1)");
            }
        }

        // ---- Screens ------------------------------------------------------------------------------------

        private static IEnumerator NcShot(Report r, float scale)
        {
            foreach (KCanvasScaler s in UnityEngine.Object.FindObjectsOfType<KCanvasScaler>()) s.SetUserScale(scale);
            NcWindow.Current?.Close();
            yield return Kit.Frames(2);
            MainMenu.Instance.NewGame();
            yield return Kit.Frames(5);
            NcWindow win = NcWindow.Current;
            if (!r.Require(win != null, "window open")) yield break;
            win.Panels.OpenGameSettings();
            yield return Kit.Frames(5);
            r.Check(win.Panels.SettingSliders.ContainsKey(Id), "Germs slider in the settings sheet");
            LocText label = win.GetComponentsInChildren<LocText>(true).FirstOrDefault(t => t.text == GermDifficultyText.Name);
            if (!r.Require(label != null, "Germs row")) yield break;
            UiScroll scroll = label.GetComponentInParent<UiScroll>();
            scroll?.SetOffset(10000f);
            yield return Kit.Frames(3);
            Transform content = label.transform.parent;
            float y = ((RectTransform)label.transform).anchoredPosition.y;
            UiInline help = content.GetComponentsInChildren<UiInline>(true).OrderBy(u => Mathf.Abs(((RectTransform)u.transform).anchoredPosition.y - y)).FirstOrDefault();
            // The rows around it, in order, for the report.
            List<string> rows = content.GetComponentsInChildren<LocText>(true).Where(t => t.fontStyle == TMPro.FontStyles.Bold || t.text.Length > 0)
                .OrderByDescending(t => ((RectTransform)t.transform).anchoredPosition.y).Select(t => t.text).ToList();
            r.Info("rows: " + string.Join(" / ", rows.ToArray()));
            int radiation = rows.IndexOf(CustomGameSettings.Instance.QualitySettings["Radiation"].label);
            r.Check(radiation >= 0 && rows.IndexOf(GermDifficultyText.Name) > radiation, "Germs after Radiation in the World group");
            UiSlider slider = win.Panels.SettingSliders[Id];
            slider.SetValue(2);
            slider.Changed?.Invoke(2);
            yield return Kit.Frames(2);
            if (r.Require(help != null, "Germs \"?\"")) help.Press();
            yield return Kit.Frames(5);
            r.Check(win.Popover.IsOpen && win.Popover.Pinned, "Germs \"?\" pinned");
        }

        private static IEnumerator GameScreen(Report r)
        {
            NcWindow.Current?.Close();
            yield return Kit.Frames(2);
            MainMenu.Instance.NewGame();
            yield return Kit.Frames(5);
            NcWindow.Current.UseGameScreens();
            bool[] ok = { false };
            yield return Kit.Until(() => UnityEngine.Object.FindObjectOfType<ModeSelectScreen>() != null, 10f, ok);
            UnityEngine.Object.FindObjectOfType<ModeSelectScreen>().OnClickSurvival();
            yield return Kit.Until(() => UnityEngine.Object.FindObjectOfType<ClusterCategorySelectionScreen>() != null, 10f, ok);
            UnityEngine.Object.FindObjectOfType<ClusterCategorySelectionScreen>().OnClickOption(ProcGen.ClusterLayout.ClusterCategory.SpacedOutStyle);
            yield return Kit.Until(() => UnityEngine.Object.FindObjectOfType<ColonyDestinationSelectScreen>() != null, 10f, ok);
            if (!r.Require(ok[0], "the game's destination screen")) yield break;
            yield return Kit.Frames(10);
            ColonyDestinationSelectScreen dest = UnityEngine.Object.FindObjectOfType<ColonyDestinationSelectScreen>();
            dest.CustomizeClicked();
            yield return Kit.Frames(5);
            CustomGameSettings cgs = CustomGameSettings.Instance;
            cgs.SetQualitySetting(cgs.QualitySettings[Id], "Hardy");
            dest.newGameSettingsPanel.Refresh();
            yield return Kit.Frames(5);
            List<string> labels = dest.newGameSettingsPanel.widgets.Select(w => w.GetComponentInChildren<LocText>()?.text).ToList();
            r.Info("game's screen: " + string.Join(" / ", labels.ToArray()));
            int disease = labels.IndexOf(cgs.QualitySettings["ImmuneSystem"].label);
            r.Equal(disease + 1, labels.IndexOf(GermDifficultyText.Name), "Germs right after Disease in the game's screen");
            r.Equal("Custom", cgs.customGameMode.ToString(), "Hardy makes the game Custom");
        }

        private static IEnumerator GameClose(Report r)
        {
            CustomGameSettings cgs = CustomGameSettings.Instance;
            cgs.SetQualitySetting(cgs.QualitySettings[Id], "Default");
            ColonyDestinationSelectScreen dest = UnityEngine.Object.FindObjectOfType<ColonyDestinationSelectScreen>();
            dest?.newGameSettingsPanel.Cancel();
            dest?.Deactivate();
            yield return Kit.Frames(5);
            r.Info("closed");
        }
    }
}
