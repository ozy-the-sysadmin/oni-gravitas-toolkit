using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using GravitasToolkit.Core.Ui;
using UnityEngine;

namespace GravitasToolkit.Features.Blueprints.Ui
{
    /// <summary>
    /// Draws a blueprint with the game's own art into one RenderTexture, redrawn only when the layer
    /// selection or the highlight changes; pan and zoom only move and scale the image.
    ///
    /// <para>Buildings and utilities: frame 0 of the kanim (the composer described in <see cref="BlueprintDrawing"/>),
    /// composed here directly into the drawing: each frame element's symbol quad (bbox corners, symbol units) goes
    /// through the element's Matrix2x3, then the controller's transform as KBatchedAnimController.GetTransformMatrix
    /// builds it: flip, scale (0.005 per anim unit, y negated), rotation about the Rotatable pivot, then the anim
    /// origin (cell bottom centre) plus the Rotatable offset. Elements are drawn last to first (the first is on top).
    /// The per-(anim, anim name, hidden caps) quad lists are cached for the viewer's session and released with it.
    /// Tiles: the def's BlockTileAtlas item chosen by BlueprintDrawing, as BlockTileRenderer meshes it. Missing-mod parts: a box
    /// with "?"; unavailable DLC parts: an unnamed grey box. A building whose kanim cannot be composed falls back to its
    /// build-menu icon (Def.GetUISprite) stretched over the footprint, and is counted in <see cref="FallbackCount"/>.</para>
    /// </summary>
    internal sealed class BpRenderer
    {
        public const float Margin = 1f;
        private const float AnimToCell = 0.005f;
        private const int MaxTexture = 2048;
        private const float FaintAlpha = 0.28f;

        private struct Quad
        {
            public Texture Texture;
            public Vector2 P0;
            public Vector2 P1;
            public Vector2 P2;
            public Vector2 P3;
            public Vector2 Uv0;
            public Vector2 Uv1;
            public Vector2 Uv2;
            public Vector2 Uv3;
            public float Alpha;
        }

        private struct AnimKey : IEquatable<AnimKey>
        {
            public KAnimFile Anim;
            public string Name;
            public int Caps;

            public bool Equals(AnimKey other) => Anim == other.Anim && Name == other.Name && Caps == other.Caps;

            public override bool Equals(object obj) => obj is AnimKey other && Equals(other);

            public override int GetHashCode() => ((Anim != null ? Anim.GetInstanceID() : 0) * 397) ^ (Name != null ? Name.GetHashCode() : 0) ^ (Caps << 24);
        }

        /// <summary>A label the UI puts over the drawing (port labels and "?" boxes), in blueprint cells.</summary>
        public struct Label
        {
            public Vector2 Cell;
            public string Text;
            public Color Colour;
            public PortSide Side;
            public bool IsPort;
        }

        private static readonly Dictionary<AnimKey, Quad[]> quadCache = new Dictionary<AnimKey, Quad[]>();
        private static readonly HashSet<string> warnedAnims = new HashSet<string>();
        private static Material material;
        private static readonly int[] capHashes = new int[12];
        private static bool capsReady;

        private readonly Blueprint bp;
        private readonly List<Quad> scratch = new List<Quad>(64);
        private Texture currentTexture;
        private bool drawing;

        public RenderTexture Texture { get; private set; }

        /// <summary>Pixels per cell of <see cref="Texture"/>.</summary>
        public int Ppc { get; private set; }

        public int FallbackCount { get; private set; }

        public readonly List<Label> Labels = new List<Label>();

        /// <summary>Pipe contents legend of the last render (element name -> colour); empty name = "empty when saved".</summary>
        public readonly List<KeyValuePair<string, Color>> Legend = new List<KeyValuePair<string, Color>>();

        public BpRenderer(Blueprint bp)
        {
            this.bp = bp;
            int span = Mathf.Max(bp.Width, bp.Height) + 2 * (int)Margin;
            Ppc = Mathf.Clamp(MaxTexture / Mathf.Max(1, span), 6, 48);
        }

        public int PixelWidth => Mathf.CeilToInt((bp.Width + 2f * Margin) * Ppc);

        public int PixelHeight => Mathf.CeilToInt((bp.Height + 2f * Margin) * Ppc);

        public static void ReleaseCache()
        {
            quadCache.Clear();
        }

