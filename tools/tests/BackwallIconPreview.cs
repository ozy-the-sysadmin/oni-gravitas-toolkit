// Preview candidate Natural Backwall icons: arg "rock,crop,brightness[,inject]" e.g. "SandStone,0.3,0.85,inject".
// Writes tools\out\icon-<arg>.png (4x enlarged) and, with inject, puts it on the build-menu toggle.
using System;
using System.IO;
using UnityEngine;
using GravitasToolkit.Features;

namespace ToolkitTests
{
    public static class BackwallIconPreview
    {
        static Color32[] Paint(Color32[] rock, float bright)
        {
            const int Size = 128; float pixel = 1f / Size, eps = pixel * 0.5f;
            Color32[] pixels = new Color32[Size * Size];
            Vector2 light = new Vector2(-0.6f, 0.8f);
            Color outlineColor = new Color32(38, 33, 40, 255);
            for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++)
            {
                float pxx = (x + 0.5f) * pixel - 0.5f, py = (y + 0.5f) * pixel - 0.5f;
                float d = BuildableBackwallIcon.Distance(pxx, py);
                float alpha = Mathf.Clamp01(0.5f - d * Size);
                if (alpha <= 0f) { pixels[y * Size + x] = new Color32(0, 0, 0, 0); continue; }
                Color fill = BuildableBackwallIcon.AverageRock(rock, Size * 2, x * 2, y * 2) * bright;
                float depth = -d - 0.035f;
                float edge = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(depth / 0.08f));
                if (edge > 0f)
                {
                    Vector2 n = new Vector2(BuildableBackwallIcon.Distance(pxx + eps, py) - BuildableBackwallIcon.Distance(pxx - eps, py), BuildableBackwallIcon.Distance(pxx, py + eps) - BuildableBackwallIcon.Distance(pxx, py - eps));
                    float facing = n.sqrMagnitude > 0f ? Vector2.Dot(n.normalized, light) : 0f;
                    fill *= facing > 0f ? 1f - 0.5f * edge * facing : 1f - 0.3f * edge * facing;
                }
                float outline = Mathf.Clamp01(0.5f + (d + 0.035f) * Size);
                Color c = Color.Lerp(fill, outlineColor, outline); c.a = alpha;
                pixels[y * Size + x] = c;
            }
            return pixels;
        }

        public static string Run(string arg)
        {
            string[] a = arg.Split(',');
            SimHashes rockId = (SimHashes)Enum.Parse(typeof(SimHashes), a[0]);
            float crop = float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture);
            float bright = float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture);
            Texture rock = ElementLoader.FindElementByHash(rockId).substance.material.mainTexture;
            int size = 256;
            RenderTexture rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32);
            float off = (1f - crop) * 0.5f;
            Graphics.Blit(rock, rt, new Vector2(crop, crop), new Vector2(off, off));
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D copy = new Texture2D(size, size, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, size, size), 0, 0, false);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            Color32[] px = copy.GetPixels32();
            File.WriteAllBytes(Path.Combine(Kit.StateDir, "raw-" + arg.Replace(',', '_') + ".png"), copy.EncodeToPNG());
            // Same painting as BuildableBackwallIcon.Paint, with the brightness as a parameter.
            Color32[] ip = Paint(px, bright);
            Texture2D outT = new Texture2D(128, 128, TextureFormat.RGBA32, false);
            outT.SetPixels32(ip); outT.Apply();
            // enlarged PNG over the build menu's grey
            Texture2D big = new Texture2D(512, 512, TextureFormat.RGBA32, false);
            Color bg = new Color32(62, 67, 87, 255);
            for (int y = 0; y < 512; y++) for (int x = 0; x < 512; x++) { Color c = ip[(y / 4) * 128 + x / 4]; big.SetPixel(x, y, Color.Lerp(bg, new Color(c.r, c.g, c.b), c.a)); }
            big.Apply();
            string path = Path.Combine(Kit.StateDir, "icon-" + arg.Replace(',', '_') + ".png");
            File.WriteAllBytes(path, big.EncodeToPNG());
            string res = "wrote " + path;
            if (a.Length > 3 && a[3] == "inject")
            {
                Sprite s = Sprite.Create(outT, new Rect(0, 0, 128, 128), Vector2.zero, a.Length > 4 ? float.Parse(a[4], System.Globalization.CultureInfo.InvariantCulture) : 50f, 0u, SpriteMeshType.FullRect);
                foreach (PlanBuildingToggle t in UnityEngine.Object.FindObjectsByType<PlanBuildingToggle>(FindObjectsSortMode.None))
                    if (t.def != null && t.def.PrefabID == "GravitasToolkit_NaturalBackwall") { t.sprite = s; t.RefreshBuildingButtonIconAndColors(true); res += " injected"; }
            }
            return res + "\nRESULT PASS 1/1";
        }
    }
}
