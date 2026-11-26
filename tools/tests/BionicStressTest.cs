// BionicStressReactions (GravitasToolkit) in-game test. arg: ';'-separated steps.
//   info                         DLC3 active for the save, feature state, Printing Pod cell, Bionic/standard counts
//   roll:<n>                     rolls n Bionic and n standard Duplicants (MinionStartingStats, nothing spawned): with the option on,
//                                Bionic reactions spread over the five and stay in the pool; off, all Stunner; standard ones keep
//                                their personality's reaction; API StressReactionsFor/TrySetStressReaction
//   opt:<true|false>             sets the option at run time (Options.Instance + ApplyOptions, nothing written)
//   lab:<x>,<y>                  remembers the lab origin (16x5 cells, bottom-left) in <StateDir>\bionicstress-lab.txt
//   react:<Trait>:<b|s>:<gunkKg>[:empty][:audience]
//                                re-carves the lab (Oxygen, Granite walls), delivers a Bionic (b) or standard (s) Duplicant with that
//                                stress reaction, sets its gunk tank (Bionic; "empty" also drains its oil so no gunk is made),
//                                holds stress at 100 until the tier-two chore starts, screenshots it mid-loop into
//                                <StateDir>\bionicstress\<Trait>-<b|s>.png, waits for that chore to end, then checks the liquid on the
//                                lab floor against the tank, and Player.log for exceptions. Deletes the Duplicants afterwards.
//                                <Trait> = RadVomit: a Stunner Bionic given 50 rads and the vomit chore RadiationMonitor creates
//                                (started directly, no stress); also checks the 20 rads removed on exit.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Klei.AI;
using UnityEngine;

namespace ToolkitTests
{
    public static class BionicStressTest
    {
        private const int LabW = 16, LabH = 5;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("BionicStress " + arg, output);
            foreach (string step in (arg ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] p = step.Split(':');
                switch (p[0])
                {
                    case "info":
                        Info(r);
                        break;
                    case "roll":
                        Roll(r, int.Parse(p[1]));
                        break;
                    case "opt":
                        GravitasToolkit.Core.Options.Instance.BionicStressReactions = bool.Parse(p[1]);
                        GravitasToolkit.Core.FeatureRegistry.ApplyOptions();
                        r.Info("option = " + GravitasToolkit.Core.Options.Instance.BionicStressReactions + ", active = " + Kit.Feature("BionicStressReactions").Active);
                        break;
                    case "lab":
                        File.WriteAllText(Path.Combine(Kit.StateDir, "bionicstress-lab.txt"), p[1]);
                        r.Info("lab origin " + p[1]);
                        break;
                    case "react":
                        yield return React(r, p);
                        break;
                    case "joy":
                        yield return Joy(r, p[1], p.Length < 3 || p[2] == "b");
                        break;
                    default:
                        r.Check(false, "unknown step " + p[0]);
                        break;
                }
            }
            r.Summary();
        }

        private static void Info(Report r)
        {
            GravitasToolkit.Core.Feature f = Kit.Feature("BionicStressReactions");
            r.Check(f != null, "feature registered");
            if (f != null)
            {
                r.Info("feature active=" + f.Active + " wanted=" + f.Wanted + " installed=" + f.Installed + " broken=" + f.Broken);
            }
            r.Info("DLC3 active for save: " + Game.IsDlcActiveForCurrentSave(DlcManager.DLC3_ID));
            GameObject pod = Kit.FindOne("Headquarters");
            if (pod != null)
            {
                Vector2I xy = Grid.CellToXY(Kit.Cell(pod));
                r.Info("Printing Pod at " + xy.x + "," + xy.y + " world " + pod.GetMyWorldId());
            }
            foreach (Personality per in Db.Get().Personalities.GetAll(onlyEnabledMinions: true, onlyStartingMinions: false).Where(x => x.model == GameTags.Minions.Models.Bionic))
            {
                r.Info("Bionic personality " + per.Id + ": stress=" + per.stresstrait + " joy=" + per.joyTrait + " sticker='" + per.stickerType + "'");
            }
            r.Info("Duplicants: " + string.Join(", ", Kit.Dupes().Select(m => m.GetProperName() + (m.HasTag(GameTags.Minions.Models.Bionic) ? "(B)" : "")
                + "[" + StressTraitOf(m.gameObject) + "]")));
        }

