namespace GravitasToolkit.Features.Blueprints
{
    /// <summary>Where the UI finds the placer.</summary>
    internal static class BlueprintPlacement
    {
        /// <summary>The placer; null while the feature is off.</summary>
        public static BlueprintPlacer Placer => BlueprintsFeature.IsActive ? BlueprintPlacer.Instance : null;

        /// <summary>Outlines left on the map by "Outline only" placements (not saved; gone on reload).</summary>
        public static int OutlineCount => BlueprintPlacer.Instance.OutlineCount;

        /// <summary>Removes every outline left on the map.</summary>
        public static void ClearOutlines()
        {
            BlueprintPlacer.Instance.ClearOutlines();
        }
    }
}
