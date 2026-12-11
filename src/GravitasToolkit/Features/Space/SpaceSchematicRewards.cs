using System;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// Where anomalies and the vault hand out Gravitas schematics. Anomalies (tier 2-3) roll a Schematic reward and take
    /// part in the colony's deal of six (SchematicPool); the vault gives the Stellar Collector outside the six. The
    /// schematics feature fills <see cref="Grant"/>; while it is off, or when the schematic is known already or the six
    /// are dealt, the record gives <see cref="DatabanksInstead"/> data banks in the hex instead.
    /// </summary>
    internal static class SpaceSchematicRewards
    {
        /// <summary>The vault's schematic (outside the colony's cap of 6).</summary>
        public const string StellarCollector = "StellarCollector";

        public const float DatabanksInstead = 20f;

        /// <summary>
        /// Unlocks the schematic <paramref name="record"/> gives (its SchematicId, or the one the schematics feature
        /// assigned to it when SchematicId is empty) and returns the building's name; null when there is none to give
        /// (feature off, cap reached, already unlocked).
        /// </summary>
        public static Func<DiscoveryRecord, string> Grant { get; set; }

        public static string TryGrant(DiscoveryRecord record)
        {
            try
            {
                return Grant?.Invoke(record);
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceDiscoveries.Schematic", e);
                return null;
            }
        }
    }
}
