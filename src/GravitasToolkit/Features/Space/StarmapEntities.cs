namespace GravitasToolkit.Features.Space
{
    internal static class StarmapEntities
    {
        /// <summary>
        /// Destroys a starmap entity of ours. It leaves the grid at once: Unity destroys at the end of the frame, and a starmap
        /// refresh before then (a new marker spawning in the same frame) would give the dying entity a picture nothing removes.
        /// </summary>
        public static void Destroy(ClusterGridEntity entity)
        {
            if (entity == null)
            {
                return;
            }
            if (ClusterGrid.Instance != null && ClusterGrid.Instance.cellContents.TryGetValue(entity.Location, out var here))
            {
                here.Remove(entity);
            }
            Util.KDestroyGameObject(entity.gameObject);
        }
    }
}
