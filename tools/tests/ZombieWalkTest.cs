// GermsAbsorbed, the zombie walk of Zombie Spores stages 2-4 (Features/GermsAbsorbed/ZombieWalk.cs). Steps (';'-separated),
// in a colony (B5_E1_SO.sav):
//   check          the built files (pre 20 / loop 16 / pst 16 frames, the stage-4 file one element more), the four added
//                  symbol frames (past every frame the game's anims use), the eyes element hidden, no eyes frame >= 29
//   lab            carves a corridor left of the Printing Pod, spawns Duplicants up to 8 (one bionic when the DLC is on)
//   dress          the variants, by Duplicant: 0 neutronium gloves stage 2, 1 gold gloves stage 3, 2 default glove stage 4,
//                  3 Atmo Suit, 4 Lead Suit, 5 Jet Suit, 6 Oxygen Mask (stage 2), 7 bionic (look applied directly when
//                  it cannot fall sick); checks overrides, tint, that the worn glove has its own frame 1, atlas count
//   pose:<a>:<f>   every Duplicant in a row playing anim a (pre, loop, pst) at frame f, paused, framed for a screenshot
//   seq:<a>:<f0>   Duplicant i plays anim a at frame f0 + i (consecutive frames across the row)
//   frames:<a>:<dir>  every frame of anim a for the whole row, one screenshot each in dir (plus each Duplicant's screen box)
//   flip:<0|1>     faces every Duplicant left (1) or right (0)
//   only:<i>       frames Duplicant i alone (camera)
//   walk:<i>       Duplicant i walks 6 cells: anims seen (pre then loop), and after the stop our pst then the game's next anim
//   hover          the jet-suited Duplicant's flight anim is the game's
//   full           Duplicant 2 (stage 4) in four outfit pieces of different sets and an Atmo Suit helmet's worth of
//                  extra textures until no texture slot is left for our parts: its own Zombie face drawn, no spots
//   tints          tint and visibility of the head symbols and the head overrides, per Duplicant
//   tint:<sym>:<r>:<g>:<b>  sets a symbol tint on Duplicant 2 (tuning the stage-4 colour against the preview)
//   off / on       option off: walk, look, tint gone from every Duplicant; on: back at the next tick
//   reset          cures everyone, level Default
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Database;
using GravitasToolkit.Features;
using Klei.AI;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class ZombieWalkTest
    {
        private const int W = 22, LabH = 6;
        private static string StateFile => Path.Combine(Kit.StateDir, "zombiewalk.txt");
        private static int labX, labY;
        private static float camSize = 4.2f;
        private static int Q(int x, int y) => Grid.XYToCell(labX + x, labY + y);

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("ZombieWalk", output);
            if (File.Exists(StateFile))
            {
                string[] t = File.ReadAllText(StateFile).Split(',');
                labX = int.Parse(t[0]);
                labY = int.Parse(t[1]);
                rowNames = t.Length > 2 ? t.Skip(2).ToArray() : null;
            }
            foreach (string step in (arg ?? "check").Split(';'))
            {
                string[] p = step.Split(':');
                output.AppendLine("== " + step);
                IEnumerator body = null;
                try
                {
                    switch (p[0])
                    {
                        case "check": Check(r); break;
                        case "lab": body = Lab(r); break;
                        case "dress": body = Dress(r); break;
                        case "pose": body = Pose(r, p[1], int.Parse(p[2]), 0); break;
                        case "seq": body = Pose(r, p[1], int.Parse(p[2]), 1); break;
                        case "frames": body = Frames(r, p[1], step.Substring(p[0].Length + p[1].Length + 2)); break;
                        case "flip": foreach (MinionIdentity m in Row()) m.GetComponent<Facing>().SetFacing(p[1] == "1"); body = Kit.Frames(3); break;
                        case "cam": camSize = float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture); break;
                        case "only": Frame(Row()[int.Parse(p[1])], camSize); body = Kit.Frames(3); break;
                        case "walk": body = Walk(r, Row()[int.Parse(p[1])]); break;
                        case "hover": Hover(r); break;
                        case "tints": Tints(r); break;
                        case "full": body = Full(r); break;
                        case "tint":
                            {
                                KBatchedAnimController tc = Row()[2].GetComponent<KBatchedAnimController>();
                                tc.SetSymbolTint(new KAnimHashedString(p[1]), new Color(float.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture), float.Parse(p[3], System.Globalization.CultureInfo.InvariantCulture), float.Parse(p[4], System.Globalization.CultureInfo.InvariantCulture)));
                                body = Kit.Frames(3);
                                break;
                            }
                        case "off": body = Toggle(r, false); break;
                        case "on": body = Toggle(r, true); break;
                        case "reset": Reset(); break;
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

        private static AbsorbedGerm Zomb => AbsorbedGermRules.All.First(g => g.Disease.Id == "ZombieSpores");

        private static string[] rowNames;

        /// <summary>The Duplicants in variant order (names saved by lab: one with an outfit glove second, the bionic last).</summary>
        private static List<MinionIdentity> Row()
        {
            List<MinionIdentity> all = Kit.Dupes().Where(m => !m.HasTag(GameTags.Dead)).ToList();
            if (rowNames == null) return all.OrderBy(m => m.HasTag(GameTags.Minions.Models.Bionic) ? 1 : 0).ThenBy(m => m.name).ToList();
            return rowNames.Select(n => all.FirstOrDefault(m => m.GetComponent<KPrefabID>().InstanceID.ToString() == n)).Where(m => m != null).ToList();
        }



        private static void SetLevel(GermLevel level)
        {
            CustomGameSettings cgs = CustomGameSettings.Instance;
            cgs.SetQualitySetting(cgs.QualitySettings[GermDifficulty.SettingId], level.ToString());
            GermDifficulty.Game_Load_Postfix();
        }

        private static void CureAll(MinionIdentity m)
        {
            AbsorbedGerms a = m.GetComponent<AbsorbedGerms>();
            if (a == null) return;
            foreach (AbsorbedGerm g in AbsorbedGermRules.All) if (g.Sickness != null) m.GetSicknesses().Get(g.Sickness.Id)?.Cure();
            foreach (AbsorbedGerm g in AbsorbedGermRules.All) a.SetAmount(g, 0f);
            a.peaks.Clear();
            a.untreated.Clear();
            a.Sim1000ms(1f);
        }

        private static AbsorbedGerms Sick(MinionIdentity m, float thresholds, int extraTicks = 0)
        {
            AbsorbedGerms a = m.GetComponent<AbsorbedGerms>();
            AbsorbedGerm g = Zomb;
            if (!m.GetSicknesses().Has(g.Sickness)) m.GetSicknesses().Infect(new SicknessExposureInfo(g.Sickness.Id, "test"));
            a.SetAmount(g, a.Threshold(g) * thresholds);
            a.Sim1000ms(1f);
            for (int i = 0; i < extraTicks; i++) a.Sim1000ms(1f);
            return a;
        }

        private static void Place(MinionIdentity m, int cell) => m.transform.SetPosition(Grid.CellToPosCBC(cell, Grid.SceneLayer.Move));

        private static void Frame(MinionIdentity m, float size) =>
            CameraController.Instance.SnapTo(m.transform.GetPosition() + new Vector3(0f, 0.9f, 0f), size);

        private static KAnimFile Zombie(bool overgrown) => Assets.GetAnim(overgrown ? ZombieWalk.OvergrownFile : ZombieWalk.WalkFile);

        private static string WalkOf(MinionIdentity m)
        {
            KAnimControllerBase c = m.GetComponent<KAnimControllerBase>();
            return string.Join(",", c.overrideAnimFiles.Where(o => o.priority == 11f).Select(o => o.file.name));
        }

        private static string H(KAnimHashedString h) => HashCache.Get().Get(h) ?? h.HashValue.ToString();

        // ---- check ------------------------------------------------------------------------------------

        private static void Check(Report r)
        {
            r.Check(ZombieWalk.Built, "zombie walk built at load");
            KAnimFileData src = Assets.GetAnim("anim_loco_new_kanim").GetData();
            KBatchGroupData g = KAnimBatchManager.Instance().GetBatchGroupData(src.animBatchTag);
            foreach (bool over in new[] { false, true })
            {
                KAnimFileData d = Zombie(over).GetData();
                r.Equal(3, d.animCount, d.name + ": anims");
                r.Equal(20, d.GetAnim("floor_floor_1_0_pre").numFrames, d.name + ": pre = game's 4 + one loop");
                r.Equal(16, d.GetAnim("floor_floor_1_0_loop").numFrames, d.name + ": loop");
                r.Equal(16, d.GetAnim("floor_floor_1_0_pst").numFrames, d.name + ": pst = game's 11 + 5 held");
                r.Equal(22.5f, d.GetAnim("floor_floor_1_0_pst").frameRate, d.name + ": pst at the zombie pace");
                KAnim.Anim loop = d.GetAnim("floor_floor_1_0_loop");
                int n = g.animFrames[loop.firstFrameIdx].numElements;
                r.Equal(over ? 38 : 37, n, d.name + ": elements of a loop frame (game 36 + our eyes" + (over ? " + spots)" : ")"));
                bool eyesHidden = true, sideways = false, openHand = true;
                for (int f = 0; f < loop.numFrames; f++)
                {
                    KAnim.Anim.Frame fr = g.animFrames[loop.firstFrameIdx + f];
                    for (int e = 0; e < fr.numElements; e++)
                    {
                        KAnim.Anim.FrameElement el = g.frameElements[fr.firstElementIdx + e];
                        if (H(el.symbol) == "snapto_eyes") { eyesHidden &= el.multAlpha == 0f; sideways |= el.frame >= 29; }
                        if (H(el.symbol) == "hand_paint") openHand &= el.frame == 1;
                    }
                }
                r.Check(eyesHidden && !sideways, d.name + ": game's eyes element hidden, never a sideways eyes frame");
                r.Check(openHand, d.name + ": both hands on glove frame 1 (open) in every loop frame");
            }
            foreach (string s in new[] { "snapto_mouth", "snapto_headshape" })
            {
                KAnim.Build.Symbol sym = g.GetSymbol(new KAnimHashedString(s));
                int last = sym.frameLookup[sym.frameLookup.Length - 1];
                r.Info($"{s}: lookup {sym.frameLookup.Length}, numFrames {sym.numFrames}, last frame -> instance {last} of {g.symbolFrameInstances.Count}");
                r.Check(last >= g.symbolFrameInstances.Count - 3, s + ": added frame reaches an appended instance");
            }
            // No game anim uses the added frames.
            int[] added = { 55, 56, 4 };
            string[] syms = { "snapto_mouth", "snapto_mouth", "snapto_headshape" };
            int uses = 0;
            foreach (KAnim.Anim a in g.anims)
            {
                if (a.animFile.name == ZombieWalk.WalkFile || a.animFile.name == ZombieWalk.OvergrownFile) continue;
                for (int f = 0; f < a.numFrames; f++)
                {
                    KAnim.Anim.Frame fr = g.animFrames[a.firstFrameIdx + f];
                    for (int e = 0; e < fr.numElements; e++)
                    {
                        KAnim.Anim.FrameElement el = g.frameElements[fr.firstElementIdx + e];
                        for (int k = 0; k < added.Length; k++) if (el.frame == added[k] && H(el.symbol) == syms[k]) uses++;
                    }
                }
            }
            r.Equal(0, uses, "game anims using the added frames");
        }

        // ---- lab and Duplicants ---------------------------------------------------------------------------

        private static IEnumerator Lab(Report r)
        {
            GameObject pod = Kit.FindOne("Headquarters");
            Grid.CellToXY(Grid.PosToCell(pod), out int px, out int py);
            labX = px - W - 4;
            labY = py + 6;
            File.WriteAllText(StateFile, labX + "," + labY);
            int[] deleted = new int[1];
            yield return Carve(labX, labY, W, LabH, new[] { new[] { 1, 1, W - 2, LabH - 2 } }, deleted, SimHashes.Unobtanium);
            List<MinionIdentity> dupes = Kit.Dupes().Where(m => !m.HasTag(GameTags.Dead)).ToList();
            bool bionic = Assets.TryGetPrefab(BionicMinionConfig.ID) != null && dupes.All(m => !m.HasTag(GameTags.Minions.Models.Bionic));
            int want = 8 - dupes.Count;
            for (int i = 0; i < want; i++)
            {
                string id = bionic && i == want - 1 ? BionicMinionConfig.ID : MinionConfig.ID;
                GameObject prefab = Assets.GetPrefab(id);
                GameObject go = Util.KInstantiate(prefab);
                go.name = prefab.name;
                Immigration.Instance.ApplyDefaultPersonalPriorities(go);
                go.transform.SetLocalPosition(Grid.CellToPosCBC(Q(2 + i, 1), Grid.SceneLayer.Move));
                go.SetActive(true);
                new MinionStartingStats(id == BionicMinionConfig.ID ? BionicMinionConfig.MODEL : MinionConfig.MODEL, false).Apply(go);
            }
            yield return RunFor(1f);
            rowNames = null;
            List<MinionIdentity> row = Row();
            rowNames = row.Select(m => m.GetComponent<KPrefabID>().InstanceID.ToString()).ToArray();
            File.WriteAllText(StateFile, labX + "," + labY + "," + string.Join(",", rowNames));
            for (int i = 0; i < row.Count; i++) { Place(row[i], Q(1 + 2 * i, 1)); FillDupe(row[i]); }
            r.Info("Duplicants: " + string.Join(", ", row.Select(m => m.name + (m.HasTag(GameTags.Minions.Models.Bionic) ? " (bionic)" : ""))));
            r.Check(row.Count >= 8, "eight Duplicants", row.Count.ToString());
            CameraController.Instance.SnapTo(new Vector3(labX + W / 2f, labY + 2.5f, 0f), 4f);
            yield return RunFor(0.5f);
        }

        private static IEnumerator Dress(Report r)
        {
            SetLevel(GermLevel.Virulent);
            List<MinionIdentity> row = Row();
            string[] suits = { null, null, null, "Atmo_Suit", "Lead_Suit", "Jet_Suit", "Oxygen_Mask", null };
            GameObject[] spawned = new GameObject[8];
            for (int i = 0; i < row.Count && i < 8; i++)
            {
                MinionIdentity m = row[i];
                CureAll(m);
                WearableAccessorizer wa = m.GetComponent<WearableAccessorizer>();
                wa.ClearClothingItems();
                string gloveAnim = i == 0 ? "gloves_neutronium_kanim" : i == 1 ? "gloves_basic_gold_kanim" : null;
                ClothingItemResource glove = gloveAnim == null ? null
                    : Db.Get().Permits.ClothingItems.resources.FirstOrDefault(c => c.Category == PermitCategory.DupeGloves && c.animFilename == gloveAnim);
                if (glove != null) wa.ApplyClothingItems(ClothingOutfitUtility.OutfitType.Clothing, new[] { glove });
                if (suits[i] != null) spawned[i] = Spawn(suits[i], Grid.PosToCell(m));
            }
            // A suit equipped in the frame it spawns gets its tank's events twice (the game asserts): wait first.
            yield return Kit.Frames(3);
            for (int i = 0; i < row.Count && i < 8; i++)
            {
                if (spawned[i] == null) continue;
                Equippable e = spawned[i].GetComponent<Equippable>();
                e.Assign(row[i].assignableProxy.Get());
                row[i].GetEquipment().Equip(e);
            }
            yield return Kit.Frames(3);
            for (int i = 0; i < row.Count && i < 8; i++)
            {
                MinionIdentity m = row[i];
                bool bionic = m.HasTag(GameTags.Minions.Models.Bionic);
                AbsorbedGerms a = m.GetComponent<AbsorbedGerms>();
                if (!bionic && a != null)
                {
                    if (i == 2) { Sick(m, 2f); Sick(m, 2f, 600); }
                    else Sick(m, i == 1 ? 2f : 1.6f);
                    r.Equal(i == 2 ? 4 : i == 1 ? 3 : 2, a.Stage(Zomb), m.name + ": stage");
                    r.Check(a.Shambling, m.name + ": shambling");
                }
                else
                {
                    // A bionic Duplicant cannot catch Zombie Spores: the look is put on directly, to see it on that body.
                    KBatchedAnimController c = m.GetComponent<KBatchedAnimController>();
                    if (!c.overrideAnimFiles.Any(o => o.file == Zombie(true))) c.AddAnimOverrides(Zombie(true), 11f);
                    ZombieWalk.SetLook(c, true, true);
                    r.Info(m.name + ": bionic (AbsorbedGerms " + (a != null) + "), look applied directly, stage-4 file");
                }
            }
            yield return Kit.Frames(3);
            for (int i = 0; i < row.Count && i < 8; i++)
            {
                MinionIdentity m = row[i];
                KBatchedAnimController c = m.GetComponent<KBatchedAnimController>();
                SymbolOverrideController soc = m.GetComponent<SymbolOverrideController>();
                bool overgrown = i == 2 || i == 7;
                r.Equal(overgrown ? ZombieWalk.OvergrownFile : ZombieWalk.WalkFile, WalkOf(m), m.name + ": walk override");
                KBatchGroupData g = KAnimBatchManager.Instance().GetBatchGroupData(c.batchGroupID);
                Color tint = c.symbolInstanceGpuData.symbolInstances[g.GetSymbol(new KAnimHashedString("snapto_headshape")).symbolIndexInSourceBuild].color;
                r.Check(overgrown ? tint.g < 0.95f && tint.r < 0.8f : tint == Color.white, m.name + ": skin tint " + tint);
                SymbolOverrideController.SymbolEntry hand = soc.symbolOverrides.Where(e => e.targetSymbol == new HashedString("hand_paint")).OrderByDescending(e => e.priority).First();
                // The override maps the body's frame instances by position: frame 1 must be the source's frame 1.
                KAnim.Build.Symbol src = hand.sourceSymbol;
                r.Check(src.numFrames > 1 && src.frameLookup != null && src.frameLookup.Length > 1 && src.frameLookup[1] == src.firstFrameIdx + 1,
                    m.name + ": hand override " + src.build.name + " has its own frame 1 (open)", "frames " + src.numFrames);
                // The mouth: ours (its box starts at -77, -16), or for a mouth set drawn with more than a mouth (Higby's
                // mustache, a bionic's screen) that set's own Zombie face mouth.
                KAnim.Build.Symbol mouthSet = m.GetComponent<Accessorizer>().GetAccessory(Db.Get().AccessorySlots.Mouth).symbol;
                int mouthInst = g.GetSymbol(new KAnimHashedString("snapto_mouth")).frameLookup[55];
                Vector2 got = c.symbolOverrideInfoGpuData.symbolOverrideInfos[mouthInst].bboxMin;
                bool own = H(mouthSet.hash) == "mouth_008" || H(mouthSet.hash) == "mouth_006";
                Vector2 want = own ? KAnimBatchManager.Instance().GetBatchGroupData(mouthSet.build.batchTag).symbolFrameInstances[mouthSet.firstFrameIdx + 23].bboxMin : new Vector2(-77f, -16f);
                r.Equal(want, got, m.name + ": mouth (" + H(mouthSet.hash) + (own ? ", own Zombie mouth)" : ", ours)"));
                KAnimBatch batch = c.GetBatch();
                r.Info($"{m.name}: hand from {hand.sourceSymbol.build.name} p{hand.priority}; atlases batch {batch?.atlases.Count} + own {soc.GetAtlasList().Count} (max {KAnimBatchManager.MaxAtlasesByMaterialType[(int)c.materialType]}); own has ours {soc.GetAtlasList().GetAtlasIdx(OurAtlas()) >= 0}");
            }
        }

        private static Texture2D OurAtlas() => Resources.FindObjectsOfTypeAll<Texture2D>().FirstOrDefault(t => t.name == "gt_zombie_parts");

        // ---- poses ----------------------------------------------------------------------------------------

        /// <summary>Every frame of anim a for the whole row, one screenshot each in dir, and each Duplicant's screen box.</summary>
        private static IEnumerator Frames(Report r, string anim, string dir)
        {
            Directory.CreateDirectory(dir);
            Type capture = Type.GetType("UnityEngine.ScreenCapture, UnityEngine.ScreenCaptureModule");
            int n = Zombie(false).GetData().GetAnim("floor_floor_1_0_" + anim).numFrames;
            StringBuilder boxes = new StringBuilder();
            for (int f = 0; f < n; f++)
            {
                StringBuilder quiet = new StringBuilder();
                yield return Pose(new Report("pose", quiet), anim, f, 0);
                if (f == 0)
                {
                    foreach (MinionIdentity m in Row())
                    {
                        Vector3 a = Camera.main.WorldToScreenPoint(m.transform.GetPosition() + new Vector3(-0.9f, -0.1f, 0f));
                        Vector3 b = Camera.main.WorldToScreenPoint(m.transform.GetPosition() + new Vector3(0.9f, 2.0f, 0f));
                        boxes.Append(m.name).Append(',').Append((int)a.x).Append(',').Append(Screen.height - (int)b.y).Append(',').Append((int)(b.x - a.x)).Append(',').Append((int)(b.y - a.y)).Append('\n');
                    }
                    File.WriteAllText(Path.Combine(dir, anim + "_boxes.txt"), boxes.ToString());
                }
                capture.GetMethod("CaptureScreenshot", new[] { typeof(string) }).Invoke(null, new object[] { Path.Combine(dir, anim + "_" + f.ToString("00") + ".png") });
                yield return Kit.Frames(6);
            }
            r.Info($"{n} frames of {anim} written to {dir}");
        }

        private static IEnumerator Pose(Report r, string anim, int frame, int step)
        {
            Kit.Pause();
            string name = "floor_floor_1_0_" + anim;
            List<MinionIdentity> row = Row();
            for (int i = 0; i < row.Count && i < 8; i++)
            {
                MinionIdentity m = row[i];
                Place(m, Q(1 + 2 * i + 1, 1));
                KBatchedAnimController c = m.GetComponent<KBatchedAnimController>();
                c.Play(name, KAnim.PlayMode.Paused);
                KAnim.Anim cur = c.CurrentAnim;
                int f = Math.Min(frame + step * i, cur.numFrames - 1);
                c.SetPositionPercent((f + 0.5f) / cur.numFrames);
                // A paused controller suspends its updates: rebuild this frame now.
                c.forceRebuild = true;
                c.UpdateAnim(0f);
                r.Info($"{m.name}: {cur.animFile.name}:{cur.name} frame {f}/{cur.numFrames}; overrides [{string.Join(", ", c.overrideAnimFiles.Select(o => o.file.name + "@" + o.priority))}]");
            }
            CameraController.Instance.SnapTo(new Vector3(labX + 9.6f, labY + 2.6f, 0f), camSize);
            yield return Kit.Frames(10);
        }

        // ---- walking --------------------------------------------------------------------------------------

        private static IEnumerator Walk(Report r, MinionIdentity m)
        {
            Place(m, Q(2, 1));
            KBatchedAnimController c = m.GetComponent<KBatchedAnimController>();
            // From a standstill (a posed Duplicant would still be in the loop, which the game continues without a pre).
            c.Play("idle_default", KAnim.PlayMode.Loop);
            yield return RunFor(0.5f, 1);
            List<string> seen = new List<string>();
            m.GetSMI<MoveToLocationMonitor.Instance>().MoveToLocation(Q(8, 1));
            Kit.Unpause();
            SpeedControlScreen.Instance.SetSpeed(0);
            float until = Time.realtimeSinceStartup + 45f;
            bool arrived = false;
            float arrivedAt = 0f;
            while (Time.realtimeSinceStartup < until)
            {
                KAnim.Anim a = c.CurrentAnim;
                string s = (a?.animFile?.name ?? "?") + ":" + a?.name;
                if (seen.Count == 0 || seen[seen.Count - 1] != s) seen.Add(s);
                if (!arrived && Grid.PosToCell(m) == Q(8, 1) && !m.GetComponent<Navigator>().IsMoving()) { arrived = true; arrivedAt = Time.realtimeSinceStartup; }
                if (arrived && Time.realtimeSinceStartup - arrivedAt > 2f) break;
                yield return null;
            }
            Kit.Pause();
            Grid.CellToXY(Grid.PosToCell(m), out int ax, out int ay);
            r.Info(m.name + " anims: " + string.Join(" > ", seen) + $"; at {ax - labX},{ay - labY}, moving {m.GetComponent<Navigator>().IsMoving()}, chore {m.GetComponent<ChoreDriver>().GetCurrentChore()?.choreType.Id}");
            int pre = seen.FindIndex(s => s.EndsWith(":floor_floor_1_0_pre") && s.StartsWith("gt_zombie"));
            int loop = seen.FindIndex(s => s.EndsWith(":floor_floor_1_0_loop") && s.StartsWith("gt_zombie"));
            int pst = loop < 0 ? -1 : seen.FindIndex(loop, s => s.EndsWith(":floor_floor_1_0_pst") && s.StartsWith("gt_zombie"));
            r.Check(pre >= 0 && loop > pre, "zombie pre then loop");
            r.Check(pst > loop, "our pst after the loop when the walk stops");
            r.Check(pst >= 0 && pst < seen.Count - 1 && !seen[pst + 1].StartsWith("gt_zombie"), "after the pst, the game's next anim (the idle, or a chore's that cuts it)", pst >= 0 && pst < seen.Count - 1 ? seen[pst + 1] : "");
        }

        private static IEnumerator Full(Report r)
        {
            MinionIdentity m = Row()[2];
            KBatchedAnimController c = m.GetComponent<KBatchedAnimController>();
            SymbolOverrideController soc = m.GetComponent<SymbolOverrideController>();
            int max = KAnimBatchManager.MaxAtlasesByMaterialType[(int)c.materialType];
            // Outfit pieces, each from its own build, until the Duplicant's textures leave no slot for ours.
            List<ClothingItemResource> worn = new List<ClothingItemResource>();
            foreach (PermitCategory cat in new[] { PermitCategory.DupeTops, PermitCategory.DupeBottoms, PermitCategory.DupeGloves, PermitCategory.DupeShoes })
            {
                foreach (ClothingItemResource item in Db.Get().Permits.ClothingItems.resources.Where(x => x.Category == cat).Take(1))
                    worn.Add(item);
            }
            m.GetComponent<WearableAccessorizer>().ApplyClothingItems(ClothingOutfitUtility.OutfitType.Clothing, worn);
            yield return Kit.Frames(3);
            // Fill the rest with textures of other clothing builds, as overrides of unused symbols at a low priority.
            int extra = 0;
            foreach (ClothingItemResource item in Db.Get().Permits.ClothingItems.resources.Where(x => !worn.Contains(x)))
            {
                if (soc.GetAtlasList().GetAtlasIdx(OurAtlas()) < 0 || extra >= 15) break;
                KAnim.Build b = item.AnimFile?.GetData().build;
                if (b == null || b.symbols.Length == 0) continue;
                soc.AddSymbolOverride(new HashedString("gt_test_filler_" + extra), b.symbols[0], -5);
                extra++;
                soc.MarkDirty();
                yield return Kit.Frames(2);
            }
            yield return Kit.Frames(3);
            KBatchGroupData g = KAnimBatchManager.Instance().GetBatchGroupData(c.batchGroupID);
            KAnim.Build.Symbol mouth = g.GetSymbol(new KAnimHashedString("snapto_mouth"));
            Vector2 eyesBox = c.symbolOverrideInfoGpuData.symbolOverrideInfos[mouth.frameLookup[56]].bboxMin;
            Vector2 mouthBox = c.symbolOverrideInfoGpuData.symbolOverrideInfos[mouth.frameLookup[55]].bboxMin;
            var zits = c.symbolOverrideInfoGpuData.symbolOverrideInfos[g.GetSymbol(new KAnimHashedString("snapto_headshape")).frameLookup[4]];
            r.Info($"{m.name}: atlases batch {c.GetBatch().atlases.Count} + own {soc.GetAtlasList().Count} of {max}; ours in list {soc.GetAtlasList().GetAtlasIdx(OurAtlas()) >= 0}; eyes box {eyesBox}, mouth box {mouthBox}, spots box {zits.bboxMin}-{zits.bboxMax}");
            r.Check(soc.GetAtlasList().GetAtlasIdx(OurAtlas()) < 0, "no slot left for our parts");
            r.Check(eyesBox != new Vector2(-56f, 14f) && eyesBox != Vector2.zero, "eyes: the Duplicant's own (Zombie face)", eyesBox.ToString());
            r.Check(mouthBox != new Vector2(-77f, -16f) && mouthBox != Vector2.zero, "mouth: the Duplicant's own (Zombie face)", mouthBox.ToString());
            r.Check(zits.bboxMin == Vector2.zero && zits.bboxMax == Vector2.zero, "no spots (empty)");
            for (int i = 0; i < extra; i++) soc.RemoveSymbolOverride(new HashedString("gt_test_filler_" + i), -5);
            m.GetComponent<WearableAccessorizer>().ClearClothingItems();
            yield return Kit.Frames(3);
        }

        private static void Tints(Report r)
        {
            foreach (MinionIdentity m in Row())
            {
                KBatchedAnimController c = m.GetComponent<KBatchedAnimController>();
                KBatchGroupData g = KAnimBatchManager.Instance().GetBatchGroupData(c.batchGroupID);
                StringBuilder s = new StringBuilder();
                foreach (string sym in new[] { "snapto_headshape", "snapto_headfx", "snapto_eyes", "arm_lower" })
                {
                    KAnim.Build.Symbol b = g.GetSymbol(new KAnimHashedString(sym));
                    var si = c.symbolInstanceGpuData.symbolInstances[b.symbolIndexInSourceBuild];
                    s.Append(sym).Append('=').Append(si.color).Append(si.isVisible > 0 ? " vis" : " hid").Append("; ");
                }
                SymbolOverrideController soc = m.GetComponent<SymbolOverrideController>();
                foreach (var e in soc.symbolOverrides)
                {
                    string t = HashCache.Get().Get(e.targetSymbol);
                    if (t != null && (t.Contains("head") || t.Contains("fx"))) s.Append(t).Append("<-").Append(H(e.sourceSymbol.hash)).Append('[').Append(e.sourceSymbol.build.name).Append("] p").Append(e.priority).Append("; ");
                }
                r.Info($"{m.name}: tint={c.TintColour} highlight={c.HighlightColour} {s}");
            }
        }

        private static void Hover(Report r)
        {
            MinionIdentity m = Row()[5];
            KBatchedAnimController c = m.GetComponent<KBatchedAnimController>();
            c.Play("hover_hover_1_0_loop", KAnim.PlayMode.Loop);
            KAnim.Anim a = c.CurrentAnim;
            r.Check(a != null && a.animFile.name != ZombieWalk.WalkFile && a.animFile.name != ZombieWalk.OvergrownFile, "jet suit flight: the game's anim (" + a?.animFile?.name + ":" + a?.name + ")");
        }

        // ---- option off and on ------------------------------------------------------------------------------

        private static IEnumerator Toggle(Report r, bool on)
        {
            SetOpt("GermsAbsorbed=" + on, null);
            List<MinionIdentity> row = Row();
            foreach (MinionIdentity m in row) m.GetComponent<AbsorbedGerms>()?.Sim1000ms(1f);
            yield return Kit.Frames(3);
            foreach (MinionIdentity m in row.Where(x => !x.HasTag(GameTags.Minions.Models.Bionic)).Take(7))
            {
                KBatchedAnimController c = m.GetComponent<KBatchedAnimController>();
                KBatchGroupData g = KAnimBatchManager.Instance().GetBatchGroupData(c.batchGroupID);
                Color tint = c.symbolInstanceGpuData.symbolInstances[g.GetSymbol(new KAnimHashedString("snapto_headshape")).symbolIndexInSourceBuild].color;
                string walk = WalkOf(m);
                if (on) r.Check(walk.StartsWith("gt_zombie"), m.name + ": walk back after on", walk);
                else r.Check(walk == "" && tint == Color.white, m.name + ": off leaves the game's walk and skin", walk + " " + tint);
            }
        }

        private static void Reset()
        {
            foreach (MinionIdentity m in Row())
            {
                if (m.HasTag(GameTags.Minions.Models.Bionic))
                {
                    KBatchedAnimController c = m.GetComponent<KBatchedAnimController>();
                    c.RemoveAnimOverrides(Zombie(true));
                    ZombieWalk.SetLook(c, false, false);
                }
                else CureAll(m);
            }
            SetLevel(GermLevel.Default);
        }
    }
}
