// GermsAbsorbed: per-Duplicant absorbed germs and the Sickness diagnostic. Steps (';'-separated), in a colony:
//   lab            carves a sealed Neutronium lab right of the Printing Pod (origin in germsabsorbed.txt): chamber A (2x2)
//                  for breathing tests, chamber B (4x3, clean oxygen) where the test Duplicants wait
//   rules          tracked germs, thresholds per level, floors and the Germ Resistance curve (got/want against the design)
//   breath:<L>     level L (Default, Hardy, Virulent): breaths, a meal and a gated breath through the game's own callbacks
//                  on a standard Duplicant; Germ Resistance -1/+1/+200 on Slimelung; no vanilla Contact state
//   room           Default: a Duplicant 35 s in chamber A, Polluted Oxygen at 10,000 Slimelung/kg: absorbed ~17,500 (x the
//                  measured concentration), status line shown, vitals row, hover line "Inhaled: +500/s"
//   clear          clearance over 600 s in 1 s steps at the multiplier read from the Duplicant awake, asleep, doctored, sick;
//                  then 60 game seconds awake in the clean chamber
//   waking:<L>     level L: past the threshold, not sick until the game's wake-up event, then sick with the source text;
//                  a cure resets the amount; just below the threshold nobody falls sick
//   timing         Default, Germ Resistance 0: the reference dose every cycle through the game's callbacks, clearance by
//                  the default schedule: cycles to pass the threshold against the formula and the game's mean (1 / chance)
//   diag           the Sickness diagnostic: none, one minor, one major, sick on waking, criterion off; sidebar row, icon,
//                  value, colours, click order
//   toggle         option off in the session: diagnostic, rows and status lines gone, the game's roll back (Contact);
//                  on again: back
//   show:<what>    leaves the screen ready for a screenshot: vitals (Condition rows and status line), immune (Details
//                  tab), hover:<shot path> (germ overlay hover card over chamber A), diag (a sick Duplicant, row tooltip)
//   scale:<f>      sets the game's UI scale (every KCanvasScaler.SetUserScale; not saved)
//   save:<n>       Slimelung 50,000 and an untracked id "NoSuchGerm" 1,234 on the first test Duplicant, saves ToolkitTest\<n>.sav
//   loaded         after loading that save: both amounts kept by id, the untracked id inert and not shown
//   off            after a load with the option off at launch: amounts kept inert on that Duplicant only, the game's roll
//                  (a breath sets Contact), no rows, no diagnostic
//   config:<on|off> writes GermsAbsorbed into the running profile's config.json for the next launch
//   reset          level Default, amounts and managed sicknesses cleared, UI scale 1
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GravitasToolkit.Features;
using Klei.AI;
using PeterHan.PLib.Options;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class GermsAbsorbedTest
    {
        private const int W = 10, H = 5;
        private static string StateFile => Path.Combine(Kit.StateDir, "germsabsorbed.txt");
        private static int labX, labY;
        private static int Q(int x, int y) => Grid.XYToCell(labX + x, labY + y);
        private static readonly int[][] Interiors = { new[] { 1, 1, 2, 2 }, new[] { 4, 1, 7, 3 } };
        private static int ChamberA(int i) => Q(1 + i % 2, 1 + i / 2);
        private static int ChamberB => Q(5, 1);

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("GermsAbsorbed " + arg, output);
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                string[] p = step.Split(new[] { ':' }, 2);
                r.Info("> " + step);
                IEnumerator body = null;
                try
                {
                    if (p[0] != "lab" && p[0] != "config" && File.Exists(StateFile)) ReadLab();
                    switch (p[0])
                    {
                        case "lab": body = Lab(r); break;
                        case "rules": Rules(r); break;
                        case "breath": Breath(r, Parse(p[1])); break;
                        case "room": body = Room(r); break;
                        case "clear": body = Clearance(r); break;
                        case "waking": Waking(r, Parse(p[1])); break;
                        case "timing": Timing(r); break;
                        case "diag": body = Diagnostic(r); break;
                        case "toggle": body = Toggle(r); break;
                        case "show": body = Show(r, p[1]); break;
                        case "scale": foreach (KCanvasScaler s in UnityEngine.Object.FindObjectsOfType<KCanvasScaler>()) s.SetUserScale(F(p[1])); break;
                        case "save": body = Save(r, p[1]); break;
                        case "loaded": Loaded(r, true); break;
                        case "off": Loaded(r, false); break;
                        case "config": Config(r, p[1] == "on"); break;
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
        private static byte Idx(string id) => Db.Get().Diseases.GetIndex(id);
        private static float C(float rating) => 0.5f - 0.5f * (float)Math.Tanh(0.25 * rating);

        private static List<MinionIdentity> Standard() =>
            Kit.Dupes().Where(m => !m.HasTag(GameTags.Minions.Models.Bionic)).OrderBy(m => m.name).ToList();

        private static void SetLevel(Report r, GermLevel level)
        {
            CustomGameSettings cgs = CustomGameSettings.Instance;
            cgs.SetQualitySetting(cgs.QualitySettings[GermDifficulty.SettingId], level.ToString());
            GermDifficulty.Game_Load_Postfix();
            r.Equal(level, GermDifficulty.Level, "colony level");
        }

        /// <summary>Puts a Germ Resistance modifier on the Duplicant so its total is <paramref name="total"/>; returns it.</summary>
        private static AttributeModifier Resistance(MinionIdentity m, float total)
        {
            AttributeInstance gr = Db.Get().Attributes.GermResistance.Lookup(m);
            AttributeModifier mod = new AttributeModifier(gr.Id, total - gr.GetTotalValue(), "test");
            m.GetAttributes().Add(mod);
            return mod;
        }

        /// <summary>Breaths of the Duplicant's own size (its air consumption x 200 ms) at <paramref name="perKg"/> germs a kg.</summary>
        private static void Breathe(GermExposureMonitor.Instance monitor, string germ, float perKg, int times = 1)
        {
            float kg = 0.2f * Db.Get().Attributes.AirConsumptionRate.Lookup(monitor.gameObject).GetTotalValue();
            int count = Mathf.RoundToInt(perKg * kg);
            for (int i = 0; i < times; i++) monitor.OnAirConsumed(SimHashes.ContaminatedOxygen, kg, 300f, Idx(germ), count);
        }

        private static void CureAll(MinionIdentity m)
        {
            Sicknesses s = m.GetSicknesses();
            foreach (AbsorbedGerm g in AbsorbedGermRules.All) if (g.Sickness != null) s.Get(g.Sickness.Id)?.Cure();
            foreach (AbsorbedGerm g in AbsorbedGermRules.All) m.GetComponent<AbsorbedGerms>()?.SetAmount(g, 0f);
            Effects fx = m.GetComponent<Effects>();
            foreach (AbsorbedGerm g in AbsorbedGermRules.All)
                if (g.Exposure?.excluded_effects != null) foreach (string e in g.Exposure.excluded_effects) fx.Remove(e);
        }

        private static void ReadLab()
        {
            string[] t = File.ReadAllText(StateFile).Split(',');
            labX = int.Parse(t[0]);
            labY = int.Parse(t[1]);
        }

        // ---- Lab and rules ----------------------------------------------------------------------------

        private static IEnumerator Lab(Report r)
        {
            GameObject pod = Kit.FindOne("Headquarters");
            Grid.CellToXY(Grid.PosToCell(pod), out int px, out int py);
            labX = px + 6;
            labY = py + 8;
            File.WriteAllText(StateFile, labX + "," + labY);
            int[] deleted = new int[1];
            yield return Carve(labX, labY, W, H, Interiors, deleted, SimHashes.Unobtanium, backwalls: false);
            foreach (int x in new[] { 4, 5, 6, 7 })
                for (int y = 1; y <= 3; y++)
                    SimMessages.ReplaceAndDisplaceElement(Q(x, y), SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 10f, 300f);
            List<MinionIdentity> dupes = Standard();
            r.Require(dupes.Count >= 3, "three standard Duplicants", dupes.Count.ToString());
            foreach (MinionIdentity m in dupes.Take(3)) m.transform.SetPosition(Grid.CellToPosCBC(ChamberB, Grid.SceneLayer.Move));
            CameraController.Instance.SnapTo(new Vector3(labX + W / 2, labY + H / 2, CameraController.Instance.transform.position.z), 10f);
            yield return RunFor(1f);
            r.Check(dupes.Take(3).All(m => m.GetComponent<AbsorbedGerms>() != null), "Duplicants carry AbsorbedGerms");
            r.Check(Kit.Feature("GermsAbsorbed").Active, "feature active");
        }

        private static void Rules(Report r)
        {
            List<string> ids = AbsorbedGermRules.All.Select(g => g.Disease.Id).ToList();
            r.Info("tracked: " + string.Join(", ", ids.ToArray()));
            r.Check(ids.Contains("SlimeLung") && ids.Contains("FoodPoisoning") && ids.Contains("ZombieSpores"), "Slimelung, Food Poisoning, Zombie Spores tracked");
            r.Check(!ids.Contains("PollenGerms"), "Allergies and Smelled Flowers keep the game's rules");
            r.Check(AbsorbedGermRules.All.Where(g => g.Disease.Id == "RadiationSickness").All(g => g.Contaminant != null && g.Sickness == null), "radiation germs, where they exist, only as a contaminant (InternalContaminationTest)");
            float[][] want = { new[] { 120000f, 80000f, 60000f }, new[] { 36000f, 24000f, 18000f }, new[] { 47000f, 31000f, 24000f } };
            string[] germs = { "SlimeLung", "FoodPoisoning", "ZombieSpores" };
            for (int i = 0; i < 3; i++)
                for (int l = 0; l < 3; l++)
                    r.Equal(want[i][l], Germ(germs[i]).Threshold((GermLevel)l), germs[i] + " threshold at " + (GermLevel)l);
            r.Equal(100f, Germ("SlimeLung").Floor(GermLevel.Default), "Slimelung floor Default");
            r.Equal(25f, Germ("SlimeLung").Floor(GermLevel.Virulent), "Slimelung floor Virulent");
            r.Near(C(5) / C(4), Germ("SlimeLung").Share(1f), 0.0005f, "Slimelung share at Germ Resistance +1 (x0.64)");
            r.Near(C(6) / C(5), Germ("FoodPoisoning").Share(1f), 0.0005f, "Food Poisoning share at +1 (r0 5, x0.63)");
            r.Near(C(-1) / C(-2), Germ("ZombieSpores").Share(1f), 0.0005f, "Zombie Spores share at +1 (x0.85)");
            r.AtMost(0.0001f, Germ("SlimeLung").Share(200f), "Total Immunity absorbs nothing");
            r.Check(Germ("SlimeLung").Inhaled && !Germ("SlimeLung").FromSkin, "Slimelung: inhaled, not from skin");
            r.Check(!Germ("FoodPoisoning").Inhaled && Germ("FoodPoisoning").FromSkin, "Food Poisoning: eaten, from skin");
            r.Check(Germ("ZombieSpores").Inhaled && Germ("ZombieSpores").FromSkin, "Zombie Spores: inhaled and contact");
        }

        // ---- Intake -----------------------------------------------------------------------------------

        private static void Breath(Report r, GermLevel level)
        {
            SetLevel(r, level);
            MinionIdentity m = Standard()[0];
            GermExposureMonitor.Instance monitor = m.GetSMI<GermExposureMonitor.Instance>();
            AbsorbedGerms a = m.GetComponent<AbsorbedGerms>();
            AbsorbedGerm slime = Germ("SlimeLung"), food = Germ("FoodPoisoning");
            CureAll(m);
            AttributeModifier zero = Resistance(m, 0f);
            try
            {
                float floor = new[] { 100f, 50f, 25f }[(int)level];
                Breathe(monitor, "SlimeLung", 10000f);
                r.Near(200f - floor, a.Amount(slime), 0.01f, level + ": one breath at 10,000 Slimelung/kg");
                Breathe(monitor, "SlimeLung", 5000f);
                r.Near(200f - floor + Math.Max(0f, 100f - floor), a.Amount(slime), 0.01f, level + ": then one at 5,000/kg (the floor at Default)");
                AttributeModifier yucky = new AttributeModifier(Db.Get().Attributes.AirConsumptionRate.Id, 0.03f, "test");
                m.GetAttributes().Add(yucky);
                float mid = a.Amount(slime);
                Breathe(monitor, "SlimeLung", 10000f);
                m.GetAttributes().Remove(yucky);
                r.Near(200f - floor, a.Amount(slime) - mid, 0.05f, level + ": a Duplicant breathing 30 % more air (Yucky Lungs) absorbs the same");
                r.Equal(GermExposureMonitor.ExposureState.None, monitor.GetExposureState("SlimeLung"), level + ": no game Contact state for a tracked germ");
                monitor.TryInjectDisease(Idx("FoodPoisoning"), 4000, new Tag("MushBar"), Sickness.InfectionVector.Digestion);
                r.Near(4000f - floor, a.Amount(food), 0.01f, level + ": a meal of 4,000 Food Poisoning germs");
                float before = a.Amount(slime);
                monitor.TryInjectDisease(Idx("SlimeLung"), 4000, new Tag("MushBar"), Sickness.InfectionVector.Digestion);
                r.Equal(before, a.Amount(slime), level + ": Slimelung is not caught by eating");
                if (level != GermLevel.Default) return;
                m.GetComponent<Effects>().Add("SlimeSicknessRecovery", true);
                Breathe(monitor, "SlimeLung", 10000f);
                r.Equal(before, a.Amount(slime), "the recovery effect blocks intake (the game's gate)");
                m.GetComponent<Effects>().Remove("SlimeSicknessRecovery");
                foreach (float total in new[] { -1f, 1f, 200f })
                {
                    a.SetAmount(slime, 0f);
                    AttributeModifier mod = Resistance(m, total);
                    Breathe(monitor, "SlimeLung", 10000f, 10);
                    m.GetAttributes().Remove(mod);
                    r.Near(1000f * C(4f + total) / C(4f), a.Amount(slime), 0.5f, "10 breaths at Germ Resistance " + total);
                }
            }
            finally
            {
                m.GetAttributes().Remove(zero);
                CureAll(m);
            }
        }

        private static IEnumerator Room(Report r)
        {
            SetLevel(r, GermLevel.Default);
            MinionIdentity m = Standard()[0];
            AbsorbedGerms a = m.GetComponent<AbsorbedGerms>();
            AbsorbedGerm slime = Germ("SlimeLung");
            CureAll(m);
            AttributeModifier zero = Resistance(m, 0f);
            for (int i = 0; i < 4; i++)
                SimMessages.ReplaceAndDisplaceElement(ChamberA(i), SimHashes.ContaminatedOxygen, CellEventLogger.Instance.SandBoxTool, 6f, 300f, Idx("SlimeLung"), 60000);
            yield return RunFor(1f);
            m.transform.SetPosition(Grid.CellToPosCBC(ChamberA(0), Grid.SceneLayer.Move));
            FillDupe(m);
            Fill(Db.Get().Amounts.Breath.Lookup(m), true);
            yield return Kit.Frames(2);
            a.SetAmount(slime, 0f);
            // Every breath the game hands the Duplicant, as the exposure monitor receives it.
            OxygenBreather breather = m.GetComponent<OxygenBreather>();
            float[] taken = { 0f, 0f, 0f, 0f };
            AttributeInstance air = Db.Get().Attributes.AirConsumptionRate.Lookup(m);
            Action<SimHashes, float, float, byte, int> hook = (el, kg, temp, idx, count) =>
            {
                if (idx != Idx("SlimeLung") || kg <= 0f) return;
                taken[0] += Math.Max(0f, count / kg - 5000f) * kg * 0.1f / air.GetTotalValue();
                taken[1]++;
                taken[2] += kg;
                taken[3] += count;
            };
            breather.onBreathableGasConsumed = (Action<SimHashes, float, float, byte, int>)Delegate.Combine(breather.onBreathableGasConsumed, hook);
            float t0 = GameClock.Instance.GetTime();
            yield return RunFor(35f, 1);
            breather.onBreathableGasConsumed = (Action<SimHashes, float, float, byte, int>)Delegate.Remove(breather.onBreathableGasConsumed, hook);
            float seconds = GameClock.Instance.GetTime() - t0;
            float perKg = taken[3] / Math.Max(taken[2], 0.001f);
            r.Info("breaths " + taken[1] + ", " + K(taken[2]) + " kg at " + K(perKg) + " germs/kg over " + K(seconds) + " s; air rate " + K(air.GetTotalValue()) + " kg/s");
            r.Near(taken[0], a.Amount(slime), taken[0] * 0.005f, "absorbed = every breath counted as a standard breath above 5,000/kg, less 35 s of clearance");
            float design = (perKg - 5000f) * 0.1f * seconds;
            r.Near(design, a.Amount(slime), design * 0.02f, "absorbed as the design's 500/s at 10,000/kg (here " + K(perKg) + "/kg; design 7.4 #1: 17,500 for 35 s)");
            r.Check(Kit.StatusItems(m.gameObject).Any(s => s.Contains(a.RowName(slime))), "status line \"Absorbed Slimelung\" shown", string.Join(" | ", Kit.StatusItems(m.gameObject).ToArray()));
            r.Check(!Kit.StatusItems(m.gameObject).Any(s => s.StartsWith("ContactWithGerms") || s.StartsWith("ExposedToGerms")), "no game Contact or Exposure line");
            m.GetAttributes().Remove(zero);
            m.transform.SetPosition(Grid.CellToPosCBC(ChamberB, Grid.SceneLayer.Move));
            OverlayScreen.Instance.ToggleOverlay(OverlayModes.Disease.ID);
            int cell = Enumerable.Range(0, 4).Select(ChamberA).First(c => Grid.Element[c].id == SimHashes.ContaminatedOxygen);
            yield return Kit.HoverAt(Grid.CellToPosCCC(cell, Grid.SceneLayer.Move));
            string hover = Kit.HoverText();
            float cellPerKg = Grid.DiseaseCount[cell] / Grid.Mass[cell];
            int wantRate = Mathf.RoundToInt(Math.Max(0f, 0.1f * cellPerKg - 500f));
            r.Info("hover: " + hover.Replace("\n", " | "));
            r.Check(hover.Contains(string.Format(GermsAbsorbedText.Inhaled, wantRate)), "hover line " + string.Format(GermsAbsorbedText.Inhaled, wantRate));
            OverlayScreen.Instance.ToggleOverlay(OverlayModes.None.ID);
            yield return Kit.HoverAt(Grid.CellToPosCCC(cell, Grid.SceneLayer.Move));
            r.Check(!Kit.HoverText().Contains(GermsAbsorbedText.Inhaled.text.Substring(0, 8)), "no hover line outside the germ overlay");
        }

        // ---- Clearance, waking, timing ----------------------------------------------------------------

        private static IEnumerator Clearance(Report r)
        {
            MinionIdentity m = Standard()[1];
            AbsorbedGerms a = m.GetComponent<AbsorbedGerms>();
            AbsorbedGerm slime = Germ("SlimeLung");
            CureAll(m);
            KPrefabID id = m.GetComponent<KPrefabID>();
            AttributeModifier doc = new AttributeModifier(Db.Get().Attributes.DoctoredLevel.Id, 1f, "test");
            string[] names = { "awake", "asleep", "doctored", "sick" };
            float[] wantMult = { 1f, 3f, 5f, 0f };
            float[] wantRatio = { 0.9512f, 0.8607f, 0.7788f, 1f };
            for (int s = 0; s < 4; s++)
            {
                if (s == 1) id.AddTag(GameTags.Asleep);
                if (s == 2) { id.RemoveTag(GameTags.Asleep); m.GetAttributes().Add(doc); }
                if (s == 3) { m.GetAttributes().Remove(doc); m.GetSicknesses().Infect(new SicknessExposureInfo(slime.Sickness.Id, "test")); }
                float mult = a.ClearanceMultiplier(slime);
                r.Equal(wantMult[s], mult, "clearance multiplier " + names[s]);
                a.SetAmount(slime, 100000f);
                for (int i = 0; i < 600; i++) a.Clear(slime, 1f, mult);
                r.Near(wantRatio[s], a.Amount(slime) / 100000f, 0.0005f, "600 s " + names[s] + ": share left");
            }
            CureAll(m);
            r.Equal(0f, a.Amount(slime), "a cure resets the amount");
            m.transform.SetPosition(Grid.CellToPosCBC(ChamberB, Grid.SceneLayer.Move));
            FillDupe(m);
            a.SetAmount(slime, 100000f);
            float t0 = GameClock.Instance.GetTime();
            yield return RunFor(60f, 3);
            float dt = GameClock.Instance.GetTime() - t0;
            bool slept = m.HasTag(GameTags.Asleep);
            r.Near(100000f * (float)Math.Exp(-0.05 * (slept ? 3 : 1) * dt / 600.0), a.Amount(slime), 40f, "in game, " + K(dt) + " s " + (slept ? "asleep" : "awake"));
            CureAll(m);
        }

        private static void Waking(Report r, GermLevel level)
        {
            SetLevel(r, level);
            MinionIdentity m = Standard()[2];
            GermExposureMonitor.Instance monitor = m.GetSMI<GermExposureMonitor.Instance>();
            AbsorbedGerms a = m.GetComponent<AbsorbedGerms>();
            AbsorbedGerm slime = Germ("SlimeLung");
            CureAll(m);
            Breathe(monitor, "SlimeLung", 15000f);
            float t = slime.Threshold(level);
            a.SetAmount(slime, t - 50f);
            m.Trigger((int)GameHashes.SleepFinished);
            r.Check(!m.GetSicknesses().Has(slime.Sickness), level + ": below the threshold, wakes up well");
            a.SetAmount(slime, t + 50f);
            r.Check(a.SickOnWaking(slime) && !m.GetSicknesses().Has(slime.Sickness), level + ": past the threshold, not sick yet (sick on waking)");
            r.Check(a.Tooltip(slime, false).Contains(GermsAbsorbedText.TipSickOnWaking), level + ": tooltip says sick on waking");
            m.Trigger((int)GameHashes.SleepFinished);
            SicknessInstance si = m.GetSicknesses().Get(slime.Sickness.Id);
            if (r.Check(si != null, level + ": sick after waking"))
            {
                string wantSource = string.Format(STRINGS.DUPLICANTS.DISEASES.INFECTIONSOURCES.AIR, new Tag(SimHashes.ContaminatedOxygen.ToString()).ProperName());
                r.Equal(wantSource, si.ExposureInfo.sourceInfo, level + ": contracted by the last source");
                r.Equal(GermExposureMonitor.ExposureState.Sick, monitor.GetExposureState("SlimeLung"), level + ": the game's state is Sick");
            }
            CureAll(m);
            r.Equal(0f, a.Amount(slime), level + ": cured, amount reset");
            r.Equal(GermExposureMonitor.ExposureState.None, monitor.GetExposureState("SlimeLung"), level + ": the game's state back to None");
            SetLevel(r, GermLevel.Default);
        }

        private static void Timing(Report r)
        {
            SetLevel(r, GermLevel.Default);
            MinionIdentity m = Standard()[0];
            GermExposureMonitor.Instance monitor = m.GetSMI<GermExposureMonitor.Instance>();
            AbsorbedGerms a = m.GetComponent<AbsorbedGerms>();
            AttributeModifier zero = Resistance(m, 0f);
            double q = Math.Exp(-0.05 * (21.0 + 3.0 * 3.0) / 24.0);
            try
            {
                foreach (string id in new[] { "SlimeLung", "FoodPoisoning", "ZombieSpores" })
                {
                    AbsorbedGerm g = Germ(id);
                    CureAll(m);
                    float dose = 0f;
                    int cycles = 0;
                    while (cycles < 100)
                    {
                        cycles++;
                        float before = a.Amount(g);
                        if (id == "FoodPoisoning") monitor.TryInjectDisease(Idx(id), 4000, new Tag("MushBar"), Sickness.InfectionVector.Digestion);
                        else Breathe(monitor, id, 10000f, 175);
                        dose = a.Amount(g) - before;
                        if (a.Amount(g) >= g.Threshold(GermLevel.Default)) break;
                        a.Clear(g, 525f, 1f);
                        a.Clear(g, 75f, 3f);
                    }
                    double formula = Math.Log(1.0 - g.Threshold(GermLevel.Default) * (1.0 - q) / dose) / Math.Log(q);
                    double vanilla = 1.0 / C(g.BaseRating);
                    r.Info(id + ": dose " + K(dose) + "/cycle, threshold " + K(g.Threshold(GermLevel.Default)) + ", formula " + formula.ToString("0.00", Inv) + " cycles, game's mean " + vanilla.ToString("0.00", Inv));
                    r.Equal((int)Math.Ceiling(formula), cycles, id + ": cycles to pass the threshold at the reference dose");
                    r.Near((float)vanilla, (float)formula, 0.6f, id + ": matches the game's mean odds (design: Slimelung 8.7/8.4, Food 13.3/13, Zombie 1.4/1.4)");
                }
            }
            finally
            {
                m.GetAttributes().Remove(zero);
                CureAll(m);
            }
        }

        // ---- Diagnostic -------------------------------------------------------------------------------

        private static SicknessDiagnostic Diag() => ColonyDiagnosticUtility.Instance.GetDiagnostic<SicknessDiagnostic>(Kit.ActiveWorld);

        private static ColonyDiagnosticScreen.DiagnosticRow Row() =>
            ColonyDiagnosticScreen.Instance.diagnosticRows.FirstOrDefault(row => row.diagnostic is SicknessDiagnostic);

        private static ColonyDiagnostic.DiagnosticResult Evaluate(SicknessDiagnostic d)
        {
            ColonyDiagnostic.DiagnosticResult res = d.Evaluate();
            d.SetResult(res);
            ColonyDiagnosticScreen.Instance.RefreshAll();
            Row()?.Update(true);
            return res;
        }

        private static IEnumerator Diagnostic(Report r)
        {
            SetLevel(r, GermLevel.Default);
            SicknessDiagnostic d = Diag();
            if (!r.Require(d != null, "Sickness diagnostic on the active world")) yield break;
            r.Equal(SicknessDiagnostic.DiagnosticId, d.id, "id");
            r.Equal(ColonyDiagnosticUtility.DisplaySetting.AlertOnly, ColonyDiagnosticUtility.Instance.diagnosticDisplaySettings[Kit.ActiveWorld][d.id], "shown on alert only by default");
            r.Equal("GravitasToolkit_SicknessDiagnostic", d.icon, "the shipped icon");
            r.Check(Assets.GetSprite(d.icon) != null && Assets.GetSprite(d.icon).texture.width == 128, "icon sprite loaded (128 px)");
            List<MinionIdentity> all = Kit.Dupes().Where(m => m.GetMyWorldId() == Kit.ActiveWorld).ToList();
            foreach (MinionIdentity m in all) CureAll(m);
            List<MinionIdentity> dupes = Standard();
            ColonyDiagnostic.DiagnosticResult res = Evaluate(d);
            r.Equal(ColonyDiagnostic.DiagnosticResult.Opinion.Normal, res.opinion, "nobody sick: Normal");
            r.Equal(GermsAbsorbedText.DiagnosticNone.text, res.Message, "nobody sick: message");
            r.Equal("0", d.ValueText, "nobody sick: value");
            r.Check(Row() != null && !Row().gameObject.activeSelf, "nobody sick: sidebar row hidden (alert only)");

            dupes[0].GetSicknesses().Infect(new SicknessExposureInfo("SlimeSickness", "test"));
            res = Evaluate(d);
            r.Equal(ColonyDiagnostic.DiagnosticResult.Opinion.Concern, res.opinion, "one Slimelung: Concern");
            r.Equal(Constants.WARNING_COLOR, d.colors[res.opinion], "Concern: yellow");
            r.Equal("1", d.ValueText, "one sick: value");
            r.Check(Row() != null && Row().gameObject.activeSelf, "one sick: sidebar row shown");
            r.Equal("1", Row()?.valueLabel.text, "sidebar value");
            r.Equal("GravitasToolkit_SicknessDiagnostic", Row()?.image.sprite?.name, "sidebar icon");
            r.Equal(Constants.WARNING_COLOR, Row()?.indicator.color ?? Color.clear, "sidebar dot yellow");

            dupes[1].GetSicknesses().Infect(new SicknessExposureInfo("ZombieSickness", "test"));
            dupes[2].GetComponent<AbsorbedGerms>().SetAmount(Germ("FoodPoisoning"), 40000f);
            res = Evaluate(d);
            r.Equal(ColonyDiagnostic.DiagnosticResult.Opinion.Bad, res.opinion, "Zombie Spores (major): Bad");
            r.Equal(Constants.NEGATIVE_COLOR, d.colors[res.opinion], "Bad: red");
            r.Equal("2", d.ValueText, "two sick: value");
            string want = string.Format(GermsAbsorbedText.DiagnosticIllness, Germ("ZombieSpores").SicknessName, 1) + "\n"
                + string.Format(GermsAbsorbedText.DiagnosticIllness, Germ("SlimeLung").SicknessName, 1) + "\n"
                + string.Format(GermsAbsorbedText.DiagnosticWaking, 1);
            r.Equal(want, res.Message, "message: one line per illness (major first at the same stage), then sick on waking");
            List<GameObject> order = d.aggregatedUniqueClickThroughObjects;
            r.Check(order.Count == 2 && order[0] == dupes[1].gameObject && order[1] == dupes[0].gameObject, "click order: sickest first", order.Count + " objects");

            ColonyDiagnosticUtility.Instance.SetCriteriaEnabled(Kit.ActiveWorld, d.id, "CheckSick", false);
            res = Evaluate(d);
            r.Equal(ColonyDiagnostic.DiagnosticResult.Opinion.Normal, res.opinion, "criterion off: Normal");
            ColonyDiagnosticUtility.Instance.SetCriteriaEnabled(Kit.ActiveWorld, d.id, "CheckSick", true);
            res = Evaluate(d);

            AllDiagnosticsScreen.Instance.Show(true);
            yield return Kit.Frames(3);
            AllDiagnosticsScreen.Instance.RefreshRows();
            bool seeAll = AllDiagnosticsScreen.Instance.diagnosticRows.TryGetValue(d.id, out GameObject seeRow);
            r.Check(seeAll && seeRow.activeSelf, "See All lists Sickness");
            if (seeAll) r.Equal("2", seeRow.GetComponent<HierarchyReferences>().GetReference<LocText>("AvailableLabel").text, "See All value");
            AllDiagnosticsScreen.Instance.Show(false);
            foreach (MinionIdentity m in all) CureAll(m);
            Evaluate(d);
        }

        private static IEnumerator Toggle(Report r)
        {
            MinionIdentity m = Standard()[0];
            GermExposureMonitor.Instance monitor = m.GetSMI<GermExposureMonitor.Instance>();
            AbsorbedGerms a = m.GetComponent<AbsorbedGerms>();
            AbsorbedGerm slime = Germ("SlimeLung");
            CureAll(m);
            a.SetAmount(slime, 70000f);
            yield return RunFor(2f);
            r.Check(Kit.StatusItems(m.gameObject).Any(s => s.Contains(a.RowName(slime))), "on: status line");
            StringBuilder o = new StringBuilder();
            SetOpt("GermsAbsorbed=false", o);
            yield return Kit.Frames(3);
            r.Check(Diag() == null, "off: no diagnostic on the world");
            r.Check(Row() == null, "off: no sidebar row");
            r.Check(!AllDiagnosticsScreen.Instance.diagnosticRows.ContainsKey(SicknessDiagnostic.DiagnosticId), "off: no See All row");
            r.Check(!Kit.StatusItems(m.gameObject).Any(s => s.Contains(a.RowName(slime))), "off: status line gone");
            float kept = a.Amount(slime);
            r.Near(70000f, kept, 50f, "off: amount kept");
            Breathe(monitor, "SlimeLung", 10000f);
            yield return RunFor(2f);
            r.Equal(kept, a.Amount(slime), "off: no intake, no clearance (inert)");
            r.Equal(GermExposureMonitor.ExposureState.Contact, monitor.GetExposureState("SlimeLung"), "off: the game's roll (Contact)");
            SetOpt("GermsAbsorbed=true", o);
            yield return RunFor(2f);
            r.Check(Diag() != null && Row() != null, "on again: diagnostic and row back");
            r.Equal(GermExposureMonitor.ExposureState.None, monitor.GetExposureState("SlimeLung"), "on again: the game's Contact state taken off");
            CureAll(m);
        }

        // ---- Screens ----------------------------------------------------------------------------------

        private static IEnumerator Show(Report r, string what)
        {
            SetLevel(r, GermLevel.Default);
            List<MinionIdentity> dupes = Standard();
            MinionIdentity m = dupes[0];
            AbsorbedGerms a = m.GetComponent<AbsorbedGerms>();
            if (what == "vitals" || what == "immune")
            {
                CureAll(m);
                Breathe(m.GetSMI<GermExposureMonitor.Instance>(), "SlimeLung", 15000f);
                m.GetSMI<GermExposureMonitor.Instance>().TryInjectDisease(Idx("FoodPoisoning"), 4000, new Tag("MushBar"), Sickness.InfectionVector.Digestion);
                a.SetAmount(Germ("SlimeLung"), 74000f);
                AttributeModifier mod = Resistance(m, 1f);
                yield return RunFor(2f);
                Kit.Select(m.gameObject);
                yield return Kit.Frames(3);
                DetailsScreen.Instance.ShowDetailTab(what == "immune" ? "DETAILS" : "SIMPLEINFO");
                yield return Kit.Frames(10);
                AbsorbedVitalsRows rows = UnityEngine.Object.FindObjectOfType<AbsorbedVitalsRows>();
                if (what == "vitals" && r.Check(rows != null, "vitals rows built"))
                {
                    List<string> texts = rows.GetComponentsInChildren<LocText>(false).Select(t => t.text).Where(t => t.StartsWith(a.RowName(Germ("SlimeLung"))) || t.StartsWith(a.RowName(Germ("FoodPoisoning")))).ToList();
                    r.Info("rows: " + string.Join(" | ", texts.ToArray()));
                    r.Check(texts.Contains(a.RowName(Germ("SlimeLung")) + ": 74k / 120k"), "row Absorbed Slimelung: 74k / 120k", string.Join(" | ", texts.ToArray()));
                    float[] values = { 0f, 999f, 1000f, 7449f, 9960f, 74000f, 120000f, 999400f, 1240000f, 12000000f };
                    r.Equal("0 999 1k 7.4k 10k 74k 120k 999k 1.2M 12M", string.Join(" ", values.Select(v => AbsorbedGerms.Short(v)).ToArray()), "short values");
                    LocText ours = rows.GetComponentsInChildren<LocText>(false).First(t => t.text.StartsWith(a.RowName(Germ("SlimeLung"))));
                    MinionVitalsPanel panel = rows.GetComponent<MinionVitalsPanel>();
                    LocText game = panel.amountsLines.Select(l => l.go.GetComponentInChildren<LocText>()).FirstOrDefault(t => t != null && t.isActiveAndEnabled);
                    r.Equal(game != null ? game.fontSize : -1f, ours.fontSize, "row text at the panel's own size (no shrink)");
                    r.Check(a.Tooltip(Germ("SlimeLung"), false).Contains("74,000"), "full value in the tooltip");
                    r.Info("tooltip: " + a.Tooltip(Germ("SlimeLung"), false).Replace("\n", " | "));
                    // Scroll the Details screen so the Condition rows show (the Status panel above is long).
                    UnityEngine.UI.ScrollRect sr = rows.GetComponentInParent<UnityEngine.UI.ScrollRect>();
                    Transform row = rows.GetComponentsInChildren<Transform>(false).FirstOrDefault(t => t.name.StartsWith("GermsAbsorbed_"));
                    if (sr != null && row != null)
                    {
                        float top = -sr.content.InverseTransformPoint(row.position).y;
                        float range = sr.content.rect.height - sr.viewport.rect.height;
                        sr.verticalNormalizedPosition = range > 0f ? Mathf.Clamp01(1f - (top - sr.viewport.rect.height * 0.6f) / range) : 1f;
                        yield return Kit.Frames(3);
                        Vector3[] c = new Vector3[4];
                        ((RectTransform)row).GetWorldCorners(c);
                        r.Info("row screen rect " + K(c[0].x) + "," + K(Screen.height - c[1].y) + " - " + K(c[2].x) + "," + K(Screen.height - c[0].y));
                    }
                }
                if (what == "immune")
                {
                    List<string> texts = UnityEngine.Object.FindObjectsOfType<LocText>().Where(t => t.isActiveAndEnabled && t.text.Contains("• ")).Select(t => t.text).ToList();
                    r.Info("immune lines: " + string.Join(" | ", texts.ToArray()));
                    r.Check(texts.Any(t => t.Contains("120,000")), "immune line shows the Slimelung threshold");
                }
                m.GetAttributes().Remove(mod);
            }
            else if (what.StartsWith("hover"))
            {
                if (!Enumerable.Range(0, 4).Select(ChamberA).Any(c => Grid.Element[c].id == SimHashes.ContaminatedOxygen))
                {
                    for (int i = 0; i < 4; i++)
                        SimMessages.ReplaceAndDisplaceElement(ChamberA(i), SimHashes.ContaminatedOxygen, CellEventLogger.Instance.SandBoxTool, 6f, 300f, Idx("SlimeLung"), 60000);
                    yield return RunFor(1f);
                }
                OverlayScreen.Instance.ToggleOverlay(OverlayModes.Disease.ID);
                Kit.Deselect();
                CameraController.Instance.SnapTo(new Vector3(labX + W / 2, labY + H / 2, CameraController.Instance.transform.position.z), 10f);
                yield return Kit.Frames(5);
                r.Info("hover cell " + Enumerable.Range(0, 4).Select(ChamberA).First(c => Grid.Element[c].id == SimHashes.ContaminatedOxygen));
            }
            else if (what == "diag")
            {
                Kit.Deselect();
                dupes[1].GetSicknesses().Infect(new SicknessExposureInfo("SlimeSickness", "test"));
                dupes[2].GetComponent<AbsorbedGerms>().SetAmount(Germ("FoodPoisoning"), 40000f);
                SicknessDiagnostic d = Diag();
                Evaluate(d);
                yield return Kit.Frames(5);
                RectTransform rt = Row()?.gameObject.transform as RectTransform;
                if (r.Check(rt != null, "sidebar row"))
                {
                    Vector3[] c = new Vector3[4];
                    rt.GetWorldCorners(c);
                    r.Info("row screen rect " + K(c[0].x) + "," + K(Screen.height - c[1].y) + " - " + K(c[2].x) + "," + K(Screen.height - c[0].y));
                }
            }
        }

        // ---- Saves ------------------------------------------------------------------------------------

        private static IEnumerator Save(Report r, string name)
        {
            MinionIdentity m = Standard()[0];
            AbsorbedGerms a = m.GetComponent<AbsorbedGerms>();
            foreach (MinionIdentity d in Kit.Dupes()) CureAll(d);
            a.SetAmount(Germ("SlimeLung"), 50000f);
            a.SavedAmounts[new HashedString("NoSuchGerm")] = 1234f;
            File.WriteAllText(Path.Combine(Kit.StateDir, "germsabsorbed_dupe.txt"), m.name);
            yield return Kit.Frames(3);
            string path = Kit.SaveDir + name + ".sav";
            SaveLoader.Instance.Save(path, false, false);
            r.Check(File.Exists(path), "saved " + path);
        }

        private static void Loaded(Report r, bool on)
        {
            string name = File.ReadAllText(Path.Combine(Kit.StateDir, "germsabsorbed_dupe.txt"));
            MinionIdentity m = Kit.Dupes().FirstOrDefault(d => d.name == name);
            if (!r.Require(m != null, "Duplicant " + name)) return;
            AbsorbedGerms a = m.GetComponent<AbsorbedGerms>();
            r.Equal(on, Kit.Feature("GermsAbsorbed").Active, "feature active");
            if (!r.Require(a != null, "AbsorbedGerms back on the Duplicant")) return;
            r.Near(50000f, a.Amount(Germ("SlimeLung")), on ? 3000f : 0.5f, "Slimelung amount kept by id" + (on ? " (cleared a little since)" : ", inert"));
            r.Check(a.SavedAmounts.TryGetValue(new HashedString("NoSuchGerm"), out float other) && other == 1234f, "untracked id kept, inert");
            r.Check(!AbsorbedGermRules.All.Any(g => g.Id == new HashedString("NoSuchGerm")), "untracked id not tracked");
            List<MinionIdentity> others = Kit.Dupes().Where(d => d != m).ToList();
            if (on)
            {
                r.Check(others.All(d => d.GetComponent<AbsorbedGerms>() != null), "every other Duplicant has the component (option on)");
                r.Check(Diag() != null, "diagnostic on the world");
                return;
            }
            r.Check(others.All(d => d.GetComponent<AbsorbedGerms>() != null && d.GetComponent<AbsorbedGerms>().SavedAmounts.Count == 0), "option off: the others keep theirs as saved (empty), inert");
            r.Check(Assets.GetPrefab(new Tag("Minion")).GetComponent<AbsorbedGerms>() == null, "option off: not on the Minion prefab");
            r.Check(Diag() == null, "option off: no Sickness diagnostic");
            r.Check(!ColonyDiagnosticScreen.Instance.diagnosticRows.Any(row => row.diagnostic is SicknessDiagnostic), "option off: no sidebar row");
            GermExposureMonitor.Instance monitor = m.GetSMI<GermExposureMonitor.Instance>();
            Breathe(monitor, "SlimeLung", 10000f);
            r.Equal(GermExposureMonitor.ExposureState.Contact, monitor.GetExposureState("SlimeLung"), "option off: the game's contraction path (Contact)");
            r.Near(50000f, a.Amount(Germ("SlimeLung")), 0.5f, "option off: no intake");
            Kit.Select(m.gameObject);
        }

        private static void Config(Report r, bool on)
        {
            GravitasToolkit.Core.Options o = POptions.ReadSettings<GravitasToolkit.Core.Options>() ?? new GravitasToolkit.Core.Options();
            o.GermsAbsorbed = on;
            POptions.WriteSettings(o);
            r.Info("config " + Kit.GravitasToolkitConfig + ": GermsAbsorbed=" + on);
        }

        private static void Reset(Report r)
        {
            foreach (MinionIdentity m in Kit.Dupes()) CureAll(m);
            SetLevel(r, GermLevel.Default);
            foreach (KCanvasScaler s in UnityEngine.Object.FindObjectsOfType<KCanvasScaler>()) s.SetUserScale(1f);
            if (OverlayScreen.Instance.mode != OverlayModes.None.ID) OverlayScreen.Instance.ToggleOverlay(OverlayModes.None.ID);
            Kit.Deselect();
        }
    }
}
