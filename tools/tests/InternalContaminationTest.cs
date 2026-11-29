// GermsAbsorbed, Internal Contamination (radiation germs, Spaced Out). Steps (';'-separated), in a colony; the test
// Duplicants wait in GermStagesTest's lab (run "lab" of GermStagesTest.cs first; its origin is read from germstages.txt):
//   rules          the radiation germ is tracked as a contaminant (no illness), thresholds and rates per level, the game's
//                  exposure entry taken over only where tracked
//   intake         per level: a breath of oxygen with radiation germs, a meal and germs on the body; Germ Resistance does not
//                  change it; Default absorbs nothing
//   rads           paused, our tick only: below / at the threshold, rads over a cycle per level and amount, Radiation
//                  Resistance; status line, notification; contamination ends below the threshold
//   stages         Virulent, at the most rads (600 a cycle, 1 a second), the game running, from 10 rads below each of the
//                  game's Minor, Major and Extreme radiation sickness: its effect about 10 s later; Deadly read from the
//                  amount only (paused, so the game's incapacitation is not reached)
//   treat          doctored: clearance x5; Basic and Intermediate Rad Pills: the game's recovery against the rads added
//   marrow         Irradiated Marrow: Extreme while contaminated then over -> 10 cycles, max health -20; Extreme without
//                  contamination, Major while contaminated -> none; contaminated at Minor then Extreme in the same
//                  episode -> given
//   diag           the Sickness diagnostic: count, line with the game's stage name, opinion Concern / Bad / threatening
//   toggle         option off in the session: status, notification and rads stop, amount inert; on again: back
//   show:<what>    for screenshots: status (selected Duplicant, status line tooltip), diag (row tooltip), vitals (rows)
//   scale:<f>      UI scale
//   save:<n>       Virulent, a contaminated Duplicant (40,000) whose episode reached Extreme; saves ToolkitTest\<n>.sav
//   loaded / off   after loading it with the option on / off
//   config:<on|off> GermsAbsorbed in the running profile's config.json for the next launch
//   base           in a game without Spaced Out: no radiation germ, nothing of Internal Contamination exists
//   reset          amounts, rads and effects cleared, level Default, UI scale 1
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
    public static class InternalContaminationTest
    {
        private static string LabFile => Path.Combine(Kit.StateDir, "germstages.txt");
        private static string DupeFile => Path.Combine(Kit.StateDir, "contamination_dupe.txt");
        private static int labX, labY;
        private static int Q(int x, int y) => Grid.XYToCell(labX + x, labY + y);

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("InternalContamination " + arg, output);
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                string[] p = step.Split(new[] { ':' }, 2);
                r.Info("> " + step);
                IEnumerator body = null;
                try
                {
                    if (File.Exists(LabFile) && p[0] != "base" && p[0] != "config") { ReadLab(); Air(); }
                    switch (p[0])
                    {
                        case "rules": Rules(r); break;
                        case "intake": Intake(r); break;
                        case "rads": Rads(r); break;
                        case "stages": body = Stages(r); break;
                        case "treat": Treat(r); break;
                        case "marrow": Marrow(r); break;
                        case "diag": Diagnostic(r); break;
                        case "toggle": body = Toggle(r); break;
                        case "show": body = Show(r, p[1]); break;
                        case "scale": foreach (KCanvasScaler s in UnityEngine.Object.FindObjectsOfType<KCanvasScaler>()) s.SetUserScale(F(p[1])); break;
                        case "save": body = Save(r, p[1]); break;
                        case "loaded": body = Loaded(r, true); break;
                        case "off": body = Loaded(r, false); break;
                        case "config": Config(r, p[1] == "on"); break;
                        case "base": Base(r); break;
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

        private static AbsorbedGerm Rc => AbsorbedGermRules.All.FirstOrDefault(g => g.Contaminant != null);

        private static List<MinionIdentity> Standard() =>
            Kit.Dupes().Where(m => !m.HasTag(GameTags.Minions.Models.Bionic) && !m.HasTag(GameTags.Dead)).OrderBy(m => m.name).ToList();

        private static void SetLevel(GermLevel level)
        {
            CustomGameSettings cgs = CustomGameSettings.Instance;
            cgs.SetQualitySetting(cgs.QualitySettings[GermDifficulty.SettingId], level.ToString());
            GermDifficulty.Game_Load_Postfix();
        }

        private static AmountInstance RadsOf(MinionIdentity m) => Db.Get().Amounts.RadiationBalance.Lookup(m.gameObject);

        private static void Clean(MinionIdentity m)
        {
            AbsorbedGerms a = m.GetComponent<AbsorbedGerms>();
            foreach (AbsorbedGerm g in AbsorbedGermRules.All) a.SetAmount(g, 0f);
            a.peaks.Clear();
            a.untreated.Clear();
            AmountInstance rads = RadsOf(m);
            if (rads != null) rads.SetValue(0f);
            Effects fx = m.GetComponent<Effects>();
            foreach (Effect e in IllnessStageTable.AfterEffects) fx.Remove(e);
            fx.Remove("Medicine_BasicRadPill");
            fx.Remove("Medicine_IntermediateRadPill");
            PrimaryElement body = m.GetComponent<PrimaryElement>();
            if (body.DiseaseIdx != byte.MaxValue) body.ModifyDiseaseCount(-body.DiseaseCount, "test");
            a.Sim1000ms(1f);
        }

        private static void Tick(AbsorbedGerms a, int seconds)
        {
            for (int i = 0; i < seconds; i++) a.Sim1000ms(1f);
        }

        private static AbsorbedGerms.GermState State(AbsorbedGerms a) => a.states[Rc.Index];

        private static void ReadLab()
        {
            string[] t = File.ReadAllText(LabFile).Split(',');
            labX = int.Parse(t[0]);
            labY = int.Parse(t[1]);
        }

        private static void Air()
        {
            for (int x = 1; x <= 4; x++)
                for (int y = 1; y <= 3; y++)
                    SimMessages.ReplaceElement(Q(x, y), SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 10f, 300f);
            foreach (MinionIdentity m in Standard()) FillDupe(m);
        }

        private static void Place(MinionIdentity m) => m.transform.SetPosition(Grid.CellToPosCBC(Q(2, 1), Grid.SceneLayer.Move));

        private static AttributeModifier Add(MinionIdentity m, Klei.AI.Attribute attribute, float value)
        {
            AttributeModifier mod = new AttributeModifier(attribute.Id, value, "test");
            m.GetAttributes().Add(mod);
            return mod;
        }

        /// <summary>Rads over 600 s of our tick alone (game paused), from <paramref name="amount"/> absorbed.</summary>
        private static float RadsOverCycle(MinionIdentity m, float amount)
        {
            AbsorbedGerms a = m.GetComponent<AbsorbedGerms>();
            AmountInstance rads = RadsOf(m);
            rads.SetValue(0f);
            a.SetAmount(Rc, amount);
            Tick(a, 600);
            float got = rads.value;
            rads.SetValue(0f);
            return got;
        }

        // ---- Rules and intake ---------------------------------------------------------------------------

        private static void Rules(Report r)
        {
            AbsorbedGerm g = Rc;
            if (!r.Require(g != null, "radiation germs tracked as a contaminant")) return;
            r.Equal("RadiationSickness", g.Disease.Id, "germ id");
            r.Check(g.Sickness == null, "no illness");
            r.Equal("0 30000 15000", string.Join(" ", new[] { GermLevel.Default, GermLevel.Hardy, GermLevel.Virulent }.Select(l => K(g.Threshold(l))).ToArray()), "contaminated from, Default / Hardy / Virulent");
            r.Equal("0 1500 750", string.Join(" ", g.Contaminant.GermsPerRad.Select(K).ToArray()), "absorbed germs per rad a cycle");
            r.Equal("False True True", string.Join(" ", new[] { GermLevel.Default, GermLevel.Hardy, GermLevel.Virulent }.Select(l => g.TrackedAt(l).ToString()).ToArray()), "tracked at each level");
            r.Equal("0 900000 450000", string.Join(" ", new[] { GermLevel.Default, GermLevel.Hardy, GermLevel.Virulent }.Select(l => K(g.Contaminant.Cap(l))).ToArray()), "cap (600 rads a cycle)");
            r.Check(g.Exposure != null && g.Exposure.sickness_id == null, "the game's exposure entry for it, with no illness");
            SetLevel(GermLevel.Default);
            r.Check(!AbsorbedGermRules.IsTracked(g.Exposure), "Default: the game's entry left to the game");
            SetLevel(GermLevel.Virulent);
            r.Check(AbsorbedGermRules.IsTracked(g.Exposure), "Virulent: the game's entry taken over");
            r.Check(IllnessStageTable.IrradiatedMarrow != null && Db.Get().effects.TryGet("GravitasToolkit_IrradiatedMarrow") != null, "Irradiated Marrow registered");
            SetLevel(GermLevel.Default);
        }

        private static void Intake(Report r)
        {
            MinionIdentity m = Standard()[0];
            AbsorbedGerms a = m.GetComponent<AbsorbedGerms>();
            GermExposureMonitor.Instance monitor = m.GetSMI<GermExposureMonitor.Instance>();
            byte idx = Rc.DiseaseIndex;
            AttributeModifier resist = null;
            foreach (GermLevel level in new[] { GermLevel.Default, GermLevel.Hardy, GermLevel.Virulent })
            {
                SetLevel(level);
                float floorScale = new[] { 1f, 0.5f, 0.25f }[(int)level];
                bool tracked = level != GermLevel.Default;
                // A breath: 0.02 kg of oxygen with 100 germs (5,000/kg); a standard breath at that concentration.
                Clean(m);
                monitor.OnAirConsumed(SimHashes.Oxygen, 0.02f, 300f, idx, 100);
                float standardKg = 0.02f * AbsorbedGermRules.BaseBreathPerSecond / Db.Get().Attributes.AirConsumptionRate.Lookup(m.gameObject).GetTotalValue();
                float wantBreath = tracked ? (5000f - floorScale * 5f / 0.1f) * standardKg : 0f;
                r.Near(wantBreath, a.Amount(Rc), 0.05f, level + ": one breath at 5,000/kg");
                Clean(m);
                monitor.TryInjectDisease(idx, 5000, new Tag("MushBar"), Sickness.InfectionVector.Digestion);
                r.Near(tracked ? 5000f - floorScale : 0f, a.Amount(Rc), 0.05f, level + ": a meal of 5,000");
                Clean(m);
                resist = Add(m, Db.Get().Attributes.GermResistance, 2f);
                monitor.TryInjectDisease(idx, 5000, new Tag("MushBar"), Sickness.InfectionVector.Digestion);
                m.GetAttributes().Remove(resist);
                r.Near(tracked ? 5000f - floorScale : 0f, a.Amount(Rc), 0.05f, level + ": the same meal at Germ Resistance +2 (not cut)");
                Clean(m);
                m.GetComponent<PrimaryElement>().AddDisease(idx, 100000, "test");
                Tick(a, 10);
                float skin = new[] { 0f, 0.0001f, 0.0003f }[(int)level] * 100000f * 10f;
                r.Near(skin, a.Amount(Rc), skin * 0.02f + 1f, level + ": 10 s with 100,000 on the body");
            }
            Clean(m);
            SetLevel(GermLevel.Default);
        }

        // ---- Rads -------------------------------------------------------------------------------------

        private static void Rads(Report r)
        {
            Kit.Pause();
            MinionIdentity m = Standard()[0];
            AbsorbedGerms a = m.GetComponent<AbsorbedGerms>();
            const float awake = 0.97541f;   // mean of e^(-0.05 t) over one cycle: the clearance while the rads come
            SetLevel(GermLevel.Virulent);
            Clean(m);
            a.SetAmount(Rc, 14999f);
            a.Sim1000ms(1f);
            r.Check(!a.Contaminated(Rc) && State(a).Contamination == System.Guid.Empty, "Virulent 14,999: not contaminated, no status line");
            r.Near(0f, RadsOverCycle(m, 14990f), 0.001f, "Virulent below the threshold: no rads");
            Clean(m);
            a.SetAmount(Rc, 14999f);
            m.GetSMI<GermExposureMonitor.Instance>().TryInjectDisease(Rc.DiseaseIndex, 10, new Tag("MushBar"), Sickness.InfectionVector.Digestion);
            a.Sim1000ms(1f);
            r.Check(a.Contaminated(Rc), "a meal of 10 crosses the threshold: contaminated", K(a.Amount(Rc)));
            List<string> lines = Kit.StatusItems(m.gameObject);
            r.Check(lines.Any(s => s.StartsWith("GravitasToolkitInternalContamination: " + GermsAbsorbedText.ContaminationName)), "status line Internal Contamination", string.Join(" | ", lines.ToArray()));
            r.Check(!lines.Any(s => s.StartsWith("GravitasToolkitGermsAbsorbed")), "no Absorbed % line while contaminated");
            r.Check(State(a).Note != null && State(a).Note.titleText == GermsAbsorbedText.ContaminationName, "notification Internal Contamination");
            var cases = new[]
            {
                new { Level = GermLevel.Virulent, Amount = 30000f, Want = 40f },
                new { Level = GermLevel.Virulent, Amount = 60000f, Want = 80f },
                new { Level = GermLevel.Hardy, Amount = 45000f, Want = 30f },
                new { Level = GermLevel.Hardy, Amount = 60000f, Want = 40f },
                new { Level = GermLevel.Default, Amount = 60000f, Want = 0f },
            };
            foreach (var c in cases)
            {
                SetLevel(c.Level);
                Clean(m);
                float got = RadsOverCycle(m, c.Amount);
                r.Near(c.Want * awake, got, 0.05f, c.Level + " " + K(c.Amount) + ": rads over a cycle");
            }
            SetLevel(GermLevel.Virulent);
            Clean(m);
            a.SetAmount(Rc, 60000f);
            a.Sim1000ms(1f);
            r.Near(80f, a.RadsPerCycle(Rc), 0.2f, "Virulent 60,000: 80 rads a cycle shown");
            r.Check(State(a).ContaminationText != null && State(a).ContaminationText.Contains("80"), "status line value", State(a).ContaminationText);
            AttributeModifier resistance = Add(m, Db.Get().Attributes.RadiationResistance, 0.5f);
            r.Near(80f * 0.5f * awake, RadsOverCycle(m, 60000f), 0.05f, "Radiation Resistance 50 %: half the rads");
            m.GetAttributes().Remove(resistance);
            // Ends when the clearance takes it below the threshold.
            Clean(m);
            a.SetAmount(Rc, 15100f);
            Tick(a, 600);
            r.Check(!a.Contaminated(Rc) && State(a).Contamination == System.Guid.Empty && State(a).Note == null, "below the threshold again: contamination, status and notification over", K(a.Amount(Rc)));
            Clean(m);
            SetLevel(GermLevel.Default);
        }

        private static IEnumerator Stages(Report r)
        {
            SetLevel(GermLevel.Virulent);
            MinionIdentity m = Standard()[0];
            Place(m);
            Clean(m);
            AbsorbedGerms a = m.GetComponent<AbsorbedGerms>();
            Effects fx = m.GetComponent<Effects>();
            RadiationMonitor.Instance mon = m.GetSMI<RadiationMonitor.Instance>();
            float scale = mon.difficultySettingMod;
            r.Info("Radiation setting factor " + K(scale) + ", cell radiation " + K(Grid.Radiation[Grid.PosToCell(m)]));
            string[] ids = { RadiationMonitor.minorSicknessEffect, RadiationMonitor.majorSicknessEffect, RadiationMonitor.extremeSicknessEffect };
            string[] names = { "Minor", "Major", "Extreme" };
            float[] at = { 100f, 300f, 600f };
            // At the most rads (600 a cycle = 1 a second), from 10 rads below each of the game's stages: the game's
            // RadiationMonitor reaches it about 10 s later (a test run cannot last the 610 s from 0 to Extreme).
            for (int i = 0; i < 3; i++)
            {
                a.SetAmount(Rc, Rc.Contaminant.Cap(GermLevel.Virulent));
                RadsOf(m).SetValue((at[i] - 10f) * scale);
                float t0 = GameClock.Instance.GetTime();
                bool[] ok = { false };
                yield return RunUntil(() => fx.HasEffect(ids[i]), 60f, ok, () => FillDupe(m), 1);
                r.Check(ok[0], "the game's " + names[i] + " radiation sickness (its effect) reached from contamination");
                r.Near(10f * scale, GameClock.Instance.GetTime() - t0, 3f, names[i] + ": seconds from 10 rads below at the most rads");
            }
            r.Equal(3, a.RadiationStage(), "radiation stage read: Extreme");
            r.Check(m.GetComponent<Effects>().HasEffect(ids[2]) && !m.HasTag(GameTags.Incapacitated), "Extreme: the game's effect, not incapacitated");
            r.Info("rads " + K(RadsOf(m).value) + ", absorbed " + K(a.Amount(Rc)));
            Kit.Pause();
            RadsOf(m).SetValue(899.5f * scale);
            Tick(a, 1);
            r.Equal(4, a.RadiationStage(), "Deadly read from the amount (paused: the game's incapacitation not reached)");
            r.Equal(GermsAbsorbedText.ContaminationName + ", " + AbsorbedGerms.RadiationStageName(4), GermsAbsorbedText.ContaminationName + ", " + AbsorbedGerms.RadiationStageName(a.RadiationStage()), "stage name");
            Clean(m);
            yield return RunFor(3f);
            r.Check(!ids.Any(fx.HasEffect), "cleared: the game's radiation effects gone");
            SetLevel(GermLevel.Default);
        }

        private static void Treat(Report r)
        {
            Kit.Pause();
            SetLevel(GermLevel.Virulent);
            MinionIdentity m = Standard()[0];
            AbsorbedGerms a = m.GetComponent<AbsorbedGerms>();
            Clean(m);
            AttributeModifier doc = Add(m, Db.Get().Attributes.DoctoredLevel, 1f);
            a.SetAmount(Rc, 100000f);
            Tick(a, 600);
            m.GetAttributes().Remove(doc);
            r.Near(0.7788f, a.Amount(Rc) / 100000f, 0.0005f, "doctored a cycle: x0.779 (25 %/cycle)");
            Clean(m);
            a.SetAmount(Rc, 100000f);
            Tick(a, 600);
            r.Near(0.9512f, a.Amount(Rc) / 100000f, 0.0005f, "awake a cycle: x0.951");
            Clean(m);
            Effects fx = m.GetComponent<Effects>();
            AttributeInstance recovery = Db.Get().Attributes.RadiationRecovery.Lookup(m.gameObject);
            float base0 = recovery.GetTotalValue() * 600f;
            foreach (string pill in new[] { "Medicine_BasicRadPill", "Medicine_IntermediateRadPill" })
            {
                fx.Add(pill, true);
                float perCycle = recovery.GetTotalValue() * 600f - base0;
                fx.Remove(pill);
                r.Check(perCycle < 0f, pill + ": the game's radiation recovery " + K(perCycle) + " rads a cycle", K(perCycle));
                r.Info(pill + " against Internal Contamination at Virulent: offsets " + K(-perCycle * 750f) + " absorbed germs (" + K(-perCycle) + " rads a cycle)");
            }
            Clean(m);
            SetLevel(GermLevel.Default);
        }

        private static void Marrow(Report r)
        {
            Kit.Pause();
            SetLevel(GermLevel.Virulent);
            MinionIdentity m = Standard()[0];
            AbsorbedGerms a = m.GetComponent<AbsorbedGerms>();
            Effects fx = m.GetComponent<Effects>();
            AttributeInstance maxHp = Db.Get().Amounts.HitPoints.maxAttribute.Lookup(m.gameObject);
            float scale = m.GetSMI<RadiationMonitor.Instance>().difficultySettingMod;
            // 1. Extreme while contaminated, then the radiation sickness ends.
            Clean(m);
            float hp0 = maxHp.GetTotalValue();
            a.SetAmount(Rc, 20000f);
            RadsOf(m).SetValue(650f * scale);
            a.Sim1000ms(1f);
            r.Equal(3, a.Peak(Rc), "Extreme while contaminated: worst stage 3 kept");
            RadsOf(m).SetValue(50f * scale);
            a.Sim1000ms(1f);
            EffectInstance marrow = fx.Get("GravitasToolkit_IrradiatedMarrow");
            r.Check(marrow != null, "radiation sickness over: Irradiated Marrow");
            r.Near(6000f, marrow != null ? marrow.timeRemaining : -1f, 1f, "for 10 cycles");
            r.Near(-20f, maxHp.GetTotalValue() - hp0, 0.01f, "max health -20");
            // 2. Extreme without contamination.
            Clean(m);
            RadsOf(m).SetValue(650f * scale);
            a.Sim1000ms(1f);
            RadsOf(m).SetValue(50f * scale);
            a.Sim1000ms(1f);
            r.Check(!fx.HasEffect("GravitasToolkit_IrradiatedMarrow"), "Extreme without contamination: no marrow");
            // 3. Major while contaminated.
            Clean(m);
            a.SetAmount(Rc, 20000f);
            RadsOf(m).SetValue(350f * scale);
            a.Sim1000ms(1f);
            RadsOf(m).SetValue(50f * scale);
            a.Sim1000ms(1f);
            r.Check(!fx.HasEffect("GravitasToolkit_IrradiatedMarrow"), "Major while contaminated: no marrow");
            // 4. Contaminated at Minor, contamination over, then Extreme in the same episode.
            Clean(m);
            a.SetAmount(Rc, 20000f);
            RadsOf(m).SetValue(150f * scale);
            a.Sim1000ms(1f);
            a.SetAmount(Rc, 0f);
            RadsOf(m).SetValue(650f * scale);
            a.Sim1000ms(1f);
            r.Equal(3, a.Peak(Rc), "episode goes on after the contamination: worst stage 3");
            RadsOf(m).SetValue(50f * scale);
            a.Sim1000ms(1f);
            r.Check(fx.HasEffect("GravitasToolkit_IrradiatedMarrow"), "contaminated during the episode, Extreme later: marrow");
            r.Equal(0, a.Peak(Rc), "episode over: worst stage cleared");
            Clean(m);
            SetLevel(GermLevel.Default);
        }

        // ---- Diagnostic and toggle ---------------------------------------------------------------------

        private static SicknessDiagnostic Diag() => ColonyDiagnosticUtility.Instance.GetDiagnostic<SicknessDiagnostic>(Kit.ActiveWorld);

        private static ColonyDiagnostic.DiagnosticResult Evaluate(SicknessDiagnostic d)
        {
            ColonyDiagnostic.DiagnosticResult res = d.Evaluate();
            d.SetResult(res);
            ColonyDiagnosticScreen.Instance.RefreshAll();
            ColonyDiagnosticScreen.Instance.diagnosticRows.FirstOrDefault(row => row.diagnostic is SicknessDiagnostic)?.Update(true);
            return res;
        }

        private static void Diagnostic(Report r)
        {
            Kit.Pause();
            SetLevel(GermLevel.Virulent);
            foreach (MinionIdentity d in Standard()) Clean(d);
            MinionIdentity m = Standard()[0];
            AbsorbedGerms a = m.GetComponent<AbsorbedGerms>();
            float scale = m.GetSMI<RadiationMonitor.Instance>().difficultySettingMod;
            SicknessDiagnostic diag = Diag();
            if (!r.Require(diag != null, "Sickness diagnostic")) return;
            r.Equal(ColonyDiagnostic.DiagnosticResult.Opinion.Normal, Evaluate(diag).opinion, "nobody contaminated: Normal");
            a.SetAmount(Rc, 20000f);
            a.Sim1000ms(1f);
            ColonyDiagnostic.DiagnosticResult res = Evaluate(diag);
            r.Equal(1, diag.SickCount, "contaminated, no radiation sickness yet: counted");
            r.Equal(ColonyDiagnostic.DiagnosticResult.Opinion.Concern, res.opinion, "Concern");
            r.Check(res.Message.Contains(string.Format(GermsAbsorbedText.DiagnosticIllness, GermsAbsorbedText.ContaminationName, 1)), "line Internal Contamination: 1", res.Message);
            RadsOf(m).SetValue(350f * scale);
            a.Sim1000ms(1f);
            res = Evaluate(diag);
            r.Check(res.Message.Contains(GermsAbsorbedText.ContaminationName + ": <b>1</b>, " + AbsorbedGerms.RadiationStageName(2)), "line with the game's stage: Major Radiation Sickness", res.Message);
            r.Equal(ColonyDiagnostic.DiagnosticResult.Opinion.Concern, res.opinion, "Major: Concern");
            RadsOf(m).SetValue(650f * scale);
            a.Sim1000ms(1f);
            r.Equal(ColonyDiagnostic.DiagnosticResult.Opinion.Bad, Evaluate(diag).opinion, "Extreme: Bad");
            RadsOf(m).SetValue(950f * scale);
            a.Sim1000ms(1f);
            r.Equal(ColonyDiagnostic.DiagnosticResult.Opinion.DuplicantThreatening, Evaluate(diag).opinion, "Deadly: Duplicant threatening");
            Clean(m);
            r.Equal(ColonyDiagnostic.DiagnosticResult.Opinion.Normal, Evaluate(diag).opinion, "cleared: Normal");
            SetLevel(GermLevel.Default);
        }

        private static IEnumerator Toggle(Report r)
        {
            Kit.Pause();
            SetLevel(GermLevel.Virulent);
            MinionIdentity m = Standard()[0];
            AbsorbedGerms a = m.GetComponent<AbsorbedGerms>();
            Clean(m);
            a.SetAmount(Rc, 60000f);
            a.Sim1000ms(1f);
            float kept = a.Amount(Rc);
            r.Check(State(a).Contamination != System.Guid.Empty && State(a).Note != null, "on: status line and notification");
            StringBuilder o = new StringBuilder();
            SetOpt("GermsAbsorbed=false", o);
            yield return Kit.Frames(3);
            r.Check(State(a).Contamination == System.Guid.Empty && State(a).Note == null, "off: status line and notification gone");
            r.Check(!Kit.StatusItems(m.gameObject).Any(s => s.StartsWith("GravitasToolkitInternalContamination")), "off: no status line on the Duplicant");
            RadsOf(m).SetValue(0f);
            Tick(a, 600);
            r.Near(0f, RadsOf(m).value, 0.001f, "off: no rads added");
            r.Near(kept, a.Amount(Rc), 0.01f, "off: amount inert");
            SetOpt("GermsAbsorbed=true", o);
            a.Sim1000ms(1f);
            r.Check(State(a).Contamination != System.Guid.Empty && a.RadsPerCycle(Rc) > 0f, "on again: contaminated, rads");
            Clean(m);
            SetLevel(GermLevel.Default);
        }

        // ---- Screens ----------------------------------------------------------------------------------

        private static IEnumerator Show(Report r, string what)
        {
            SetLevel(GermLevel.Virulent);
            List<MinionIdentity> d = Standard();
            foreach (MinionIdentity x in d) Clean(x);
            MinionIdentity m = d[0];
            Place(m);
            AbsorbedGerms a = m.GetComponent<AbsorbedGerms>();
            float scale = m.GetSMI<RadiationMonitor.Instance>().difficultySettingMod;
            a.SetAmount(Rc, 60000f);
            RadsOf(m).SetValue(350f * scale);
            a.Sim1000ms(1f);
            yield return RunFor(2f);
            Kit.Pause();
            CameraController.Instance.SnapTo(m.transform.GetPosition() + new Vector3(0f, 1f, 0f), 6f);
            if (what == "status" || what == "vitals")
            {
                Kit.Select(m.gameObject);
                yield return Kit.Frames(3);
                DetailsScreen.Instance.ShowDetailTab("SIMPLEINFO");
                yield return Kit.Frames(10);
                if (what == "status")
                {
                    foreach (UnityEngine.UI.ScrollRect sr in DetailsScreen.Instance.GetComponentsInChildren<UnityEngine.UI.ScrollRect>(false)) sr.verticalNormalizedPosition = 1f;
                    yield return Kit.Frames(3);
                    LocText line = UnityEngine.Object.FindObjectsOfType<LocText>().FirstOrDefault(t => t.isActiveAndEnabled && t.text.Contains(GermsAbsorbedText.ContaminationName + ": +"));
                    ToolTip tip = line != null ? line.GetComponentInParent<ToolTip>() : null;
                    if (r.Check(tip != null, "status line in the details panel"))
                    {
                        r.Info("status line: " + line.text);
                        r.Info("tooltip: " + a.Tooltip(Rc, false).Replace("\n", " | "));
                        ToolTipScreen.Instance.SetToolTip(tip);
                    }
                }
                else
                {
                    AbsorbedVitalsRows rows = UnityEngine.Object.FindObjectOfType<AbsorbedVitalsRows>();
                    List<string> texts = rows != null ? rows.GetComponentsInChildren<LocText>(false).Select(t => t.text).Where(t => t.StartsWith(a.RowName(Rc))).ToList() : new List<string>();
                    r.Check(texts.Contains(a.RowName(Rc) + ": 60k / 15k"), "row " + a.RowName(Rc) + ": 60k / 15k", string.Join(" | ", texts.ToArray()));
                    UnityEngine.UI.ScrollRect sr = rows != null ? rows.GetComponentInParent<UnityEngine.UI.ScrollRect>() : null;
                    Transform row = rows != null ? rows.GetComponentsInChildren<Transform>(false).FirstOrDefault(t => t.name == "GermsAbsorbed_" + Rc.Disease.Id) : null;
                    if (sr != null && row != null)
                    {
                        float top = -sr.content.InverseTransformPoint(row.position).y;
                        float range = sr.content.rect.height - sr.viewport.rect.height;
                        sr.verticalNormalizedPosition = range > 0f ? Mathf.Clamp01(1f - (top - sr.viewport.rect.height * 0.6f) / range) : 1f;
                        yield return Kit.Frames(3);
                    }
                }
            }
            else if (what == "diag")
            {
                Kit.Deselect();
                SicknessDiagnostic diag = Diag();
                Evaluate(diag);
                yield return Kit.Frames(5);
                ColonyDiagnosticScreen.DiagnosticRow row = ColonyDiagnosticScreen.Instance.diagnosticRows.FirstOrDefault(x => x.diagnostic is SicknessDiagnostic);
                if (r.Check(row != null, "sidebar row"))
                {
                    ToolTip tip = row.gameObject.GetComponentInChildren<ToolTip>();
                    if (tip != null) ToolTipScreen.Instance.SetToolTip(tip);
                    r.Info("message: " + diag.LatestResult.Message.Replace("\n", " | "));
                }
            }
            yield return Kit.Frames(5);
        }

        // ---- Saves ------------------------------------------------------------------------------------

        private static IEnumerator Save(Report r, string name)
        {
            Kit.Pause();
            SetLevel(GermLevel.Virulent);
            MinionIdentity m = Standard()[0];
            foreach (MinionIdentity d in Standard()) Clean(d);
            AbsorbedGerms a = m.GetComponent<AbsorbedGerms>();
            float scale = m.GetSMI<RadiationMonitor.Instance>().difficultySettingMod;
            a.SetAmount(Rc, 40000f);
            RadsOf(m).SetValue(650f * scale);
            a.Sim1000ms(1f);
            RadsOf(m).SetValue(250f * scale);
            a.Sim1000ms(1f);
            File.WriteAllText(DupeFile, m.name);
            r.Info("saved: " + m.name + " absorbed " + K(a.Amount(Rc)) + ", worst stage " + a.Peak(Rc) + ", rads " + K(RadsOf(m).value));
            yield return Kit.Frames(3);
            string path = Kit.SaveDir + name + ".sav";
            SaveLoader.Instance.Save(path, false, false);
            r.Check(File.Exists(path), "saved " + path);
        }

        private static IEnumerator Loaded(Report r, bool on)
        {
            Kit.Pause();
            string dupe = File.ReadAllText(DupeFile);
            MinionIdentity m = Kit.Dupes().FirstOrDefault(x => x.name == dupe);
            if (!r.Require(m != null, "the Duplicant")) yield break;
            r.Equal(on, Kit.Feature("GermsAbsorbed").Active, "feature active");
            AbsorbedGerms a = m.GetComponent<AbsorbedGerms>();
            r.Near(40000f, a.SavedAmounts.TryGetValue(new HashedString("RadiationSickness"), out float v) ? v : -1f, 100f, "amount kept by germ id");
            r.Equal(3, a.peaks.TryGetValue(new HashedString("RadiationSickness"), out int peak) ? peak : -1, "the episode's worst stage kept");
            Kit.Unpause();
            yield return RunFor(3f);
            Kit.Pause();
            if (on)
            {
                r.Check(a.Contaminated(Rc) && State(a).Contamination != System.Guid.Empty && State(a).Note != null, "contaminated, status line and notification back");
                r.AtLeast(1f, a.RadsPerCycle(Rc), "rads again");
                yield break;
            }
            r.Check(!Kit.StatusItems(m.gameObject).Any(s => s.StartsWith("GravitasToolkitInternalContamination")), "off: no status line");
            r.Check(a.states == null || State(a).Note == null, "off: no notification");
            Clean(m);
        }

        private static void Config(Report r, bool on)
        {
            GravitasToolkit.Core.Options o = POptions.ReadSettings<GravitasToolkit.Core.Options>() ?? new GravitasToolkit.Core.Options();
            o.GermsAbsorbed = on;
            POptions.WriteSettings(o);
            r.Info("config " + Kit.GravitasToolkitConfig + ": GermsAbsorbed=" + on);
        }

        // ---- Base game --------------------------------------------------------------------------------

        private static void Base(Report r)
        {
            r.Check(!DlcManager.IsExpansion1Active() && !DlcManager.FeatureRadiationEnabled(), "a game without Spaced Out");
            r.Check(Db.Get().Diseases.TryGet("RadiationSickness") == null, "no radiation germ in the game");
            r.Check(AbsorbedGermRules.All.All(g => g.Contaminant == null), "nothing tracked as a contaminant", string.Join(", ", AbsorbedGermRules.All.Select(g => g.Disease.Id).ToArray()));
            r.Equal(3, AbsorbedGermRules.All.Count, "the three illness germs tracked");
            r.Check(IllnessStageTable.IrradiatedMarrow == null && Db.Get().effects.TryGet("GravitasToolkit_IrradiatedMarrow") == null, "no Irradiated Marrow");
            r.Check(Kit.Feature("GermsAbsorbed").Active && Diag() != null, "Germs Absorbed and its diagnostic on");
        }

        private static void Reset(Report r)
        {
            foreach (MinionIdentity m in Standard()) Clean(m);
            SetLevel(GermLevel.Default);
            foreach (KCanvasScaler s in UnityEngine.Object.FindObjectsOfType<KCanvasScaler>()) s.SetUserScale(1f);
            Kit.Deselect();
            r.Info("reset");
        }
    }
}
