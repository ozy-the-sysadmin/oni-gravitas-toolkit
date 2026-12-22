using System.Collections.Generic;
using GravitasToolkit.Features.Blueprints;
using OniKit.Ui;
using Rendering;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The picture of a block tile as the world draws it: a lone tile, body and trim, with the textures of the renderer
    /// entry (BlockTileRenderer.RenderInfo) that draws the copied tile. A build-menu icon is one drawing per building; a
    /// mod that gives tiles a texture per material changes the renderer entries only, so they are what is read here.
    /// </summary>
    internal sealed class PcTileLook
    {
        /// <summary>The width of the picture in cells: a lone tile, with room for its trim. The quad's outer rim is empty.</summary>
        private const float Span = 1.2f;

        private readonly TileMesh body;
        private readonly TileMesh trim;
        private BuildingDef def;
        private BlockTileRenderer.RenderInfo look;

        public PcTileLook(Transform parent, float x, float y, float size)
        {
            RectTransform box = PcKit.Rect(parent, "TileLook", x, y, size, size);
            body = Layer(box, "Body");
            trim = Layer(box, "Trim");
        }

        private static TileMesh Layer(RectTransform box, string name)
        {
            RectTransform rt = UiKit.Fill(box, name);
            rt.gameObject.AddComponent<CanvasRenderer>();
            TileMesh mesh = rt.gameObject.AddComponent<TileMesh>();
            mesh.raycastTarget = false;
            mesh.enabled = false;
            return mesh;
        }

        /// <summary>Shows what Copy would build; false when it is not a tile the world draws, so the icon is used.</summary>
        public bool Show(BuildingDef copied, Building source)
        {
            BlockTileRenderer.RenderInfo found = copied != null && copied.BlockTileAtlas != null ? Find(copied, source) : null;
            if (found != look || copied != def)
            {
                def = copied;
                look = found;
                Draw();
            }
            return body.enabled;
        }

        private BlockTileRenderer.RenderInfo Find(BuildingDef copied, Building source)
        {
            BlockTileRenderer renderer = World.Instance != null ? World.Instance.blockTileRenderer : null;
            if (renderer == null)
            {
                return null;
            }
            // A built tile: the entry that draws its cell. After a pick from the menu or Copy itself the source is the
            // prefab: the entry of the material in hand, or the look already shown for this building.
            int cell = source != null && source.gameObject.activeInHierarchy ? Grid.PosToCell(source) : Grid.InvalidCell;
            SimHashes material = cell == Grid.InvalidCell ? MaterialInHand(copied) : SimHashes.Void;
            BlockTileRenderer.RenderInfo shared = null;
            bool lookAlive = false;
            foreach (KeyValuePair<KeyValuePair<BuildingDef, BlockTileRenderer.RenderInfoLayer>, BlockTileRenderer.RenderInfo> entry in renderer.renderInfo)
            {
                BlockTileRenderer.RenderInfoLayer layer = entry.Key.Value;
                if (entry.Key.Key != copied || layer == BlockTileRenderer.RenderInfoLayer.UnderConstruction || layer == BlockTileRenderer.RenderInfoLayer.Replacement)
                {
                    continue;
                }
                BlockTileRenderer.RenderInfo info = entry.Value;
                if (cell != Grid.InvalidCell ? info.occupiedCells.ContainsKey(cell) : material != SimHashes.Void && info.element == material)
                {
                    return info;
                }
                if (layer == BlockTileRenderer.RenderInfoLayer.Built)
                {
                    // The game's own entry: one for every material.
                    shared = info;
                }
                lookAlive |= info == look;
            }
            return shared ?? (lookAlive && material == SimHashes.Void ? look : null);
        }

        private static SimHashes MaterialInHand(BuildingDef copied)
        {
            BuildTool tool = BuildTool.Instance;
            if (tool == null || tool.def != copied || tool.selectedElements == null || tool.selectedElements.Count == 0)
            {
                return SimHashes.Void;
            }
            Element element = ElementLoader.GetElement(tool.selectedElements[0]);
            return element != null ? element.id : SimHashes.Void;
        }

        private void Draw()
        {
            body.Clear();
            trim.Clear();
            int item = look != null ? BlueprintDrawing.PickAtlasItem(def.BlockTileAtlas, 0) : -1;
            if (item >= 0 && look.material != null)
            {
                BlueprintDrawing.TileQuad(0, 0, 0, def.BlockTileAtlas.items[item].uvBox, out Rect quad, out Vector2 uvMin, out Vector2 uvMax);
                body.Quad(quad, uvMin, uvMax);
                body.Show(look.material.GetTexture("_MainTex"));
                if (body.enabled && look.decorRenderInfo != null)
                {
                    AddTrim(look.decorRenderInfo);
                }
            }
            if (!trim.Filled)
            {
                trim.Show(null);
            }
            if (!body.Filled)
            {
                body.Show(null);
            }
        }

        /// <summary>The trim of a tile with no neighbour, as DecorRenderInfo.AddDecor picks it; pieces the world only
        /// scatters now and then are left out.</summary>
        private void AddTrim(BlockTileRenderer.DecorRenderInfo decorInfo)
        {
            List<BlockTileDecorInfo.Decor> pieces = new List<BlockTileDecorInfo.Decor>();
            foreach (BlockTileDecorInfo.Decor decor in decorInfo.decorInfo.decor)
            {
                if (decor.requiredConnections == 0 && decor.probabilityCutoff < 0.5f && decor.variants != null && decor.variants.Length > 0
                    && decor.variants[0].atlasItem.vertices != null)
                {
                    pieces.Add(decor);
                }
            }
            pieces.Sort((a, b) => a.sortOrder.CompareTo(b.sortOrder));
            foreach (BlockTileDecorInfo.Decor decor in pieces)
            {
                TextureAtlas.Item item = decor.variants[0].atlasItem;
                trim.Add(item.vertices, item.uvs, item.indices, decor.variants[0].offset);
            }
            if (trim.Filled)
            {
                trim.Show(decorInfo.material.GetTexture("_MainTex"));
            }
        }

        /// <summary>Triangles in cell units (y up, the cell from 0 to 1), drawn with one texture, the cell centred.</summary>
        private sealed class TileMesh : MaskableGraphic
        {
            private readonly List<Vector2> points = new List<Vector2>();
            private readonly List<Vector2> uvs = new List<Vector2>();
            private readonly List<int> triangles = new List<int>();
            private Texture texture;

            public override Texture mainTexture => texture != null ? texture : s_WhiteTexture;

            public bool Filled => triangles.Count > 0;

            public void Clear()
            {
                points.Clear();
                uvs.Clear();
                triangles.Clear();
            }

            public void Quad(Rect at, Vector2 uvMin, Vector2 uvMax)
            {
                int first = points.Count;
                points.Add(at.min);
                points.Add(new Vector2(at.xMax, at.yMin));
                points.Add(at.max);
                points.Add(new Vector2(at.xMin, at.yMax));
                uvs.Add(uvMin);
                uvs.Add(new Vector2(uvMax.x, uvMin.y));
                uvs.Add(uvMax);
                uvs.Add(new Vector2(uvMin.x, uvMax.y));
                triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }

            public void Add(Vector3[] vertices, Vector2[] vertexUvs, int[] indices, Vector3 offset)
            {
                int first = points.Count;
                for (int i = 0; i < vertices.Length; i++)
                {
                    points.Add(vertices[i] + offset);
                    uvs.Add(vertexUvs[i]);
                }
                foreach (int index in indices)
                {
                    triangles.Add(first + index);
                }
            }

            /// <summary>Draws the triangles added so far with this texture; null: nothing.</summary>
            public void Show(Texture with)
            {
                texture = with;
                enabled = with != null;
                SetAllDirty();
            }

            protected override void OnPopulateMesh(VertexHelper vh)
            {
                vh.Clear();
                Rect rect = rectTransform.rect;
                float scale = rect.width / Span;
                for (int i = 0; i < points.Count; i++)
                {
                    vh.AddVert(rect.center + (points[i] - new Vector2(0.5f, 0.5f)) * scale, color, uvs[i]);
                }
                for (int i = 0; i + 2 < triangles.Count; i += 3)
                {
                    vh.AddTriangle(triangles[i], triangles[i + 1], triangles[i + 2]);
                }
            }
        }
    }
}
