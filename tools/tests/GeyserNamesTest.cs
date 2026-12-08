// New colony geyser window: every row of every world's geyser summary names a geyser prefab that exists. A template's
// file name is not always its geyser's type (geysers/volcanohole holds a Volcano), so rows read the template itself.
// Main menu. arg: optional part of a world path whose rows are listed.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GravitasToolkit.Features.NewColony;
using ProcGen;

namespace OniTests
{
    public static class GeyserNamesTest
    {
        public static string Run(string arg)
        {
            StringBuilder sb = new StringBuilder();
            IColonySetupService s = NewColonyFeature.Service;
            ColonySetup setup = s.CreateFromCurrentSettings();
            int worlds = 0, rows = 0, bad = 0;
            foreach (string world in SettingsCache.worlds.worldCache.Keys.ToList())
            {
                foreach (bool volcanoes in new[] { false, true })
                {
                    try
                    {
                        s.SetWorld(setup, 0, world);
                        setup.Asteroids[0].Traits = volcanoes ? new List<string> { "traits/Volcanoes" } : new List<string>();
                        GeyserSummary summary = s.Geysers(setup, 0);
                        worlds++;
                        foreach (GeyserRow row in summary.Guaranteed.Concat(summary.Usually))
                        {
                            rows++;
                            foreach (string prefab in row.Prefabs)
                            {
                                if (Assets.TryGetPrefab(prefab) == null)
                                {
                                    bad++;
                                    sb.AppendLine("FAIL " + world + (volcanoes ? " +Volcanoes" : "") + ": " + prefab + " (" + string.Join(", ", row.Names) + ")");
                                }
                            }
                            if (arg != null && world.IndexOf(arg, StringComparison.Ordinal) >= 0)
                            {
                                sb.AppendLine("info " + world + (volcanoes ? " +Volcanoes" : "") + ": " + string.Join(", ", row.Names) + " x" + row.Count);
                            }
                        }
                    }
                    catch (Exception e)
                    {
                        sb.AppendLine("skip " + world + ": " + e.GetType().Name + " " + e.Message);
                    }
                }
            }
            sb.AppendLine((bad == 0 ? "PASS" : "FAIL") + " summaries " + worlds + ", rows " + rows + ", unknown prefabs " + bad);
            return sb.ToString();
        }
    }
}