        public void Release()
        {
            if (Texture != null)
            {
                Texture.Release();
                UnityEngine.Object.Destroy(Texture);
                Texture = null;
            }
        }

        private static Material Material
        {
            get
            {
                if (material == null)
                {
                    material = new Material(UnityEngine.UI.Graphic.defaultGraphicMaterial)
                    {
                        name = "BlueprintsDrawing",
                        hideFlags = HideFlags.HideAndDontSave,
                    };
                }
                return material;
            }
        }

        /// <summary>Redraws everything. <paramref name="selected"/>: the layer selection (All = every layer at full
        /// strength); other layers are drawn faint underneath. <paramref name="highlight"/>: parts to outline in pink.</summary>
        public void Render(byte selected, ICollection<int> highlight)
        {
            if (Texture == null)
            {
                Texture = new RenderTexture(PixelWidth, PixelHeight, 0, RenderTextureFormat.ARGB32)
                {
                    name = "BlueprintsDrawing",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave,
                };
                Texture.Create();
            }
            Labels.Clear();
            Legend.Clear();
            FallbackCount = 0;
            BlueprintAnalysis analysis = BlueprintAnalysis.For(bp);
            BlueprintDrawing data = BlueprintDrawing.For(bp);
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = Texture;
            GL.PushMatrix();
            try
            {
                GL.LoadPixelMatrix(0f, Texture.width, 0f, Texture.height);
                GL.Clear(true, true, BpColors.Canvas);
                currentTexture = null;
                drawing = false;
                Rect(0f, 0f, bp.Width, bp.Height, BpColors.Board);
                Grid();
                Context();
                bool all = selected == BlueprintLayers.All || selected == analysis.PresentLayers();
                IReadOnlyList<Drawable> ordered = data.Ordered;
                if (!all)
                {
                    for (int i = 0; i < ordered.Count; i++)
                    {
                        if (!BlueprintLayers.Contains(selected, ordered[i].Layer))
                        {
                            Draw(ordered[i], analysis, FaintAlpha, false);
                        }
                    }
                }
                for (int i = 0; i < ordered.Count; i++)
                {
                    if (all || BlueprintLayers.Contains(selected, ordered[i].Layer))
                    {
                        Draw(ordered[i], analysis, 1f, true);
                    }
                }
                if (highlight != null && highlight.Count > 0)
                {
                    Color pink = UiPalette.WithAlpha(BpColors.PinkActive, 0.45f);
                    foreach (int index in highlight)
                    {
                        if (index >= 0 && index < analysis.Parts.Count)
                        {
                            foreach (Vector2I c in analysis.Parts[index].Cells)
                            {
                                Rect(c.x + 0.04f, c.y + 0.04f, 0.92f, 0.92f, pink);
                            }
                        }
                    }
                }
                if (!all)
                {
                    Contents(analysis, selected);
                }
                Ports(all ? BlueprintLayers.All : selected);
                End();
            }
            catch (Exception e)
            {
                End();
                Log.WarnOnce("Blueprints.Ui.Render", e);
            }
            finally
            {
                GL.PopMatrix();
                RenderTexture.active = previous;
            }
        }

        // ---- Primitives ---------------------------------------------------------------------------------

        private Vector2 Px(Vector2 cell)
        {
            return new Vector2((cell.x + Margin) * Ppc, (cell.y + Margin) * Ppc);
        }

        private void Use(Texture texture)
        {
            if (texture == null)
            {
                texture = Texture2D.whiteTexture;
            }
            if (drawing && texture == currentTexture)
            {
                return;
            }
            End();
            Material.mainTexture = texture;
            Material.SetPass(0);
            GL.Begin(GL.QUADS);
            currentTexture = texture;
            drawing = true;
        }

        private void End()
        {
            if (drawing)
            {
                GL.End();
                drawing = false;
            }
        }

        private void Vertex(Vector2 cell, Vector2 uv)
        {
            Vector2 p = Px(cell);
            GL.TexCoord2(uv.x, uv.y);
            GL.Vertex3(p.x, p.y, 0f);
        }

        private void QuadCells(Texture texture, Color colour, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            Use(texture);
            GL.Color(colour);
            Vertex(a, ua);
            Vertex(b, ub);
            Vertex(c, uc);
            Vertex(d, ud);
        }

