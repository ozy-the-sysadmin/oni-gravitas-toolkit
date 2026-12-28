using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// What the interface lays on the game's starmap while its panel serves: the names, the outline of what is selected or
    /// pointed at in the panel, and a veil over what a search does not find or a rocket cannot reach. The map itself, its
    /// drag, zoom and clicks stay the game's; nothing here takes the mouse.
    /// </summary>
    internal sealed class PcStarmapMap : PcPart
    {
        /// <summary>Time given each frame to asking the game for the way to the next hexes.</summary>
        private const int ReachMilliseconds = 4;

        private static readonly Color Veil = new Color(0f, 0f, 0f, 0.62f);
        private static readonly Color Chosen = Color.white;
        private static readonly Color PointedAt = new Color(1f, 1f, 1f, 0.7f);

        private static PcStarmapMap shown;

        private readonly PcStarmapNames names = new PcStarmapNames();
        private readonly HashSet<AxialI> found = new HashSet<AxialI>();
        private readonly List<AxialI> toAsk = new List<AxialI>();
        private readonly Stopwatch watch = new Stopwatch();
        private RectTransform holder;
        private PcStarmapVeil veil;
        private PcStarmapOutlines outlines;
        private bool searching;
        private bool changed;
        private ClusterGridEntity pointed;

        // Where a rocket can go.
        private ClusterDestinationSelector choosing;
        private AxialI from;
        private int range;
        private int asked;

        private int marked;
        private Vector2 pan;

        public override string Name => "StarmapMap";

        public override void HideGameParts(Action<Component> hide)
        {
            if (!PcStarmap.Broken)
            {
                hide(ClusterNameDisplayScreen.Instance);
            }
        }

        public override void Build(RectTransform root)
        {
            shown = this;
            holder = root;
            names.Build(root);
        }

        public override void Tick()
        {
            if (!PcStarmap.Serves)
            {
                if (veil != null)
                {
                    TakeDown();
                }
                return;
            }
            try
            {
                Follow(ClusterMapScreen.Instance);
            }
            catch (Exception e)
            {
                PcStarmap.Fail(e);
            }
        }

        private void Follow(ClusterMapScreen map)
        {
            RectTransform content = map.mapScrollRect.content;
            if (veil == null)
            {
                veil = PcStarmapVeil.Lay<PcStarmapVeil>(content, "GravitasToolkitVeil");
                veil.color = Veil;
                outlines = PcStarmapVeil.Lay<PcStarmapOutlines>(content, "GravitasToolkitOutlines");
                changed = true;
            }
            if (outlines.transform.GetSiblingIndex() != content.childCount - 1)
            {
                veil.transform.SetAsLastSibling();
                outlines.transform.SetAsLastSibling();
            }
            veil.transform.position = outlines.transform.position = Origin(map).position;
            Pan(map, content);
            names.Tick(map);
            Ask(map);
            if (changed)
            {
                changed = false;
                veil.Lit.Clear();
                if (choosing != null)
                {
                    veil.Lit.UnionWith(reached.Keys);
                    veil.Lit.Add(from);
                }
                else if (searching)
                {
                    veil.Lit.UnionWith(found);
                }
                veil.enabled = choosing != null || searching;
                veil.SetVerticesDirty();
                marked = 0;
            }
            Mark(map);
            outlines.HexSize = content.lossyScale.x / holder.lossyScale.x;
        }

        /// <summary>Where the game draws the hexes: hex (0, 0) lies at its position, a hex has radius 1.</summary>
        public static Transform Origin(ClusterMapScreen map) => map.cellVisContainer.transform;

        // ---- What the panel asks for ----

        /// <summary>Only these hexes stay lit, outlined; null when nothing is searched for.</summary>
        public static void Find(IEnumerable<AxialI> hexes)
        {
            if (shown == null || hexes == null && !shown.searching)
            {
                return;
            }
            shown.found.Clear();
            shown.searching = hexes != null;
            if (hexes != null)
            {
                shown.found.UnionWith(hexes);
            }
            shown.changed = true;
        }

        /// <summary>The mouse is on its line in the panel.</summary>
        public static void Point(ClusterGridEntity entity)
        {
            if (shown != null)
            {
                shown.pointed = entity;
            }
        }

        /// <summary>Moves the map, no more than needed, so that the hex is seen beside the panel.</summary>
        public static void Show(AxialI hex)
        {
            if (shown == null || shown.holder == null || ClusterMapScreen.Instance == null)
            {
                return;
            }
            RectTransform holder = shown.holder;
            Vector2 at = holder.InverseTransformPoint(Origin(ClusterMapScreen.Instance).TransformPoint(AxialUtil.AxialToWorld(hex.r, hex.q)));
            Rect all = holder.rect;
            // The wider of the two sides of the panel.
            Rect panel = PcStarmap.PanelRect;
            bool left = panel.xMin >= PcLayout.Width - panel.xMax;
            Rect room = Rect.MinMaxRect(all.xMin + 80f + (left ? 0f : panel.xMax), all.yMin + 110f, all.xMin + (left ? panel.xMin : PcLayout.Width) - 80f, all.yMax - 150f);
            if (!room.Contains(at))
            {
                float inX = room.width * 0.15f, inY = room.height * 0.15f;
                shown.pan = new Vector2(Mathf.Clamp(at.x, room.xMin + inX, room.xMax - inX), Mathf.Clamp(at.y, room.yMin + inY, room.yMax - inY)) - at;
            }
        }

        private void Pan(ClusterMapScreen map, RectTransform content)
        {
            if (pan == Vector2.zero)
            {
                return;
            }
            if (map.mapScrollRect.isDragging || map.movingToTargetNISPosition)
            {
                pan = Vector2.zero;
                return;
            }
            Vector2 step = pan.sqrMagnitude < 1f ? pan : pan * Mathf.Min(1f, 9f * Time.unscaledDeltaTime);
            pan -= step;
            content.position += holder.TransformVector(step);
        }

        // ---- Where a rocket can go ----

        private readonly Dictionary<AxialI, int> reached = new Dictionary<AxialI, int>();

        /// <summary>Asks the game for the way to every hex within range, the nearest first, some each frame: the lit part grows from the rocket.</summary>
        private void Ask(ClusterMapScreen map)
        {
            ClusterDestinationSelector now = PcStarmap.Choosing;
            if (now == null)
            {
                if (!ReferenceEquals(choosing, null))
                {
                    choosing = null;
                    reached.Clear();
                    toAsk.Clear();
                    changed = true;
                }
                return;
            }
            AxialI here = now.GetMyWorldLocation();
            int limit = PcStarmapData.Range(now);
            if (now != choosing || here != from || limit != range)
            {
                choosing = now;
                from = here;
                range = limit;
                asked = 0;
                reached.Clear();
                toAsk.Clear();
                foreach (AxialI hex in map.m_cellVisByLocation.Keys)
                {
                    if (hex != here && (limit < 0 || AxialUtil.GetDistance(here, hex) <= limit))
                    {
                        toAsk.Add(hex);
                    }
                }
                toAsk.Sort((a, b) => AxialUtil.GetDistance(here, a).CompareTo(AxialUtil.GetDistance(here, b)));
                changed = true;
            }
            if (asked >= toAsk.Count)
            {
                return;
            }
            watch.Restart();
            while (asked < toAsk.Count && watch.ElapsedMilliseconds < ReachMilliseconds)
            {
                AxialI hex = toAsk[asked++];
                int way = PcStarmapData.Way(now, hex, out _);
                if (way > 0 && (limit < 0 || way <= limit))
                {
                    reached.Add(hex, way);
                }
            }
            changed = true;
        }

        // ---- Outlines ----

        private void Mark(ClusterMapScreen map)
        {
            PcTheme t = PcTheme.Current;
            ClusterGridEntity selected = choosing != null ? null : PcStarmap.Selected;
            ClusterMapHex over = choosing != null ? map.m_hoveredHex : null;
            bool tooFar = false;
            int n = 17;
            if (selected != null)
            {
                n = n * 31 + selected.Location.GetHashCode() + 1;
            }
            if (pointed != null && choosing == null)
            {
                n = n * 31 + pointed.Location.GetHashCode() + 2;
            }
            if (over != null)
            {
                // Not asked yet counts as reachable: it is lit within the second.
                tooFar = !reached.ContainsKey(over.location) && asked >= toAsk.Count;
                n = n * 31 + over.location.GetHashCode() + (tooFar ? 4 : 3);
            }
            if (tooFar && over.location != from && map.m_previewMapPath != null && map.m_previewMapPath.m_color != t.Bad)
            {
                map.m_previewMapPath.SetColor(t.Bad);
            }
            if (n == marked)
            {
                return;
            }
            marked = n;
            outlines.Clear();
            if (choosing != null)
            {
                outlines.Add(from, Chosen, 4f);
                if (over != null && over.location != from)
                {
                    outlines.Add(over.location, tooFar ? t.Bad : t.Acc, 5f);
                }
                return;
            }
            if (searching)
            {
                foreach (AxialI hex in found)
                {
                    outlines.Add(hex, t.Acc, 3.5f);
                }
            }
            if (pointed != null)
            {
                outlines.Add(pointed.Location, PointedAt, 3f);
            }
            if (selected != null)
            {
                outlines.Add(selected.Location, Chosen, 4f);
            }
        }

        /// <summary>The map is as the game made it again.</summary>
        private void TakeDown()
        {
            names.Clear();
            if (veil != null)
            {
                UnityEngine.Object.Destroy(veil.gameObject);
            }
            if (outlines != null)
            {
                UnityEngine.Object.Destroy(outlines.gameObject);
            }
            veil = null;
            outlines = null;
            choosing = null;
            pointed = null;
            searching = false;
            found.Clear();
            reached.Clear();
            toAsk.Clear();
            pan = Vector2.zero;
        }

        public override void Forget()
        {
            TakeDown();
            names.Forget();
            holder = null;
            shown = null;
        }
    }
}
