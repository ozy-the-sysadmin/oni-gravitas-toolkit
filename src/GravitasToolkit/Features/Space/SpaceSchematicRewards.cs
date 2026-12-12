using System;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// Where anomalies hand out Gravitas schematics. Anomalies (tier 2-3) roll a Schematic reward and take part in the
    /// colony's deal of six (SchematicPool). The schematics feature fills <see cref="Grant"/>; while it is off, or when
    /// the schematic is known already or the six are dealt, the record gives <see cref="DatabanksInstead"/> data banks
    /// in the hex instead.
    /// </summary>
    internal static class SpaceSchematicRewards
    {
        public const float DatabanksInstead = 20f;

        /// <summary>
        /// Unlocks the schematic the schematics feature dealt to <paramref name="record"/> and returns the building's
        /// name; null when there is none to give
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