        /// <summary>A flat rectangle in cells (x, y bottom-left).</summary>
        private void Rect(float x, float y, float w, float h, Color colour)
        {
            QuadCells(Texture2D.whiteTexture, colour, new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h),
                Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
        }

        private void SpriteRect(Sprite sprite, float x, float y, float w, float h, Color colour, bool preserveAspect)
        {
            Texture2D tex = sprite.texture;
            UnityEngine.Rect r = sprite.textureRect;
            if (preserveAspect && r.width > 0f && r.height > 0f)
            {
                float aspect = r.width / r.height;
                if (w / h > aspect)
                {
                    float nw = h * aspect;
                    x += (w - nw) / 2f;
                    w = nw;
                }
                else
                {
                    float nh = w / aspect;
                    y += (h - nh) / 2f;
                    h = nh;
                }
            }
            Vector2 u0 = new Vector2(r.xMin / tex.width, r.yMin / tex.height);
            Vector2 u1 = new Vector2(r.xMax / tex.width, r.yMax / tex.height);
            QuadCells(tex, colour, new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h),
                u0, new Vector2(u1.x, u0.y), u1, new Vector2(u0.x, u1.y));
        }

        private void Grid()
        {
            if (Ppc < 8)
            {
                return;
            }
            Color line = BpColors.GridLine;
            float t = 1f / Ppc;
            for (int x = 0; x <= bp.Width; x++)
            {
                Rect(x - t / 2f, 0f, t, bp.Height, line);
            }
            for (int y = 0; y <= bp.Height; y++)
            {
                Rect(0f, y - t / 2f, bp.Width, t, line);
            }
        }

        /// <summary>Natural cells saved for context (never placed), drawn faintly in the element's colour.</summary>
        private void Context()
        {
            if (bp.ContextCells == null || bp.ContextPalette == null)
            {
                return;
            }
            Color[] colours = new Color[bp.ContextPalette.Length];
            for (int i = 0; i < colours.Length; i++)
            {
                colours[i] = UiPalette.WithAlpha(BlueprintDrawing.ElementColour(bp.ContextPalette[i]), 0.22f);
            }
            for (int y = 0; y < bp.Height; y++)
            {
                for (int x = 0; x < bp.Width; x++)
                {
                    byte index = bp.ContextCells[y * bp.Width + x];
                    if (index < colours.Length)
                    {
                        Rect(x, y, 1f, 1f, colours[index]);
                    }
                }
            }
        }

        // ---- Parts ----------------------------------------------------------------------------------------

        private void Draw(Drawable d, BlueprintAnalysis analysis, float alpha, bool labels)
        {
            Color tint = d.Planned ? new Color(0.72f, 0.85f, 1f, alpha * 0.85f) : new Color(1f, 1f, 1f, alpha);
            switch (d.Kind)
            {
                case DrawableKind.Tile:
                    if (!DrawTile(d, tint))
                    {
                        Fallback(d, tint);
                    }
                    break;
                case DrawableKind.Building:
                case DrawableKind.Utility:
                    if (!DrawAnim(d, tint))
                    {
                        Fallback(d, tint);
                    }
                    break;
                default:
                    Placeholder(d, analysis, alpha, labels);
                    break;
            }
        }

        private bool DrawTile(Drawable d, Color tint)
        {
            if (d.Atlas == null || d.Atlas.texture == null || d.Atlas.items == null || d.AtlasItem < 0 || d.AtlasItem >= d.Atlas.items.Length)
            {
                return false;
            }
            Vector4 box = d.Atlas.items[d.AtlasItem].uvBox;
            BlueprintDrawing.TileQuad(d.X, d.Y, d.TileBits, box, out UnityEngine.Rect quad, out Vector2 uvMin, out Vector2 uvMax);
            QuadCells(d.Atlas.texture, tint,
                new Vector2(quad.xMin, quad.yMin), new Vector2(quad.xMax, quad.yMin), new Vector2(quad.xMax, quad.yMax), new Vector2(quad.xMin, quad.yMax),
                uvMin, new Vector2(uvMax.x, uvMin.y), uvMax, new Vector2(uvMin.x, uvMax.y));
            return true;
        }

