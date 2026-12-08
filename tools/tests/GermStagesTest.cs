// GermsAbsorbed, illness stages 2-4, death and after-effects. Steps (';'-separated), in a colony (B5_E1_SO.sav):
//   lab            carves a sealed lab right of the Printing Pod (origin in germstages.txt): A clean oxygen (the test
//                  Duplicants wait there), B carbon dioxide, C oxygen at 360 K, D oxygen at 170 K, E water at the floor
//   hold           Virulent, 30 game seconds: the game's recovery held at stage 3 untreated, running at stage 2 and doctored
//   zombie         Virulent Zombie Spores in game: shambling at stage 2 and off when doctored; a trance at stage 3 (on the
//                  spot, status, length, next one), ended by a doctor; guard rails (CO2, hot, cold, water, carrying)
//   trances:<s>    s game seconds at stage 3 untreated: number, lengths and gaps of the trances
//   puffs          a stage-4 spore puff (germ count in the cell), puffs over 130 s at stage 4
//   spores         one puff's spores in chambers of pure chlorine and oxygen (1.8 and 10 kg a cell), 300 K, 600 s: seconds
//                  to half and to below 10 (changes chambers B-E: run lab again after)
//   coughs         Slimelung stage 2 over 120 s: extra coughs and their Polluted Oxygen
//   vomits:<s>     Food Poisoning stage s (3: over 400 s, 2: over 300 s): vomits
//   toggle         option off with a stage-3 Duplicant: effects, notification, status hook gone, count frozen, recovery
//                  running; on again: back
//   save:<n>       stage 3 Slimelung (300 s untreated), Food Poisoning stage 2, Scarred Lungs; saves ToolkitTest\<n>.sav
//   loaded / off   after loading it with the option on / off
//   death:<germ>   Virulent, untreated from the threshold in 1 s steps until the Duplicant dies: cycles to death
//   show:<what>    for screenshots: notes (notifications at stages 2-4), status (selected stage-3 Duplicant, tooltip),
//                  diag (stage lines in the diagnostic tooltip), trance (a Duplicant in a trance), shamble (walking)
//   scale:<f>      UI scale; reset: cures everyone, level Default
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GravitasToolkit.Features;
using Klei.AI;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class GermStagesTest
    {
        private const int W = 18, H = 5;
        private static string StateFile => Path.Combine(Kit.StateDir, "germstages.txt");
        private static int labX, labY;
        private static int Q(int x, int y) => Grid.XYToCell(labX + x, labY + y);
        private static readonly int[][] Interiors =
        {
            new[] { 1, 1, 4, 3 }, new[] { 6, 1, 7, 3 }, new[] { 9, 1, 10, 3 }, new[] { 12, 1, 13, 3 }, new[] { 15, 1, 16, 3 },
        };
        private static int ChamberA => Q(2, 1);
        private static int ChamberCO2 => Q(6, 1);
        private static int ChamberHot => Q(9, 1);
        private static int ChamberCold => Q(12, 1);
        private static int ChamberWater => Q(15, 1);

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("GermStages " + arg, output);
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                string[] p = step.Split(new[] { ':' }, 2);
                r.Info("> " + step);
                IEnumerator body = null;
                try
                {
                    if (p[0] != "lab" && File.Exists(StateFile)) { ReadLab(); Air(); NoBedtime(); }
                    switch (p[0])
                    {
                        case "lab": body = Lab(r); break;
                        case "hold": body = Hold(r); break;
                        case "zombie": body = Zombie(r); break;
                        case "trances": body = Trances(r, F(p[1])); break;
                        case "puffs": body = Puffs(r); break;
                        case "spores": body = Spores(r); break;
                        case "coughs": body = Coughs(r); break;
                        case "vomits": body = Vomits(r, int.Parse(p[1])); break;
                        case "toggle": body = Toggle(r); break;
                        case "save": body = Save(r, p[1]); break;
                        case "loaded": body = Loaded(r, true); break;
                        case "off": body = Loaded(r, false); break;
                        case "death": body = Death(r, p[1]); break;
                        case "show": body = Show(r, p[1]); break;
                        case "scale": foreach (KCanvasScaler s in UnityEngine.Object.FindObjectsOfType<KCanvasScaler>()) s.SetUserScale(F(p[1])); break;
                        case "reset": Reset(r); break;
                        default: r.Check(false, "unknown step " + p[0]); break;
                    }
                }
                catch (Exception e)
                {
                    r.Check(false, step + " threw", e.ToString());
                }
                if (body != null) yield return body;
            }
            r.Summary();
        }

        // ---- Helpers ----------------------------------------------------------------------------------

        private static GermLevel Parse(string s) => (GermLevel)Enum.Parse(typeof(GermLevel), s);
        private static AbsorbedGerm Germ(string id) => AbsorbedGermRules.All.First(g => g.Disease.Id == id);
        private static AbsorbedGerm Slime => Germ("SlimeLung");
        private static AbsorbedGerm Food => Germ("FoodPoisoning");
        private static AbsorbedGerm Zomb => Germ("ZombieSpores");

        private static List<MinionIdentity> Standard() =>
            Kit.Dupes().Where(m => !m.HasTag(GameTags.Minions.Models.Bionic) && !m.HasTag(GameTags.Dead)).OrderBy(m => m.name).ToList();

        private static void SetLevel(GermLevel level)
        {
            CustomGameSettings cgs = CustomGameSettings.Instance;
            cgs.SetQualitySetting(cgs.QualitySettings[GermDifficulty.SettingId], level.ToString());
            GermDifficulty.Game_Load_Postfix();
        }

        private static AttributeModifier Doctor(MinionIdentity m)
        {
            AttributeModifier doc = new AttributeModifier(Db.Get().Attributes.DoctoredLevel.Id, 1f, "test");
            m.GetAttributes().Add(doc);
            return doc;
        }

        private static void CureAll(MinionIdentity m)
        {
            Sicknesses s = m.GetSicknesses();
            foreach (AbsorbedGerm g in AbsorbedGermRules.All) if (g.Sickness != null) s.Get(g.Sickness.Id)?.Cure();
            AbsorbedGerms a = m.GetComponent<AbsorbedGerms>();
            foreach (AbsorbedGerm g in AbsorbedGermRules.All) a?.SetAmount(g, 0f);
            Effects fx = m.GetComponent<Effects>();
            foreach (AbsorbedGerm g in AbsorbedGermRules.All)
                if (g.Exposure?.excluded_effects != null) foreach (string e in g.Exposure.excluded_effects) fx.Remove(e);
            foreach (Effect e in IllnessStageTable.AfterEffects) fx.Remove(e);
            a?.peaks.Clear();
            a?.untreated.Clear();
        }

        /// <summary>Sick with the germ's illness at <paramref name="thresholds"/> times its threshold, after one tick.</summary>
        private static AbsorbedGerms Sick(MinionIdentity m, AbsorbedGerm g, float thresholds)
        {
            AbsorbedGerms a = m.GetComponent<AbsorbedGerms>();
            if (!m.GetSicknesses().Has(g.Sickness)) m.GetSicknesses().Infect(new SicknessExposureInfo(g.Sickness.Id, "test"));
            a.SetAmount(g, a.Threshold(g) * thresholds);
            a.Sim1000ms(1f);
            return a;
        }

        private static void Tick(AbsorbedGerms a, int seconds)
        {
            for (int i = 0; i < seconds; i++) a.Sim1000ms(1f);
        }

        private static AbsorbedGerms.GermState State(AbsorbedGerms a, AbsorbedGerm g) => a.states[g.Index];

        private static void ReadLab()
        {
            string[] t = File.ReadAllText(StateFile).Split(',');
            labX = int.Parse(t[0]);
            labY = int.Parse(t[1]);
        }

        /// <summary>Fresh oxygen in chamber A (three Duplicants breathe 0.3 kg a second) and full breath.</summary>
        private static void Air()
        {
            for (int x = 1; x <= 4; x++)
                for (int y = 1; y <= 3; y++)
                    SimMessages.ReplaceElement(Q(x, y), SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 10f, 300f);
            foreach (MinionIdentity m in Standard()) Fill(Db.Get().Amounts.Breath.Lookup(m), true);
        }

        private static float lastAir;

        /// <summary>Every schedule block is work time, so no test Duplicant goes to bed during a step.</summary>
        private static void NoBedtime()
        {
            foreach (Schedule schedule in ScheduleManager.Instance.GetSchedules())
                for (int i = 0; i < schedule.GetBlocks().Count; i++)
                    if (schedule.GetBlocks()[i].GroupId != Db.Get().ScheduleGroups.Worktime.Id) schedule.SetBlockGroup(i, Db.Get().ScheduleGroups.Worktime);
            foreach (MinionIdentity m in Standard()) Fill(Db.Get().Amounts.Stamina.Lookup(m), true);
        }

        /// <summary>For long runs: <see cref="Air"/> every 60 game seconds, the Duplicant's needs filled every frame.</summary>
        private static void Keep(MinionIdentity m)
        {
            FillDupe(m);
            float now = GameClock.Instance.GetTime();
            if (now - lastAir < 60f) return;
            lastAir = now;
            Air();
        }

        private static void Place(MinionIdentity m, int cell) => m.transform.SetPosition(Grid.CellToPosCBC(cell, Grid.SceneLayer.Move));

        // ---- Lab ----------------------------------------------------------------------------------------

        private static IEnumerator Lab(Report r)
        {
            GameObject pod = Kit.FindOne("Headquarters");
            Grid.CellToXY(Grid.PosToCell(pod), out int px, out int py);
            labX = px + 6;
            labY = py + 8;
            File.WriteAllText(StateFile, labX + "," + labY);
            int[] deleted = new int[1];
            yield return Carve(labX, labY, W, H, Interiors, deleted, SimHashes.Unobtanium, backwalls: false);
            for (int y = 1; y <= 3; y++)
            {
                for (int x = 1; x <= 4; x++) SimMessages.ReplaceAndDisplaceElement(Q(x, y), SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 10f, 300f);
                for (int x = 6; x <= 7; x++) SimMessages.ReplaceAndDisplaceElement(Q(x, y), SimHashes.CarbonDioxide, CellEventLogger.Instance.SandBoxTool, 2f, 300f);
                for (int x = 9; x <= 10; x++) SimMessages.ReplaceAndDisplaceElement(Q(x, y), SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 20f, 420f);
                for (int x = 12; x <= 13; x++) SimMessages.ReplaceAndDisplaceElement(Q(x, y), SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 20f, 130f);
                for (int x = 15; x <= 16; x++)
                    SimMessages.ReplaceAndDisplaceElement(Q(x, y), y == 1 ? SimHashes.Water : SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, y == 1 ? 900f : 2f, 300f);
            }
            List<MinionIdentity> dupes = Standard();
            r.Require(dupes.Count >= 3, "three standard Duplicants", dupes.Count.ToString());
            foreach (MinionIdentity m in dupes.Take(3)) { Place(m, ChamberA); FillDupe(m); CureAll(m); }
            CameraController.Instance.SnapTo(new Vector3(labX + W / 2, labY + H / 2, CameraController.Instance.transform.position.z), 10f);
            yield return RunFor(1f);
            r.Check(Kit.Feature("GermsAbsorbed").Active, "feature active");
            r.Check(Db.Get().effects.TryGet("GravitasToolkit_ScarredLungs") != null, "after-effects registered in the game's effects");
        }

        // ---- Recovery hold ----------------------------------------------------------------------------

        private static IEnumerator Hold(Report r)
        {
            SetLevel(GermLevel.Virulent);
            MinionIdentity m = Standard()[0];
            CureAll(m);
            Place(m, ChamberA);
            FillDupe(m);
            string[] names = { "stage 3 untreated", "stage 2 untreated", "stage 3 doctored" };
            float[] amounts = { 2.1f, 1.6f, 2.1f };
            for (int c = 0; c < 3; c++)
            {
                AbsorbedGerms a = Sick(m, Slime, amounts[c]);
                AttributeModifier doc = c == 2 ? Doctor(m) : null;
                SicknessInstance si = m.GetSicknesses().Get(Slime.Sickness.Id);
                float p0 = si.GetPercentCured();
                yield return RunFor(30f);
                float p1 = si.GetPercentCured();
                if (doc != null) m.GetAttributes().Remove(doc);
                r.Info(names[c] + ": recovered " + (p1 - p0).ToString("0.######", Inv));
                if (c == 0) r.Equal(p0, p1, names[c] + ": the game's recovery held");
                else r.AtLeast(0.000001f, p1 - p0, names[c] + ": the game's recovery runs");
                CureAll(m);
            }
            SetLevel(GermLevel.Default);
        }

        private static SicknessDiagnostic Diag() => ColonyDiagnosticUtility.Instance.GetDiagnostic<SicknessDiagnostic>(Kit.ActiveWorld);

        private static ColonyDiagnostic.DiagnosticResult Evaluate(SicknessDiagnostic d)
        {
            ColonyDiagnostic.DiagnosticResult res = d.Evaluate();
            d.SetResult(res);
            ColonyDiagnosticScreen.Instance.RefreshAll();
            ColonyDiagnosticScreen.Instance.diagnosticRows.FirstOrDefault(row => row.diagnostic is SicknessDiagnostic)?.Update(true);
            return res;
        }

        // ---- Zombie Spores behaviours -----------------------------------------------------------------

        private static bool HasShamble(MinionIdentity m) =>
            m.GetComponent<KAnimControllerBase>().overrideAnimFiles.Any(o => o.file != null && o.file.name == ZombieWalk.WalkFile && o.priority == 11f);

        private static IEnumerator Zombie(Report r)
        {
            SetLevel(GermLevel.Virulent);
            List<MinionIdentity> d = Standard();
            MinionIdentity m = d[1];
            CureAll(m);
            Place(m, ChamberA);
            FillDupe(m);
            AbsorbedGerms a = Sick(m, Zomb, 1f);
            r.Check(!HasShamble(m), "stage 1: no shamble");
            a = Sick(m, Zomb, 1.6f);
            r.Check(HasShamble(m) && a.Shambling, "stage 2: shambling walk (the zombie walk, priority 11 over the spore walk)");
            AttributeModifier doc = Doctor(m);
            a.Sim1000ms(1f);
            r.Check(!HasShamble(m), "doctored: shamble off");
            m.GetAttributes().Remove(doc);
            a.SetAmount(Zomb, 1.6f * a.Threshold(Zomb));
            a.Sim1000ms(1f);
            r.Check(HasShamble(m), "not doctored: shamble back");
            r.Check(!a.InTrance, "stage 2: no trance");

            a = Sick(m, Zomb, 2f);
            a.nextTrance = GameClock.Instance.GetTime() + 1f;
            bool[] ok = { false };
            yield return RunUntil(() => a.InTrance && m.HasTag(GameTags.Asleep), 30f, ok, () => a.untreated.Clear());
            if (r.Check(ok[0], "stage 3: falls into a trance (asleep)"))
            {
                List<string> lines = Kit.StatusItems(m.gameObject);
                string all = string.Join(" | ", lines.ToArray());
                r.Info("status lines in a trance: " + all);
                r.Equal(1, lines.Count(s => s.Contains(GermsAbsorbedText.StageZombie3)), "one status line reads Spore Trance (the illness's): " + all);
                r.Check(!all.Contains(STRINGS.DUPLICANTS.MODIFIERS.NARCOLEPTICSLEEP.NAME) && !all.Contains(STRINGS.DUPLICANTS.CHORES.NARCOLEPSY.STATUS), "no Narcoleptic Nap line", all);
                Chore errand = m.GetComponent<ChoreDriver>().GetCurrentChore();
                r.Equal(GermsAbsorbedText.StageZombie3 + "|" + GermsAbsorbedText.StageZombie3, errand != null ? errand.choreType.Name + "|" + errand.GetReportName() : "none", "errand (type " + (errand != null ? errand.choreType.Id : "") + ")");
                Effects fx = m.GetComponent<Effects>();
                r.Check(fx.HasEffect(IllnessStageTable.TranceSleep.Id) && !fx.HasEffect("NarcolepticSleep"), "the trance's own hidden sleep effect");
                int asleepAt = Grid.PosToCell(m);
                float t0 = GameClock.Instance.GetTime();
                yield return RunFor(5f, 1, () => a.untreated.Clear());
                r.Equal(asleepAt, Grid.PosToCell(m), "stays on the spot while in the trance");
                yield return RunUntil(() => !m.HasTag(GameTags.Asleep), 90f, ok, () => a.untreated.Clear());
                float length = GameClock.Instance.GetTime() - t0;
                r.Check(ok[0] && length >= 29f && length <= 62f, "trance length 30-60 s", K(length));
                yield return RunFor(2f);
                float next = a.nextTrance - GameClock.Instance.GetTime();
                r.Check(next >= 145f && next <= 300f, "next trance 150-300 s after", K(next));
            }
            a.nextTrance = GameClock.Instance.GetTime() + 1f;
            yield return RunUntil(() => a.InTrance && m.HasTag(GameTags.Asleep), 30f, ok, () => a.untreated.Clear());
            r.Check(ok[0], "second trance (forced)");
            doc = Doctor(m);
            yield return RunUntil(() => !m.HasTag(GameTags.Asleep) && !a.InTrance, 5f, ok);
            r.Check(ok[0], "doctored: trance ends at once");
            m.GetAttributes().Remove(doc);

            // Guard rails, at the trance's own check.
            Kit.Pause();
            r.Check(a.SafeForTrance(), "clean oxygen: safe");
            var places = new[] { new { Cell = ChamberCO2, Name = "carbon dioxide" }, new { Cell = ChamberHot, Name = "oxygen at 420 K (scalding)" },
                new { Cell = ChamberCold, Name = "oxygen at 130 K (freezing)" }, new { Cell = ChamberWater, Name = "water at the feet" } };
            foreach (var p in places)
            {
                Place(m, p.Cell);
                yield return RunFor(3f);
                r.Check(!a.SafeForTrance(), p.Name + ": no trance", "cell " + Grid.Element[Grid.PosToCell(m)].id + " " + K(Grid.Temperature[Grid.PosToCell(m)]) + " K");
                a.nextTrance = GameClock.Instance.GetTime();
                a.Sim1000ms(1f);
                r.Check(!a.InTrance, p.Name + ": the due trance waits");
            }
            Place(m, ChamberA);
            FillDupe(m);
            yield return RunFor(3f);
            MinionIdentity carried = d[2];
            m.GetComponent<Storage>().Store(carried.gameObject);
            r.Check(!a.SafeForTrance(), "carrying a Duplicant: no trance");
            m.GetComponent<Storage>().Drop(carried.gameObject);
            Place(carried, ChamberA);
            r.Check(a.SafeForTrance(), "dropped: safe again");
            CureAll(m);
            yield return RunFor(2f);
            r.Check(!HasShamble(m) && !a.InTrance, "cured: no shamble, no trance");
            SetLevel(GermLevel.Default);
        }

        private static IEnumerator Trances(Report r, float seconds)
        {
            SetLevel(GermLevel.Virulent);
            MinionIdentity m = Standard()[1];
            CureAll(m);
            Place(m, ChamberA);
            FillDupe(m);
            AbsorbedGerms a = Sick(m, Zomb, 2f);
            List<float> starts = new List<float>(), ends = new List<float>();
            bool was = false;
            float t0 = GameClock.Instance.GetTime();
            yield return RunFor(seconds, 3, () =>
            {
                a.untreated.Clear();
                Keep(m);
                bool now = a.InTrance && m.HasTag(GameTags.Asleep);
                if (now && !was) starts.Add(GameClock.Instance.GetTime());
                if (!now && was) ends.Add(GameClock.Instance.GetTime());
                was = now;
            });
            float span = GameClock.Instance.GetTime() - t0;
            r.Info("over " + K(span) + " s: trances at " + string.Join(", ", starts.Select(s => K(s - t0)).ToArray()) + "; ends " + string.Join(", ", ends.Select(s => K(s - t0)).ToArray()));
            float perCycle = starts.Count * 600f / span;
            r.Check(perCycle >= 1.5f && perCycle <= 4.5f, "trances a cycle (design 2-4)", K(perCycle));
            for (int i = 0; i < ends.Count && i < starts.Count; i++)
                r.Check(ends[i] - starts[i] >= 29f && ends[i] - starts[i] <= 62f, "trance " + (i + 1) + " length 30-60 s", K(ends[i] - starts[i]));
            for (int i = 1; i < starts.Count && i - 1 < ends.Count; i++)
                r.AtLeast(149f, starts[i] - ends[i - 1], "gap before trance " + (i + 1) + " (at least 150 s)");
            CureAll(m);
            SetLevel(GermLevel.Default);
        }

        private static float GermsAround(int cell, byte idx)
        {
            float sum = 0f;
            for (int dx = -2; dx <= 2; dx++)
                for (int dy = -1; dy <= 3; dy++)
                {
                    int c = Grid.OffsetCell(cell, dx, dy);
                    if (Grid.IsValidCell(c) && Grid.DiseaseIdx[c] == idx) sum += Grid.DiseaseCount[c];
                }
            return sum;
        }

        private static IEnumerator Puffs(Report r)
        {
            SetLevel(GermLevel.Virulent);
            MinionIdentity m = Standard()[1];
            CureAll(m);
            Place(m, ChamberA);
            FillDupe(m);
            byte idx = Zomb.DiseaseIndex;
            for (int x = 1; x <= 4; x++)
                for (int y = 1; y <= 3; y++)
                    SimMessages.ReplaceAndDisplaceElement(Q(x, y), SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 10f, 300f);
            yield return RunFor(1f);
            AbsorbedGerms a = Sick(m, Zomb, 2f);
            Tick(a, 600);
            r.Equal(4, a.Stage(Zomb), "Zombie Spores stage 4 (Overgrown)");
            IllnessStage four = Zomb.Stages.Stage(4);
            int cell = Grid.PosToCell(m);
            float before = GermsAround(cell, idx);
            a.Emit(Zomb, four);
            yield return RunFor(0.5f, 1);
            float after = GermsAround(cell, idx);
            r.Near(250f, after - before, 20f, "one puff: 250 spores where it stands");
            int puffs = 0;
            bool had = false;
            float t0 = GameClock.Instance.GetTime();
            yield return RunFor(130f, 3, () =>
            {
                Keep(m);
                a.nextTrance = GameClock.Instance.GetTime() + 100f;
                bool has = State(a, Zomb).Puff != null;
                if (has && !had) puffs++;
                had = has;
            });
            r.Info("puffs over " + K(GameClock.Instance.GetTime() - t0) + " s: " + puffs);
            r.Check(puffs >= 4 && puffs <= 5, "a puff every 30 s", puffs.ToString());
            CureAll(m);
            SetLevel(GermLevel.Default);
        }

        /// <summary>
        /// One puff's spores, side by side in four sealed chambers each filled with one gas only (every cell replaced,
        /// nothing left at the floor), 300 K, 600 game seconds: 1,000 in chlorine, in oxygen at 1.8 kg a cell (Sick Bay
        /// pressure) and at 10 kg, and 250 in oxygen at 1.8 kg. Seconds to half and to below 10 spores. The chambers are
        /// changed: run "lab" again before "zombie".
        /// </summary>
        private static IEnumerator Spores(Report r)
        {
            byte idx = Zomb.DiseaseIndex;
            int[] left = { 6, 9, 12, 15 };
            SimHashes[] gas = { SimHashes.ChlorineGas, SimHashes.Oxygen, SimHashes.Oxygen, SimHashes.Oxygen };
            float[] kg = { 1.8f, 1.8f, 10f, 1.8f };
            int[] size = { 1000, 1000, 1000, 250 };
            for (int c = 0; c < 4; c++)
                for (int x = left[c]; x <= left[c] + 1; x++)
                    for (int y = 1; y <= 3; y++)
                        SimMessages.ReplaceElement(Q(x, y), gas[c], CellEventLogger.Instance.SandBoxTool, kg[c], 300f);
            yield return RunFor(2f);
            Func<int, float> total = c =>
            {
                float sum = 0f;
                for (int x = left[c]; x <= left[c] + 1; x++)
                    for (int y = 1; y <= 3; y++)
                        if (Grid.DiseaseIdx[Q(x, y)] == idx) sum += Grid.DiseaseCount[Q(x, y)];
                return sum;
            };
            string[] name = new string[4];
            for (int c = 0; c < 4; c++)
            {
                bool pure = true;
                for (int x = left[c]; x <= left[c] + 1; x++)
                    for (int y = 1; y <= 3; y++)
                        pure &= Grid.Element[Q(x, y)].id == gas[c] && Grid.DiseaseIdx[Q(x, y)] == byte.MaxValue && Math.Abs(Grid.Mass[Q(x, y)] - kg[c]) < 0.2f;
                name[c] = size[c] + " spores in " + gas[c] + " at " + K(kg[c]) + " kg/cell";
                r.Check(pure, name[c] + ": every cell of the chamber that gas and mass, no germs");
                SimMessages.ModifyDiseaseOnCell(Q(left[c], 1), idx, size[c]);
            }
            yield return RunFor(0.5f, 1);
            float t0 = GameClock.Instance.GetTime();
            float[] start = new float[4], half = { -1f, -1f, -1f, -1f }, gone = { -1f, -1f, -1f, -1f };
            for (int c = 0; c < 4; c++) start[c] = total(c);
            yield return RunFor(600f, 3, () =>
            {
                float t = GameClock.Instance.GetTime() - t0;
                for (int c = 0; c < 4; c++)
                {
                    float now = total(c);
                    if (half[c] < 0f && now <= start[c] / 2f) half[c] = t;
                    if (gone[c] < 0f && now < 10f) gone[c] = t;
                }
            });
            float span = GameClock.Instance.GetTime() - t0;
            for (int c = 0; c < 4; c++)
                r.Info(name[c] + ": " + K(start[c]) + " at the start, half gone after " + (half[c] < 0f ? "never" : K(half[c]) + " s")
                    + ", below 10 after " + (gone[c] < 0f ? "never (" + K(total(c)) + " left at " + K(span) + " s)" : K(gone[c]) + " s"));
            r.Check(half[0] >= 0f && half[0] <= 15f, name[0] + ": half gone within 15 s (the game's 10 s half-life in chlorine)", K(half[0]));
            r.Check(gone[3] >= 0f && gone[3] <= 120f, name[3] + " (a puff): below 10 within 2 minutes", K(gone[3]));
        }

        private static IEnumerator Coughs(Report r)
        {
            SetLevel(GermLevel.Virulent);
            MinionIdentity m = Standard()[0];
            CureAll(m);
            Place(m, ChamberA);
            FillDupe(m);
            AbsorbedGerms a = Sick(m, Slime, 1.6f);
            r.Equal(2, a.Stage(Slime), "Slimelung stage 2");
            float polluted0 = 0f;
            for (int x = 1; x <= 4; x++) for (int y = 1; y <= 3; y++) if (Grid.Element[Q(x, y)].id == SimHashes.ContaminatedOxygen) polluted0 += Grid.Mass[Q(x, y)];
            int coughs = 0, game = 0;
            bool had = false, gameHad = false;
            SicknessInstance si = m.GetSicknesses().Get(Slime.Sickness.Id);
            var vanilla = si.smi.componentData.OfType<SlimeSickness.SlimeLungComponent.StatesInstance>().FirstOrDefault();
            float t0 = GameClock.Instance.GetTime();
            yield return RunFor(240f, 3, () =>
            {
                Keep(m);
                bool has = State(a, Slime).Puff != null;
                if (has && !had) coughs++;
                had = has;
                bool gameHas = vanilla != null && vanilla.IsInsideState(vanilla.sm.breathing.cough);
                if (gameHas && !gameHad) game++;
                gameHad = gameHas;
            });
            float span = GameClock.Instance.GetTime() - t0;
            r.Info("over " + K(span) + " s: extra coughs " + coughs + ", the game's coughs " + game);
            r.AtLeast(Math.Max(1, game - 1), coughs, "extra coughs keep pace with the game's own (both wait for the game's reactions)");
            CureAll(m);
            SetLevel(GermLevel.Default);
        }

        private static IEnumerator Vomits(Report r, int stage)
        {
            SetLevel(GermLevel.Virulent);
            MinionIdentity m = Standard()[2];
            foreach (var c in new[] { new { At = 2f, Span = 400f }, new { At = 1.6f, Span = 300f } }.Where(x => x.At == (stage == 3 ? 2f : 1.6f)))
            {
                CureAll(m);
                Place(m, ChamberA);
                FillDupe(m);
                AbsorbedGerms a = Sick(m, Food, c.At);
                int vomits = 0;
                bool was = false;
                StringBuilder times = new StringBuilder();
                Chore lastChore = null;
                float t0 = GameClock.Instance.GetTime();
                ChoreDriver driver = m.GetComponent<ChoreDriver>();
                // The amount is held where it was set: untreated it grows, and could reach the next stage mid-run.
                float held = a.Threshold(Food) * c.At;
                int stageAtStart = a.Stage(Food);
                yield return RunFor(c.Span, 3, () =>
                {
                    Keep(m);
                    a.SetAmount(Food, held);
                    bool now = driver.GetCurrentChore() is VomitChore;
                    if (now && !was) { vomits++; times.Append(K(GameClock.Instance.GetTime() - t0)).Append(' '); }
                    if (State(a, Food).Vomit != lastChore) { lastChore = State(a, Food).Vomit; times.Append("(new ").Append(K(GameClock.Instance.GetTime() - t0)).Append(") "); }
                    was = now;
                });
                r.Info("vomits at " + times + "s; pending chore " + (State(a, Food).Vomit != null ? State(a, Food).Vomit.GetType().Name + " driver " + (State(a, Food).Vomit.driver != null) : "none") + "; current " + driver.GetCurrentChore()?.choreType.Id);
                float period = Food.Stages.Stage(stageAtStart).VomitEvery;
                float span = GameClock.Instance.GetTime() - t0;
                int want = span < period / 2f ? 0 : (int)((span - period / 2f) / period) + 1;
                r.Check(vomits == want || vomits == want - 1 && span - period / 2f - (want - 1) * period < 15f,
                    "Food Poisoning stage " + stageAtStart + ": vomits in " + K(span) + " s (one every " + period + " s, the first after half of it)", vomits + ", want " + want);
            }
            CureAll(m);
            SetLevel(GermLevel.Default);
        }

        // ---- Option off, saves, death -----------------------------------------------------------------

        private static IEnumerator Toggle(Report r)
        {
            SetLevel(GermLevel.Virulent);
            MinionIdentity m = Standard()[0];
            CureAll(m);
            Place(m, ChamberA);
            AbsorbedGerms a = Sick(m, Slime, 2f);
            Tick(a, 300);
            Effects fx = m.GetComponent<Effects>();
            Effect three = Slime.Stages.Stage(3).Effect;
            SicknessInstance si = m.GetSicknesses().Get(Slime.Sickness.Id);
            r.Check(fx.HasEffect(three) && State(a, Slime).Note != null && si.GetStatusItem().resolveStringCallback != null, "on: stage effect, notification, status line");
            StringBuilder o = new StringBuilder();
            SetOpt("GermsAbsorbed=false", o);
            yield return Kit.Frames(3);
            r.Check(!fx.HasEffect(three), "off: stage effect gone");
            r.Check(State(a, Slime).Note == null, "off: notification gone");
            r.Check(si.GetStatusItem().resolveStringCallback == null, "off: the game's status line given back");
            float count = a.UntreatedSeconds(Slime);
            float p0 = si.GetPercentCured();
            yield return RunFor(20f);
            r.Equal(count, a.UntreatedSeconds(Slime), "off: death count frozen");
            r.AtLeast(0.000001f, si.GetPercentCured() - p0, "off: the game's recovery runs");
            SetOpt("GermsAbsorbed=true", o);
            yield return RunFor(2f);
            r.Check(fx.HasEffect(three) && State(a, Slime).Note != null, "on again: stage effect and notification back");
            CureAll(m);
            SetLevel(GermLevel.Default);
        }

        private static IEnumerator Save(Report r, string name)
        {
            SetLevel(GermLevel.Virulent);
            List<MinionIdentity> d = Standard();
            foreach (MinionIdentity m in Kit.Dupes()) CureAll(m);
            AbsorbedGerms a = Sick(d[0], Slime, 2f);
            Tick(a, 300);
            Sick(d[1], Food, 1.6f);
            EffectInstance scar = d[2].GetComponent<Effects>().Add("GravitasToolkit_ScarredLungs", true);
            scar.timeRemaining = 9000f;
            File.WriteAllText(Path.Combine(Kit.StateDir, "germstages_dupes.txt"), d[0].name + "," + d[1].name + "," + d[2].name);
            r.Info("saved: " + d[0].name + " Slimelung stage " + a.Stage(Slime) + ", untreated " + K(a.UntreatedSeconds(Slime)) + "; " + d[1].name + " Food Poisoning stage 2; " + d[2].name + " Scarred Lungs");
            yield return Kit.Frames(3);
            string path = Kit.SaveDir + name + ".sav";
            SaveLoader.Instance.Save(path, false, false);
            r.Check(File.Exists(path), "saved " + path);
        }

        private static IEnumerator Loaded(Report r, bool on)
        {
            string[] names = File.ReadAllText(Path.Combine(Kit.StateDir, "germstages_dupes.txt")).Split(',');
            MinionIdentity[] d = names.Select(n => Kit.Dupes().FirstOrDefault(x => x.name == n)).ToArray();
            if (!r.Require(d.All(x => x != null), "the three Duplicants")) yield break;
            r.Equal(on, Kit.Feature("GermsAbsorbed").Active, "feature active");
            r.Equal(GermLevel.Virulent, GermDifficulty.ChosenLevel(), "colony level Virulent");
            AbsorbedGerms a = d[0].GetComponent<AbsorbedGerms>();
            r.Equal(3, a.Peak(Slime), "peak stage kept by germ id");
            float saved = a.UntreatedSeconds(Slime);
            r.Near(300f, saved, 6f, "untreated seconds kept");
            r.Check(d[0].GetSicknesses().Has(Slime.Sickness), "still sick with Slimelung");
            EffectInstance scar = d[2].GetComponent<Effects>().Get("GravitasToolkit_ScarredLungs");
            r.Check(scar != null && scar.timeRemaining > 8900f && scar.timeRemaining <= 9000f, "Scarred Lungs kept with its time", scar?.timeRemaining.ToString());
            Effect three = Slime.Stages.Stage(3).Effect;
            yield return RunFor(3f);
            SicknessInstance si = d[0].GetSicknesses().Get(Slime.Sickness.Id);
            if (on)
            {
                r.Check(d[0].GetComponent<Effects>().HasEffect(three), "stage 3 effect applied again after the load");
                r.Equal(3, a.Stage(Slime), "stage 3 after the load");
                r.Check(State(a, Slime).Note != null, "notification back after the load");
                r.Check(d[1].GetComponent<Effects>().HasEffect(Food.Stages.Stage(2).Effect), "Food Poisoning stage 2 effect back");
                r.AtLeast(saved + 2f, a.UntreatedSeconds(Slime), "death count runs on");
                yield break;
            }
            r.Check(!d[0].GetComponent<Effects>().HasEffect(three), "off: no stage effect");
            r.Check(a.states == null || State(a, Slime).Note == null, "off: no notification");
            r.Equal(saved, a.UntreatedSeconds(Slime), "off: death count frozen");
            float p0 = si.GetPercentCured();
            yield return RunFor(20f);
            r.AtLeast(0.000001f, si.GetPercentCured() - p0, "off: the game's recovery runs");
            r.Check(scar.timeRemaining < 8990f, "off: Scarred Lungs runs out", scar.timeRemaining.ToString());
        }

        private static IEnumerator Death(Report r, string id)
        {
            SetLevel(GermLevel.Virulent);
            AbsorbedGerm g = Germ(id);
            MinionIdentity m = Standard()[id == "SlimeLung" ? 0 : 1];
            CureAll(m);
            Place(m, ChamberA);
            AbsorbedGerms a = Sick(m, g, 1f);
            int seconds = 1;
            while (seconds < 12 * 600 && !m.HasTag(GameTags.Dead))
            {
                DeathMonitor.Instance dm = m.GetSMI<DeathMonitor.Instance>();
                if (dm != null && dm.sm.death.Get(dm) != null) break;
                a.Sim1000ms(1f);
                seconds++;
            }
            float want = id == "SlimeLung" ? 8f : 5.5f;
            r.Near(want, seconds / 600f, 0.01f, id + ": cycles from falling sick to death, untreated (Virulent)");
            DeathMonitor.Instance death = m.GetSMI<DeathMonitor.Instance>();
            r.Equal(Db.Get().Deaths.FatalDisease, death?.sm.death.Get(death), "death: Succumbed to Disease");
            yield return RunFor(5f);
            r.Check(m == null || m.HasTag(GameTags.Dying) || m.HasTag(GameTags.Dead), "dying");
            SetLevel(GermLevel.Default);
        }

        // ---- Screens ----------------------------------------------------------------------------------

        private static IEnumerator Show(Report r, string what)
        {
            SetLevel(GermLevel.Virulent);
            List<MinionIdentity> d = Standard();
            foreach (MinionIdentity m in d.Take(3)) { Place(m, ChamberA); FillDupe(m); }
            CameraController.Instance.SnapTo(new Vector3(labX + 3, labY + 2, CameraController.Instance.transform.position.z), 6f);
            if (what == "notes" || what == "diag" || what == "status")
            {
                foreach (MinionIdentity m in Kit.Dupes()) CureAll(m);
                yield return Kit.Frames(3);
                Sick(d[2], Food, 1.6f);
                Sick(d[1], Zomb, 2f);
                AbsorbedGerms a = Sick(d[0], Slime, 2f);
                Tick(a, 700);
                yield return Kit.Frames(10);
                if (what == "status")
                {
                    Kit.Select(d[0].gameObject);
                    yield return Kit.Frames(3);
                    DetailsScreen.Instance.ShowDetailTab("SIMPLEINFO");
                    yield return Kit.Frames(10);
                    LocText line = UnityEngine.Object.FindObjectsOfType<LocText>().FirstOrDefault(t => t.isActiveAndEnabled && t.text.Contains(GermsAbsorbedText.StageSlime4));
                    ToolTip tip = line != null ? line.GetComponentInParent<ToolTip>() : null;
                    if (r.Check(tip != null, "status line in the details panel"))
                    {
                        Vector3[] c = new Vector3[4];
                        line.rectTransform.GetWorldCorners(c);
                        r.Info("status line rect " + K(c[0].x) + "," + K(Screen.height - c[1].y) + " - " + K(c[2].x) + "," + K(Screen.height - c[0].y));
                        ToolTipScreen.Instance.SetToolTip(tip);
                    }
                }
                if (what == "diag")
                {
                    Kit.Deselect();
                    SicknessDiagnostic diag = Diag();
                    Evaluate(diag);
                    yield return Kit.Frames(5);
                    ColonyDiagnosticScreen.DiagnosticRow row = ColonyDiagnosticScreen.Instance.diagnosticRows.FirstOrDefault(x => x.diagnostic is SicknessDiagnostic);
                    if (r.Check(row != null, "sidebar row"))
                    {
                        Vector3[] c = new Vector3[4];
                        ((RectTransform)row.gameObject.transform).GetWorldCorners(c);
                        r.Info("row rect " + K(c[0].x) + "," + K(Screen.height - c[1].y) + " - " + K(c[2].x) + "," + K(Screen.height - c[0].y));
                        ToolTip tip = row.gameObject.GetComponentInChildren<ToolTip>();
                        if (tip != null) ToolTipScreen.Instance.SetToolTip(tip);
                        r.Info("message: " + diag.LatestResult.Message.Replace("\n", " | "));
                    }
                }
            }
            else if (what == "trance" || what == "shamble")
            {
                MinionIdentity m = d[1];
                foreach (MinionIdentity x in Kit.Dupes()) CureAll(x);
                AbsorbedGerms a = Sick(m, Zomb, what == "trance" ? 2f : 1.6f);
                if (what == "trance")
                {
                    a.nextTrance = GameClock.Instance.GetTime() + 1f;
                    bool[] ok = { false };
                    yield return RunUntil(() => m.HasTag(GameTags.Asleep), 30f, ok, () => a.untreated.Clear());
                    yield return RunFor(3f, 1, () => a.untreated.Clear());
                    r.Check(ok[0], "in a trance");
                    Kit.Select(m.gameObject);
                }
                else
                {
                    m.transform.SetPosition(Grid.CellToPosCBC(Q(1, 1), Grid.SceneLayer.Move));
                    yield return RunFor(5f, 1);
                    m.GetSMI<MoveToLocationMonitor.Instance>().MoveToLocation(Q(4, 1));
                    yield return RunFor(1.5f, 1);
                    r.Check(a.Shambling, "shambling");
                }
                CameraController.Instance.SnapTo(m.transform.GetPosition() + new Vector3(0f, 1f, 0f), 4f);
                yield return Kit.Frames(3);
            }
        }

        private static void Reset(Report r)
        {
            foreach (MinionIdentity m in Kit.Dupes()) if (!m.HasTag(GameTags.Dead)) CureAll(m);
            SetLevel(GermLevel.Default);
            foreach (KCanvasScaler s in UnityEngine.Object.FindObjectsOfType<KCanvasScaler>()) s.SetUserScale(1f);
            Kit.Deselect();
            r.Info("reset");
        }
    }
}
