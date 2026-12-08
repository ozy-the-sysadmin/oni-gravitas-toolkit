using System;
using System.Collections.Generic;
using PeterHan.PLib.UI;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The zombie walk of Zombie Spores stages 2-4 (arms held out rigid, the glove along the forearm, a fixed zombie face;
    /// stage 4 adds a sickly tint on the skin and on the game's spore head effect, which covers the face, and spots on the head).
    ///
    /// Built once at load from the game's own walk (anim_loco_new_kanim floor_floor_1_0_pre/loop/pst), so outfits, suits
    /// and mods that replace the walk are followed: two anim-only files (<see cref="WalkFile"/>, and
    /// <see cref="OvergrownFile"/> with the spots) appended to the Duplicant anim group right after the game parses it,
    /// before any batch is made. A shambling Duplicant gets one as an anim override (priority 11, over the wounded,
    /// radiation and cold walks).
    ///
    /// The hand is the game's own glove, frame 1 (open), carried by the straightened forearm and turned at the wrist to lie along it, so
    /// every glove (outfit, suit, bionic) keeps its own drawing through the game's symbol overrides. New art (eyes, mouth,
    /// spots, from the mod's embedded PNGs) is drawn through three symbol frames this class adds to the group: appended
    /// instances, reached through frame numbers past the end of snapto_mouth (mouth and eyes: an eyes element at frame 29
    /// or above would switch the game's face to its sideways shapes) and snapto_headshape, so no anim of the game uses
    /// them. Each takes the tint and visibility of its own body symbol and draws nothing until a per-Duplicant override
    /// fills it, written after the game's own overrides (<see cref="SymbolOverrideController.ApplyOverrides"/>), the way
    /// the game's faces are.
    ///
    /// Start: the pre is the game's 4 frames plus one loop (20 frames), the arms rising over its first 14, so the queued
    /// loop goes on where it ended; movement never waits for an anim. Stop: the game never plays the walk's pst (a stop
    /// plays the idle at once), so <see cref="Navigator.Stop"/> plays ours (the game's 11 frames and 5 held, arms lowering
    /// over 16, at the zombie pace of 22.5 frames a second) before the idle when the zombie walk was playing; a chore that
    /// plays its own anim cuts it, as it cuts the idle. Steps, ladders, poles, tubes and the jet suit's flight keep the
    /// game's anims.
    /// </summary>
    internal static class ZombieWalk
    {
        internal const string WalkFile = "gt_zombie_loco_kanim";
        internal const string OvergrownFile = "gt_zombie_loco_overgrown_kanim";
        private const string SourceFile = "anim_loco_new_kanim";
        private const string PreAnim = "floor_floor_1_0_pre", LoopAnim = "floor_floor_1_0_loop", PstAnim = "floor_floor_1_0_pst";

        // The pose. Lean, NearUp, FarUp and SwayHand are degrees; the shoulder values shift the shoulders in the walk's art units.
        private const float Lean = 14f, NearUp = 2f, FarUp = 5f, SwayHand = 2.5f;
        private const float FrontShoulder = 10f, BackShoulder = -10f, ShoulderLift = -1f;
        private const float Settle = 0.3f;

        /// <summary>The open glove frame; its drawing lies about Align degrees above the walk's fist line.</summary>
        private const int OpenHand = 1;
        private const float Align = 50f;
        private const int BlendIn = 14, BlendOut = 16;
        private const float PstFrameRate = 22.5f;
        private static readonly Color Sick = new Color(0.68f, 0.78f, 0.46f);
        private const float SickStrength = 0.7f;

        /// <summary>
        /// The game's Zombie Spores head effect lays a pale cyan mask over the face, which the skin tint alone leaves grey-green;
        /// this tint on it, measured in game, gives a tan face the preview's olive (about 162, 140, 65).
        /// </summary>
        private static readonly Color MaskTint = new Color(0.74f, 0.51f, 0.09f);

        private static readonly KAnimHashedString Hand = "hand_paint", Cuff = "cuff", LowerSleeve = "arm_lower_sleeve",
            Lower = "arm_lower", Sleeve = "arm_sleeve", Upper = "arm_upper", Leg = "leg", LegSkin = "leg_skin", Foot = "foot",
            Pivot = "snapto_pivot", Eyes = "snapto_eyes", Mouth = "snapto_mouth", Head = "snapto_headshape",
            HeadFx = "snapto_headfx";
        private static readonly float[] Identity = { 1f, 0f, 0f, 0f, 1f, 0f };
        private static readonly KAnimHashedString[] RigParts = { Upper, Sleeve, Lower, LowerSleeve, Cuff, Hand };

        /// <summary>The arm as a chain, parents first: each part's parent in <see cref="ChainParent"/> (-1 for the upper arm).</summary>
        private static readonly KAnimHashedString[] Chain = { Upper, Lower, Sleeve, LowerSleeve, Cuff, Hand };
        private static readonly int[] ChainParent = { -1, 0, 0, 1, 1, 1 };
        private const int HandLink = 5;
        private static readonly int[] chainAt = new int[6];
        private static readonly float[][] chainGame = new float[6][], chainOurs = new float[6][];
        /// <summary>Tinted at stage 4 with the sick colour: the skin.</summary>
        private static readonly KAnimHashedString[] Skin = { Head, Lower, Upper, LegSkin };

        private enum Part { Eyes, Mouth, Zits }
        private static readonly string[] PartResources = { "zombie_eyes.png", "zombie_mouth.png", "zombie_zits.png" };

        /// <summary>Each part's box in its symbol's space (x0, y0, x1, y1; y down), as cut for the preview.</summary>
        private static readonly float[][] PartBoxes =
        {
            new[] { -56f, 14f, 42f, 34f },
            new[] { -77f, -16f, 37f, 48f },
            new[] { -89.5f, -140.513f, 72.5f, 19.488f },
        };

        private static KAnimFile walk, overgrown;
        private static KBatchGroupData group;

        /// <summary>The added symbol frame instances (index in the group) and the frame numbers that reach them.</summary>
        private static readonly int[] instances = { -1, -1, -1 };
        private static readonly int[] frames = new int[3];

        private static Texture2D atlas;
        private static bool atlasFailed, atlasFull;
        private static readonly KAnim.Build.SymbolFrameInstance[] partFrames = new KAnim.Build.SymbolFrameInstance[3];

        /// <summary>Duplicants wearing the zombie look: the overgrown flag (spots) by their override controller.</summary>
        private static readonly Dictionary<SymbolOverrideController, bool> looks = new Dictionary<SymbolOverrideController, bool>();

        internal static bool Built => walk != null;

        /// <summary>The zombie walk file for a stage, or null when it could not be built.</summary>
        internal static KAnimFile File(bool overgrownLook) => overgrownLook ? overgrown : walk;

        internal static void Forget() => looks.Clear();

        // ---- Building the anims (once, at load) ---------------------------------------------------

        /// <summary>Postfix of KAnimGroupFile.LoadAll: the anims are parsed, no batch exists yet.</summary>
        internal static void OnAnimsLoaded()
        {
            try
            {
                Build();
            }
            catch (Exception e)
            {
                walk = overgrown = null;
                Log.WarnOnce("GermsAbsorbed.ZombieWalk", e);
            }
        }

        private static void Build()
        {
            if (walk != null || !Assets.TryGetAnim(SourceFile, out KAnimFile source))
            {
                return;
            }
            KAnimFileData src = source.GetData();
            KBatchGroupData g = KAnimBatchManager.Instance().GetBatchGroupData(src.animBatchTag);
            KAnim.Anim pre = src.GetAnim(PreAnim), loop = src.GetAnim(LoopAnim), pst = src.GetAnim(PstAnim);
            KAnim.Build.Symbol hand = g.GetSymbol(Hand), mouth = g.GetSymbol(Mouth), head = g.GetSymbol(Head), eyes = g.GetSymbol(Eyes);
            if (pre == null || loop == null || pst == null || hand == null || mouth == null || head == null || eyes == null)
            {
                throw new InvalidOperationException("the Duplicant walk or its symbols were not found");
            }
            group = g;
            Rig rig = new Rig(Elements(g, loop, 0));
            frames[(int)Part.Mouth] = AddFrame(g, mouth, mouth, out instances[(int)Part.Mouth]);
            frames[(int)Part.Eyes] = AddFrame(g, mouth, eyes, out instances[(int)Part.Eyes]);
            frames[(int)Part.Zits] = AddFrame(g, head, head, out instances[(int)Part.Zits]);
            walk = BuildFile(WalkFile, src, g, rig, pre, loop, pst, false);
            overgrown = BuildFile(OvergrownFile, src, g, rig, pre, loop, pst, true);
        }

        /// <summary>A symbol frame instance at the end of the group, reached by the next frame number of host; drawn with look's tint and visibility, empty until overridden.</summary>
        private static int AddFrame(KBatchGroupData g, KAnim.Build.Symbol host, KAnim.Build.Symbol look, out int instance)
        {
            instance = g.symbolFrameInstances.Count;
            int frame = host.frameLookup.Length;
            g.symbolFrameInstances.Add(new KAnim.Build.SymbolFrameInstance
            {
                sourceFrameNum = frame,
                duration = 1,
                buildImageIdx = -1,
                symbolIdx = g.GetSymbolIndex(look.hash),
            });
            int[] lookup = new int[frame + 1];
            Array.Copy(host.frameLookup, lookup, frame);
            lookup[frame] = instance;
            host.frameLookup = lookup;
            host.numLookupFrames = lookup.Length;
            return frame;
        }

        private static KAnimFile BuildFile(string name, KAnimFileData src, KBatchGroupData g, Rig rig, KAnim.Anim pre, KAnim.Anim loop, KAnim.Anim pst, bool zits)
        {
            KAnimFile file = ScriptableObject.CreateInstance<KAnimFile>();
            file.name = name;
            KAnimFileData d = KGlobalAnimParser.Get().GetFile(file);
            d.batchTag = src.batchTag;
            d.animBatchTag = src.animBatchTag;
            d.buildIndex = -1;
            d.firstAnimIndex = g.anims.Count;
            d.firstElementIndex = g.frameElements.Count;
            g.animIndex[new KAnimHashedString(name)] = g.anims.Count;

            // Pre: the game's pre, then one loop, so the queued loop goes on where it ended; weight up over BlendIn frames.
            List<Source> seq = new List<Source>();
            for (int f = 0; f < pre.numFrames; f++) seq.Add(new Source(pre, f, 0f));
            for (int f = 0; f < loop.numFrames; f++) seq.Add(new Source(loop, f, 2f * Mathf.PI * f / loop.numFrames));
            for (int i = 0; i < seq.Count; i++) seq[i] = seq[i].Weighted(Mathf.Min(1f, (i + 1f) / BlendIn));
            AddAnim(d, g, rig, pre, seq, pre.frameRate, zits);

            seq.Clear();
            for (int f = 0; f < loop.numFrames; f++) seq.Add(new Source(loop, f, 2f * Mathf.PI * f / loop.numFrames).Weighted(1f));
            AddAnim(d, g, rig, loop, seq, loop.frameRate, zits);

            // Pst: the game's pst, its last frame held until the weight is down (BlendOut frames).
            seq.Clear();
            for (int i = 0; i < Math.Max(pst.numFrames, BlendOut); i++)
            {
                seq.Add(new Source(pst, Math.Min(i, pst.numFrames - 1), 0f).Weighted(Mathf.Max(0f, 1f - i / (float)(BlendOut - 1))));
            }
            AddAnim(d, g, rig, pst, seq, PstFrameRate, zits);
            Assets.AnimTable[new HashedString(name)] = file;
            return file;
        }

        private readonly struct Source
        {
            public readonly KAnim.Anim Anim;
            public readonly int Frame;
            public readonly float Phase;
            public readonly float Weight;

            public Source(KAnim.Anim anim, int frame, float phase, float weight = 0f)
            {
                Anim = anim;
                Frame = frame;
                Phase = phase;
                Weight = weight;
            }

            public Source Weighted(float w) => new Source(Anim, Frame, Phase, w);
        }

        private static void AddAnim(KAnimFileData d, KBatchGroupData g, Rig rig, KAnim.Anim like, List<Source> seq, float rate, bool zits)
        {
            KAnim.Anim a = new KAnim.Anim(d, g.anims.Count)
            {
                name = like.name,
                id = d.name + "." + like.name,
                hash = like.hash,
                rootSymbol = like.rootSymbol,
                frameRate = rate,
                numFrames = seq.Count,
                totalTime = seq.Count / rate,
                scaledBoundingRadius = like.scaledBoundingRadius,
                unScaledSize = like.unScaledSize,
                firstFrameIdx = g.animFrames.Count,
            };
            foreach (Source s in seq)
            {
                KAnim.Anim.Frame source = g.animFrames[s.Anim.firstFrameIdx + s.Frame];
                List<El> el = Elements(g, s.Anim, s.Frame);
                Zombie(el, rig, s.Weight, s.Phase, zits);
                KAnim.Anim.Frame frame = source;
                frame.firstElementIdx = g.frameElements.Count;
                frame.numElements = el.Count;
                foreach (El e in el)
                {
                    g.frameElements.Add(new KAnim.Anim.FrameElement
                    {
                        symbol = e.Symbol,
                        frame = e.Frame,
                        multAlpha = e.Alpha,
                        transform = new Matrix2x3 { m00 = e.M[0], m01 = e.M[1], m02 = e.M[2], m10 = e.M[3], m11 = e.M[4], m12 = e.M[5] },
                    });
                }
                g.animFrames.Add(frame);
                d.frameCount++;
                d.elementCount += el.Count;
                d.maxVisSymbolFrames = Math.Max(d.maxVisSymbolFrames, el.Count);
            }
            g.AddAnim(a);
            d.animCount++;
        }

        // ---- The pose (a port of the preview's zombie(); matrices [m00, m01, m02, m10, m11, m12], y down) ----

        private sealed class El
        {
            public KAnimHashedString Symbol;
            public int Frame;
            public float[] M;
            public float Alpha;
        }

        private static List<El> Elements(KBatchGroupData g, KAnim.Anim anim, int f)
        {
            KAnim.Anim.Frame frame = g.animFrames[anim.firstFrameIdx + f];
            List<El> el = new List<El>(frame.numElements + 2);
            for (int i = 0; i < frame.numElements; i++)
            {
                KAnim.Anim.FrameElement e = g.frameElements[frame.firstElementIdx + i];
                Matrix2x3 t = e.transform;
                el.Add(new El { Symbol = e.symbol, Frame = e.frame, Alpha = e.multAlpha, M = new[] { t.m00, t.m01, t.m02, t.m10, t.m11, t.m12 } });
            }
            return el;
        }

        private static int Nth(List<El> el, KAnimHashedString s, int n)
        {
            for (int i = 0; i < el.Count; i++)
            {
                if (el[i].Symbol == s && n-- == 0) return i;
            }
            return -1;
        }

        private static float[] Mul(float[] a, float[] b) => new[]
        {
            a[0] * b[0] + a[1] * b[3], a[0] * b[1] + a[1] * b[4], a[0] * b[2] + a[1] * b[5] + a[2],
            a[3] * b[0] + a[4] * b[3], a[3] * b[1] + a[4] * b[4], a[3] * b[2] + a[4] * b[5] + a[5],
        };

        private static float[] Invert(float[] m)
        {
            float det = m[0] * m[4] - m[1] * m[3], a = m[4] / det, b = -m[1] / det, c = -m[3] / det, d = m[0] / det;
            return new[] { a, b, -(a * m[2] + b * m[5]), c, d, -(c * m[2] + d * m[5]) };
        }

        private static Vector2 Apply(float[] m, Vector2 p) => new Vector2(m[0] * p.x + m[1] * p.y + m[2], m[3] * p.x + m[4] * p.y + m[5]);

        private static Vector2 Pos(float[] m) => new Vector2(m[2], m[5]);

        /// <summary>The linear part turned by a (radians, toward +y), placed at p.</summary>
        private static float[] Rot(float[] m, float a, Vector2 p)
        {
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new[] { c * m[0] - s * m[3], c * m[1] - s * m[4], p.x, s * m[0] + c * m[3], s * m[1] + c * m[4], p.y };
        }

        private static Vector2 RotateAbout(Vector2 p, float a, Vector2 o)
        {
            float c = Mathf.Cos(a), s = Mathf.Sin(a), x = p.x - o.x, y = p.y - o.y;
            return new Vector2(o.x + c * x - s * y, o.y + s * x + c * y);
        }

        private static float Ang(Vector2 v) => Mathf.Atan2(v.y, v.x);

        private static float LerpAngle(float a, float b, float t)
        {
            float d = b - a;
            while (d > Mathf.PI) d -= 2f * Mathf.PI;
            while (d < -Mathf.PI) d += 2f * Mathf.PI;
            return a + d * t;
        }

        private static float Ease(float w) => w <= 0f ? 0f : w >= 1f ? 1f : w * w * (3f - 2f * w);

        /// <summary>A matrix between two others: position, turn and scale interpolated; ours mirrored across its length when the game's part is mirrored.</summary>
        private static float[] Blend(float[] v, float[] z, float t)
        {
            if (t >= 1f) return z;
            float dv = v[0] * v[4] - v[1] * v[3];
            if (dv * (z[0] * z[4] - z[1] * z[3]) < 0f) z = new[] { -z[0], z[1], z[2], -z[3], z[4], z[5] };
            float dz = z[0] * z[4] - z[1] * z[3];
            float sxv = Mathf.Sqrt(v[0] * v[0] + v[3] * v[3]), sxz = Mathf.Sqrt(z[0] * z[0] + z[3] * z[3]);
            float sx = sxv + (sxz - sxv) * t, sy = dv / sxv + (dz / sxz - dv / sxv) * t;
            float r = LerpAngle(Ang(new Vector2(v[0], v[3])), Ang(new Vector2(z[0], z[3])), t);
            float c = Mathf.Cos(r), n = Mathf.Sin(r);
            return new[] { sx * c, -sy * n, v[2] + (z[2] - v[2]) * t, sx * n, sy * c, v[5] + (z[5] - v[5]) * t };
        }

        /// <summary>The rigid arm: arm 0 of the loop's first frame straightened at the elbow, in the upper arm's space.</summary>
        private sealed class Rig
        {
            public readonly Dictionary<KAnimHashedString, float[]> Parts = new Dictionary<KAnimHashedString, float[]>();
            public readonly Vector2 Wrist;

            public Rig(List<El> f0)
            {
                float[] mu = f0[Nth(f0, Upper, 0)].M, ml = f0[Nth(f0, Lower, 0)].M, mh = f0[Nth(f0, Hand, 0)].M;
                float[] iu = Invert(mu);
                Vector2 elbow = Pos(ml), wrist = Pos(mh);
                float u = Ang(elbow - Pos(mu)), f = Ang(wrist - elbow);
                foreach (KAnimHashedString s in RigParts)
                {
                    int i = Nth(f0, s, 0);
                    if (i < 0) continue;
                    float[] m = f0[i].M;
                    bool fore = s != Upper && s != Sleeve;
                    Parts[s] = Mul(iu, fore ? Rot(m, u - f, RotateAbout(Pos(m), u - f, elbow)) : m);
                }
                Vector2 wr = RotateAbout(wrist, u - f, elbow);
                float det = mu[0] * mu[4] - mu[1] * mu[3], x = wr.x - mu[2], y = wr.y - mu[5];
                Wrist = new Vector2((mu[4] * x - mu[1] * y) / det, (-mu[3] * x + mu[0] * y) / det);
            }
        }

        private static void Zombie(List<El> el, Rig r, float weight, float phase, bool zits)
        {
            float w = Ease(weight);
            for (int arm = 0; arm < 2; arm++)
            {
                int up = Nth(el, Upper, arm), ha = Nth(el, Hand, arm);
                if (up < 0 || ha < 0 || w <= 0f) continue;
                float[] mu = el[up].M;
                // Where each shoulder sits when the arms are out; the shift follows w^3 so a rising arm keeps its shoulder.
                float ws = w * w * w;
                Vector2 sh = new Vector2(mu[2] + ws * (arm == 0 ? FrontShoulder : BackShoulder), mu[5] - ws * ShoulderLift);
                float target = -(Lean + (arm == 0 ? NearUp : FarUp)) * Mathf.Deg2Rad, a = LerpAngle(90f * Mathf.Deg2Rad, target, w);
                // Below Settle each part moves onto the game's own part, so the game's arm takes over where ours is.
                float k = Mathf.Min(1f, w / Settle);
                float[] arms = Rot(Identity, a - Ang(r.Wrist), sh);
                // Targets: the rigid arm's parts, and the game's glove carried by the straight forearm as the walk
                // carries it, turned at the wrist (its pivot) to lie along the forearm, swaying with the bob.
                for (int p = 0; p < Chain.Length; p++)
                {
                    chainAt[p] = Nth(el, Chain[p], arm);
                    chainGame[p] = chainAt[p] >= 0 ? el[chainAt[p]].M : null;
                    chainOurs[p] = chainAt[p] >= 0 && r.Parts.TryGetValue(Chain[p], out float[] part) ? Mul(arms, part) : null;
                }
                float[] hz = chainOurs[HandLink];
                if (hz != null)
                {
                    float d = w * (Align + SwayHand * Mathf.Sin(2f * phase + arm)) * Mathf.Deg2Rad;
                    chainOurs[HandLink] = Rot(hz, d, Pos(hz));
                }
                // While settling each part blends relative to its parent (upper arm, forearm), so the elbow, cuffs and
                // glove stay on the arm while it turns; the upper arm blends on its own.
                for (int p = 0; p < Chain.Length; p++)
                {
                    int i = chainAt[p];
                    if (i < 0 || chainOurs[p] == null) continue;
                    int q = ChainParent[p];
                    if (q < 0 || chainAt[q] < 0 || chainOurs[q] == null)
                    {
                        el[i].M = Blend(chainGame[p], chainOurs[p], k);
                    }
                    else
                    {
                        float[] rel = Blend(Mul(Invert(chainGame[q]), chainGame[p]), Mul(Invert(chainOurs[q]), chainOurs[p]), k);
                        el[i].M = Mul(el[chainAt[q]].M, rel);
                    }
                    if (k > 0.5f) el[i].Frame = p == HandLink ? OpenHand : 0;
                }
            }
            // Lean: everything but the legs turns forward about the hips (the middle of the leg pivots).
            Vector2 hip = Vector2.zero;
            int n = 0;
            foreach (El e in el)
            {
                if (e.Symbol == Leg) { hip += Pos(e.M); n++; }
            }
            if (n > 0 && w > 0f)
            {
                hip /= n;
                float a = w * Lean * Mathf.Deg2Rad;
                foreach (El e in el)
                {
                    if (e.Symbol == Leg || e.Symbol == LegSkin || e.Symbol == Foot || e.Symbol == Pivot) continue;
                    e.M = Rot(e.M, a, RotateAbout(Pos(e.M), a, hip));
                }
            }
            // The face: our mouth in the mouth's place; the eyes element stays (hidden) for anything that follows it, ours
            // drawn just behind it.
            int mouth = Nth(el, Mouth, 0);
            if (mouth >= 0) el[mouth].Frame = frames[(int)Part.Mouth];
            int eyes = Nth(el, Eyes, 0);
            if (eyes >= 0)
            {
                el.Insert(eyes + 1, new El { Symbol = Mouth, Frame = frames[(int)Part.Eyes], M = el[eyes].M, Alpha = el[eyes].Alpha });
                el[eyes].Alpha = 0f;
            }
            // The spots on the head shape, in front of the head effect: the game's Zombie Spores face covers the head with a
            // pale mask there (headfx_spores).
            int head = Nth(el, Head, 0), fx = Nth(el, HeadFx, 0);
            if (zits && head >= 0)
            {
                el.Insert(fx >= 0 && fx < head ? fx : head, new El { Symbol = Head, Frame = frames[(int)Part.Zits], M = el[head].M, Alpha = el[head].Alpha });
            }
        }

        // ---- The look on a Duplicant ---------------------------------------------------------------------

        /// <summary>Puts the zombie look (parts, stage-4 tint) on a Duplicant or takes it off; the walk override is the caller's.</summary>
        internal static void SetLook(KBatchedAnimController anim, bool on, bool overgrownLook)
        {
            SymbolOverrideController soc = anim.GetComponent<SymbolOverrideController>();
            if (soc == null)
            {
                return;
            }
            if (on)
            {
                looks[soc] = overgrownLook;
            }
            else
            {
                looks.Remove(soc);
            }
            Color tint = on && overgrownLook ? Color.Lerp(Color.white, Sick, SickStrength) : Color.white;
            foreach (KAnimHashedString s in Skin)
            {
                anim.SetSymbolTint(s, tint);
            }
            anim.SetSymbolTint(HeadFx, on && overgrownLook ? MaskTint : Color.white);
            soc.MarkDirty();
        }

        /// <summary>After the game's overrides (and faces): our parts on a Duplicant wearing the look.</summary>
        internal static void AfterOverrides(SymbolOverrideController __instance)
        {
            if (looks.Count == 0 || !looks.ContainsKey(__instance))
            {
                return;
            }
            try
            {
                Write(__instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermsAbsorbed.ZombieLook", e);
            }
        }

        private static void Write(SymbolOverrideController soc)
        {
            KBatchedAnimController anim = soc.animController;
            KAnimBatch batch = anim != null ? anim.GetBatch() : null;
            if (batch == null || group == null || anim.batchGroupID != group.groupID)
            {
                return;
            }
            Texture2D texture = Atlas();
            int atlasIdx = texture != null ? AtlasIndex(batch, soc, anim, texture) : -1;
            Accessorizer accessorizer = soc.GetComponent<Accessorizer>();
            for (int p = 0; p < partFrames.Length; p++)
            {
                KAnim.Build.SymbolFrameInstance part = partFrames[p];
                part.buildImageIdx = atlasIdx;
                // Without a texture slot for our parts (a Duplicant already showing many outfit pieces), or for a mouth
                // set drawn with more than a mouth, the Duplicant's own Zombie face; no spots then.
                bool own = atlasIdx < 0 || (p == (int)Part.Mouth && OwnMouthSets.Contains(Set(accessorizer, Db.Get().AccessorySlots.Mouth)?.hash ?? default));
                if (own && !OwnFace(p, accessorizer, soc, batch, anim, out part))
                {
                    part = default;
                }
                anim.SetSymbolOverride(instances[p], ref part);
            }
        }

        /// <summary>
        /// Mouth sets drawn with more than a mouth (mouth_008: Higby's mustache; mouth_006: a bionic's screen mouth). No
        /// facial-hair symbol exists to draw over ours, so such a Duplicant keeps its own set's Zombie face mouth.
        /// </summary>
        private static readonly HashSet<KAnimHashedString> OwnMouthSets = new HashSet<KAnimHashedString> { "mouth_006", "mouth_008" };
        private static readonly int[] zombieFaceFrames = { -2, -2 };

        private static KAnim.Build.Symbol Set(Accessorizer accessorizer, AccessorySlot slot) =>
            accessorizer != null ? accessorizer.GetAccessory(slot)?.symbol : null;

        /// <summary>The Duplicant's own eyes or mouth of the game's Zombie face for one of our parts (none for the spots).</summary>
        private static bool OwnFace(int p, Accessorizer accessorizer, SymbolOverrideController soc, KAnimBatch batch, KBatchedAnimController anim,
            out KAnim.Build.SymbolFrameInstance face)
        {
            face = default;
            if (p == (int)Part.Zits)
            {
                return false;
            }
            bool eyes = p == (int)Part.Eyes;
            KAnim.Build.Symbol set = Set(accessorizer, eyes ? Db.Get().AccessorySlots.Eyes : Db.Get().AccessorySlots.Mouth);
            int frame = ZombieFaceFrame(eyes ? Eyes : Mouth, eyes ? 0 : 1);
            if (set == null || frame < 0 || frame >= set.numFrames)
            {
                return false;
            }
            KBatchGroupData data = KAnimBatchManager.Instance().GetBatchGroupData(set.build.batchTag);
            face = data.symbolFrameInstances[set.firstFrameIdx + frame];
            face.buildImageIdx = AtlasIndex(batch, soc, anim, set.build.GetTexture(0));
            return face.buildImageIdx >= 0;
        }

        /// <summary>The frame of a face symbol in the game's Zombie face (its anim in head_master_swap_kanim, read as FaceGraph reads it), or -1.</summary>
        private static int ZombieFaceFrame(KAnimHashedString symbol, int cache)
        {
            if (zombieFaceFrames[cache] != -2)
            {
                return zombieFaceFrames[cache];
            }
            zombieFaceFrames[cache] = -1;
            KAnimFileData shapes = Assets.GetAnim("head_master_swap_kanim").GetData();
            KBatchGroupData g = KAnimBatchManager.Instance().GetBatchGroupData(shapes.animBatchTag);
            KAnim.Anim zombie = null;
            for (int i = 0; i < shapes.animCount && zombie == null; i++)
            {
                if (shapes.GetAnim(i).hash == Db.Get().Faces.Zombie.hash) zombie = shapes.GetAnim(i);
            }
            if (zombie != null && g.TryGetFrame(zombie.firstFrameIdx, out KAnim.Anim.Frame f))
            {
                for (int e = 0; e < f.numElements; e++)
                {
                    if (g.GetFrameElement(f.firstElementIdx + e).symbol == symbol)
                    {
                        zombieFaceFrames[cache] = g.GetFrameElement(f.firstElementIdx + e).frame;
                        break;
                    }
                }
            }
            return zombieFaceFrames[cache];
        }

        /// <summary>The atlas index of a texture for this Duplicant: the batch's, else its own list (added when there is room).</summary>
        private static int AtlasIndex(KAnimBatch batch, SymbolOverrideController soc, KBatchedAnimController anim, Texture2D texture)
        {
            int idx = batch.atlases.GetAtlasIdx(texture);
            if (idx >= 0) return idx;
            KAnimBatch.AtlasList own = soc.GetAtlasList();
            idx = own.GetAtlasIdx(texture);
            if (idx >= 0) return idx;
            if (batch.atlases.Count + own.Count >= KAnimBatchManager.MaxAtlasesByMaterialType[(int)anim.materialType])
            {
                if (!atlasFull)
                {
                    atlasFull = true;
                    Log.Warn("GermsAbsorbed: no atlas slot left for the zombie look on " + anim.name);
                }
                return -1;
            }
            return own.Add(texture);
        }

        /// <summary>The parts packed in one texture, built on first use (the spots take the head shape's tint, as on the skin).</summary>
        private static Texture2D Atlas()
        {
            if (atlas != null || atlasFailed)
            {
                return atlas;
            }
            atlasFailed = true;
            Texture2D[] parts = new Texture2D[PartResources.Length];
            try
            {
                for (int p = 0; p < parts.Length; p++)
                {
                    parts[p] = PUIUtils.LoadSprite(typeof(ZombieWalk).Assembly, "GravitasToolkit.Features.GermsAbsorbed." + PartResources[p]).texture;
                }
                Texture2D packed = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "gt_zombie_parts", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                Rect[] rects = packed.PackTextures(parts, 4, 1024, false);
                for (int p = 0; p < parts.Length; p++)
                {
                    Rect u = rects[p];
                    float[] box = PartBoxes[p];
                    // The game's frames pair the box's top (y down) with the texture's top row (v up).
                    partFrames[p] = new KAnim.Build.SymbolFrameInstance
                    {
                        duration = 1,
                        bboxMin = new Vector2(box[0], box[1]),
                        bboxMax = new Vector2(box[2], box[3]),
                        uvMin = new Vector2(u.xMin, u.yMax),
                        uvMax = new Vector2(u.xMax, u.yMin),
                        symbolIdx = -1,
                    };
                }
                atlas = packed;
                atlasFailed = false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermsAbsorbed.ZombieParts", e);
            }
            finally
            {
                foreach (Texture2D t in parts)
                {
                    if (t != null) UnityEngine.Object.Destroy(t);
                }
            }
            return atlas;
        }

        // ---- The stop -----------------------------------------------------------------------------------

        /// <summary>Records whether the zombie walk plays when a stop comes (the game then plays the idle at once).</summary>
        internal static void BeforeStop(Navigator __instance, bool play_idle, out bool __state)
        {
            __state = false;
            if (!play_idle || looks.Count == 0 || !GermsAbsorbed.On)
            {
                return;
            }
            try
            {
                KAnim.Anim current = __instance.animController.CurrentAnim;
                KAnimFileData file = current?.animFile;
                __state = file != null && (file == walk?.GetData() || file == overgrown?.GetData()) && current.name != PstAnim;
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermsAbsorbed.ZombieStop", e);
            }
        }

        /// <summary>The arms lower (our pst) before the idle the game asked for.</summary>
        internal static void AfterStop(Navigator __instance, bool __state)
        {
            if (!__state)
            {
                return;
            }
            try
            {
                KAnimControllerBase anim = __instance.animController;
                anim.Play(PstAnim);
                anim.Queue(__instance.NavGrid.GetIdleAnim(__instance.CurrentNavType), KAnim.PlayMode.Loop);
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermsAbsorbed.ZombieStop", e);
            }
        }
    }
}
