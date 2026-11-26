using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using Unity.Collections;
using UnityEngine;

namespace GravitasToolkit.Features.Loading
{
    /// <summary>
    /// One Duplicant's animations, copied out of the game into plain memory so that the loading-screen
    /// thread can draw them without Unity. Nothing is shipped with the mod: the pictures and the
    /// animation data are the game's own, read at run time.
    ///
    /// How the game stores a Duplicant (all of it shader-driven, so re-done here on the CPU):
    ///  - An animation is a list of frames; a frame is a list of elements; an element names a symbol
    ///    ("snapTo_hair", "torso", ...), a frame number of that symbol, a 2x3 transform and an alpha.
    ///  - A symbol frame is a rectangle of an atlas texture plus the box it fills in animation space
    ///    (animation units, y pointing down, origin at the Duplicant's feet).
    ///  - Which picture a symbol shows depends on the Duplicant: each accessory slot (hair, eyes,
    ///    head shape, torso...) replaces one target symbol with a symbol from a "swap" atlas, chosen
    ///    from the personality's numbers. Symbols without an accessory come from the default body.
    /// The corners of an element are its symbol frame's box pushed through the element's transform.
    /// </summary>
    internal sealed class DupeArt
    {
        /// <summary>One textured quad of a frame.</summary>
        internal sealed class Part
        {
            public Bitmap32 Image;
            // Image pixel (u, v) from its top-left -> animation space (x right, y down, origin at the feet).
            public float M00, M01, M10, M11, Tx, Ty;
            public byte Alpha;
        }

        internal sealed class Clip
        {
            /// <summary>Per frame, the parts in drawing order (back to front).</summary>
            public Part[][] Frames;
            public float FrameRate;
            public float Duration => Frames.Length / FrameRate;
        }

        public string Name;
        public Clip Idle, Walk, Fall, Cheer, Wave, Shock;
        /// <summary>Extent of the idle pose above the feet, in animation units.</summary>
        public float Height = 300f;

        // The Duplicant's standard animation files, in the game's order; walking and falling are in one of them.
        private static readonly string[] BaseFiles =
        {
            "anim_idles_default_kanim", "anim_loco_new_kanim", "anim_construction_default_kanim",
        };

        private static readonly string[] IdleFiles = { "anim_idles_default_kanim" };
        private static readonly string[] CheerFiles = { "anim_cheer_kanim" };
        private static readonly string[] WaveFiles = { "anim_react_wave_kanim" };
        private static readonly string[] ShockFiles = { "anim_react_shock_kanim" };

        // Symbols a plain Duplicant never shows (hat, suit attachment points, optional clothing).
        private static readonly string[] HiddenSymbols =
        {
            "snapTo_hat", "snapTo_hat_hair", "snapTo_headfx", "snapTo_chest", "snapTo_neck", "snapTo_goggles",
            "snapTo_pivot", "snapTo_rgtHand", "necklace", "skirt",
        };

        /// <summary>Builds the art for one personality. Main thread. Returns null if the game's data does not have the expected shape.</summary>
        public static DupeArt Capture(string name, Personality personality, SpriteReader reader)
        {
            try
            {
                Look look = Look.For(personality);
                if (look == null)
                {
                    return null;
                }
                DupeArt art = new DupeArt { Name = name };
                art.Idle = CaptureClip(look, reader, IdleFiles, "idle_default");
                if (art.Idle == null)
                {
                    return null;
                }
                art.Walk = CaptureClip(look, reader, BaseFiles, "floor_floor_1_0_loop");
                art.Fall = CaptureClip(look, reader, BaseFiles, "fall_loop");
                art.Cheer = CaptureClip(look, reader, CheerFiles, "cheer_loop");
                art.Wave = CaptureClip(look, reader, WaveFiles, "react");
                art.Shock = CaptureClip(look, reader, ShockFiles, "react");

                // Height of the idle pose, for sizing and for the name above the head.
                float top = 0f;
                foreach (Part part in art.Idle.Frames[0])
                {
                    top = Math.Min(top, Math.Min(Math.Min(part.Ty, part.Ty + part.M10 * part.Image.Width),
                        Math.Min(part.Ty + part.M11 * part.Image.Height, part.Ty + part.M10 * part.Image.Width + part.M11 * part.Image.Height)));
                }
                if (top < -50f)
                {
                    art.Height = -top;
                }
                return art;
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeArt.Capture", e);
                return null;
            }
        }

