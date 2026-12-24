using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.Blueprints
{
    /// <summary>
    /// Builds a blueprint's parts straight into the edit room, finished and exactly as saved: no materials, no research
    /// and no support needed, since a saved part may stand where the game would not let it be built (its floor was
    /// changed later).
    /// </summary>
    internal static class BpRoomBuilder
    {
        /// <summary>Builds every part this game knows; the others are added to <paramref name="unknown"/>.</summary>
        public static void Build(IEnumerable<BlueprintPart> parts, int originX, int originY, List<BlueprintPart> unknown)
        {
            foreach (BlueprintPart part in parts)
            {
                BuildingDef def = BlueprintGame.Def(part.PrefabId);
                Tag[] materials = def != null ? Materials(part, def) : null;
                GameObject made = null;
                if (materials != null)
                {
                    try
                    {
                        made = Build(part, def, materials, Grid.XYToCell(originX + part.X, originY + part.Y));
                    }
                    catch (Exception e)
                    {
                        Log.WarnOnce("Blueprints.Room.Build." + part.PrefabId, e);
                    }
                }
                if (made == null)
                {
                    unknown?.Add(part);
                }
            }
        }

        private static GameObject Build(BlueprintPart part, BuildingDef def, Tag[] materials, int cell)
        {
            float temperature = Mathf.Min(def.Temperature, ElementLoader.GetMinMeltingPointAmongElements(materials) - 10f);
            GameObject made = def.Build(cell, part.Orientation, null, materials, temperature,
                BlueprintGame.OwnedFacade(part.Facade, def)?.Id, false, GameClock.Instance.GetTime());
            if (made == null)
            {
                return null;
            }
            if (def.isUtility && made.TryGetComponent(out KAnimGraphTileVisualizer visualizer))
            {
                visualizer.Connections = (UtilityConnections)(part.Connections & 15);
            }
            PendingSettings.ApplyWhenSpawned(made, PendingSettings.ForSite(part.Settings, def));
            return made;
        }

        /// <summary>One material per ingredient: the saved one, or a fitting one where this game does not have it. Null when
        /// an ingredient has none at all.</summary>
        private static Tag[] Materials(BlueprintPart part, BuildingDef def)
        {
            Tag[] result = new Tag[def.MaterialCategory.Length];
            for (int i = 0; i < result.Length; i++)
            {
                if (i < part.Materials.Length && BlueprintGame.TryMaterial(part.Materials[i], out Tag saved, out Element _))
                {
                    result[i] = saved;
                    continue;
                }
                List<Tag> fitting = BlueprintGame.MaterialsFor(def.MaterialCategory[i]);
                if (fitting.Count == 0)
                {
                    return null;
                }
                result[i] = fitting[0];
            }
            return result;
        }
    }
}
