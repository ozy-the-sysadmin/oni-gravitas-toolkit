using System;
using System.Collections.Generic;
using OniKit.Ui;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    internal enum PcSpotKind
    {
        Rocket,
        Asteroid,
        Space,
    }

    /// <summary>A place or a rocket on the starmap, as the panel lists it.</summary>
    internal sealed class PcSpot
    {
        public ClusterGridEntity Entity;
        public PcSpotKind Kind;
        public string Name;

        /// <summary>From the home asteroid.</summary>
        public int Hexes;

        /// <summary>Loose resources in the hex of another place: the list names the place only, the search finds both.</summary>
        public bool Beside;

        /// <summary>Resources found there, with their share of the whole (0-1), the largest first; null when there are none.</summary>
        public List<KeyValuePair<string, float>> Contents;
    }

    /// <summary>
    /// What the starmap's panel and tips say, read from the game. The places are those the map itself draws, and only
    /// where they are revealed: what the map shows as unknown is not named here either.
    /// </summary>
    internal static class PcStarmapData
    {
        private const float CycleSeconds = 600f;

        private static readonly List<int> order = new List<int>();

        /// <summary>The map shows what this is.</summary>
        public static bool Known(ClusterGridEntity entity)
        {
            return entity != null && entity.IsVisible && ClusterMapScreen.GetRevealLevel(entity) == ClusterRevealLevel.Visible;
        }

        /// <summary>Everything that can be selected on the map: rockets by name, asteroids in the game's hotkey order, the rest by distance from home.</summary>
        public static void List(List<PcSpot> into)
        {
            into.Clear();
            AxialI home = Home.Location;
            PcColumnData.Asteroids(order);
            foreach (ClusterGridEntity entity in ClusterMapScreen.Instance.m_gridEntityVis.Keys)
            {
                if (!Known(entity) || !Listed(entity))
                {
                    continue;
                }
                into.Add(new PcSpot
                {
                    Entity = entity,
                    Kind = KindOf(entity),
                    Name = NameOf(entity),
                    Hexes = AxialUtil.GetDistance(entity.Location, home),
                    Contents = Contents(entity),
                    Beside = entity.Layer == EntityLayer.Debri && ClusterGrid.Instance.GetVisibleEntitiesAtCell(entity.Location).Exists(other => other.Layer == EntityLayer.POI && Known(other)),
                });
            }
            into.Sort((a, b) => a.Kind != b.Kind ? a.Kind.CompareTo(b.Kind) : Compare(a, b));
        }

        /// <summary>It can be selected. A landed rocket too: the map gives the click to its asteroid, the panel shows both.</summary>
        public static bool Listed(ClusterGridEntity entity)
        {
            return entity is Clustercraft
                || entity.TryGetComponent(out KSelectable selectable) && selectable.IsSelectable && entity.Layer != EntityLayer.FX && entity.Layer != EntityLayer.Telescope;
        }

        /// <summary>Its picture: the game has none for loose resources, so the first of them stands for all.</summary>
        public static Sprite PictureOf(ClusterGridEntity entity)
        {
            if (entity.Layer == EntityLayer.Debri && entity.TryGetComponent(out StarmapHexCellInventoryVisuals pile) && pile.inventory != null)
            {
                StarmapHexCellInventory.SerializedItem most = null;
                foreach (StarmapHexCellInventory.SerializedItem item in pile.inventory.Items)
                {
                    most = most == null || item.Mass > most.Mass ? item : most;
                }
                Sprite picture = most != null ? Def.GetUISprite(most.ID)?.first : null;
                return picture != null ? picture : Assets.GetSprite("ui_resources");
            }
            return entity.GetUISprite();
        }

        /// <summary>The game's sign for a rocket without a crew module is white, which a light theme would not show.</summary>
        public static Color TintOf(Sprite picture) => picture != null && picture.name == "ic_rocket" ? PcTheme.Current.T1 : Color.white;

        /// <summary>The place loose resources lie at.</summary>
        public static string PlaceOf(PcSpot loose)
        {
            ClusterGridEntity place = loose.Entity != null ? ClusterGrid.Instance.GetVisibleEntityOfLayerAtCell(loose.Entity.Location, EntityLayer.POI) : null;
            return place != null ? string.Format(PcStarmapText.StoppedAt, NameOf(place)) : string.Empty;
        }

        private static int Compare(PcSpot a, PcSpot b)
        {
            // What flies about comes after the places.
            int by = a.Kind != PcSpotKind.Space ? 0 : (a.Entity.Layer == EntityLayer.Payload).CompareTo(b.Entity.Layer == EntityLayer.Payload);
            if (by != 0)
            {
                return by;
            }
            by = a.Kind == PcSpotKind.Asteroid ? Place(a.Entity).CompareTo(Place(b.Entity)) : a.Kind == PcSpotKind.Space ? a.Hexes.CompareTo(b.Hexes) : 0;
            by = by != 0 ? by : string.Compare(a.Name, b.Name, StringComparison.CurrentCulture);
            return by != 0 ? by : a.Entity.GetInstanceID().CompareTo(b.Entity.GetInstanceID());
        }

        private static int Place(ClusterGridEntity asteroid)
        {
            int at = asteroid.TryGetComponent(out WorldContainer world) ? order.IndexOf(world.id) : -1;
            return at >= 0 ? at : 1000 + AxialUtil.GetDistance(asteroid.Location, Home.Location);
        }

        public static PcSpotKind KindOf(ClusterGridEntity entity) => entity is Clustercraft ? PcSpotKind.Rocket : entity is AsteroidGridEntity ? PcSpotKind.Asteroid : PcSpotKind.Space;

        public static string NameOf(ClusterGridEntity entity) => UiText.Plain(entity.GetProperName());

        public static ClusterGridEntity Home => ClusterManager.Instance.GetStartWorld().GetComponent<ClusterGridEntity>();

        public static string Hexes(int n) => n == 1 ? (string)PcStarmapText.OneHex : string.Format(PcStarmapText.Hexes, n);

        public static string Cycles(float seconds) => GameUtil.GetFormattedCycles(seconds, "F1", true);

        public static string Duplicants(ClusterGridEntity asteroid)
        {
            int n = asteroid != null && asteroid.TryGetComponent(out WorldContainer world) ? Components.LiveMinionIdentities.GetWorldItems(world.id).Count : 0;
            return n == 0 ? string.Empty : n == 1 ? (string)PcStarmapText.OneDuplicant : string.Format(PcStarmapText.Duplicants, n);
        }

        // ---- Resources ----

        public static List<KeyValuePair<string, float>> Contents(ClusterGridEntity entity)
        {
            List<KeyValuePair<string, float>> found = new List<KeyValuePair<string, float>>();
            float all = 0f;
            if (entity is HarvestablePOIClusterGridEntity)
            {
                Dictionary<SimHashes, float> weights = entity.GetSMI<HarvestablePOIStates.Instance>()?.configuration?.GetElementsWithWeights();
                if (weights != null)
                {
                    foreach (KeyValuePair<SimHashes, float> element in weights)
                    {
                        all += Add(found, UiText.Plain(ElementLoader.FindElementByHash(element.Key).name), element.Value);
                    }
                }
            }
            else if (entity.TryGetComponent(out StarmapHexCellInventoryVisuals loose) && loose.inventory != null)
            {
                foreach (StarmapHexCellInventory.SerializedItem item in loose.inventory.Items)
                {
                    all += Add(found, UiText.Plain(item.ID.ProperName()), item.Mass);
                }
            }
            if (all <= 0f)
            {
                return null;
            }
            for (int i = 0; i < found.Count; i++)
            {
                found[i] = new KeyValuePair<string, float>(found[i].Key, found[i].Value / all);
            }
            found.Sort((a, b) => b.Value.CompareTo(a.Value));
            return found;
        }

        private static float Add(List<KeyValuePair<string, float>> into, string name, float amount)
        {
            into.Add(new KeyValuePair<string, float>(name, amount));
            return amount;
        }

        public static string Share(KeyValuePair<string, float> content) => content.Key + " " + GameUtil.GetFormattedPercent(content.Value * 100f);

        // ---- Rockets ----

        /// <summary>Its status is told apart from its destination: the game's own line says "In Flight" of a landed one.</summary>
        public static bool Landed(Clustercraft craft) => craft.Status == Clustercraft.CraftStatus.Grounded;

        public static bool Flying(Clustercraft craft) => craft.Status == Clustercraft.CraftStatus.InFlight && Traveler(craft).IsTraveling();

        public static ClusterTraveler Traveler(Clustercraft craft) => craft.GetComponent<ClusterTraveler>();

        public static ClusterDestinationSelector Selector(Clustercraft craft) => craft.ModuleInterface.GetClusterDestinationSelector();

        /// <summary>The asteroid a rocket stands on, or null.</summary>
        public static ClusterGridEntity LandedOn(Clustercraft craft)
        {
            LaunchPad pad = Landed(craft) ? craft.ModuleInterface.CurrentPad : null;
            WorldContainer world = pad != null ? pad.GetMyWorld() : null;
            return world != null ? world.GetComponent<ClusterGridEntity>() : null;
        }

        /// <summary>Where it is, or where it is going.</summary>
        public static string Status(Clustercraft craft)
        {
            if (craft == null)
            {
                return string.Empty;
            }
            switch (craft.Status)
            {
                case Clustercraft.CraftStatus.Grounded:
                    ClusterGridEntity on = LandedOn(craft);
                    return on != null ? string.Format(PcStarmapText.LandedOn, NameOf(on)) : (string)PcStarmapText.Landed;
                case Clustercraft.CraftStatus.Launching:
                    return PcStarmapText.Launching;
                case Clustercraft.CraftStatus.Landing:
                    return string.Format(PcStarmapText.Landing, Place(craft.Destination));
            }
            if (Traveler(craft).IsTraveling())
            {
                return string.Format(PcStarmapText.FlyingTo, DestinationName(Selector(craft)));
            }
            ClusterGridEntity at = craft.GetPOIAtCurrentLocation();
            if (at != null)
            {
                return string.Format(PcStarmapText.StoppedAt, NameOf(at));
            }
            at = craft.GetStableOrbitAsteroid();
            return at != null ? string.Format(PcStarmapText.InOrbit, NameOf(at)) : (string)PcStarmapText.InSpace;
        }

        /// <summary>Time left, for one on its way; empty when it stands still or has no engine power.</summary>
        public static string Arrival(Clustercraft craft)
        {
            if (craft == null || !Flying(craft))
            {
                return string.Empty;
            }
            float seconds = Traveler(craft).TravelETA();
            return float.IsInfinity(seconds) || float.IsNaN(seconds) ? string.Empty : Cycles(Mathf.Max(0f, seconds));
        }

        public static string DestinationName(ClusterDestinationSelector selector)
        {
            ClusterGridEntity target = selector.GetClusterEntityTarget();
            return target != null ? NameOf(target) : Place(selector.GetDestination());
        }

        /// <summary>The game's name for a hex: what is there, an asteroid's orbit or empty space.</summary>
        public static string Place(AxialI hex)
        {
            ClusterGrid.Instance.GetLocationDescription(hex, out _, out string label, out _);
            return UiText.Plain(label);
        }

        /// <summary>The way to a hex by the game's own rules: its length, or -1 with the reason.</summary>
        public static int Way(ClusterDestinationSelector selector, AxialI to, out string reason)
        {
            List<AxialI> path = ClusterGrid.Instance.GetPath(selector.GetMyWorldLocation(), to, selector, out reason);
            return path != null ? path.Count : -1;
        }

        /// <summary>How far it can go now, -1 when that is not limited.</summary>
        public static int Range(ClusterDestinationSelector selector) => selector.TryGetComponent(out IClusterRange range) ? range.GetRangeInTiles() : -1;

        /// <summary>It stands where it was sent, and goes back by itself.</summary>
        public static bool Returning(Clustercraft craft)
        {
            return Selector(craft) is RocketClusterDestinationSelector selector && selector.IsAtDestination() && selector.Repeat && selector.PreviousDestination != AxialI.INVALID;
        }

        /// <summary>Its fuel does not take it to its destination.</summary>
        public static bool TooFar(Clustercraft craft) => craft != null && Traveler(craft).RemainingTravelNodes() > craft.ModuleInterface.RangeInTiles;

        /// <summary>How far its destination is.</summary>
        public static string WayLeft(Clustercraft craft)
        {
            if (craft == null)
            {
                return string.Empty;
            }
            ClusterTraveler traveler = Traveler(craft);
            if (traveler.CurrentPath == null)
            {
                return PcStarmapText.NoWay;
            }
            int left = traveler.RemainingTravelNodes();
            return TooFar(craft) ? string.Format(PcStarmapText.TooFarBy, Hexes(left)) : Flying(craft) ? Hexes(left) : Trip(Selector(craft), craft.Destination, left);
        }

        /// <summary>Where it lands, null for any platform: the game's own call leaves a chosen one in place then.</summary>
        public static void TakePad(RocketClusterDestinationSelector selector, LaunchPad pad)
        {
            if (pad == null)
            {
                selector.AddDestinationPad(selector.GetDestination(), null);
            }
            selector.SetDestinationPad(pad);
        }

        /// <summary>"3 hexes, 0.9 cycles" of a way not begun yet: as the game counts, the last hex to an asteroid takes no time.</summary>
        public static string Trip(ClusterDestinationSelector selector, AxialI to, int hexes)
        {
            Clustercraft craft = selector.GetComponent<Clustercraft>();
            float speed = craft != null ? craft.Speed : 0f;
            if (speed <= 0f)
            {
                return Hexes(hexes);
            }
            bool asteroid = ClusterUtil.GetAsteroidWorldIdAtLocation(to) >= 0;
            return Hexes(hexes) + ", " + Cycles(Mathf.Max(0, asteroid ? hexes - 1 : hexes) * CycleSeconds / speed);
        }
    }
}