        private static string StressTraitOf(GameObject go)
        {
            Traits traits = go.GetComponent<Traits>();
            string[] ids = { "StressShocker", "Aggressive", "Banshee", "UglyCrier", "StressVomiter", "BingeEater" };
            return traits == null ? "?" : string.Join("+", ids.Where(traits.HasTrait));
        }

        private static void Roll(Report r, int n)
        {
            bool active = Kit.Feature("BionicStressReactions").Active;
            var tally = new Dictionary<string, int>();
            string[] pool = { "StressShocker", "Aggressive", "StressVomiter" };
            bool allInPool = true;
            for (int i = 0; i < n; i++)
            {
                MinionStartingStats s = new MinionStartingStats(GameTags.Minions.Models.Bionic, false);
                string id = s.stressTrait == null ? "null" : s.stressTrait.Id;
                tally[id] = tally.TryGetValue(id, out int c) ? c + 1 : 1;
                allInPool &= pool.Contains(id);
            }
            r.Info("Bionic rolls: " + string.Join(", ", tally.Select(kv => kv.Key + "=" + kv.Value)));
            if (active)
            {
                r.Check(allInPool, "every Bionic roll is one of the three");
                r.Check(tally.Count == 3, "Bionic rolls spread over the reactions", tally.Count + " distinct");
            }
            else
            {
                r.Check(tally.Count == 1 && tally.ContainsKey("StressShocker"), "option off: every Bionic roll is a Stunner");
            }
            bool stdOk = true;
            var stdTally = new Dictionary<string, int>();
            for (int i = 0; i < n; i++)
            {
                MinionStartingStats s = new MinionStartingStats(GameTags.Minions.Models.Standard, false);
                stdOk &= s.stressTrait != null && s.stressTrait.Id == s.personality.stresstrait;
                stdTally[s.stressTrait.Id] = stdTally.TryGetValue(s.stressTrait.Id, out int c) ? c + 1 : 1;
            }
            r.Info("standard rolls: " + string.Join(", ", stdTally.Select(kv => kv.Key + "=" + kv.Value)));
            r.Check(stdOk, "standard Duplicants keep their personality's reaction");

            IReadOnlyList<Trait> api = GravitasToolkit.Features.BionicStressReactions.StressReactionsFor(GameTags.Minions.Models.Bionic);
            if (active)
            {
                r.Check(api != null && api.Count == 3, "API lists three reactions for a Bionic", api == null ? "null" : string.Join(",", api.Select(t => t.Id)));
                MinionStartingStats b = new MinionStartingStats(GameTags.Minions.Models.Bionic, false);
                r.Check(GravitasToolkit.Features.BionicStressReactions.TrySetStressReaction(b, "StressVomiter") && b.stressTrait.Id == "StressVomiter", "API sets Vomiter");
                r.Check(!GravitasToolkit.Features.BionicStressReactions.TrySetStressReaction(b, "Banshee") && !GravitasToolkit.Features.BionicStressReactions.TrySetStressReaction(b, "UglyCrier") && b.stressTrait.Id == "StressVomiter", "API refuses Banshee and Ugly Crier");
            }
            else
            {
                r.Check(api == null, "API: null while off");
            }
            r.Check(GravitasToolkit.Features.BionicStressReactions.StressReactionsFor(GameTags.Minions.Models.Standard) == null, "API: null for standard Duplicants");

            // Overjoyed responses.
            string[] joyPool = { "DataRainer", "RoboDancer", "SuperProductive", "SparkleStreaker" };
            var joyTally = new Dictionary<string, int>();
            for (int i = 0; i < n; i++)
            {
                MinionStartingStats s = new MinionStartingStats(GameTags.Minions.Models.Bionic, false);
                string id = s.joyTrait == null ? "null" : s.joyTrait.Id;
                joyTally[id] = joyTally.TryGetValue(id, out int c) ? c + 1 : 1;
            }
            r.Info("Bionic joy rolls: " + string.Join(", ", joyTally.Select(kv => kv.Key + "=" + kv.Value)));
            if (active)
            {
                r.Check(joyTally.Keys.All(joyPool.Contains) && joyTally.Count == 4, "Bionic joy rolls spread over the four", joyTally.Count + " distinct");
            }
            else
            {
                r.Check(joyTally.Keys.All(k => k == "DataRainer" || k == "RoboDancer"), "option off: Bionic joy is Rainmaker or Flash Mobber");
            }
            bool stdJoy = true;
            for (int i = 0; i < n; i++)
            {
                MinionStartingStats s = new MinionStartingStats(GameTags.Minions.Models.Standard, false);
                stdJoy &= s.joyTrait != null && s.joyTrait.Id == s.personality.joyTrait;
            }
            r.Check(stdJoy, "standard Duplicants keep their personality's Overjoyed response");
            IReadOnlyList<Trait> joyApi = GravitasToolkit.Features.BionicStressReactions.JoyResponsesFor(GameTags.Minions.Models.Bionic);
            if (active)
            {
                r.Check(joyApi != null && joyApi.Count == 4, "API lists four Overjoyed responses for a Bionic", joyApi == null ? "null" : string.Join(",", joyApi.Select(t => t.Id)));
                MinionStartingStats b = new MinionStartingStats(GameTags.Minions.Models.Bionic, false);
                r.Check(GravitasToolkit.Features.BionicStressReactions.TrySetJoyResponse(b, "SparkleStreaker") && b.joyTrait.Id == "SparkleStreaker", "API sets Sparkle Streaker");
                r.Check(!GravitasToolkit.Features.BionicStressReactions.TrySetJoyResponse(b, "BalloonArtist") && b.joyTrait.Id == "SparkleStreaker", "API refuses Balloon Artist");
            }
            else
            {
                r.Check(joyApi == null, "joy API: null while off");
            }
            r.Check(GravitasToolkit.Features.BionicStressReactions.JoyResponsesFor(GameTags.Minions.Models.Standard) == null, "joy API: null for standard Duplicants");
        }

