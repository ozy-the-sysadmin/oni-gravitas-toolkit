using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>Darkens every hex of the starmap but some. Lies in the map's own space (a hex has radius 1), over what the map draws.</summary>
    internal sealed class PcStarmapVeil : Graphic
    {
        /// <summary>Hexes darkened past the edge of the map, so that no edge shows at any zoom.</summary>
        private const int Beyond = 16;

        private static readonly Vector2[] corners = Corners();

        /// <summary>The hexes left as they are.</summary>
        public readonly HashSet<AxialI> Lit = new HashSet<AxialI>();

        public static T Lay<T>(RectTransform map, string name) where T : Graphic
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            go.layer = map.gameObject.layer;
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(map, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.localPosition = Vector3.zero;
            rt.sizeDelta = new Vector2(100f, 100f);
            T made = go.AddComponent<T>();
            made.raycastTarget = false;
            return made;
        }

        private static Vector2[] Corners()
        {
            Vector2[] made = new Vector2[6];
            for (int i = 0; i < 6; i++)
            {
                float angle = Mathf.Deg2Rad * (60f * i - 90f);
                made[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }
            return made;
        }

        public static Vector2 Corner(int i) => corners[i % 6];

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (ClusterGrid.Instance == null)
            {
                return;
            }
            int radius = ClusterGrid.Instance.numRings + Beyond;
            for (int q = -radius; q <= radius; q++)
            {
                for (int r = Mathf.Max(-radius, -q - radius); r <= Mathf.Min(radius, -q + radius); r++)
                {
                    if (Lit.Contains(new AxialI(r, q)))
                    {
                        continue;
                    }
                    Vector2 at = AxialUtil.AxialToWorld(r, q);
                    int first = mesh.currentVertCount;
                    for (int i = 0; i < 6; i++)
                    {
                        mesh.AddVert(at + corners[i], color, Vector2.zero);
                    }
                    for (int i = 1; i < 5; i++)
                    {
                        mesh.AddTriangle(first, first + i, first + i + 1);
                    }
                }
            }
        }
    }

    /// <summary>Outlines of hexes on the starmap, as wide on the screen at every zoom.</summary>
    internal sealed class PcStarmapOutlines : Graphic
    {
        private const float Outer = 0.95f;

        private struct Mark
        {
            public AxialI At;
            public Color Colour;
            public float Width;
        }

        private readonly List<Mark> marks = new List<Mark>();
        private float hexSize = 100f;

        /// <summary>Design units to one of the map's.</summary>
        public float HexSize
        {
            set
            {
                if (Mathf.Abs(value - hexSize) > hexSize * 0.01f)
                {
                    hexSize = value;
                    if (marks.Count > 0)
                    {
                        SetVerticesDirty();
                    }
                }
            }
        }

        public void Clear()
        {
            marks.Clear();
            SetVerticesDirty();
        }

        public void Add(AxialI at, Color colour, float width) => marks.Add(new Mark { At = at, Colour = colour, Width = width });

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            foreach (Mark mark in marks)
            {
                Vector2 at = AxialUtil.AxialToWorld(mark.At.r, mark.At.q);
                float inner = Outer - mark.Width / hexSize * 1.1547f;
                int first = mesh.currentVertCount;
                for (int i = 0; i < 6; i++)
                {
                    mesh.AddVert(at + PcStarmapVeil.Corner(i) * Outer, mark.Colour, Vector2.zero);
                    mesh.AddVert(at + PcStarmapVeil.Corner(i) * inner, mark.Colour, Vector2.zero);
                }
                for (int i = 0; i < 6; i++)
                {
                    int a = first + 2 * i, b = first + 2 * ((i + 1) % 6);
                    mesh.AddTriangle(a, b, b + 1);
                    mesh.AddTriangle(a, b + 1, a + 1);
                }
            }
        }
    }
}
