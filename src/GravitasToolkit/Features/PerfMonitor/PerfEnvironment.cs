using System;
using System.Reflection;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.PerfMonitor
{
    /// <summary>
    /// What the monitor needs to know about the engine it runs on, read without a reference to any other assembly.
    /// Moono: an assembly whose name starts with "OniMoono" is loaded (Moono's own host and game tweaks are), or, as a
    /// second sign, the runtime is not Mono (the original Unity player always has the Mono.Runtime type; Moono runs on
    /// .NET).
    /// </summary>
    internal static class PerfEnvironment
    {
        private static bool checkedMoono;
        private static bool onMoono;
        private static string moonoSign = "not checked";

        /// <summary>Tests only: pretend the engine is (true) or is not (false) Moono; null = detect.</summary>
        public static bool? TestOverride { get; set; }

        public static bool OnMoono
        {
            get
            {
                if (TestOverride.HasValue)
                {
                    return TestOverride.Value;
                }
                if (!checkedMoono)
                {
                    checkedMoono = true;
                    DetectMoono();
                }
                return onMoono;
            }
        }

        /// <summary>Which sign was used (for the log and tests).</summary>
        public static string MoonoSign
        {
            get
            {
                _ = OnMoono;
                return moonoSign;
            }
        }

        private static void DetectMoono()
        {
            try
            {
                foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    string name = a.GetName().Name;
                    if (name != null && name.StartsWith("OniMoono", StringComparison.Ordinal))
                    {
                        onMoono = true;
                        moonoSign = "assembly " + name + " loaded";
                        return;
                    }
                }
                if (Type.GetType("Mono.Runtime") == null)
                {
                    onMoono = true;
                    moonoSign = "no OniMoono assembly, but the runtime is not Mono";
                    return;
                }
                moonoSign = "no OniMoono assembly, Mono runtime";
            }
            catch (Exception e)
            {
                moonoSign = "check failed: " + e.GetType().Name;
            }
        }

        // ---- Vertical sync ----

        private static bool vsyncChecked;
        private static FieldInfo[] releaseVsyncOverride = Array.Empty<FieldInfo>();

        /// <summary>
        /// The swap interval Moono uses instead of the game's QualitySettings.vSyncCount, or -1 when it follows the game's
        /// setting (always -1 on the original player). Moono takes it from its `--vsync-count` launch option; a mod's
        /// change to vSyncCount then has no effect. Read by reflection from VkDevice/GlDevice.SwapIntervalOverride.
        /// </summary>
        public static int MoonoVsyncOverride()
        {
            if (!OnMoono)
            {
                return -1;
            }
            if (!vsyncChecked)
            {
                vsyncChecked = true;
                try
                {
                    var fields = new System.Collections.Generic.List<FieldInfo>();
                    foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        string name = a.GetName().Name;
                        if (name == null || !name.StartsWith("OniMoono", StringComparison.Ordinal))
                        {
                            continue;
                        }
                        foreach (string tn in new[] { "OniMoono.Desktop.Vulkan.VkDevice", "OniMoono.Desktop.Gl.GlDevice" })
                        {
                            Type t = a.GetType(tn, false);
                            FieldInfo f = t?.GetField("SwapIntervalOverride", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                            if (f != null && f.FieldType == typeof(int))
                            {
                                fields.Add(f);
                            }
                        }
                    }
                    releaseVsyncOverride = fields.ToArray();
                }
                catch (Exception e)
                {
                    Log.WarnOnce("PerfMonitor.MoonoVsyncFields", e);
                }
            }
            try
            {
                foreach (FieldInfo f in releaseVsyncOverride)
                {
                    int r = (int)f.GetValue(null);
                    if (r >= 0)
                    {
                        return r;
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PerfMonitor.MoonoVsync", e);
            }
            return -1;
        }

        /// <summary>Refreshes per picture the frames are held to now: Moono's override when it has one, else the game's setting.</summary>
        public static int EffectiveVsync()
        {
            int o = MoonoVsyncOverride();
            return o >= 0 ? o : QualitySettings.vSyncCount;
        }

        /// <summary>Tests: where the vsync reading comes from.</summary>
        public static string VsyncSources()
        {
            MoonoVsyncOverride();
            return "releaseFields=" + releaseVsyncOverride.Length + " override=" + MoonoVsyncOverride() + " quality=" + QualitySettings.vSyncCount;
        }
    }

    /// <summary>The colony's size, counted on request (opening the window, the measuring pass), never per frame. A count
    /// that cannot be taken (a list the game has not made yet) stays -1, which the window shows as no number.</summary>
    internal struct PerfColonyCounts
    {
        public int Cycle, Duplicants, Critters, LooseItems, Buildings, Utilities, Asteroids;
        public int Plants, Pipes, Rails, Wires, LogicWires, Rockets, Rooms, Doors, StorageBuildings;

        public static PerfColonyCounts Take()
        {
            PerfColonyCounts c = new PerfColonyCounts { Cycle = -1, Duplicants = -1, Critters = -1, LooseItems = -1, Buildings = -1, Utilities = -1, Asteroids = -1,
                Plants = -1, Pipes = -1, Rails = -1, Wires = -1, LogicWires = -1, Rockets = -1, Rooms = -1, Doors = -1, StorageBuildings = -1 };
            if (Game.Instance == null)
            {
                return c;
            }
            try { c.Cycle = GameClock.Instance.GetCycle() + 1; } catch (Exception) { }
            try { c.Duplicants = Components.LiveMinionIdentities.Count; } catch (Exception) { }
            try
            {
                // Critters and robots (sweepies, rovers): the brains that are not a Duplicant's.
                int n = 0;
                foreach (Brain b in Components.Brains.Items)
                {
                    if (b == null)
                    {
                        continue;
                    }
                    KPrefabID id = b.GetComponent<KPrefabID>();
                    if (b is CreatureBrain || (id != null && (id.HasTag(GameTags.Creature) || id.HasTag(GameTags.Robot))))
                    {
                        n++;
                    }
                }
                c.Critters = n;
            }
            catch (Exception) { }
            try { c.Plants = Components.Uprootables.Count; } catch (Exception) { }
            try { c.Rockets = Components.Clustercrafts.Count; } catch (Exception) { }
            try
            {
                // Rooms of a kind (a bedroom, a great hall...): the prober also lists plain enclosed spaces.
                RoomType neutral = Db.Get().RoomTypes.Neutral;
                int n = 0;
                foreach (Room room in Game.Instance.roomProber.rooms)
                {
                    if (room != null && room.roomType != null && room.roomType != neutral)
                    {
                        n++;
                    }
                }
                c.Rooms = n;
            }
            catch (Exception) { }
            try
            {
                int n = 0;
                foreach (Pickupable p in Components.Pickupables.Items)
                {
                    if (p != null && p.storage == null && p.KPrefabID != null && !p.KPrefabID.HasTag(GameTags.Creature) && !p.KPrefabID.HasTag(GameTags.BaseMinion))
                    {
                        n++;
                    }
                }
                c.LooseItems = n;
            }
            catch (Exception) { }
            try
            {
                int b = 0, u = 0, pipes = 0, rails = 0, wires = 0, logic = 0, doors = 0, storage = 0;
                foreach (BuildingComplete bc in Components.BuildingCompletes.Items)
                {
                    if (bc == null)
                    {
                        continue;
                    }
                    if (bc.Def != null && bc.Def.isUtility)
                    {
                        u++;
                        switch (bc.Def.ObjectLayer)
                        {
                            case ObjectLayer.GasConduit:
                            case ObjectLayer.LiquidConduit:
                                pipes++;
                                break;
                            case ObjectLayer.SolidConduit:
                                rails++;
                                break;
                            case ObjectLayer.Wire:
                                wires++;
                                break;
                            case ObjectLayer.LogicWire:
                                logic++;
                                break;
                        }
                    }
                    else
                    {
                        b++;
                        if (bc.GetComponent<Door>() != null)
                        {
                            doors++;
                        }
                        else if (bc.GetComponent<Storage>() != null)
                        {
                            storage++;
                        }
                    }
                }
                c.Buildings = b;
                c.Utilities = u;
                c.Pipes = pipes;
                c.Rails = rails;
                c.Wires = wires;
                c.LogicWires = logic;
                c.Doors = doors;
                c.StorageBuildings = storage;
            }
            catch (Exception) { }
            try
            {
                int n = 0;
                foreach (WorldContainer w in ClusterManager.Instance.WorldContainers)
                {
                    if (w != null && !w.IsModuleInterior && w.IsDiscovered)
                    {
                        n++;
                    }
                }
                c.Asteroids = n;
            }
            catch (Exception) { }
            return c;
        }
    }
}