        private static IEnumerator React(Report r, string[] p)
        {
            string traitId = p[1];
            bool bionic = p[2] == "b";
            float gunkKg = float.Parse(p[3], Inv);
            bool empty = p.Contains("empty");
            bool audience = p.Contains("audience");
            string name = traitId + "-" + p[2] + (empty ? "-empty" : "");
            string labFile = Path.Combine(Kit.StateDir, "bionicstress-lab.txt");
            if (!r.Require(File.Exists(labFile), "lab origin set"))
            {
                yield break;
            }
            int[] o = Array.ConvertAll(File.ReadAllText(labFile).Trim().Split(','), int.Parse);
            int x0 = o[0], y0 = o[1];
            if (!r.Require(Grid.IsValidCell(Grid.XYToCell(x0, y0)) && Grid.WorldIdx[Grid.XYToCell(x0, y0)] == Kit.ActiveWorld, "lab on the active world"))
            {
                yield break;
            }
            yield return Carve(x0, y0);

            long logStart = LogLength();
            var spawned = new List<GameObject>();
            int spawnCell = Grid.XYToCell(x0 + LabW / 2, y0);
            // RadVomit: the vomit chore RadiationMonitor creates for radiation sickness, started directly; stress is not used.
            bool rad = traitId == "RadVomit";
            Trait trait = Db.Get().traits.Get(rad ? "StressShocker" : traitId);
            GameObject dupe = Spawn(bionic ? GameTags.Minions.Models.Bionic : GameTags.Minions.Models.Standard, trait, spawnCell);
            spawned.Add(dupe);
            if (audience)
            {
                spawned.Add(Spawn(GameTags.Minions.Models.Standard, Db.Get().traits.Get("Aggressive"), Grid.XYToCell(x0 + 2, y0)));
            }
            yield return Kit.Frames(5);
            r.Check(dupe.GetComponent<Traits>().HasTrait(trait.Id), name + ": Duplicant has " + trait.Id);
            GunkMonitor.Instance tank = dupe.GetSMI<GunkMonitor.Instance>();
            AmountInstance oil = Db.Get().Amounts.BionicOil.Lookup(dupe);
            if (bionic)
            {
                if (!r.Require(tank != null, name + ": gunk tank found"))
                {
                    yield break;
                }
                // No oil, so none is burnt into gunk during the chore. The monitor turns any drop it sees into gunk, so
                // its last reading is moved too (else the 200 kg drop fills the tank and it spills).
                if (empty)
                {
                    oil.SetValue(0f);
                    dupe.GetSMI<BionicOilMonitor.Instance>().LastOilAmountMassRecorded = 0f;
                }
                tank.SetGunkMassValue(gunkKg);
            }
            Kit.Focus(dupe, 4f);
            Kit.Unpause();
            SpeedControlScreen.Instance.SetSpeed(2);

            ChoreType wanted = ChoreTypeFor(traitId);
            AmountInstance stress = Db.Get().Amounts.Stress.Lookup(dupe);
            ChoreDriver driver = dupe.GetComponent<ChoreDriver>();
            Chore chore = null;
            // Tier one first, as when stress builds up: the behaviour monitor only hears "had enough" once it is stressed.
            StressBehaviourMonitor.Instance behaviour = dupe.GetSMI<StressBehaviourMonitor.Instance>();
            AmountInstance rads = Db.Get().Amounts.RadiationBalance.Lookup(dupe);
            float rads0 = 0f;
            float deadline = Time.realtimeSinceStartup + 20f;
            if (rad)
            {
                if (rads != null)
                {
                    rads.SetValue(50f);
                    rads0 = rads.value;
                }
                Chore radChore = new VomitChore(Db.Get().ChoreTypes.Vomit, dupe.GetComponent<KPrefabID>(), Db.Get().DuplicantStatusItems.Vomiting, null);
                yield return Kit.Until(() => driver.GetCurrentChore() == radChore, 30f, new bool[1]);
                chore = driver.GetCurrentChore() == radChore ? radChore : null;
                deadline = 0f;
            }
            while (!rad && !behaviour.IsInsideState(behaviour.sm.stressed) && Time.realtimeSinceStartup < deadline)
            {
                stress.SetValue(80f);
                yield return null;
            }
            // The tier-one signal (an emote with the reaction's own animation), pictured once.
            deadline = Time.realtimeSinceStartup + 8f;
            while (!rad && Time.realtimeSinceStartup < deadline && driver.GetCurrentChore()?.choreType != Db.Get().ChoreTypes.StressEmote)
            {
                stress.SetValue(80f);
                yield return null;
            }
            if (!rad && driver.GetCurrentChore()?.choreType == Db.Get().ChoreTypes.StressEmote)
            {
                yield return Kit.Frames(25);
                KBatchedAnimController k1 = dupe.GetComponent<KBatchedAnimController>();
                r.Info(name + ": tier one emote anim " + (k1.CurrentAnim == null ? "-" : k1.CurrentAnim.name));
                yield return Shoot(r, dupe, name + "-tier1");
            }
            deadline = Time.realtimeSinceStartup + 60f;
            var trace = new List<string>();
            while (chore == null && Time.realtimeSinceStartup < deadline)
            {
                stress.SetValue(100f);
                Chore c = driver.GetCurrentChore();
                string t = behaviour.GetCurrentState().name + "/" + (c == null ? "none" : c.choreType.Id);
                if (trace.Count == 0 || trace[trace.Count - 1] != t)
                {
                    trace.Add(t);
                }
                if (c != null && c.choreType == wanted)
                {
                    chore = c;
                }
                yield return null;
            }
            if (!r.Require(chore != null, name + ": " + wanted.Id + " chore started", "current " + (driver.GetCurrentChore()?.choreType.Id ?? "none")))
            {
                StressMonitor.Instance sm = dupe.GetSMI<StressMonitor.Instance>();
                StressBehaviourMonitor.Instance sb = dupe.GetSMI<StressBehaviourMonitor.Instance>();
                r.Info("stress=" + stress.value + " monitor=" + (sm == null ? "null" : sm.GetCurrentState().name + " allowBreak=" + sm.allowStressBreak)
                    + " behaviour=" + (sb == null ? "null" : sb.GetCurrentState().name) + " paused=" + Kit.Paused + " speed=" + SpeedControlScreen.Instance.GetSpeed());
                r.Info("trace: " + string.Join(" > ", trace.Take(40)));
                Cleanup(spawned);
                yield break;
            }
            float gunk0 = bionic ? tank.CurrentGunkMass : 0f, oil0 = bionic ? oil.value : 0f;
            AmountInstance o2Tank = bionic ? Db.Get().Amounts.BionicOxygenTank.Lookup(dupe) : null;
            float o20 = o2Tank != null ? o2Tank.value : 0f;
            float gameStart = GameClock.Instance.GetTime();

            // Mid-loop screenshot: the first "loop" animation of the chore (vomit_loop, working_loop).
            KBatchedAnimController kbac = dupe.GetComponent<KBatchedAnimController>();
            bool shot = false;
            var anims = new List<string>();
            while (!ChoreEnded(chore, driver) && Time.realtimeSinceStartup < deadline + 120f)
            {
                string anim = kbac.CurrentAnim == null ? "-" : kbac.CurrentAnim.name;
                if (anims.Count == 0 || anims[anims.Count - 1] != anim)
                {
                    anims.Add(anim);
                }
                if (!shot && (anim == "working_loop" || anim == "vomit_loop"))
                {
                    shot = true;
                    Kit.Focus(dupe, 4f);
                    yield return Kit.Frames(20);
                    yield return Shoot(r, dupe, name);
                }
                yield return null;
            }
            float gameSecs = GameClock.Instance.GetTime() - gameStart;
            r.Check(ChoreEnded(chore, driver), name + ": chore ended", "after " + gameSecs.ToString("F1", Inv) + " game s; anims " + string.Join(">", anims));
            r.Info(name + ": chore isComplete=" + chore.isComplete + " anims played " + string.Join(">", anims));
            // The Stunner runs around shocking things with its loco animations only (no working/vomit loop).
            r.Check(shot || traitId == "StressShocker", name + ": screenshot taken mid-loop");
            r.Check(!anims.Any(a => a == "-"), name + ": an animation played throughout");

            // Calm the Duplicant so the next tier-two chore does not start, let the sim apply the last messages, then read the floor.
            float settle = GameClock.Instance.GetTime() + 3f, settleReal = Time.realtimeSinceStartup + 10f;
            while (GameClock.Instance.GetTime() < settle && Time.realtimeSinceStartup < settleReal)
            {
                stress.SetValue(0f);
                yield return null;
            }
            float gunkAfter = bionic ? tank.CurrentGunkMass : 0f, oilAfter = bionic ? oil.value : 0f;
            Kit.Pause();
            Dictionary<SimHashes, float> floor = FloorLiquids(x0, y0);
            float floorGunk = floor.TryGetValue(SimHashes.LiquidGunk, out float g) ? g : 0f;
            float floorDirty = floor.TryGetValue(SimHashes.DirtyWater, out float d) ? d : 0f;
            float floorWater = floor.TryGetValue(SimHashes.Water, out float w) ? w : 0f;
            r.Info(name + ": floor " + string.Join(", ", floor.Select(kv => kv.Key + " " + kv.Value.ToString("F3", Inv) + " kg")));
            if (bionic)
            {
                // Oil burnt during the chore turns into gunk in the tank, so what left the tank is the drop plus the oil used.
                float expelled = (gunk0 - gunkAfter) + (oil0 - oilAfter);
                r.Info(name + ": tank " + gunk0.ToString("F3", Inv) + " -> " + gunkAfter.ToString("F3", Inv) + " kg, oil used " + (oil0 - oilAfter).ToString("F3", Inv)
                    + " kg, expelled " + expelled.ToString("F3", Inv) + " kg");
                if (o2Tank != null)
                {
                    r.Info(name + ": oxygen tank " + o20.ToString("F1", Inv) + " -> " + o2Tank.value.ToString("F1", Inv) + " kg");
                }
                r.Check(floorDirty < 0.001f && floorWater < 0.001f, name + ": no water or polluted water on the floor");
                if (rad && rads != null)
                {
                    // Radiation sickness unchanged: the vomit still removes up to 20 rads on exit.
                    r.Check(Mathf.Abs(rads0 - rads.value - 20f) < 1f, name + ": vomit removed 20 rads as in the base game",
                        rads0.ToString("F1", Inv) + " -> " + rads.value.ToString("F1", Inv));
                }
                if (traitId == "StressVomiter" || traitId == "UglyCrier" || rad)
                {
                    // The game's figures: 0.9 kg spread over vomit_loop (about 0.72 kg is emitted before the loop ends), 0.04 kg/s for 18 s.
                    float expected = 0.72f;
                    if (empty)
                    {
                        r.Check(floorGunk < 0.001f, name + ": empty tank, nothing comes out", floorGunk.ToString("F3", Inv) + " kg");
                    }
                    else
                    {
                        r.Check(Mathf.Abs(floorGunk - expected) < 0.2f, name + ": gunk on the floor ~" + expected + " kg", floorGunk.ToString("F3", Inv) + " kg");
                        r.Check(Mathf.Abs(expelled - floorGunk) < 0.05f, name + ": the tank lost what is on the floor", "expelled " + expelled.ToString("F3", Inv) + " floor " + floorGunk.ToString("F3", Inv));
                    }
                }
                else
                {
                    r.Check(floorGunk < 0.001f, name + ": no gunk from this reaction");
                }
            }
            else
            {
                r.Check(floorGunk < 0.001f, name + ": standard Duplicant makes no gunk");
                if (traitId == "StressVomiter")
                {
                    r.Check(floorDirty > 0.6f && floorDirty < 1.2f, name + ": polluted water as in the base game", floorDirty.ToString("F3", Inv) + " kg");
                }
                if (traitId == "UglyCrier")
                {
                    r.Check(floorWater > 0.5f && floorWater < 1f, name + ": water tears as in the base game", floorWater.ToString("F3", Inv) + " kg");
                }
            }
            if (audience && spawned.Count > 1)
            {
                r.Check(spawned[1].GetComponent<Effects>().HasEffect("WailedAt"), name + ": the audience was wailed at");
            }
            string log = NewLog(logStart);
            string[] bad = log.Split('\n').Where(l => l.Contains("Exception") || l.Contains("[ERROR]") || (l.Contains("[GravitasToolkit]") && l.Contains("WARN"))).Take(5).ToArray();
            r.Check(bad.Length == 0, name + ": no exceptions or GravitasToolkit warnings in Player.log", string.Join(" | ", bad));
            Cleanup(spawned);
            yield return Kit.Frames(5);
        }

