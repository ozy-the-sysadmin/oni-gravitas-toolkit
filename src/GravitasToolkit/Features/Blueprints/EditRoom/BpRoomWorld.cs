using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.Blueprints
{
    /// <summary>
    /// The edit room's place on the starmap: hidden, never registered in the cluster grid. The game reads the active world's
    /// entity (name, location) in several screens, so the room must have one.
    /// </summary>
    internal sealed class BpRoomEntity : ClusterGridEntity
    {
        public override string Name => BlueprintsText.EditRoomName;

        public override EntityLayer Layer => EntityLayer.Craft;

        public override List<AnimConfig> AnimConfigs => new List<AnimConfig>();

        public override bool IsVisible => false;

        public override ClusterRevealLevel IsVisibleInFOW => ClusterRevealLevel.Hidden;

        public override void OnSpawn()
        {
        }

        public override void OnCleanUp()
        {
        }
    }

    /// <summary>
    /// A temporary walled world in the free part of the game's grid, where rocket interiors go. It is never announced as a
    /// new world (the asteroid list stays as it is) and never saved: saving waits until it is gone. Only Spaced Out's grid
    /// has free space.
    /// </summary>
    internal sealed class BpRoomWorld
    {
        private const int Wall = 2;
        private const int MinWidth = 44;
        private const int MinHeight = 30;

        /// <summary>Free cells around the blueprint, the widest that fits the grid being used.</summary>
        private static readonly int[] margins = { 16, 10, 6, 3 };

        private static GameObject prefab;

        private readonly WorldContainer world;
        private readonly int homeWorld;
        private readonly int saveBlocker;
        private readonly BpRoomBackdrop backdrop;

        public int Id => world.id;

        /// <summary>The bottom-left cell inside the walls, and the size inside them.</summary>
        public int X => world.WorldOffset.x + Wall;

        public int Y => world.WorldOffset.y + Wall;

        public int Width => world.Width - 2 * Wall;

        public int Height => world.Height - 2 * Wall;

        /// <summary>The size of the room for a blueprint; false when the grid has no free space for one.</summary>
        public static bool FindSize(Blueprint bp, out Vector2I size)
        {
            size = default;
            ClusterManager cluster = ClusterManager.Instance;
            if (cluster == null)
            {
                return false;
            }
            foreach (int margin in margins)
            {
                size = new Vector2I(Side(bp.Width, margin, MinWidth), Side(bp.Height, margin, MinHeight));
                if (size.x >= Grid.WidthInCells || size.y >= Grid.HeightInCells)
                {
                    continue;
                }
                Vector2I grid = BestFit.GetGridOffset(cluster.WorldContainers, cluster.PendingRocketInteriorDestructions, size, out Vector2I _);
                if (grid.x <= Grid.WidthInCells && grid.y <= Grid.HeightInCells)
                {
                    return true;
                }
            }
            return false;
        }

        private static int Side(int cells, int margin, int min)
        {
            return Mathf.Max(cells, Mathf.Min(BlueprintCapture.MaxSize, Mathf.Max(min, cells + 2 * margin))) + 2 * Wall;
        }

        /// <summary>Makes the room and its walls; null when the grid has no space after all.</summary>
        public static BpRoomWorld Create(Vector2I size)
        {
            return Grid.GetFreeGridSpace(size, out Vector2I offset) ? new BpRoomWorld(size, offset) : null;
        }

        private BpRoomWorld(Vector2I size, Vector2I offset)
        {
            ClusterManager cluster = ClusterManager.Instance;
            homeWorld = cluster.activeWorldId;
            saveBlocker = cluster.AddSaveBlocker("Gravitas Toolkit blueprint edit room");
            if (prefab == null)
            {
                prefab = EntityTemplates.CreateEntity("GravitasToolkitBlueprintRoom", "Blueprint edit room", false);
                prefab.AddOrGet<WorldInventory>();
                prefab.AddOrGet<WorldContainer>();
                prefab.AddOrGet<BpRoomEntity>();
                prefab.AddOrGetDef<AlertStateManager.Def>();
            }
            GameObject go = Util.KInstantiate(prefab);
            world = go.GetComponent<WorldContainer>();
            world.SetID(cluster.GetNextWorldId());
            world.worldOffset = offset;
            world.worldSize = size;
            world.isDiscovered = true;
            world.fullyEnclosedBorder = true;
            world.m_seasonIds = new List<string>();
            world.worldName = string.Empty;
            world.worldType = string.Empty;
            go.GetComponent<BpRoomEntity>().m_location = cluster.GetWorld(homeWorld).GetMyWorldLocation();
            ForEachCell((cell, edge) =>
            {
                Grid.WorldIdx[cell] = (byte)world.id;
                Grid.Visible[cell] = byte.MaxValue;
                Grid.Spawnable[cell] = byte.MaxValue;
                Pathfinding.Instance.AddDirtyNavGridCell(cell);
                if (edge)
                {
                    SimMessages.ReplaceElement(cell, SimHashes.Unobtanium, CellEventLogger.Instance.DebugTool, 20000f, 298f);
                }
            });
            go.SetActive(true);
            // What the game does for a new world, without telling the screens that list worlds. The diagnostics read the trackers.
            TrackerTool.Instance.AddNewWorldTrackers(world.id);
            ColonyDiagnosticUtility.Instance.AddWorld(world.id);
            backdrop = new BpRoomBackdrop(offset, size);
        }

        /// <summary>Shows the room, with a blueprint of this size in its middle filling most of the screen.</summary>
        public void Enter(int width, int height)
        {
            ClusterManager.Instance.SetActiveWorld(world.id);
            // At once: the game's own zoom drifts toward the mouse on the way.
            CameraController.Instance.SnapTo(new Vector3(world.WorldOffset.x + world.Width / 2f, world.WorldOffset.y + world.Height / 2f),
                Mathf.Clamp(Mathf.Max(height * 0.8f, width * 0.45f), 8f, 20f));
        }

        /// <summary>Back to the world the player came from, where they were looking.</summary>
        public void Exit()
        {
            ClusterManager.Instance.SetActiveWorld(homeWorld);
            if (SaveGame.Instance != null && SaveGame.Instance.TryGetComponent(out UserNavigation navigation))
            {
                // The camera's place in each world is saved with the colony.
                navigation.worldCameraPositions.Remove(world.id);
            }
        }

        public bool Holds(int cell)
        {
            return Grid.IsValidCell(cell) && Grid.WorldIdx[cell] == world.id;
        }

        /// <summary>Inside the walls.</summary>
        public bool Inside(int x, int y)
        {
            return x >= X && y >= Y && x < X + Width && y < Y + Height;
        }

        /// <summary>Everything that stands or lies in the room goes; the walls after it, a few frames later.</summary>
        public void DestroyContents()
        {
            foreach (BuildingComplete building in new List<BuildingComplete>(Components.BuildingCompletes.Items))
            {
                if (Holds(Grid.PosToCell(building)))
                {
                    Util.KDestroyGameObject(building.gameObject);
                }
            }
        }

        /// <summary>Things lying about: a blueprint holds none.</summary>
        public void DestroyItems()
        {
            foreach (Pickupable item in new List<Pickupable>(Components.Pickupables.Items))
            {
                if (item != null && Holds(Grid.PosToCell(item)))
                {
                    Util.KDestroyGameObject(item.gameObject);
                }
            }
        }

        public void DestroyRest()
        {
            DestroyItems();
            ForEachCell((cell, edge) => SimMessages.ReplaceElement(cell, SimHashes.Vacuum, CellEventLogger.Instance.DebugTool, 0f, 0f));
        }

        /// <summary>Gives the grid space back and lets the colony save again.</summary>
        public void Free()
        {
            try
            {
                backdrop.Destroy();
                Vector2I size = world.WorldSize;
                Vector2I offset = world.WorldOffset;
                world.CancelChores();
                ClusterManager.Instance.UnregisterWorldContainer(world);
                // Saved with the colony, and the one thing the game itself does not clear for a world that is gone.
                ColonyDiagnosticUtility.Instance.diagnosticCriteriaDisabled.Remove(world.id);
                ForEachCell((cell, edge) =>
                {
                    Grid.WorldIdx[cell] = ClusterManager.INVALID_WORLD_IDX;
                    Grid.Visible[cell] = 0;
                    Grid.Spawnable[cell] = 0;
                });
                Util.KDestroyGameObject(world.gameObject);
                Grid.FreeGridSpace(size, offset);
            }
            finally
            {
                ClusterManager.Instance.RemoveSaveBlocker(saveBlocker);
            }
        }

        private void ForEachCell(Action<int, bool> action)
        {
            Vector2I offset = world.WorldOffset;
            for (int y = 0; y < world.WorldSize.y; y++)
            {
                for (int x = 0; x < world.WorldSize.x; x++)
                {
                    bool edge = x < Wall || y < Wall || x >= world.WorldSize.x - Wall || y >= world.WorldSize.y - Wall;
                    action(Grid.XYToCell(offset.x + x, offset.y + y), edge);
                }
            }
        }
    }

    /// <summary>Drafting paper behind the edit room, one square a cell, in place of the starry sky.</summary>
    internal sealed class BpRoomBackdrop
    {
        private const int CellPixels = 32;
        private static readonly Color32 paper = new Color32(32, 44, 61, 255);
        private static readonly Color32 line = new Color32(62, 82, 108, 255);

        private readonly GameObject quad;
        private readonly Material material;
        private readonly Texture2D texture;
        private readonly Mesh mesh;

        public BpRoomBackdrop(Vector2I offset, Vector2I size)
        {
            texture = new Texture2D(CellPixels, CellPixels, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            Color32[] pixels = new Color32[CellPixels * CellPixels];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = i % CellPixels == 0 || i < CellPixels ? line : paper;
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            material = new Material(Shader.Find("Sprites/Default")) { mainTexture = texture };
            mesh = new Mesh
            {
                vertices = new[] { new Vector3(0f, 0f), new Vector3(0f, 1f), new Vector3(1f, 1f), new Vector3(1f, 0f) },
                uv = new[] { new Vector2(0f, 0f), new Vector2(0f, size.y), new Vector2(size.x, size.y), new Vector2(size.x, 0f) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
            quad = new GameObject("GravitasToolkitBlueprintRoomBackdrop", typeof(MeshFilter), typeof(MeshRenderer));
            quad.GetComponent<MeshFilter>().sharedMesh = mesh;
            quad.transform.position = new Vector3(offset.x, offset.y, Grid.GetLayerZ(Grid.SceneLayer.Background) - 0.1f);
            quad.transform.localScale = new Vector3(size.x, size.y, 1f);
            quad.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        public void Destroy()
        {
            UnityEngine.Object.Destroy(quad);
            UnityEngine.Object.Destroy(material);
            UnityEngine.Object.Destroy(texture);
            UnityEngine.Object.Destroy(mesh);
        }
    }
}
