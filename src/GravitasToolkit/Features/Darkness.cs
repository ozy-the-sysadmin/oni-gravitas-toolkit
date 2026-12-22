using System;
using GravitasToolkit.Core;
using Unity.Collections;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Darkens the world where little light falls, so lamps and sunlight matter to the eye.
    ///
    /// A black quad covering the whole grid is drawn by the world camera (the "MRT" copy MultipleRenderTarget makes of
    /// CameraController.baseCamera, which itself only shows the copy's first render target) in front of every
    /// scene layer, with a one-texel-per-cell alpha texture: alpha = strength x (1 - lit), lit = sqrt(lux / full), capped
    /// at 1, where full is the option's "light for full brightness". Bilinear filtering softens the cell edges.
    /// Cell lux is the game's own (Grid.LightIntensity: building lights plus the share of the world's sunlight
    /// the cell gets), computed here with the active world's sunlight read once per frame. Only the visible cells are rewritten each frame. The overlay cameras (selection, placement, tool
    /// previews) and the light buffer's glow come after the world camera, so they stay bright.
    /// Each Duplicant also carries a light seen only here (added to the cell lux of this texture, never to Grid.LightCount,
    /// so plants, Lit Workspace and other lux readers are unaffected): a disc around the head, open cells on the straight
    /// line from the head required, its reach scaled by the range option.
    /// Drawn only without an overlay: overlays dim the world themselves and must stay readable.
    /// Purely visual: nothing patched, nothing saved.
    /// </summary>
    [FeatureInfo(FeatureCategory.Interface, "sprite:overlay_lights|sprite:icon_category_lights", Tags = FeatureTags.AddsContent, IdeaBy = "Nevir", IdeaMod = "Darkness Not Excluded")]
    internal sealed class Darkness : Feature
    {
        /// <summary>Cells drawn beyond the screen's edge, so filtering at the border reads fresh values.</summary>
        private const int Padding = 2;

        /// <summary>Reach of a Duplicant's own light, in cells from its head.</summary>
        private const int DupeRadius = 5;
        /// <summary>A Duplicant's light at its head; it falls off like a building light's (falloff rate 0.5).</summary>
        private const int DupeLux = 600;

        /// <summary>Alpha by lux, from 0 to the lux at which a cell counts as fully lit, for the current strength.</summary>
        private byte[] alphaByLux;

        // A Duplicant's light, as cells around the head: offset, lux there, and the cells between that must be open.
        private int[] rayDx;
        private int[] rayDy;
        private int[] rayLux;
        private int[] pathStart;
        private int[] pathDx;
        private int[] pathDy;

        /// <summary>Light from Duplicants this frame, by cell; only the darkness reads it.</summary>
        private int[] dupeLux;
        private int dupeRadius;
        /// <summary>The cells of <see cref="dupeLux"/> set this frame, cleared after use.</summary>
        private readonly System.Collections.Generic.List<int> lit = new System.Collections.Generic.List<int>(1024);

        /// <summary>The camera that draws the world: baseCamera's MultipleRenderTarget copy, made a frame after it.</summary>
        private Camera worldCamera;
        private Texture2D texture;
        private Mesh mesh;
        private Material material;
        private int layer;
        private int width;
        private int height;
        private bool subscribed;

        public override string Id => "Darkness";

        public override string[] ConflictingMods => new[] { "nevir.DarknessNotExcluded" };

        public override bool IsWanted(Options options) => options.Darkness;

        protected override void InstallPatches()
        {
            ForgetOnSceneLoad(Release);
            // Nothing patched starts it: on at load, it starts here (OnActiveChanged runs only on a change).
            OnActiveChanged();
        }

        protected override void OnActiveChanged()
        {
            if (Active && !subscribed)
            {
                BuildTable();
                Ticker.Start();
                Ticker.Update += OnFrame;
                subscribed = true;
            }
            else if (!Active && subscribed)
            {
                Ticker.Update -= OnFrame;
                subscribed = false;
            }
        }

        public override void OnOptionsChanged() => BuildTable();

        private void BuildTable()
        {
            float strength = Options.Instance.DarknessStrength / 100f;
            int fullLux = Options.Instance.DarknessFullLux;
            alphaByLux = new byte[fullLux + 1];
            for (int lux = 0; lux <= fullLux; lux++)
            {
                float lit = Mathf.Sqrt(lux / (float)fullLux);
                alphaByLux[lux] = (byte)Mathf.RoundToInt(255f * strength * (1f - lit));
            }
            BuildRays(Mathf.RoundToInt(DupeRadius * Options.Instance.DarknessDupeLightRange / 100f));
        }

        /// <summary>
        /// The cells a Duplicant's light reaches within <paramref name="radius"/> (a disc), with the lux at each, falling
        /// off with distance like a building light (lux / (0.5 x distance)) stretched to the radius, and for each the
        /// cells on the straight line from the head, which must not be solid for the light to get there.
        /// </summary>
        private void BuildRays(int radius)
        {
            var dx = new System.Collections.Generic.List<int>();
            var dy = new System.Collections.Generic.List<int>();
            var lux = new System.Collections.Generic.List<int>();
            var start = new System.Collections.Generic.List<int>();
            var px = new System.Collections.Generic.List<int>();
            var py = new System.Collections.Generic.List<int>();
            for (int y = -radius; y <= radius && radius > 0; y++)
            {
                for (int x = -radius; x <= radius; x++)
                {
                    float distance = Mathf.Sqrt(x * x + y * y);
                    if (distance > radius + 0.5f)
                    {
                        continue;
                    }
                    dx.Add(x);
                    dy.Add(y);
                    lux.Add(Mathf.RoundToInt(DupeLux / Mathf.Max(1f, 0.5f * distance * DupeRadius / radius)));
                    start.Add(px.Count);
                    int steps = Mathf.Max(Mathf.Abs(x), Mathf.Abs(y));
                    for (int i = 1; i < steps; i++)
                    {
                        px.Add(Mathf.RoundToInt(x * i / (float)steps));
                        py.Add(Mathf.RoundToInt(y * i / (float)steps));
                    }
                }
            }
            start.Add(px.Count);
            rayDx = dx.ToArray();
            rayDy = dy.ToArray();
            rayLux = lux.ToArray();
            pathStart = start.ToArray();
            pathDx = px.ToArray();
            pathDy = py.ToArray();
            dupeRadius = radius;
        }

        /// <summary>Adds each Duplicant's light to <see cref="dupeLux"/> for the cells of the given area it reaches.</summary>
        private void AddDupeLights(int x0, int y0, int x1, int y1)
        {
            System.Collections.Generic.List<MinionIdentity> dupes = Components.LiveMinionIdentities.Items;
            for (int d = 0; d < dupes.Count; d++)
            {
                MinionIdentity dupe = dupes[d];
                if (dupe == null)
                {
                    continue;
                }
                int head = Grid.CellAbove(Grid.PosToCell(dupe));
                if (!Grid.IsValidCell(head))
                {
                    continue;
                }
                Grid.CellToXY(head, out int hx, out int hy);
                if (hx < x0 - dupeRadius || hx >= x1 + dupeRadius || hy < y0 - dupeRadius || hy >= y1 + dupeRadius)
                {
                    continue;
                }
                for (int r = 0; r < rayDx.Length; r++)
                {
                    int tx = hx + rayDx[r];
                    int ty = hy + rayDy[r];
                    if (tx < x0 || tx >= x1 || ty < y0 || ty >= y1)
                    {
                        continue;
                    }
                    bool open = true;
                    for (int p = pathStart[r]; p < pathStart[r + 1] && open; p++)
                    {
                        open = !Grid.Solid[(hy + pathDy[p]) * width + hx + pathDx[p]];
                    }
                    if (!open)
                    {
                        continue;
                    }
                    int cell = ty * width + tx;
                    if (dupeLux[cell] == 0)
                    {
                        lit.Add(cell);
                    }
                    dupeLux[cell] += rayLux[r];
                }
            }
        }

        private void Release()
        {
            if (texture != null)
            {
                UnityEngine.Object.Destroy(texture);
            }
            if (mesh != null)
            {
                UnityEngine.Object.Destroy(mesh);
            }
            texture = null;
            mesh = null;
            worldCamera = null;
            dupeLux = null;
            lit.Clear();
            width = 0;
            height = 0;
        }

        private void OnFrame()
        {
            try
            {
                CameraController controller = CameraController.Instance;
                if (controller == null || controller.baseCamera == null || Grid.WidthInCells <= 0
                    || ClusterManager.Instance == null || alphaByLux[0] == 0)
                {
                    return;
                }
                if (OverlayScreen.Instance != null && OverlayScreen.Instance.mode != OverlayModes.None.ID)
                {
                    return;
                }
                if (texture == null || width != Grid.WidthInCells || height != Grid.HeightInCells)
                {
                    Build();
                }
                if (worldCamera == null)
                {
                    MultipleRenderTargetProxy proxy = controller.baseCamera.GetComponentInChildren<MultipleRenderTargetProxy>();
                    if (proxy == null)
                    {
                        return;
                    }
                    worldCamera = proxy.GetComponent<Camera>();
                }
                Fill();
                Graphics.DrawMesh(mesh, Matrix4x4.identity, material, layer, worldCamera);
            }
            catch (Exception e)
            {
                Log.WarnOnce("Darkness.OnFrame", e);
            }
        }

        private void Build()
        {
            Release();
            width = Grid.WidthInCells;
            height = Grid.HeightInCells;
            dupeLux = new int[width * height];
            texture = new Texture2D(width, height, TextureFormat.Alpha8, false)
            {
                name = "GravitasToolkitDarkness",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            NativeArray<byte> pixels = texture.GetRawTextureData<byte>();
            byte dark = alphaByLux[0];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = dark;
            }

            float z = Grid.GetLayerZ(Grid.SceneLayer.SceneMAX);
            float w = Grid.WidthInMeters;
            float h = Grid.HeightInMeters;
            mesh = new Mesh
            {
                name = "GravitasToolkitDarkness",
                vertices = new[] { new Vector3(0f, 0f, z), new Vector3(w, 0f, z), new Vector3(0f, h, z), new Vector3(w, h, z) },
                uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) },
                colors32 = new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255) },
                triangles = new[] { 0, 2, 1, 2, 3, 1 },
            };
            mesh.bounds = new Bounds(new Vector3(w / 2f, h / 2f, z), new Vector3(w, h, 1f));

            if (material == null)
            {
                // Sprites/Default blends premultiplied: a black tint leaves dest x (1 - alpha).
                material = new Material(Shader.Find("Sprites/Default"))
                {
                    name = "GravitasToolkitDarkness",
                    color = Color.black,
                    renderQueue = 4000,
                };
                layer = LayerMask.NameToLayer("Default");
            }
            material.mainTexture = texture;
        }

        /// <summary>Rewrites the visible cells' alpha from their lux and uploads the texture.</summary>
        private void Fill()
        {
            GridArea area = GridVisibleArea.GetVisibleAreaExtended(Padding);
            int x0 = Mathf.Max(0, area.Min.x);
            int y0 = Mathf.Max(0, area.Min.y);
            int x1 = Mathf.Min(width, area.Max.x);
            int y1 = Mathf.Min(height, area.Max.y);
            WorldContainer world = ClusterManager.Instance.activeWorld;
            float sunPerExposure = (world != null ? world.currentSunlightIntensity : Game.Instance.currentFallbackSunlightIntensity) / 255f;
            NativeArray<byte> pixels = texture.GetRawTextureData<byte>();
            int[] lightCount = Grid.LightCount;
            if (dupeRadius > 0)
            {
                AddDupeLights(x0, y0, x1, y1);
            }
            for (int y = y0; y < y1; y++)
            {
                int cell = y * width + x0;
                for (int x = x0; x < x1; x++, cell++)
                {
                    int lux = (int)(Grid.ExposedToSunlight[cell] * sunPerExposure) + lightCount[cell] + dupeLux[cell];
                    pixels[cell] = lux >= alphaByLux.Length ? (byte)0 : alphaByLux[lux < 0 ? 0 : lux];
                }
            }
            for (int i = 0; i < lit.Count; i++)
            {
                dupeLux[lit[i]] = 0;
            }
            lit.Clear();
            texture.Apply(false);
        }
    }
}
