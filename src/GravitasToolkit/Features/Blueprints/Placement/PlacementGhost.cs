using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GravitasToolkit.Features.Blueprints
{
    /// <summary>
    /// The ghost that follows the cursor: one mesh of tinted cells (tiles and buildings as filled cells, utilities as
    /// their saved joins), one mesh of dig marks, and pooled sprites with the build-menu icon of each building. The
    /// geometry is built once per plan in blueprint cells; a cursor move only moves the root, and a new evaluation only
    /// rewrites vertex colours and the dig marks. It never instantiates the game's BuildingPreview prefabs, which write
    /// themselves into Grid.Objects. Nothing runs per frame. Main thread only.
    /// </summary>
    internal sealed class PlacementGhost
    {
        // Tints chosen to read like the game's build preview (blue valid, red invalid) plus green "already there".
        private static readonly Color32 PlaceColour = new Color32(90, 160, 255, 115);
        private static readonly Color32 AlreadyColour = new Color32(90, 220, 120, 110);
        private static readonly Color32 BlockedColour = new Color32(240, 70, 70, 140);
        private static readonly Color32 UnavailableColour = new Color32(150, 150, 150, 70);
        private static readonly Color32 OutlineColour = new Color32(255, 255, 255, 70);
        private static readonly Color32 DigColour = new Color32(255, 210, 90, 190);
        private static readonly Color32 Hidden = new Color32(0, 0, 0, 0);
        private static readonly Color IconOutline = new Color(1f, 1f, 1f, 0.5f);
        private static readonly Color IconBlocked = new Color(1f, 0.55f, 0.55f, 0.8f);
        private static readonly Color IconAlready = new Color(0.65f, 1f, 0.7f, 0.6f);
        private static readonly Color IconPlace = new Color(1f, 1f, 1f, 0.8f);
        private static readonly Color DigIcon = new Color(1f, 1f, 1f, 0.45f);

        private const float Inset = 0.04f;
        private const float PipeLow = 0.34f;
        private const float PipeHigh = 0.66f;
        private const float IconFill = 0.85f;

        private static Material material;

        private GameObject root;
        private Mesh partsMesh;
        private Mesh marksMesh;
        private readonly List<Vector3> verts = new List<Vector3>(1024);
        private readonly List<Color32> colours = new List<Color32>(1024);
        private readonly List<int> tris = new List<int>(1536);
        private readonly List<Vector3> markVerts = new List<Vector3>(256);
        private readonly List<Color32> markColours = new List<Color32>(256);
        private readonly List<int> markTris = new List<int>(384);
        private readonly List<SpriteRenderer> icons = new List<SpriteRenderer>();
        private readonly List<int> iconParts = new List<int>();
        private int iconCount;
        private bool visible = true;

        private static int RenderLayer
        {
            get
            {
                int layer = LayerMask.NameToLayer("Place");
                return layer >= 0 ? layer : 0;
            }
        }

        private static float BaseZ => Grid.GetLayerZ(Grid.SceneLayer.FXFront);

        private static Material Material
        {
            get
            {
                if (material == null)
                {
                    Shader shader = Shader.Find("Sprites/Default");
                    if (shader != null)
                    {
                        material = new Material(shader);
                    }
                    else
                    {
                        GameObject probe = new GameObject("GravitasToolkitBlueprintMaterialProbe");
                        material = probe.AddComponent<SpriteRenderer>().sharedMaterial;
                        UnityEngine.Object.Destroy(probe);
                    }
                }
                return material;
            }
        }

        private void EnsureRoot()
        {
            if (root != null)
            {
                return;
            }
            icons.Clear();
            iconParts.Clear();
            iconCount = 0;
            visible = true;
            root = new GameObject("GravitasToolkitBlueprintGhost");
            root.layer = RenderLayer;
            partsMesh = NewMesh();
            marksMesh = NewMesh();
            AddMeshChild(root, "Parts", partsMesh, 0f);
            AddMeshChild(root, "Marks", marksMesh, -0.01f);
        }

        private static Mesh NewMesh()
        {
            Mesh mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            mesh.MarkDynamic();
            return mesh;
        }

        private static void AddMeshChild(GameObject parent, string name, Mesh mesh, float z)
        {
            GameObject child = new GameObject(name);
            child.layer = parent.layer;
            child.transform.SetParent(parent.transform, false);
            child.transform.localPosition = new Vector3(0f, 0f, z);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = child.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // ---- Geometry (once per plan) --------------------------------------------------------------------

        public void Build(PlacementPlan plan)
        {
            EnsureRoot();
            verts.Clear();
            tris.Clear();
            for (int i = 0; i < plan.Parts.Count; i++)
            {
                PlanPart p = plan.Parts[i];
                p.VertexStart = verts.Count;
                if (p.Def != null && p.Def.isUtility && p.Cells.Length == 1)
                {
                    float x = p.Cells[0].x;
                    float y = p.Cells[0].y;
                    Quad(verts, tris, x + PipeLow, y + PipeLow, x + PipeHigh, y + PipeHigh, 0f);
                    if ((p.Mask & (int)UtilityConnections.Left) != 0)
                    {
                        Quad(verts, tris, x, y + PipeLow, x + PipeLow, y + PipeHigh, 0f);
                    }
                    if ((p.Mask & (int)UtilityConnections.Right) != 0)
                    {
                        Quad(verts, tris, x + PipeHigh, y + PipeLow, x + 1f, y + PipeHigh, 0f);
                    }
                    if ((p.Mask & (int)UtilityConnections.Up) != 0)
                    {
                        Quad(verts, tris, x + PipeLow, y + PipeHigh, x + PipeHigh, y + 1f, 0f);
                    }
                    if ((p.Mask & (int)UtilityConnections.Down) != 0)
                    {
                        Quad(verts, tris, x + PipeLow, y, x + PipeHigh, y + PipeLow, 0f);
                    }
                }
                else
                {
                    foreach (Vector2I c in p.Cells)
                    {
                        Quad(verts, tris, c.x + Inset, c.y + Inset, c.x + 1f - Inset, c.y + 1f - Inset, 0f);
                    }
                }
                p.VertexCount = verts.Count - p.VertexStart;
            }
            colours.Clear();
            for (int i = 0; i < verts.Count; i++)
            {
                colours.Add(PlaceColour);
            }
            partsMesh.Clear();
            partsMesh.SetVertices(verts);
            partsMesh.SetColors(colours);
            partsMesh.SetTriangles(tris, 0);
            partsMesh.RecalculateBounds();
            BuildIcons(plan);
        }

        private void BuildIcons(PlacementPlan plan)
        {
            iconCount = 0;
            iconParts.Clear();
            for (int i = 0; i < plan.Parts.Count; i++)
            {
                PlanPart p = plan.Parts[i];
                if (!p.ShowIcon || p.Cells.Length == 0)
                {
                    continue;
                }
                Sprite sprite;
                try
                {
                    sprite = p.Def.GetUISprite();
                }
                catch (Exception e)
                {
                    PlacementPlan.WarnOnce("Icon", e);
                    sprite = null;
                }
                if (sprite == null)
                {
                    continue;
                }
                SpriteRenderer icon = Icon(iconCount++);
                icon.sprite = sprite;
                Bounds(p.Cells, out float minX, out float minY, out float maxX, out float maxY);
                Vector3 size = sprite.bounds.size;
                float scale = size.x > 0f && size.y > 0f ? Mathf.Min((maxX - minX) / size.x, (maxY - minY) / size.y) * IconFill : 1f;
                icon.transform.localPosition = new Vector3((minX + maxX) * 0.5f - sprite.bounds.center.x * scale,
                    (minY + maxY) * 0.5f - sprite.bounds.center.y * scale, -0.02f);
                icon.transform.localScale = new Vector3(scale, scale, 1f);
                icon.gameObject.SetActive(true);
                iconParts.Add(i);
            }
            for (int i = iconCount; i < icons.Count; i++)
            {
                icons[i].gameObject.SetActive(false);
            }
        }

        private SpriteRenderer Icon(int index)
        {
            if (index < icons.Count)
            {
                return icons[index];
            }
            GameObject go = new GameObject("Icon");
            go.layer = root.layer;
            go.transform.SetParent(root.transform, false);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            icons.Add(sr);
            return sr;
        }

        private static void Bounds(Vector2I[] cells, out float minX, out float minY, out float maxX, out float maxY)
        {
            minX = float.MaxValue;
            minY = float.MaxValue;
            maxX = float.MinValue;
            maxY = float.MinValue;
            foreach (Vector2I c in cells)
            {
                minX = Mathf.Min(minX, c.x);
                minY = Mathf.Min(minY, c.y);
                maxX = Mathf.Max(maxX, c.x + 1);
                maxY = Mathf.Max(maxY, c.y + 1);
            }
        }

        private static void Quad(List<Vector3> v, List<int> t, float x0, float y0, float x1, float y1, float z)
        {
            int i = v.Count;
            v.Add(new Vector3(x0, y0, z));
            v.Add(new Vector3(x0, y1, z));
            v.Add(new Vector3(x1, y1, z));
            v.Add(new Vector3(x1, y0, z));
            t.Add(i);
            t.Add(i + 1);
            t.Add(i + 2);
            t.Add(i);
            t.Add(i + 2);
            t.Add(i + 3);
        }

        // ---- Per evaluation ------------------------------------------------------------------------------

        /// <summary>Moves the ghost to the plan's origin and tints every part by its outcome.</summary>
        public void Show(PlacementPlan plan)
        {
            if (root == null)
            {
                return;
            }
            root.transform.position = new Vector3(plan.OriginX * Grid.CellSizeInMeters, plan.OriginY * Grid.CellSizeInMeters, BaseZ);
            for (int i = 0; i < plan.Parts.Count; i++)
            {
                PlanPart p = plan.Parts[i];
                Color32 c = ColourOf(p.Outcome, plan.OutlineOnly);
                int end = p.VertexStart + p.VertexCount;
                for (int v = p.VertexStart; v < end; v++)
                {
                    colours[v] = c;
                }
            }
            partsMesh.SetColors(colours);
            for (int i = 0; i < iconCount; i++)
            {
                PlanPart p = plan.Parts[iconParts[i]];
                icons[i].color = IconTint(p.Outcome, plan.OutlineOnly);
            }
            markVerts.Clear();
            markColours.Clear();
            markTris.Clear();
            foreach (int cell in plan.DigCells)
            {
                Grid.CellToXY(cell, out int x, out int y);
                float lx = x - plan.OriginX;
                float ly = y - plan.OriginY;
                // A small cross reads as "dig" without hiding the cell.
                Quad(markVerts, markTris, lx + 0.2f, ly + 0.45f, lx + 0.8f, ly + 0.55f, 0f);
                Quad(markVerts, markTris, lx + 0.45f, ly + 0.2f, lx + 0.55f, ly + 0.8f, 0f);
            }
            for (int i = 0; i < markVerts.Count; i++)
            {
                markColours.Add(DigColour);
            }
            marksMesh.Clear();
            marksMesh.SetVertices(markVerts);
            marksMesh.SetColors(markColours);
            marksMesh.SetTriangles(markTris, 0);
            marksMesh.RecalculateBounds();
        }

        private static Color32 ColourOf(PartOutcome outcome, bool outline)
        {
            switch (outcome)
            {
                case PartOutcome.Unavailable:
                    return UnavailableColour;
                case PartOutcome.Blocked:
                    return BlockedColour;
                case PartOutcome.Already:
                case PartOutcome.Join:
                    return outline ? OutlineColour : AlreadyColour;
                default:
                    return outline ? OutlineColour : PlaceColour;
            }
        }

        private static Color IconTint(PartOutcome outcome, bool outline)
        {
            if (outline)
            {
                return IconOutline;
            }
            switch (outcome)
            {
                case PartOutcome.Blocked:
                    return IconBlocked;
                case PartOutcome.Already:
                case PartOutcome.Join:
                    return IconAlready;
                default:
                    return IconPlace;
            }
        }

        public bool WorldBounds(out Bounds bounds)
        {
            bounds = default;
            if (root == null || !visible || partsMesh.vertexCount == 0)
            {
                return false;
            }
            bounds = partsMesh.bounds;
            bounds.center += root.transform.position;
            return true;
        }

        public void SetVisible(bool show)
        {
            if (root != null && visible != show)
            {
                visible = show;
                root.SetActive(show);
            }
        }

        public void Hide()
        {
            if (root != null)
            {
                visible = false;
                root.SetActive(false);
            }
        }

        public void Activate()
        {
            if (root != null)
            {
                visible = true;
                root.SetActive(true);
            }
        }

        /// <summary>A faint copy of the ghost left on the map ("outline only"): not interactive, not saved.</summary>
        public GameObject MakeOutline(PlacementPlan plan)
        {
            if (root == null)
            {
                return null;
            }
            GameObject outline = new GameObject("GravitasToolkitBlueprintOutline");
            outline.layer = RenderLayer;
            outline.transform.position = root.transform.position;
            Mesh mesh = NewMesh();
            List<Color32> faint = new List<Color32>(colours.Count);
            for (int i = 0; i < colours.Count; i++)
            {
                faint.Add(OutlineColour);
            }
            for (int i = 0; i < plan.Parts.Count; i++)
            {
                PlanPart p = plan.Parts[i];
                if (p.Outcome == PartOutcome.Unavailable || p.Outcome == PartOutcome.Blocked)
                {
                    for (int v = p.VertexStart; v < p.VertexStart + p.VertexCount; v++)
                    {
                        faint[v] = Hidden;
                    }
                }
            }
            mesh.SetVertices(verts);
            mesh.SetColors(faint);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            AddMeshChild(outline, "Parts", mesh, 0f);
            for (int i = 0; i < iconCount; i++)
            {
                PlanPart p = plan.Parts[iconParts[i]];
                if (p.Outcome == PartOutcome.Blocked)
                {
                    continue;
                }
                GameObject go = new GameObject("Icon");
                go.layer = outline.layer;
                go.transform.SetParent(outline.transform, false);
                go.transform.localPosition = icons[i].transform.localPosition;
                go.transform.localScale = icons[i].transform.localScale;
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = icons[i].sprite;
                sr.color = DigIcon;
            }
            return outline;
        }

        public static void DestroyOutline(GameObject outline)
        {
            if (outline == null)
            {
                return;
            }
            MeshFilter filter = outline.GetComponentInChildren<MeshFilter>();
            if (filter != null && filter.sharedMesh != null)
            {
                UnityEngine.Object.Destroy(filter.sharedMesh);
            }
            UnityEngine.Object.Destroy(outline);
        }

        /// <summary>Destroys the ghost (scene change, feature off). The material is kept for the session.</summary>
        public void Destroy()
        {
            if (root != null)
            {
                UnityEngine.Object.Destroy(root);
            }
            if (partsMesh != null)
            {
                UnityEngine.Object.Destroy(partsMesh);
            }
            if (marksMesh != null)
            {
                UnityEngine.Object.Destroy(marksMesh);
            }
            root = null;
            partsMesh = null;
            marksMesh = null;
            icons.Clear();
            iconParts.Clear();
            iconCount = 0;
            visible = true;
        }
    }
}