        private bool DrawAnim(Drawable d, Color tint)
        {
            if (d.Anim == null)
            {
                return false;
            }
            string name = d.AnimName;
            Quad[] quads = null;
            if (d.Planned && d.Kind == DrawableKind.Utility)
            {
                quads = Quads(d.Anim, name + "_place", d.HiddenCaps, false);
            }
            if (quads == null)
            {
                quads = Quads(d.Anim, name, d.HiddenCaps, true);
            }
            if (quads == null || quads.Length == 0)
            {
                return false;
            }
            float radians = d.RotationDegrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);
            Vector2 origin = d.AnimOrigin + d.Offset;
            for (int i = 0; i < quads.Length; i++)
            {
                Quad q = quads[i];
                Color c = tint;
                c.a *= q.Alpha;
                if (c.a <= 0.003f)
                {
                    continue;
                }
                QuadCells(q.Texture, c,
                    Place(q.P0, d, origin, cos, sin), Place(q.P1, d, origin, cos, sin), Place(q.P2, d, origin, cos, sin), Place(q.P3, d, origin, cos, sin),
                    q.Uv0, q.Uv1, q.Uv2, q.Uv3);
            }
            return true;
        }

        /// <summary>Anim units (y down) to blueprint cells, as KBatchedAnimController.GetTransformMatrix.</summary>
        private static Vector2 Place(Vector2 p, Drawable d, Vector2 origin, float cos, float sin)
        {
            float x = d.FlipX ? -p.x : p.x;
            float y = d.FlipY ? -p.y : p.y;
            Vector2 s = new Vector2(x * AnimToCell, -y * AnimToCell);
            if (d.RotationDegrees != 0f)
            {
                Vector2 v = s - d.Pivot;
                s = new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos) + d.Pivot;
            }
            return origin + s;
        }

        /// <summary>The footprint with the build-menu icon (a part whose kanim could not be composed), or a plain box.</summary>
        private void Fallback(Drawable d, Color tint)
        {
            FallbackCount++;
            float x = d.MinX;
            float y = d.MinY;
            float w = d.MaxX - d.MinX + 1;
            float h = d.MaxY - d.MinY + 1;
            if (w <= 0f || h <= 0f)
            {
                x = d.X;
                y = d.Y;
                w = h = 1f;
            }
            Sprite icon = BpIcons.Building(d.Def, out Color _);
            Rect(x + 0.05f, y + 0.05f, w - 0.1f, h - 0.1f, new Color(0.3f, 0.32f, 0.4f, 0.5f * tint.a));
            if (icon != null)
            {
                SpriteRect(icon, x, y, w, h, tint, true);
            }
        }

        private void Placeholder(Drawable d, BlueprintAnalysis analysis, float alpha, bool labels)
        {
            float x = d.MinX;
            float y = d.MinY;
            float w = d.MaxX - d.MinX + 1;
            float h = d.MaxY - d.MinY + 1;
            if (w <= 0f || h <= 0f)
            {
                x = d.X;
                y = d.Y;
                w = h = 1f;
            }
            bool dlc = d.Availability == PartAvailability.DlcNotOwned || d.Availability == PartAvailability.DlcNotActive;
            Color fill = dlc ? new Color(0.33f, 0.34f, 0.38f, 0.9f * alpha) : new Color(0.24f, 0.25f, 0.3f, 0.9f * alpha);
            Color edge = new Color(0.6f, 0.62f, 0.7f, 0.8f * alpha);
            Rect(x + 0.06f, y + 0.06f, w - 0.12f, h - 0.12f, fill);
            float t = Mathf.Max(1.5f / Ppc, 0.04f);
            Rect(x + 0.06f, y + 0.06f, w - 0.12f, t, edge);
            Rect(x + 0.06f, y + h - 0.06f - t, w - 0.12f, t, edge);
            Rect(x + 0.06f, y + 0.06f, t, h - 0.12f, edge);
            Rect(x + w - 0.06f - t, y + 0.06f, t, h - 0.12f, edge);
            if (!dlc && labels)
            {
                Labels.Add(new Label { Cell = new Vector2(x + w / 2f, y + h / 2f), Text = "?", Colour = BpColors.TextSoft });
            }
        }

        // ---- Pipe contents and edge ports ------------------------------------------------

        private void Contents(BlueprintAnalysis analysis, byte selected)
        {
            Texture2D dot = UiGlyphs.Dot.texture;
            HashSet<string> seen = new HashSet<string>();
            foreach (UtilityNetwork net in analysis.Networks)
            {
                if (!BlueprintLayers.Contains(selected, net.Layer) || net.Carried == null
                    || (net.Layer != BlueprintLayer.LiquidPipes && net.Layer != BlueprintLayer.GasPipes && net.Layer != BlueprintLayer.ConveyorRails))
                {
                    continue;
                }
                string element = net.Carried;
                Color colour = BlueprintDrawing.ElementColour(element);
                if (seen.Add(element))
                {
                    string name = element.Length == 0 ? string.Empty : BlueprintGame.MaterialDisplayName(element) ?? BlueprintsText.UnknownMaterial;
                    Legend.Add(new KeyValuePair<string, Color>(name, colour));
                }
                if (element.Length == 0)
                {
                    continue;
                }
                for (int k = 0; k < net.Cells.Count; k += 2)
                {
                    Vector2I c = net.Cells[k];
                    float r = 0.17f;
                    Vector2 centre = new Vector2(c.x + 0.5f, c.y + 0.5f);
                    QuadCells(dot, Color.black, centre + new Vector2(-r - 0.04f, -r - 0.04f), centre + new Vector2(r + 0.04f, -r - 0.04f),
                        centre + new Vector2(r + 0.04f, r + 0.04f), centre + new Vector2(-r - 0.04f, r + 0.04f), Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                    QuadCells(dot, colour, centre + new Vector2(-r, -r), centre + new Vector2(r, -r), centre + new Vector2(r, r), centre + new Vector2(-r, r),
                        Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                }
            }
        }

        private void Ports(byte visible)
        {
            foreach (EdgePort port in bp.Ports)
            {
                if (!BlueprintLayers.Contains(visible, port.Layer))
                {
                    continue;
                }
                Color colour = BpColors.Layer[(int)port.Layer];
                Vector2 dir;
                switch (port.Side)
                {
                    case PortSide.Left:
                        dir = Vector2.left;
                        break;
                    case PortSide.Right:
                        dir = Vector2.right;
                        break;
                    case PortSide.Up:
                        dir = Vector2.up;
                        break;
                    default:
                        dir = Vector2.down;
                        break;
                }
                Vector2 start = new Vector2(port.X + 0.5f, port.Y + 0.5f) + dir * 0.5f;
                float length = 0.6f;
                float half = 0.1f;
                Vector2 side = new Vector2(-dir.y, dir.x);
                bool labelled = !string.IsNullOrEmpty(port.Label);
                int dashes = labelled ? 1 : 3;
                float step = length / (dashes * 2 - 1);
                for (int k = 0; k < dashes; k++)
                {
                    Vector2 a = start + dir * (k * 2 * step);
                    Vector2 b = a + dir * (labelled ? length : step);
                    QuadCells(Texture2D.whiteTexture, Color.black, a - side * (half + 0.04f), b - side * (half + 0.04f), b + side * (half + 0.04f), a + side * (half + 0.04f),
                        Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                    QuadCells(Texture2D.whiteTexture, colour, a - side * half, b - side * half, b + side * half, a + side * half,
                        Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                }
                if (labelled)
                {
                    Labels.Add(new Label { Cell = start + dir * (length + 0.1f), Text = port.Label, Colour = colour, Side = port.Side, IsPort = true });
                }
            }
        }

        // ---- The kanim composer -----------------------------------------------------------------------

        private static void EnsureCaps()
        {
            if (capsReady)
            {
                return;
            }
            string[] names = { "cap_left", "cap_left_fg", "cap_left_place", "cap_right", "cap_right_fg", "cap_right_place",
                "cap_top", "cap_top_fg", "cap_top_place", "cap_bottom", "cap_bottom_fg", "cap_bottom_place" };
            for (int i = 0; i < names.Length; i++)
            {
                capHashes[i] = new KAnimHashedString(names[i]).HashValue;
            }
            capsReady = true;
        }

        private static bool Hidden(int symbol, int caps)
        {
            if (caps == 0)
            {
                return false;
            }
            for (int side = 0; side < 4; side++)
            {
                if ((caps & (1 << side)) == 0)
                {
                    continue;
                }
                for (int k = 0; k < 3; k++)
                {
                    if (capHashes[side * 3 + k] == symbol)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>The symbol quads of frame 0 of an anim, in anim units (y down), last element first. Null when the
        /// anim is missing (with <paramref name="fallbacks"/>: tries "off", "idle", "ui", then the first anim).</summary>
        private Quad[] Quads(KAnimFile file, string animName, int caps, bool fallbacks)
        {
            AnimKey key = new AnimKey { Anim = file, Name = animName, Caps = caps };
            if (quadCache.TryGetValue(key, out Quad[] cached))
            {
                return cached;
            }
            Quad[] result = null;
            try
            {
                result = Compose(file, animName, caps, fallbacks);
            }
            catch (Exception e)
            {
                string warnKey = file.name + ":" + animName;
                if (warnedAnims.Add(warnKey))
                {
                    Log.Warn("Blueprints: could not compose " + warnKey + " (" + e.GetType().Name + ": " + e.Message + "), its build-menu icon is drawn instead");
                }
                result = null;
            }
            quadCache[key] = result;
            return result;
        }

        private Quad[] Compose(KAnimFile file, string animName, int caps, bool fallbacks)
        {
            EnsureCaps();
            KAnimFileData data = file.GetData();
            if (data == null)
            {
                return null;
            }
            KAnim.Build build = data.build;
            if (build == null)
            {
                return null;
            }
            KAnim.Anim anim = data.GetAnim(animName);
            if (anim == null && fallbacks)
            {
                anim = data.GetAnim("off") ?? data.GetAnim("idle") ?? data.GetAnim("ui");
                if (anim == null && data.animCount > 0)
                {
                    anim = data.GetAnim(0);
                }
            }
            if (anim == null || anim.numFrames <= 0)
            {
                return null;
            }
            KBatchGroupData animGroup = KAnimBatchManager.Instance().GetBatchGroupData(data.animBatchTag);
            KBatchGroupData buildGroup = KAnimBatchManager.Instance().GetBatchGroupData(build.batchTag);
            if (animGroup == null || buildGroup == null || !anim.TryGetFrame(data.animBatchTag, 0, out KAnim.Anim.Frame frame))
            {
                return null;
            }
            scratch.Clear();
            for (int i = frame.numElements - 1; i >= 0; i--)
            {
                KAnim.Anim.FrameElement element = animGroup.GetFrameElement(frame.firstElementIdx + i);
                if (element.symbol == KGlobalAnimParser.MISSING_SYMBOL || element.multAlpha <= 0.003f || Hidden(element.symbol.HashValue, caps))
                {
                    continue;
                }
                KAnim.Build.Symbol symbol = build.GetSymbol(element.symbol);
                if (symbol == null || symbol.frameLookup == null || symbol.frameLookup.Length == 0)
                {
                    continue;
                }
                int frameIndex = symbol.GetFrameIdx(element.frame);
                if (frameIndex < 0)
                {
                    continue;
                }
                KAnim.Build.SymbolFrameInstance sfi = buildGroup.GetSymbolFrameInstance(frameIndex);
                if (sfi.symbolIdx < 0)
                {
                    continue;
                }
                Texture2D texture = buildGroup.GetTexure(sfi.buildImageIdx);
                if (texture == null)
                {
                    continue;
                }
                Matrix2x3 m = element.transform;
                Vector2 b0 = sfi.bboxMin;
                Vector2 b1 = sfi.bboxMax;
                scratch.Add(new Quad
                {
                    Texture = texture,
                    P0 = Apply(m, b0.x, b0.y),
                    P1 = Apply(m, b1.x, b0.y),
                    P2 = Apply(m, b1.x, b1.y),
                    P3 = Apply(m, b0.x, b1.y),
                    Uv0 = sfi.uvMin,
                    Uv1 = new Vector2(sfi.uvMax.x, sfi.uvMin.y),
                    Uv2 = sfi.uvMax,
                    Uv3 = new Vector2(sfi.uvMin.x, sfi.uvMax.y),
                    Alpha = Mathf.Clamp01(element.multAlpha),
                });
            }
            return scratch.ToArray();
        }

        private static Vector2 Apply(Matrix2x3 m, float x, float y)
        {
            return new Vector2(x * m.m00 + y * m.m01 + m.m02, x * m.m10 + y * m.m11 + m.m12);
        }
    }
}
