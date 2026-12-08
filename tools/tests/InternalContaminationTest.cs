// GermsAbsorbed, Internal Contamination (radiation germs, Spaced Out). Steps (';'-separated), in a colony; the test
// Duplicants wait in GermStagesTest's lab (run "lab" of GermStagesTest.cs first; its origin is read from germstages.txt):
//   stages         Virulent, at the most rads (600 a cycle, 1 a second), the game running, from 10 rads below each of the
//                  game's Minor, Major and Extreme radiation sickness: its effect about 10 s later; Deadly read from the
//                  amount only (paused, so the game's incapacitation is not reached)
//   show:<what>    for screenshots: status (selected Duplicant, status line tooltip), diag (row tooltip), vitals (rows)
//   scale:<f>      UI scale
//   save:<n>       Virulent, a contaminated Duplicant (40,000) whose episode reached Extreme; saves ToolkitTest\<n>.sav
//   loaded / off   after loading it with the option on / off
//   reset          amounts, rads and effects cleared, level Default, UI scale 1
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
                    if (File.Exists(LabFile)) { ReadLab(); Air(); }
                    switch (p[0])
                    {
                        case "stages": body = Stages(r); break;
                        case "show": body = Show(r, p[1]); break;
                        case "scale": foreach (KCanvasScaler s in UnityEngine.Object.FindObjectsOfType<KCanvasScaler>()) s.SetUserScale(F(p[1])); break;
                        case "save": body = Save(r, p[1]); break;
                        case "loaded": body = Loaded(r, true); break;
                        case "off": body = Loaded(r, false); break;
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

        // ---- Radiation stages -------------------------------------------------------------------------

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

        // ---- Diagnostic -------------------------------------------------------------------------------

        private static SicknessDiagnostic Diag() => ColonyDiagnosticUtility.Instance.GetDiagnostic<SicknessDiagnostic>(Kit.ActiveWorld);

        private static ColonyDiagnostic.DiagnosticResult Evaluate(SicknessDiagnostic d)
        {
            ColonyDiagnostic.DiagnosticResult res = d.Evaluate();
            d.SetResult(res);
            ColonyDiagnosticScreen.Instance.RefreshAll();
            ColonyDiagnosticScreen.Instance.diagnosticRows.FirstOrDefault(row => row.diagnostic is SicknessDiagnostic)?.Update(true);
            return res;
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
