using System.Collections.Generic;
using System.Text;
using GravitasToolkit.Core;
using UnityEngine;

namespace ToolkitTests
{
    /// <summary>
    /// StorageCapacity: raises the solid and gas multipliers in-game, checks prefabs, built buildings, the
    /// capacity side-screen maximum and the reservoir pipe intake, then sets 1 again and checks every value
    /// is back to the game's own. Not compiled by the author (needs the deployed GravitasToolkit.dll).
    /// </summary>
    public static class StorageCapacityTest
    {
        public static string Run(string arg)
        {
            var output = new StringBuilder();
            var r = new Report("StorageCapacity", output);
            Options o = Options.Instance;
            float oldSolid = o.StorageCapacitySolid, oldGas = o.StorageCapacityGas;
            bool oldOn = o.StorageCapacity;
            try
            {
                Storage binPrefab = Assets.GetPrefab(StorageLockerConfig.ID).GetComponent<Storage>();
                GameObject gasPrefab = Assets.GetPrefab(GasReservoirConfig.ID);
                StorageTile.Def tileDef = Assets.GetPrefab(StorageTileConfig.ID).GetDef<StorageTile.Def>();
                int binComponents = binPrefab.GetComponents<Component>().Length;
                r.Equal(20000f, binPrefab.capacityKg, "bin prefab at 1x");
                r.Equal(1000f, gasPrefab.GetComponent<Storage>().capacityKg, "gas reservoir prefab at 1x");
                r.Equal(1000f, gasPrefab.GetComponent<ConduitConsumer>().capacityKG, "gas reservoir intake at 1x");
                r.Equal(1000f, tileDef.MaxCapacity, "storage tile slider max at 1x");

                GameObject bin = Kit.FindOne(StorageLockerConfig.ID);
                GameObject gas = Kit.FindOne(GasReservoirConfig.ID);
                List<string> before = bin != null ? Kit.Descriptors(bin) : null;

                o.StorageCapacity = true;
                o.StorageCapacitySolid = 3f;
                o.StorageCapacityGas = 2f;
                FeatureRegistry.ApplyOptions();
                r.Equal(60000f, binPrefab.capacityKg, "bin prefab at 3x");
                r.Equal(3000f, tileDef.MaxCapacity, "storage tile slider max at 3x");
                r.Equal(2000f, gasPrefab.GetComponent<ConduitConsumer>().capacityKG, "gas reservoir intake at 2x");
                if (bin != null)
                {
                    r.Equal(60000f, bin.GetComponent<Storage>().capacityKg, "built bin at 3x");
                    r.Equal(60000f, bin.GetComponent<IUserControlledCapacity>().MaxCapacity, "bin side-screen max at 3x");
                    r.Info("bin descriptors 1x: " + string.Join(" | ", before));
                    r.Info("bin descriptors 3x: " + string.Join(" | ", Kit.Descriptors(bin)));
                }
                if (gas != null)
                {
                    r.Equal(2000f, gas.GetComponent<Storage>().capacityKg, "built gas reservoir at 2x");
                    r.Equal(2000f, gas.GetComponent<ConduitConsumer>().capacityKG, "built gas reservoir intake at 2x");
                }

                o.StorageCapacitySolid = 1f;
                o.StorageCapacityGas = 1f;
                FeatureRegistry.ApplyOptions();
                r.Equal(20000f, binPrefab.capacityKg, "bin prefab back at 1x");
                r.Equal(1000f, tileDef.MaxCapacity, "storage tile slider max back at 1x");
                r.Equal(1000f, gasPrefab.GetComponent<ConduitConsumer>().capacityKG, "gas intake back at 1x");
                r.Equal(binComponents, binPrefab.GetComponents<Component>().Length, "no component added to the bin prefab");
                if (bin != null)
                {
                    r.Equal(20000f, bin.GetComponent<Storage>().capacityKg, "built bin back at 1x");
                }
            }
            finally
            {
                o.StorageCapacitySolid = oldSolid;
                o.StorageCapacityGas = oldGas;
                o.StorageCapacity = oldOn;
                FeatureRegistry.ApplyOptions();
            }
            r.Summary();
            return output.ToString();
        }
    }
}
