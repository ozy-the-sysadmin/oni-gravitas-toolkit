// New colony (ClusterSetup option), stage A: the model, its operations and the generation hooks. arg: ';'-separated steps.
//   model[:<clusterId>@<seed>]  front end: create, refresh, validate, change count, undo/redo, code round trip, composition
//                               operations, radius, Demolior cycles, the game's coordinate. Prints the predicted hexes.
//   positions:<clusterId>@<seed> prints every asteroid's and point of interest's predicted hex (compare with the mock-up's ?positions).
//   start:<code>                parses a settings code (ours or the game's) and starts world generation with it (front end).
//   startedit[:<clusterId>@<seed>] a customised setup (copy added, asteroid swapped and pinned, size 90%, traits chosen, radius +2,
//                               a POI with capacity, Demolior 350 cycles) is started; then use "colony" in the new colony.
//   teleporter[:<clusterId>@<seed>] 40 new sets and 40 rerolls of the teleporter's asteroid: kept, and no avoidable TeleporterMoved.
//   colony                      new colony: compares the generated cluster with the last started setup (hexes, worlds, traits,
//                               seasons, fixed traits, POIs and their capacity/refill, sizes, Demolior time).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Klei.CustomSettings;
using GravitasToolkit.Features.NewColony;

namespace OniTests
{
    public static class ClusterModelTest
    {
        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("ClusterModel " + arg, output);
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                int colon = step.IndexOf(':');
                string name = colon < 0 ? step : step.Substring(0, colon);
                string rest = colon < 0 ? "" : step.Substring(colon + 1);
                r.Info("> " + step);
                try
                {
                    switch (name)
                    {
                        case "model": Model(r, rest); break;
                        case "positions": Positions(r, Setup(r, rest)); break;
                        case "start": StartCode(r, rest); break;
                        case "startedit": StartEdited(r, rest); break;
                        case "colony": Colony(r); break;
                        case "teleporter": Teleporter(r, rest); break;
                        default: r.Check(false, "unknown step " + name); break;
                    }
                }
                catch (Exception e)
                {
                    r.Check(false, step + " threw", e.ToString());
                }
                yield return null;
            }
            r.Summary();
        }

        static IColonySetupService S => NewColonyFeature.Service;

        static ColonySetup Setup(Report r, string spec)
        {
            ColonySetup setup = S.CreateFromCurrentSettings();
            if (!string.IsNullOrEmpty(spec))
            {
                string[] p = spec.Split('@');
                setup = S.Create(p[0], p.Length > 1 ? int.Parse(p[1]) : setup.Seed, setup);
            }
            r.Info("cluster " + setup.ClusterId + " seed " + setup.Seed + " radius " + setup.Radius + " asteroids " + setup.Asteroids.Count + " pois " + setup.Pois.Count);
            return setup;
        }

        static void Positions(Report r, ColonySetup setup)
        {
            for (int i = 0; i < setup.Asteroids.Count; i++)
            {
                AsteroidSetup a = setup.Asteroids[i];
                r.Info("#" + i + " " + S.World(a.World)?.Name + " " + a.World + " hex " + a.Hex + " ring " + a.Hex.Ring + (a.IsStart ? " START" : "") + (a.OutsideOwnRings ? " outside-own-rings" : "")
                    + " traits [" + string.Join(", ", a.Traits.ToArray()) + "] landmarks [" + string.Join(", ", S.LandmarksOf(setup, i).ToArray()) + "]");
            }
            foreach (PoiSetup p in setup.Pois)
            {
                r.Info("poi " + p.Source + " " + p.Type + " " + p.Hex);
            }
        }

        static void Model(Report r, string spec)
        {
            if (!r.Require(S != null, "service available (option on)")) return;
            ColonySetup setup = Setup(r, spec);
            ProcGen.ClusterLayout layout = SettingsCacheLayout(setup.ClusterId);
            r.Check(layout != null, "cluster found");
            r.Equal(layout.worldPlacements.Count, setup.Asteroids.Count, "own asteroid count");
            r.Equal(1, setup.Asteroids.Count(a => a.IsStart), "one start");
            r.Equal(layout.numRings, setup.Radius, "own radius");
            r.Equal(0, S.ChangeCount(setup), "no changes on a fresh setup");
            List<SetupProblem> problems = S.Validate(setup);
            foreach (SetupProblem p in problems) r.Info("problem: " + p);
            r.Check(!problems.Exists(p => p.Severity == ProblemSeverity.Error), "fresh setup has no errors");
            r.Check(setup.Asteroids.Select(a => a.Hex).Distinct().Count() == setup.Asteroids.Count, "asteroid hexes distinct");
            Positions(r, setup);

            // Code round trip
            string code = S.ToCode(setup);
            r.Info("code " + code.Length + " chars: " + code);
            r.Check(S.TryParseCode(code, out ColonySetup parsed, out string error), "own code parses", error);
            if (parsed != null) r.Equal(code, S.ToCode(parsed), "code round trip");
            string coordinate = CustomGameSettings.Instance.GetSettingsCoordinate();
            r.Check(S.TryParseCode(coordinate, out ColonySetup fromGame, out error), "game coordinate parses: " + coordinate, error);

            // History
            var history = new ColonySetupHistory();
            history.Push("add", setup);
            int added = S.AddRandomAsteroid(setup, new Random(1));
            r.Check(added >= 0 && setup.Asteroids.Count == layout.worldPlacements.Count + 1, "add random asteroid");
            r.Check(S.ChangeCount(setup) >= 1, "change counted after add");
            ColonySetup undone = history.Undo(setup);
            r.Check(undone != null && undone.Asteroids.Count == layout.worldPlacements.Count, "undo restores the count");
            ColonySetup redone = history.Redo(undone);
            r.Check(redone != null && redone.Asteroids.Count == layout.worldPlacements.Count + 1, "redo re-adds");
            setup = redone;

            // A copy of an asteroid that is already there, with its own traits
            int start = setup.StartIndex;
            int outer = setup.Asteroids.FindIndex(a => !a.IsStart);
            if (outer >= 0)
            {
                string world = setup.Asteroids[outer].World;
                int copy = S.AddAsteroid(setup, world, null);
                r.Check(copy >= 0 && setup.Asteroids.Count(a => a.World == world) >= 2, "duplicate asteroid added");
                setup.Asteroids[copy].TraitsChosen = true;
                setup.Asteroids[copy].Traits = S.RandomTraits(setup, copy, new Random(2));
                S.Refresh(setup);
                r.Check(!setup.Asteroids[outer].TraitsChosen, "original keeps its seed traits");
                S.RemoveAsteroid(setup, copy, true);
            }
            S.RemoveAsteroid(setup, start, true);
            r.Check(setup.StartIndex >= 0, "start cannot be removed");

            // Radius
            int radius = setup.Radius;
            setup.Radius = radius + 2;
            S.Refresh(setup);
            r.Check(setup.Asteroids.TrueForAll(a => a.Hex.Ring <= setup.Radius - 1), "hexes on the larger map");
            r.Info("natural radii: " + string.Join(", ", S.NaturalRadii(setup).Select(x => x.ToString()).ToArray()));
            S.NewAsteroidSet(setup, new Random(3));
            r.Info("new set: " + setup.Asteroids.Count + " asteroids at radius " + setup.Radius);
            r.Check(!S.Validate(setup).Exists(p => p.Code == "HexTaken" || p.Code == "OffMap"), "new set has distinct hexes on the map");

            // Pin an asteroid on a free hex
            int pin = setup.Asteroids.FindIndex(a => !a.IsStart);
            HexPos? free = S.NearestFreeHex(setup, new HexPos(setup.Radius - 1, 0));
            if (pin >= 0 && free.HasValue)
            {
                r.Check(S.CanPlace(setup, free.Value, false, pin) == null, "free hex accepted");
                setup.Asteroids[pin].Hex = free.Value;
                setup.Asteroids[pin].Pinned = true;
                S.Refresh(setup);
                r.Equal(free.Value, setup.Asteroids[pin].Hex, "pinned hex kept after refresh");
                S.SetSeed(setup, setup.Seed + 1);
                r.Equal(free.Value, setup.Asteroids[pin].Hex, "pinned hex kept after a new seed");
            }

            // Demolior
            S.SetDemoliorCycles(setup, 350);
            r.Equal(350, S.DemoliorCycles(setup), "Demolior 350 cycles");
            S.SetDemoliorCycles(setup, 300);
            r.Equal("Easy", setup.GameSettings[CustomGameSettingConfigs.DemoliorDifficulty.id], "300 cycles is the game's Easy level");

            // Catalog sanity
            r.Check(S.Clusters().Count > 0, "clusters listed");
            r.Check(S.WorldChoices(setup, setup.StartIndex).TrueForAll(c => c.World.CanStart), "start choices can start");
            r.Info("traits " + S.Traits(setup, 0).Count + ", seasons " + S.Seasons(setup, 0).Count + ", geyser types " + S.GeyserTypes(setup).Count
                + ", poi types " + S.PoiTypes(setup).Count + ", stories " + S.Stories(setup).Count + ", settings " + S.GameSettings(setup).Count + ", mixing " + S.MixingSettings(setup).Count);
            GeyserSummary g = S.Geysers(setup, setup.StartIndex);
            r.Info("start geysers: guaranteed " + g.Guaranteed.Count + " usually " + g.Usually.Count + " random " + g.Random);
            foreach (ChangeLine line in S.Changes(setup)) r.Info("change: " + line);
        }

        static bool Moved(ColonySetup setup) => S.Validate(setup).Exists(p => p.Code == "TeleporterMoved");

        static bool HasTeleporter(ColonySetup setup)
        {
            for (int i = 0; i < setup.Asteroids.Count; i++)
            {
                if (S.LandmarksOf(setup, i).Contains("Teleporter")) return true;
            }
            return false;
        }

        // New sets and rerolls of the teleporter's asteroid keep the teleporter and put it on a world that places it by itself.
        static void Teleporter(Report r, string spec)
        {
            ColonySetup fresh = Setup(r, spec);
            if (!r.Require(HasTeleporter(fresh), "cluster has a teleporter")) return;
            int setsMoved = 0, setsLost = 0;
            for (int k = 1; k <= 40; k++)
            {
                ColonySetup setup = fresh.Clone();
                S.NewAsteroidSet(setup, new Random(k));
                if (!HasTeleporter(setup)) setsLost++;
                else if (Moved(setup))
                {
                    setsMoved++;
                    Positions(r, setup);
                }
            }
            r.Equal(0, setsLost, "new sets keep the teleporter");
            r.Equal(0, setsMoved, "new sets: no TeleporterMoved warning");
            int rerollsMoved = 0, rerollsAvoidable = 0;
            for (int k = 1; k <= 40; k++)
            {
                ColonySetup setup = fresh.Clone();
                int holder = Enumerable.Range(0, setup.Asteroids.Count).First(i => S.LandmarksOf(setup, i).Contains("Teleporter"));
                S.RerollAsteroid(setup, holder, new Random(k));
                if (!Moved(setup)) continue;
                rerollsMoved++;
                // A warning is right only when no other outer asteroid places the teleporter by itself.
                if (setup.Asteroids.Exists(a => !a.IsStart && a.World != setup.Asteroids[holder].World
                    && ProcGen.SettingsCache.worlds.GetWorldData(a.World)?.startingBaseTemplate?.Contains("warpworld") == true))
                {
                    rerollsAvoidable++;
                }
            }
            r.Equal(0, rerollsAvoidable, "rerolls: no avoidable TeleporterMoved warning");
            r.Equal(0, rerollsMoved, "rerolls of the teleporter's asteroid draw a world that places it");
        }

        static ProcGen.ClusterLayout SettingsCacheLayout(string id) =>
            ProcGen.SettingsCache.clusterLayouts.clusterCache.TryGetValue(id, out var layout) ? layout : null;

        static void StartCode(Report r, string code)
        {
            if (!r.Require(S.TryParseCode(code, out ColonySetup setup, out string error), "code parses", error)) return;
            foreach (SetupProblem p in S.Validate(setup)) r.Info("problem: " + p);
            S.Start(setup);
            r.Check(true, "started " + setup.ClusterId + " seed " + setup.Seed);
        }

        static void StartEdited(Report r, string spec)
        {
            ColonySetup setup = Setup(r, spec);
            setup.Radius += 2;
            S.Refresh(setup);
            int outer = setup.Asteroids.FindIndex(a => !a.IsStart);
            if (outer >= 0)
            {
                S.AddAsteroid(setup, setup.Asteroids[outer].World, null);
                var swap = S.WorldChoices(setup, outer).FirstOrDefault(c => c.Unavailable == null && !c.IsCurrent);
                if (swap != null) S.SetWorld(setup, outer, swap.World.Path);
                setup.Asteroids[outer].SizePercent = 90;
                setup.Asteroids[outer].TraitsChosen = true;
                setup.Asteroids[outer].Traits = S.RandomTraits(setup, outer, new Random(5));
                HexPos? free = S.NearestFreeHex(setup, new HexPos(setup.Radius - 1, 0));
                if (free.HasValue)
                {
                    setup.Asteroids[outer].Hex = free.Value;
                    setup.Asteroids[outer].Pinned = true;
                }
            }
            if (setup.Pois.Count > 0)
            {
                PoiSetup poi = setup.Pois.FirstOrDefault(p => p.Type.StartsWith("HarvestableSpacePOI_"));
                if (poi != null)
                {
                    poi.CapacityKg = 123456f;
                    poi.RefillCycles = 42f;
                }
            }
            S.SetDemoliorCycles(setup, 350);
            S.Refresh(setup);
            foreach (SetupProblem p in S.Validate(setup)) r.Info("problem: " + p);
            r.Info("code " + S.ToCode(setup));
            Positions(r, setup);
            S.Start(setup);
            r.Check(true, "started");
        }

        static void Colony(Report r)
        {
            ColonySetup setup = S.LastStarted;
            if (!r.Require(setup != null, "a setup was started")) return;
            var cluster = SaveLoader.Instance.clusterDetailSave;
            var worlds = ClusterManager.Instance.WorldContainers.Where(w => !w.IsModuleInterior).ToList();
            r.Equal(setup.Asteroids.Count, worlds.Count, "asteroid count");
            foreach (WorldContainer w in worlds)
            {
                var entity = w.GetComponent<AsteroidGridEntity>();
                r.Info("world " + w.id + " " + w.worldName + " size " + w.WorldSize + " at " + entity.Location + " traits [" + string.Join(", ", w.WorldTraitIds?.ToArray() ?? new string[0])
                    + "] sun " + w.sunlightFixedTrait + " rad " + w.cosmicRadiationFixedTrait + " nl " + w.northernLightFixedTrait);
            }
            for (int i = 0; i < setup.Asteroids.Count; i++)
            {
                AsteroidSetup a = setup.Asteroids[i];
                WorldContainer w = worlds.FirstOrDefault(c => c.GetComponent<AsteroidGridEntity>().Location == new AxialI(a.Hex.R, a.Hex.Q));
                if (!r.Check(w != null, "asteroid #" + i + " " + a.World + " on " + a.Hex)) continue;
                r.Equal(a.World, w.worldName, "#" + i + " world");
                if (a.TraitsChosen) r.Check(new HashSet<string>(w.WorldTraitIds ?? new List<string>()).SetEquals(a.Traits), "#" + i + " traits");
                if (a.Sunlight != null) r.Equal(a.Sunlight, w.sunlightFixedTrait, "#" + i + " sunlight");
            }
            if (DlcManager.FeatureClusterSpaceEnabled())
            {
                foreach (PoiSetup p in setup.Pois)
                {
                    var at = ClusterGrid.Instance.GetEntitiesOnCell(new AxialI(p.Hex.R, p.Hex.Q));
                    var entity = at.FirstOrDefault(e => e.PrefabID().Name == p.Type);
                    r.Check(entity != null, "poi " + p.Type + " on " + p.Hex);
                    if (entity != null && p.CapacityKg != null)
                    {
                        var smi = entity.GetSMI<HarvestablePOIStates.Instance>();
                        r.Check(smi != null && Math.Abs(smi.configuration.GetMaxCapacity() - p.CapacityKg.Value) < 1f, "poi capacity " + p.CapacityKg, smi?.configuration.GetMaxCapacity().ToString());
                        if (p.RefillCycles != null) r.Check(smi != null && Math.Abs(smi.configuration.GetRechargeTime() - p.RefillCycles.Value * 600f) < 1f, "poi refill " + p.RefillCycles, smi?.configuration.GetRechargeTime().ToString());
                    }
                }
            }
            if (setup.GameSettings.TryGetValue(CustomGameSettingConfigs.DemoliorDifficulty.id, out string level))
            {
                r.Info("Demolior level " + level + " impact time " + LargeImpactorEvent.GetImpactTime() / 600f + " cycles");
            }
        }
    }
}
