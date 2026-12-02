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
    /// scene layer, with a one-texel-per-cell alpha texture: alpha = strength x (1 - lit), lit = sqrt(lux / 1000) capped
    /// at 1. Bilinear filtering softens the cell edges. Cell lux is the game's own (Grid.LightIntensity: building lights
    /// plus the share of the world's sunlight the cell gets), computed here with the active world's sunlight read once
    /// per frame. Only the visible cells are rewritten each frame. The overlay cameras (selection, placement, tool
    /// previews) and the light buffer's glow come after the world camera, so they stay bright.
    /// Drawn only without an overlay: overlays dim the world themselves and must stay readable.
    /// Purely visual: nothing patched, nothing saved.
    /// </summary>
    [FeatureInfo(FeatureCategory.Interface, "sprite:overlay_lights|sprite:icon_category_lights", IdeaBy = "Nevir", IdeaMod = "Darkness Not Excluded")]
    internal sealed class Darkness : Feature
    {
        /// <summary>Lux at which a cell counts as fully lit; a Ceiling Light gives about 450 at the edge of its range.</summary>
        private const int FullLux = 1000;
        /// <summary>Cells drawn beyond the screen's edge, so filtering at the border reads fresh values.</summary>
        private const int Padding = 2;

        /// <summary>Alpha by lux from 0 to FullLux, for the current strength.</summary>
        private readonly byte[] alphaByLux = new byte[FullLux + 1];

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
            float strength = Mathf.Clamp01(Options.Instance.DarknessStrength / 100f);
            for (int lux = 0; lux <= FullLux; lux++)
            {
                float lit = Mathf.Sqrt(lux / (float)FullLux);
                alphaByLux[lux] = (byte)Mathf.RoundToInt(255f * strength * (1f - lit));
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
            for (int y = y0; y < y1; y++)
            {
                int cell = y * width + x0;
                for (int x = x0; x < x1; x++, cell++)
                {
                    int lux = (int)(Grid.ExposedToSunlight[cell] * sunPerExposure) + lightCount[cell];
                    pixels[cell] = lux >= FullLux ? (byte)0 : alphaByLux[lux < 0 ? 0 : lux];
                }
            }
            texture.Apply(false);
        }
    }
}