        private static Clip CaptureClip(Look look, SpriteReader reader, string[] files, string animName)
        {
            foreach (string file in files)
            {
                if (!Assets.TryGetAnim(file, out KAnimFile animFile) || animFile == null)
                {
                    continue;
                }
                KAnimFileData data = animFile.GetData();
                for (int i = 0; i < data.animCount; i++)
                {
                    KAnim.Anim anim = data.GetAnim(i);
                    if (anim != null && anim.name == animName && anim.numFrames > 0 && anim.frameRate > 0f)
                    {
                        return CaptureClip(look, reader, KAnimBatchManager.Instance().GetBatchGroupData(data.animBatchTag), anim);
                    }
                }
            }
            return null;
        }

        private static Clip CaptureClip(Look look, SpriteReader reader, KBatchGroupData group, KAnim.Anim anim)
        {
            if (group == null)
            {
                return null;
            }
            // Long clips are cut: this is a toy, and every frame costs memory.
            int count = Math.Min(anim.numFrames, 90);
            Clip clip = new Clip { Frames = new Part[count][], FrameRate = anim.frameRate };
            List<Part> parts = new List<Part>(48);
            for (int f = 0; f < count; f++)
            {
                parts.Clear();
                if (group.TryGetFrame(anim.firstFrameIdx + f, out KAnim.Anim.Frame frame))
                {
                    // The game draws a frame's first element in front, so go through them backwards.
                    for (int k = frame.numElements - 1; k >= 0; k--)
                    {
                        KAnim.Anim.FrameElement element = group.GetFrameElement(frame.firstElementIdx + k);
                        Part part = look.Resolve(group, element, reader);
                        if (part != null)
                        {
                            parts.Add(part);
                        }
                    }
                }
                clip.Frames[f] = parts.ToArray();
            }
            return clip;
        }

        /// <summary>Which picture each symbol shows for one personality.</summary>
        private sealed class Look
        {
            private readonly Dictionary<KAnimHashedString, KAnim.Build.Symbol> overrides = new Dictionary<KAnimHashedString, KAnim.Build.Symbol>();
            private readonly HashSet<KAnimHashedString> hidden = new HashSet<KAnimHashedString>();
            private KAnim.Build body;

            public static Look For(Personality personality)
            {
                if (personality == null || !Assets.TryGetAnim("body_comp_default_kanim", out KAnimFile bodyFile) || bodyFile == null)
                {
                    return null;
                }
                Look look = new Look { body = bodyFile.GetData().build };
                if (look.body == null)
                {
                    return null;
                }
                foreach (string symbol in HiddenSymbols)
                {
                    look.hidden.Add(new KAnimHashedString(symbol));
                }

                // The same list the game's own main-menu Duplicants use.
                Database.AccessorySlots slots = Db.Get().AccessorySlots;
                KCompBuilder.BodyData bodyData = MinionStartingStats.CreateBodyData(personality);
                look.Add(slots.Hair.Lookup(bodyData.hair));
                look.Add(slots.Eyes.Lookup(bodyData.eyes));
                look.Add(slots.HeadShape.Lookup(bodyData.headShape));
                look.Add(slots.Mouth.Lookup(bodyData.mouth));
                look.Add(slots.Body.Lookup(bodyData.body));
                look.Add(slots.Arm.Lookup(bodyData.arms));
                look.Add(slots.ArmLower.Lookup(bodyData.armslower));
                look.Add(slots.Belt.Lookup(bodyData.belt));
                look.Add(slots.Hand.Lookup(bodyData.hand));
                look.Add(slots.Neck.Lookup(bodyData.neck));
                look.Add(slots.Cuff.Lookup(bodyData.cuff));
                look.Add(slots.Pelvis.Lookup(bodyData.pelvis));
                look.Add(slots.Leg.Lookup(bodyData.legs));
                look.Add(slots.Foot.Lookup(bodyData.foot));
                look.Add(slots.ArmLowerSkin.Lookup(bodyData.armLowerSkin));
                look.Add(slots.ArmUpperSkin.Lookup(bodyData.armUpperSkin));
                look.Add(slots.LegSkin.Lookup(bodyData.legSkin));
                return look.overrides.Count >= 4 ? look : null; // no head parts found: not a Duplicant this code can draw
            }

            private void Add(Accessory accessory)
            {
                if (accessory != null && accessory.symbol != null && accessory.slot != null)
                {
                    overrides[accessory.slot.targetSymbolId] = accessory.symbol;
                    hidden.Remove(accessory.slot.targetSymbolId);
                }
            }

