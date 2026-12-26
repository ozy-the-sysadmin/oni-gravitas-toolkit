using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The lines of a tree: each leaves the right of one box, turns once at a rounded corner each way, and enters the left
    /// of another. One mesh with soft edges. Coordinates are design units from the top left, y down.
    /// </summary>
    internal sealed class PcLines : MaskableGraphic
    {
        public sealed class Line
        {
            public string From, To;
            public Vector2 Start, End;
            /// <summary>Where it runs up or down.</summary>
            public float Bend;
            public Color Colour;
            public float Width;
        }

        private const float Radius = 9f;
        private const int ArcSteps = 5;

        public readonly List<Line> Lines = new List<Line>();

        private readonly List<Vector2> points = new List<Vector2>();

        public static PcLines Add(RectTransform area)
        {
            PcLines lines = Holder(area).gameObject.AddComponent<PcLines>();
            lines.raycastTarget = false;
            return lines;
        }

        private static RectTransform Holder(RectTransform area)
        {
            RectTransform rt = OniKit.Ui.UiKit.Fill(area, "Lines");
            rt.pivot = new Vector2(0f, 1f);
            rt.gameObject.AddComponent<CanvasRenderer>();
            return rt;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            foreach (Line line in Lines)
            {
                points.Clear();
                points.Add(line.Start);
                float rise = line.End.y - line.Start.y;
                if (Mathf.Abs(rise) > 0.5f)
                {
                    float r = Mathf.Min(Radius, Mathf.Abs(rise) / 2f);
                    float way = Mathf.Sign(rise);
                    Arc(new Vector2(line.Bend - r, line.Start.y + way * r), r, -way * 90f, 0f);
                    Arc(new Vector2(line.Bend + r, line.End.y - way * r), r, way * 180f, way * 90f);
                }
                points.Add(line.End);
                Stroke(vh, points, line.Width, line.Colour * color);
            }
        }

        private void Arc(Vector2 centre, float r, float from, float to)
        {
            for (int i = 0; i <= ArcSteps; i++)
            {
                float a = Mathf.Lerp(from, to, i / (float)ArcSteps) * Mathf.Deg2Rad;
                points.Add(centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
            }
        }

        /// <summary>A line through points, with soft edges.</summary>
        public static void Stroke(VertexHelper vh, List<Vector2> points, float width, Color colour)
        {
            Color32 full = colour;
            Color32 none = PcTheme.A(colour, 0f);
            float half = width / 2f;
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 along = (points[Mathf.Min(i + 1, points.Count - 1)] - points[Mathf.Max(i - 1, 0)]).normalized;
                Vector2 side = new Vector2(-along.y, along.x);
                int at = vh.currentVertCount;
                Vertex(vh, points[i] - side * (half + 0.5f), none);
                Vertex(vh, points[i] - side * (half - 0.5f), full);
                Vertex(vh, points[i] + side * (half - 0.5f), full);
                Vertex(vh, points[i] + side * (half + 0.5f), none);
                if (i > 0)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        vh.AddTriangle(at - 4 + k, at - 3 + k, at + 1 + k);
                        vh.AddTriangle(at - 4 + k, at + 1 + k, at + k);
                    }
                }
            }
        }

        private static void Vertex(VertexHelper vh, Vector2 p, Color32 colour) => vh.AddVert(new Vector3(p.x, -p.y), colour, Vector2.zero);
    }
}