        // Overjoyed response on a fresh Duplicant in the lab: forced on, walked across the lab (loco animations and FX),
        // Super Productive's cheer played, screenshots, then ended early (transition time now) and checked to clean up.
        private static IEnumerator Joy(Report r, string traitId, bool bionic)
        {
            string name = "joy-" + traitId + "-" + (bionic ? "b" : "s");
            string labFile = Path.Combine(Kit.StateDir, "bionicstress-lab.txt");
            if (!r.Require(File.Exists(labFile), "lab origin set"))
            {
                yield break;
            }
            int[] o = Array.ConvertAll(File.ReadAllText(labFile).Trim().Split(','), int.Parse);
            int x0 = o[0], y0 = o[1];
            yield return Carve(x0, y0);
            long logStart = LogLength();
            var spawned = new List<GameObject>();
            MinionStartingStats stats = new MinionStartingStats(bionic ? GameTags.Minions.Models.Bionic : GameTags.Minions.Models.Standard, false);
            stats.joyTrait = Db.Get().traits.Get(traitId);
            GameObject dupe = stats.Deliver(Grid.CellToPosCBC(Grid.XYToCell(x0 + 1, y0), Grid.SceneLayer.Move));
            spawned.Add(dupe);
            spawned.Add(Spawn(GameTags.Minions.Models.Standard, Db.Get().traits.Get("Aggressive"), Grid.XYToCell(x0 + LabW / 2, y0)));
            yield return Kit.Frames(5);
            r.Check(dupe.GetComponent<Traits>().HasTrait(traitId), name + ": Duplicant has " + traitId);
            Kit.Unpause();
            SpeedControlScreen.Instance.SetSpeed(0);
            yield return Kit.GameSeconds(6f, 20f); // portal arrival emote
            JoyBehaviourMonitor.Instance joy = dupe.GetSMI<JoyBehaviourMonitor.Instance>();
            if (!r.Require(joy != null, name + ": joy monitor found"))
            {
                Cleanup(spawned);
                yield break;
            }
            joy.GoToOverjoyed();
            yield return Kit.Frames(5);
            KPrefabID kpid = dupe.GetComponent<KPrefabID>();
            r.Check(kpid.HasTag(GameTags.Overjoyed), name + ": Overjoyed");
            dupe.GetSMI<MoveToLocationMonitor.Instance>().MoveToLocation(Grid.XYToCell(x0 + LabW - 2, y0));
            KBatchedAnimController kbac = dupe.GetComponent<KBatchedAnimController>();
            var anims = new List<string>();
            bool walkShot = false;
            float until = Time.realtimeSinceStartup + 15f;
            while (Time.realtimeSinceStartup < until)
            {
                string anim = kbac.CurrentAnim == null ? "-" : kbac.CurrentAnim.name;
                if (anims.Count == 0 || anims[anims.Count - 1] != anim)
                {
                    anims.Add(anim);
                }
                if (!walkShot && dupe.GetComponent<Navigator>().IsMoving() && Grid.CellToXY(Kit.Cell(dupe)).x >= x0 + 5)
                {
                    walkShot = true;
                    Kit.Focus(dupe, 4f);
                    yield return Kit.Frames(10);
                    yield return Shoot(r, dupe, name + "-walk");
                }
                yield return null;
            }
            r.Info(name + ": anims " + string.Join(">", anims.Take(20)));
            r.Check(walkShot, name + ": pictured walking while Overjoyed");
            r.Check(!anims.Contains("-"), name + ": an animation played throughout");
            if (traitId == "SparkleStreaker")
            {
                SparkleStreaker.Instance s = dupe.GetSMI<SparkleStreaker.Instance>();
                r.Check(s != null && s.sparkleStreakFX != null && s.sparkleStreakFX.activeInHierarchy, name + ": sparkle trail shown");
            }
            if (traitId == "SuperProductive")
            {
                SuperProductive.Instance s = dupe.GetSMI<SuperProductive.Instance>();
                r.Check(s != null && s.fx != null, name + ": productive glow shown");
                // What a work finished instantly triggers (SuperProductive.cs superProductive state).
                s.ReactSuperProductive();
                s.fx.sm.wasProductive.Trigger(s.fx);
                // The cheer is a self-emote reactable that lives 1 s and fires on a navigation step, hard to time in a
                // test; the same emote is played as a chore to check its animation on this body.
                new EmoteChore(dupe.GetComponent<KPrefabID>(), Db.Get().ChoreTypes.EmoteHighPriority, Db.Get().Emotes.Minion.ProductiveCheer);
                bool[] cheered = new bool[1];
                var after = new List<string>();
                yield return Kit.Until(() =>
                {
                    string a = kbac.CurrentAnim == null ? "-" : kbac.CurrentAnim.name;
                    if (after.Count == 0 || after[after.Count - 1] != a)
                    {
                        after.Add(a);
                    }
                    return a == "productive";
                }, 20f, cheered);
                r.Check(cheered[0], name + ": productive cheer played", string.Join(">", after.Take(20)));
                if (cheered[0])
                {
                    Kit.Focus(dupe, 4f);
                    yield return Kit.Frames(15);
                    yield return Shoot(r, dupe, name + "-cheer");
                }
            }
            joy.transitionTime = GameClock.Instance.GetTime();
            bool[] calm = new bool[1];
            yield return Kit.Until(() => !kpid.HasTag(GameTags.Overjoyed), 10f, calm);
            r.Check(calm[0], name + ": Overjoyed ends");
            if (traitId == "SparkleStreaker")
            {
                r.Check(dupe.GetSMI<SparkleStreaker.Instance>().sparkleStreakFX == null, name + ": sparkle trail removed");
            }
            Kit.Pause();
            string log = NewLog(logStart);
            string[] bad = log.Split('\n').Where(l => l.Contains("Exception") || l.Contains("[ERROR]") || (l.Contains("[GravitasToolkit]") && l.Contains("WARN"))).Take(5).ToArray();
            r.Check(bad.Length == 0, name + ": no exceptions or GravitasToolkit warnings in Player.log", string.Join(" | ", bad));
            Cleanup(spawned);
            yield return Kit.Frames(5);
        }