            public Part Resolve(KBatchGroupData group, KAnim.Anim.FrameElement element, SpriteReader reader)
            {
                if (hidden.Contains(element.symbol) || element.multAlpha <= 0.004f)
                {
                    return null;
                }
                // The symbol as the animation knows it, and which of its frames the element wants.
                KAnim.Build.Symbol target = group.GetSymbol(element.symbol);
                if (target == null)
                {
                    return null;
                }
                int absolute = target.GetFrameIdx(element.frame);
                if (absolute < 0)
                {
                    return null;
                }
                int ordinal = absolute - target.firstFrameIdx;

                // The symbol that supplies the picture: the Duplicant's accessory, else the default body, else itself.
                KAnim.Build.Symbol source;
                bool replaced = true;
                if (!overrides.TryGetValue(element.symbol, out source) || source == null)
                {
                    source = body.GetSymbol(element.symbol);
                    if (source == null)
                    {
                        source = target;
                        replaced = false;
                    }
                }
                if (source.build == null || source.numFrames <= 0)
                {
                    return null;
                }
                KBatchGroupData sourceGroup = KAnimBatchManager.Instance().GetBatchGroupData(source.build.batchTag);
                if (sourceGroup == null)
                {
                    return null;
                }
                KAnim.Build.SymbolFrameInstance symbolFrame =
                    sourceGroup.GetSymbolFrameInstance(source.firstFrameIdx + Math.Min(ordinal, source.numFrames - 1));
                if (symbolFrame.symbolIdx < 0)
                {
                    return null;
                }
                // A replaced symbol always uses its build's first atlas (as the game does); otherwise the frame says which.
                Texture2D texture = replaced || symbolFrame.buildImageIdx < 0
                    ? source.build.GetTexture(0)
                    : sourceGroup.GetTexure(symbolFrame.buildImageIdx);
                if (texture == null)
                {
                    return null;
                }
                Bitmap32 image = reader.Read(texture, symbolFrame.uvMin, symbolFrame.uvMax);
                if (image == null)
                {
                    return null;
                }

                // Image pixel -> the symbol frame's box -> through the element's transform.
                float boxX = symbolFrame.bboxMin.x, boxY = symbolFrame.bboxMin.y;
                float scaleX = (symbolFrame.bboxMax.x - boxX) / image.Width;
                float scaleY = (symbolFrame.bboxMax.y - boxY) / image.Height;
                Matrix2x3 m = element.transform;
                return new Part
                {
                    Image = image,
                    M00 = m.m00 * scaleX,
                    M01 = m.m01 * scaleY,
                    M10 = m.m10 * scaleX,
                    M11 = m.m11 * scaleY,
                    Tx = m.m00 * boxX + m.m01 * boxY + m.m02,
                    Ty = m.m10 * boxX + m.m11 * boxY + m.m12,
                    Alpha = (byte)Mathf.Clamp(Mathf.RoundToInt(element.multAlpha * 255f), 0, 255),
                };
            }
        }
    }

    /// <summary>
    /// Pictures for the toys: the icons of some of the game's space artifacts (the Rubik's cube, the
    /// teapot...). Each icon is one symbol of an artifact animation file, named like its "ui" animation.
    /// </summary>
    internal static class ToyArt
    {
        // Animation file, icon symbol. The first is always used when present; the rest are drawn at random.
        private static readonly string[][] Candidates =
        {
            new[] { "artifacts_kanim", "ui_rubiks_cube" },
            new[] { "artifacts_kanim", "ui_teapot" },
            new[] { "artifacts_kanim", "ui_coffee_mug" },
            new[] { "artifacts_kanim", "ui_saxophone" },
            new[] { "artifacts_kanim", "ui_brick_phone" },
            new[] { "artifacts_kanim", "ui_egg_rock_rainbow" },
            new[] { "artifacts_kanim", "ui_blender" },
            new[] { "artifacts_2_kanim", "ui_honey_jar" },
        };

