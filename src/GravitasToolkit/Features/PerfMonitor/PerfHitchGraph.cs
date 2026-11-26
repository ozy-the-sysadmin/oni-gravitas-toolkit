using System;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PerfMonitor
{
    /// <summary>
    /// The Hitches tab's frame-time graph as a mesh: background, two dashed guide lines (60 fps, 0.1 s) and one bar per
    /// column (the longest frame in it), coloured by the worst kind of frame it holds. Rebuilt only when the page asks
    /// (at most once a second); its own time is added to the feature's cost.
    /// </summary>
    internal sealed class PerfHitchGraph : MaskableGraphic
    {
        public float[] Max;
        public byte[] Flags;

        private static readonly UIVertex[] quad = new UIVertex[4];

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            vh.Clear();
            Rect r = rectTransform.rect;
            Quad(vh, r.xMin, r.yMin, r.xMax, r.yMax, PerfHitchesPage.GraphBack);
            Guide(vh, r, 1000f / 60f);
            Guide(vh, r, 100f);
            if (Max != null && Flags != null)
            {
                int cols = Max.Length;
                float cw = r.width / cols;
                for (int c = 0; c < cols; c++)
                {
                    byte f = Flags[c];
                    if (f == 0)
                    {
                        continue;
                    }
                    Color col = (f & PerfHitches.FlagFreeze) != 0 ? PerfOverlay.Bad
                        : (f & PerfHitches.FlagStutter) != 0 ? PerfOverlay.Warn
                        : (f & PerfHitches.FlagPlay) != 0 ? PerfHitchesPage.BarPlay : PerfHitchesPage.BarOther;
                    float h = Math.Max(1f, PerfHitchesPage.Frac(Max[c]) * r.height);
                    float x0 = r.xMin + c * cw;
                    Quad(vh, x0, r.yMin, x0 + cw, r.yMin + h, col);
                }
            }
            PerfMonitorFeature.CostTicks += System.Diagnostics.Stopwatch.GetTimestamp() - t0;
        }

        private static void Guide(VertexHelper vh, Rect r, float ms)
        {
            float y = r.yMin + PerfHitchesPage.Frac(ms) * r.height;
            for (float x = r.xMin; x < r.xMax; x += 8f)
            {
                Quad(vh, x, y, Math.Min(x + 4f, r.xMax), y + 1f, PerfHitchesPage.GridLine);
            }
        }

        private static void Quad(VertexHelper vh, float x0, float y0, float x1, float y1, Color colour)
        {
            Color32 c = colour;
            for (int i = 0; i < 4; i++)
            {
                quad[i] = UIVertex.simpleVert;
                quad[i].color = c;
            }
            quad[0].position = new Vector3(x0, y0);
            quad[1].position = new Vector3(x0, y1);
            quad[2].position = new Vector3(x1, y1);
            quad[3].position = new Vector3(x1, y0);
            vh.AddUIVertexQuad(quad);
        }
    }
}