        private static bool ChoreEnded(Chore chore, ChoreDriver driver) => chore.isComplete || driver.GetCurrentChore() != chore;

        private static ChoreType ChoreTypeFor(string traitId)
        {
            Database.ChoreTypes t = Db.Get().ChoreTypes;
            switch (traitId)
            {
                case "StressVomiter":
                case "RadVomit": return t.Vomit; // VomitChore's constructor ignores the StressVomit type it is given
                case "UglyCrier": return t.UglyCry;
                case "Banshee": return t.BansheeWail;
                case "Aggressive": return t.StressActingOut;
                case "StressShocker": return t.StressShock;
                default: return null;
            }
        }

        private static GameObject Spawn(Tag model, Trait stressTrait, int cell)
        {
            MinionStartingStats stats = new MinionStartingStats(model, false);
            stats.stressTrait = stressTrait;
            GameObject go = stats.Deliver(Grid.CellToPosCBC(cell, Grid.SceneLayer.Move));
            return go;
        }

        private static void Cleanup(List<GameObject> spawned)
        {
            foreach (GameObject go in spawned)
            {
                if (go != null)
                {
                    Util.KDestroyGameObject(go);
                }
            }
        }

        private static IEnumerator Carve(int x0, int y0)
        {
            for (int x = x0 - 1; x <= x0 + LabW; x++)
            {
                for (int y = y0 - 1; y <= y0 + LabH; y++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (!Grid.IsValidCell(cell))
                    {
                        continue;
                    }
                    bool inside = x >= x0 && x < x0 + LabW && y >= y0 && y < y0 + LabH;
                    // Replace, not displace: liquid left by an earlier step must go, not be pushed aside.
                    SimMessages.ReplaceElement(cell, inside ? SimHashes.Oxygen : SimHashes.Granite, CellEventLogger.Instance.SandBoxTool,
                        inside ? 1f : 1000f, 293f);
                    Grid.Reveal(cell, byte.MaxValue, true);
                }
            }
            yield return Kit.Frames(15);
        }

