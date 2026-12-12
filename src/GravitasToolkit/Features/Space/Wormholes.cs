using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using HarmonyLib;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// "Wormholes" (Spaced Out, colonies made with a sun; 0-2 pairs set in New colony's Space sheet): a wormhole and its
    /// white hole on free hexes of the starmap, rolled once per colony (WormholeData) and shown as markers that are never
    /// saved (WormholeMarker).
    /// - A rocket that flies into a wormhole comes out at its white hole on the next 200 ms tick (WormholeTeleport): no
    ///   fuel, no stop, no "bad path" notice. A one-way trip ends there; a round trip flies home from the white hole.
    /// - Paths never pass through a mouth (ClusterGrid.HasVisibleAsteroidAtCell, as for the sun), and a white hole cannot
    ///   be a destination (ClusterGrid.GetPath): one way only. A rocket that runs dry at a white hole is stranded as
    ///   anywhere else in the game.
    /// - Where a wormhole leads shows only after a rocket went through.
    /// Event-driven (the game's ClusterLocationChanged) plus a once-a-second look at the few rockets; nothing per frame.
    /// Off: no markers, rockets fly through the hexes; the pairs stay recorded and come back. Without the mod: no
    /// markers; a rocket bound for a wormhole arrives at an empty hex. documentation/space.md.
    /// </summary>
    [FeatureInfo(FeatureCategory.WorldGeneration, "sprite:ic_rocket", Tags = FeatureTags.SavedWithColony | FeatureTags.AddsContent | FeatureTags.ChangesBalance,
        Dlc = FeatureDlc.SpacedOut, Summary = "Wormholes on the starmap, set in New colony: a rocket that flies in comes out at its white hole, for free.")]
    internal sealed class Wormholes : Feature
    {
        private static Wormholes instance;

        /// <summary>Live markers: index 2 * pair is the wormhole, 2 * pair + 1 its white hole.</summary>
        private static readonly List<WormholeMarker> markers = new List<WormholeMarker>();

        /// <summary>Pair index by wormhole hex, and by white hole hex.</summary>
        private static readonly Dictionary<AxialI, int> entries = new Dictionary<AxialI, int>();
        private static readonly Dictionary<AxialI, int> exits = new Dictionary<AxialI, int>();

        /// <summary>Rockets that reached a wormhole, moved on the next tick (the move's own event chain is still running).</summary>
        private static readonly List<Clustercraft> queued = new List<Clustercraft>();

        private static int subscription = -1;
        private static float sinceScan;

        public Wormholes()
        {
            instance = this;
        }

        public override string Id => "Wormholes";

        public override bool IsWanted(Options options) => options.Wormholes;

        public static bool IsActive => instance != null && instance.Active;

        /// <summary>New colony's Space sheet shows the Wormholes row.</summary>
        public static bool Offered => IsActive && SpaceSun.Offered;

        /// <summary>The loaded colony has a sun and the feature is on.</summary>
        public static bool InColony => IsActive && SpaceColonyData.Instance != null && SpaceColonyData.Instance.HasStar && DlcManager.FeatureClusterSpaceEnabled();

        protected override void InstallPatches()
        {
            PrefabComponents.KeepOnSaveGame<WormholeData>();
            Postfix(AccessTools.Method(typeof(ClusterGrid), nameof(ClusterGrid.HasVisibleAsteroidAtCell)), nameof(HasVisibleAsteroidAtCell_Postfix), "ClusterGrid.HasVisibleAsteroidAtCell");
            Prefix(AccessTools.Method(typeof(ClusterGrid), nameof(ClusterGrid.GetPath),
                new[] { typeof(AxialI), typeof(AxialI), typeof(ClusterDestinationSelector), typeof(string).MakeByRefType(), typeof(bool) }),
                nameof(GetPath_Prefix), "ClusterGrid.GetPath");
            Postfix(AccessTools.Method(typeof(Game), nameof(Game.OnSpawn)), nameof(Game_OnSpawn_Postfix), "Game.OnSpawn");
            ForgetOnSceneLoad(() =>
            {
                markers.Clear();
                entries.Clear();
                exits.Clear();
                queued.Clear();
                subscription = -1;
                WormholeData.Forget();
            });
        }

        protected override void OnActiveChanged()
        {
            Refresh();
        }

        private static void Game_OnSpawn_Postfix()
        {
            try
            {
                Refresh();
            }
            catch (Exception e)
            {
                Log.WarnOnce("Wormholes.GameSpawn", e);
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Pairs and markers
        // ------------------------------------------------------------------------------------------------

        /// <summary>Rolls the colony's pairs the first time, then puts the markers up or takes them down to match the option.</summary>
        public static void Refresh()
        {
            ClearMarkers();
            if (!InColony || ClusterGrid.Instance == null || SaveGame.Instance == null || Game.Instance == null)
            {
                Unsubscribe();
                return;
            }
            WormholeData data = SaveGame.Instance.GetComponent<WormholeData>();
            int pairs = SpaceColonyData.Instance.wormholePairs;
            if (data == null && pairs <= 0)
            {
                Unsubscribe();
                return;
            }
            if (data == null)
            {
                data = SaveGame.Instance.gameObject.AddComponent<WormholeData>();
            }
            if (!data.placed)
            {
                if (!SpaceColonyData.StarmapReady)
                {
                    return;
                }
                data.Place(SpaceColonyData.Instance.seed, pairs);
            }
            for (int i = 0; i < data.Count; i++)
            {
                entries[data.Entry(i)] = i;
                exits[data.Exit(i)] = i;
                markers.Add(MakeMarker(data, i, false));
                markers.Add(MakeMarker(data, i, true));
            }
            if (subscription < 0 && entries.Count > 0)
            {
                subscription = Game.Instance.Subscribe((int)GameHashes.ClusterLocationChanged, OnClusterLocationChanged);
            }
        }

        private static void Unsubscribe()
        {
            if (subscription >= 0 && Game.Instance != null)
            {
                Game.Instance.Unsubscribe(subscription);
            }
            subscription = -1;
        }

        private static void ClearMarkers()
        {
            foreach (WormholeMarker marker in markers)
            {
                if (marker != null)
                {
                    Util.KDestroyGameObject(marker.gameObject);
                }
            }
            markers.Clear();
            entries.Clear();
            exits.Clear();
            queued.Clear();
        }

        private static WormholeMarker MakeMarker(WormholeData data, int pair, bool isExit)
        {
            GameObject go = new GameObject((isExit ? "GravitasToolkitWhiteHole" : "GravitasToolkitWormhole") + pair);
            go.SetActive(false);
            go.AddComponent<KPrefabID>().PrefabTag = new Tag(isExit ? "GravitasToolkitWhiteHole" : "GravitasToolkitWormhole");
            go.AddComponent<KSelectable>();
            go.AddComponent<InfoDescription>().description = Description(data, pair, isExit);
            WormholeMarker marker = go.AddComponent<WormholeMarker>();
            marker.Init(pair, isExit, isExit ? data.Exit(pair) : data.Entry(pair));
            go.SetActive(true);
            return marker;
        }

        private static string Description(WormholeData data, int pair, bool isExit)
        {
            if (isExit)
            {
                return WormholeText.WhiteHoleDesc;
            }
            string link = data.known[pair]
                ? string.Format(WormholeText.WormholeKnownFormat, AxialUtil.GetDistance(data.Exit(pair), StartHex()))
                : string.Format(WormholeText.WormholeUnknownFormat, ClusterGrid.Instance.numRings);
            return WormholeText.WormholeDesc + "\n\n" + link;
        }

        public static AxialI StartHex()
        {
            WorldContainer start = ClusterManager.Instance?.GetStartWorld();
            AsteroidGridEntity asteroid = start != null ? start.GetComponent<AsteroidGridEntity>() : null;
            return asteroid != null ? asteroid.Location : AxialI.ZERO;
        }

        public static bool LinkKnown(int pair)
        {
            WormholeData data = WormholeData.Instance;
            return data != null && pair >= 0 && pair < data.Count && data.known[pair];
        }

        /// <summary>Selects one mouth of a pair on the starmap.</summary>
        public static void ShowMouth(int pair, bool exit)
        {
            try
            {
                int index = pair * 2 + (exit ? 1 : 0);
                WormholeMarker marker = index < markers.Count ? markers[index] : null;
                if (marker == null || ClusterMapScreen.Instance == null)
                {
                    return;
                }
                ClusterMapScreen.Instance.SetTargetFocusPosition(marker.Location);
                ClusterMapScreen.Instance.SelectEntity(marker, frameDelay: true);
            }
            catch (Exception e)
            {
                Log.WarnOnce("Wormholes.ShowMouth", e);
            }
        }

        /// <summary>A rocket went through: the wormhole now says where it leads.</summary>
        public static void MarkKnown(int pair)
        {
            WormholeData data = WormholeData.Instance;
            if (data == null || pair < 0 || pair >= data.Count || data.known[pair])
            {
                return;
            }
            data.known[pair] = true;
            int index = pair * 2;
            if (index < markers.Count && markers[index] != null)
            {
                Util.KDestroyGameObject(markers[index].gameObject);
                markers[index] = MakeMarker(data, pair, false);
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Routing
        // ------------------------------------------------------------------------------------------------

        private static void HasVisibleAsteroidAtCell_Postfix(AxialI cell, ref bool __result)
        {
            if (!__result && entries.Count > 0 && (entries.ContainsKey(cell) || exits.ContainsKey(cell)))
            {
                __result = true;
            }
        }

        private static bool GetPath_Prefix(AxialI start, AxialI end, ref string fail_reason, ref List<AxialI> __result)
        {
            if (exits.Count == 0 || start == end || !exits.ContainsKey(end))
            {
                return true;
            }
            fail_reason = WormholeText.WhiteHoleBlocked;
            __result = null;
            return false;
        }

        // ------------------------------------------------------------------------------------------------
        // Trips
        // ------------------------------------------------------------------------------------------------

        private static void OnClusterLocationChanged(object data)
        {
            try
            {
                if (data is ClusterLocationChangedEvent move && entries.ContainsKey(move.newLocation) && move.entity is Clustercraft craft && !queued.Contains(craft))
                {
                    queued.Add(craft);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Wormholes.Moved", e);
            }
        }

        /// <summary>200 ms: rockets queued by their move go through; once a second, any rocket found sitting in a wormhole too.</summary>
        public static void Tick(float dt)
        {
            if (!InColony || entries.Count == 0)
            {
                return;
            }
            try
            {
                sinceScan += dt;
                if (sinceScan >= 1f)
                {
                    sinceScan = 0f;
                    foreach (Clustercraft craft in Components.Clustercrafts.Items)
                    {
                        if (craft != null && entries.ContainsKey(craft.Location) && !queued.Contains(craft))
                        {
                            queued.Add(craft);
                        }
                    }
                }
                if (queued.Count == 0)
                {
                    return;
                }
                WormholeData data = WormholeData.Instance;
                for (int i = queued.Count - 1; i >= 0; i--)
                {
                    Clustercraft craft = queued[i];
                    queued.RemoveAt(i);
                    if (data != null && craft != null && craft.Status == Clustercraft.CraftStatus.InFlight && entries.TryGetValue(craft.Location, out int pair))
                    {
                        WormholeTeleport.Send(craft, data.Entry(pair), data.Exit(pair));
                        MarkKnown(pair);
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Wormholes.Tick", e);
            }
        }
    }
}
