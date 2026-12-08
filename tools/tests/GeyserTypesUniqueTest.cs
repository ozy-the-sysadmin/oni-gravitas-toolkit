// New colony geyser picker: one entry per geyser type and no two entries with the same name. The game registers
// "molten_niobium" twice (the generic geyser and the deprecated NiobiumGeyser entity).
// Main menu.
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GravitasToolkit.Features.NewColony;

namespace OniTests
{
    public static class GeyserTypesUniqueTest
    {
        public static string Run(string arg)
        {
            StringBuilder sb = new StringBuilder();
            IColonySetupService s = NewColonyFeature.Service;
            ColonySetup setup = s.CreateFromCurrentSettings();
            List<GeyserTypeInfo> types = s.GeyserTypes(setup);
            int bad = 0;
            foreach (IGrouping<string, GeyserTypeInfo> g in types.GroupBy(t => t.Id).Where(g => g.Count() > 1))
            {
                bad++;
                sb.AppendLine("FAIL id " + g.Key + " x" + g.Count());
            }
            foreach (IGrouping<string, GeyserTypeInfo> g in types.GroupBy(t => t.Name).Where(g => g.Count() > 1))
            {
                bad++;
                sb.AppendLine("FAIL name " + g.Key + ": " + string.Join(", ", g.Select(t => t.Id)));
            }
            GeyserTypeInfo niobium = types.FirstOrDefault(t => t.Id == "molten_niobium");
            sb.AppendLine("info molten_niobium: " + (niobium == null ? "absent" : niobium.Name + ", " + (niobium.Unavailable ?? "available")));
            sb.AppendLine((bad == 0 ? "PASS" : "FAIL") + " geyser types " + types.Count + ", duplicates " + bad);
            return sb.ToString();
        }
    }
}