        private static Dictionary<SimHashes, float> FloorLiquids(int x0, int y0)
        {
            var sums = new Dictionary<SimHashes, float>();
            for (int x = x0; x < x0 + LabW; x++)
            {
                for (int y = y0; y < y0 + LabH; y++)
                {
                    int cell = Grid.XYToCell(x, y);
                    Element e = Grid.Element[cell];
                    if (e.IsLiquid)
                    {
                        sums[e.id] = (sums.TryGetValue(e.id, out float m) ? m : 0f) + Grid.Mass[cell];
                    }
                }
            }
            return sums;
        }

        private static IEnumerator Shoot(Report r, GameObject dupe, string name)
        {
            string dir = Path.Combine(Kit.StateDir, "bionicstress");
            Directory.CreateDirectory(dir);
            Vector2 c = ToolkitProbe.Coords.ToTopLeft(ToolkitProbe.Coords.WorldToScreen(dupe.transform.position + new Vector3(0f, 0.8f, 0f)));
            var req = new ToolkitProbe.Req();
            req.Q["path"] = Path.Combine(dir, name + ".png");
            req.Q["x"] = ((int)c.x - 300).ToString(Inv);
            req.Q["y"] = ((int)c.y - 250).ToString(Inv);
            req.Q["w"] = "600";
            req.Q["h"] = "500";
            req.Q["maxw"] = "0";
            yield return ToolkitProbe.Shots.Take(req);
            r.Info(name + ": screenshot " + req.Q["path"]);
        }

        private static long LogLength()
        {
            try
            {
                return new FileInfo(Kit.PlayerLog).Length;
            }
            catch (IOException)
            {
                return 0;
            }
        }

        private static string NewLog(long from)
        {
            try
            {
                using (var fs = new FileStream(Kit.PlayerLog, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    fs.Seek(from, SeekOrigin.Begin);
                    using (var sr = new StreamReader(fs))
                    {
                        return sr.ReadToEnd();
                    }
                }
            }
            catch (IOException)
            {
                return "";
            }
        }
    }
}