        /// <summary>Up to <paramref name="count"/> toy pictures. Main thread.</summary>
        public static Bitmap32[] Capture(SpriteReader reader, System.Random random, int count)
        {
            List<Bitmap32> toys = new List<Bitmap32>();
            List<int> order = new List<int>();
            for (int i = 1; i < Candidates.Length; i++)
            {
                order.Insert(random.Next(order.Count + 1), i);
            }
            order.Insert(0, 0);
            foreach (int index in order)
            {
                if (toys.Count >= count)
                {
                    break;
                }
                try
                {
                    Bitmap32 image = Read(reader, Candidates[index][0], Candidates[index][1]);
                    if (image != null)
                    {
                        toys.Add(image);
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("ToyArt." + Candidates[index][1], e);
                }
            }
            return toys.ToArray();
        }

        private static Bitmap32 Read(SpriteReader reader, string file, string symbolName)
        {
            if (!Assets.TryGetAnim(file, out KAnimFile animFile) || animFile == null)
            {
                return null;
            }
            KAnim.Build build = animFile.GetData().build;
            KAnim.Build.Symbol symbol = build == null ? null : build.GetSymbol(new KAnimHashedString(symbolName));
            if (symbol == null || symbol.numFrames <= 0)
            {
                return null;
            }
            KBatchGroupData group = KAnimBatchManager.Instance().GetBatchGroupData(build.batchTag);
            Texture2D texture = build.GetTexture(0);
            if (group == null || texture == null)
            {
                return null;
            }
            KAnim.Build.SymbolFrameInstance frame = group.GetSymbolFrameInstance(symbol.firstFrameIdx);
            return frame.symbolIdx < 0 ? null : reader.Read(texture, frame.uvMin, frame.uvMax);
        }
    }

    /// <summary>
    /// Copies rectangles of the game's atlas textures into memory. The atlases are not readable from
    /// script, so each one is drawn once to a render target and the wanted rectangles are read from
    /// that. Only the pieces a Duplicant uses are copied, not whole atlases (they can be 4096 square).
    /// Main thread; call <see cref="Release"/> when a capture is finished. Pieces are kept for later loads.
    /// </summary>
    internal sealed class SpriteReader
    {
        private readonly Dictionary<Texture, RenderTexture> targets = new Dictionary<Texture, RenderTexture>();
        private readonly Dictionary<string, Bitmap32> cache = new Dictionary<string, Bitmap32>();
        private Texture2D scratch;

        public Bitmap32 Read(Texture2D texture, Vector2 uvMin, Vector2 uvMax)
        {
            // Prefer the high-resolution copy the game streams in; the coordinates are fractions, so either works.
            Texture source = texture;
            try
            {
                if (StreamedTextures.AreBundlesLoaded())
                {
                    Texture2D sharp = StreamedTextures.GetTexture(texture.name);
                    if (sharp != null)
                    {
                        source = sharp;
                    }
                }
            }
            catch (Exception)
            {
                // Keep the standard texture.
            }

            int width = source.width, height = source.height;
            // In Unity's bottom-up pixel coordinates; uvMin.y is the top edge.
            int x0 = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(uvMin.x, uvMax.x) * width), 0, width - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(uvMin.x, uvMax.x) * width), x0 + 1, width);
            int y0 = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(uvMin.y, uvMax.y) * height), 0, height - 1);
            int y1 = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(uvMin.y, uvMax.y) * height), y0 + 1, height);
            int w = x1 - x0, h = y1 - y0;

            string key = source.GetInstanceID() + ":" + x0 + ":" + y0 + ":" + w + ":" + h;
            if (cache.TryGetValue(key, out Bitmap32 cached))
            {
                return cached;
            }

            if (!targets.TryGetValue(source, out RenderTexture target))
            {
                target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(source, target);
                targets[source] = target;
            }
            if (scratch == null || scratch.width < w || scratch.height < h)
            {
                if (scratch != null)
                {
                    UnityEngine.Object.Destroy(scratch);
                }
                scratch = new Texture2D(Mathf.NextPowerOfTwo(Math.Max(w, 256)), Mathf.NextPowerOfTwo(Math.Max(h, 256)), TextureFormat.RGBA32, false);
            }

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            scratch.ReadPixels(new Rect(x0, y0, w, h), 0, 0, false);
            RenderTexture.active = previous;

            NativeArray<Color32> pixels = scratch.GetRawTextureData<Color32>();
            int stride = scratch.width;
            Bitmap32 bitmap = new Bitmap32(w, h);
            uint[] dst = bitmap.Pixels;
            for (int y = 0; y < h; y++)
            {
                int srcRow = (h - 1 - y) * stride; // flip to top-down
                int dstRow = y * w;
                for (int x = 0; x < w; x++)
                {
                    Color32 c = pixels[srcRow + x];
                    uint a = c.a;
                    dst[dstRow + x] = (a << 24) | ((c.r * a / 255) << 16) | ((c.g * a / 255) << 8) | (c.b * a / 255);
                }
            }
            cache[key] = bitmap;
            return bitmap;
        }

        /// <summary>Frees the render targets. The copied pieces stay cached.</summary>
        public void Release()
        {
            foreach (RenderTexture target in targets.Values)
            {
                RenderTexture.ReleaseTemporary(target);
            }
            targets.Clear();
            if (scratch != null)
            {
                UnityEngine.Object.Destroy(scratch);
                scratch = null;
            }
        }
    }
}
