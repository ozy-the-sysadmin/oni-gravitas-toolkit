using System.Collections.Generic;
using GravitasToolkit.Features.Space;
using OniKit.Ui;
using TMPro;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The names on the starmap, in place of the game's, which it shows only when zoomed in: at every zoom, one size, and
    /// never one over another (a name that would be goes above its place, beside it or further down). Named is what the
    /// game names: asteroids, rockets on their way, and the sun, wormholes and discoveries of this mod. An asteroid has a small
    /// rocket for each one landed there, and with a sun its light and radiation.
    /// </summary>
    internal sealed class PcStarmapNames
    {
        private const float RefreshSeconds = 0.5f;
        private const float IconSize = 20f;

        private sealed class Tag
        {
            public ClusterGridEntity Entity;
            public RectTransform Box;
            public LocText Name;
            public RectTransform Sky;
            public LocText Lux, Rads;
            public string Shown;
            public int Rockets;
            public float Width, Height;
            public Vector3 MapPosition;
        }

        private readonly Dictionary<ClusterGridEntity, Tag> tags = new Dictionary<ClusterGridEntity, Tag>();
        private readonly List<Tag> order = new List<Tag>();
        private readonly List<ClusterGridEntity> gone = new List<ClusterGridEntity>();
        private readonly List<Rect> taken = new List<Rect>();
        private RectTransform holder;
        private RectTransform root;
        private Material outlined;
        private float nextRefresh;
        private float scale;

        private static float Size => PcLayout.Tight ? 24f : 22f;

        public void Build(RectTransform under)
        {
            holder = under;
            root = UiKit.Rect(under, "Names");
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = Vector2.zero;
        }

        public void Forget()
        {
            Clear();
            if (outlined != null)
            {
                Object.Destroy(outlined);
            }
            outlined = null;
            holder = root = null;
        }

        public void Clear()
        {
            foreach (Tag tag in tags.Values)
            {
                UiKit.Destroy(tag.Box);
            }
            tags.Clear();
            order.Clear();
            nextRefresh = 0f;
        }

        /// <summary>Follows the map every frame; reads the names again twice a second.</summary>
        public void Tick(ClusterMapScreen map)
        {
            RectTransform content = map.mapScrollRect.content;
            // The game shifts what it draws inside the scrolled content: positions are read from where its hexes are.
            root.localPosition = holder.InverseTransformPoint(PcStarmapMap.Origin(map).position);
            float now = content.lossyScale.x / holder.lossyScale.x;
            bool place = Mathf.Abs(now - scale) > scale * 0.0005f;
            scale = now;
            if (Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + RefreshSeconds;
                place |= Refresh(map);
            }
            foreach (Tag tag in order)
            {
                if (tag.Entity != null && map.m_gridEntityVis.TryGetValue(tag.Entity, out ClusterMapVisualizer drawn) && drawn != null)
                {
                    Vector3 at = drawn.transform.localPosition;
                    if (at != tag.MapPosition)
                    {
                        tag.MapPosition = at;
                        place = true;
                    }
                }
            }
            if (place)
            {
                Place();
            }
        }

        // ---- What is named ----

        private bool Refresh(ClusterMapScreen map)
        {
            bool changed = false;
            foreach (ClusterGridEntity entity in tags.Keys)
            {
                if (!Named(entity) || !map.m_gridEntityVis.ContainsKey(entity))
                {
                    gone.Add(entity);
                }
            }
            foreach (ClusterGridEntity entity in gone)
            {
                UiKit.Destroy(tags[entity].Box);
                order.Remove(tags[entity]);
                tags.Remove(entity);
                changed = true;
            }
            gone.Clear();
            foreach (ClusterGridEntity entity in map.m_gridEntityVis.Keys)
            {
                if (!Named(entity))
                {
                    continue;
                }
                if (!tags.TryGetValue(entity, out Tag tag))
                {
                    tag = new Tag { Entity = entity };
                    tags.Add(entity, tag);
                    order.Add(tag);
                    changed = true;
                }
                changed |= Write(tag);
            }
            if (changed)
            {
                // An asteroid's name has the first choice of place; the oldest first, so that names do not swap places.
                order.Sort((a, b) => Rank(a.Entity) != Rank(b.Entity) ? Rank(a.Entity).CompareTo(Rank(b.Entity)) : a.Entity.GetInstanceID().CompareTo(b.Entity.GetInstanceID()));
            }
            return changed;
        }

        private static bool Named(ClusterGridEntity entity) => PcStarmapData.Known(entity) && entity.ShowName();

        private static int Rank(ClusterGridEntity entity) => entity is AsteroidGridEntity ? 0 : entity is Clustercraft ? 1 : 2;

        private bool Write(Tag tag)
        {
            string name = PcStarmapData.NameOf(tag.Entity);
            int rockets = tag.Entity is AsteroidGridEntity ? LandedOn(tag.Entity) : 0;
            WorldContainer world = SpaceSun.InColony && tag.Entity is AsteroidGridEntity ? tag.Entity.GetComponent<WorldContainer>() : null;
            bool redraw = tag.Box == null || name != tag.Shown || rockets != tag.Rockets || world != null != (tag.Sky != null);
            if (redraw)
            {
                Draw(tag, name, rockets, world != null);
            }
            if (world != null)
            {
                string before = tag.Lux.text + tag.Rads.text;
                SpaceSun.WriteSky(world, tag.Lux, tag.Rads);
                if (redraw || before != tag.Lux.text + tag.Rads.text)
                {
                    LayOut(tag);
                    redraw = true;
                }
            }
            else if (redraw)
            {
                LayOut(tag);
            }
            return redraw;
        }

        private static int LandedOn(ClusterGridEntity asteroid)
        {
            int n = 0;
            foreach (Clustercraft craft in Components.Clustercrafts.Items)
            {
                if (craft != null && PcStarmapData.Landed(craft) && PcStarmapData.LandedOn(craft) == asteroid)
                {
                    n++;
                }
            }
            return n;
        }

        private void Draw(Tag tag, string name, int rockets, bool sky)
        {
            UiKit.Destroy(tag.Box);
            tag.Shown = name;
            tag.Rockets = rockets;
            tag.Box = PcKit.Rect(root, "Name " + name, 0f, 0f, 10f, 10f);
            tag.Name = Text(tag.Box, name, Size, true);
            for (int i = 0; i < rockets; i++)
            {
                PcKit.Icon(tag.Box, "Landed", Assets.GetSprite("ic_rocket"), 0f, 0f, IconSize, IconSize, Color.white);
            }
            tag.Sky = null;
            if (sky)
            {
                tag.Sky = PcKit.Rect(tag.Box, "Sky", 0f, 0f, 10f, 20f);
                PcKit.Icon(tag.Sky, "Light", Assets.GetSprite("overlay_lights"), 0f, 0f, IconSize, IconSize);
                tag.Lux = Text(tag.Sky, string.Empty, Size - 5f, false);
                PcKit.Icon(tag.Sky, "Radiation", Assets.GetSprite("overlay_radiation"), 0f, 0f, IconSize, IconSize);
                tag.Rads = Text(tag.Sky, string.Empty, Size - 5f, false);
            }
        }

        private LocText Text(RectTransform box, string text, float size, bool title)
        {
            LocText label = PcKit.Label(box, "Text", text, 0f, 0f, 10f, 10f, size, Color.white, !title, title);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            if (title)
            {
                if (outlined == null)
                {
                    // Readable on a bright asteroid as on black space.
                    outlined = new Material(label.fontSharedMaterial);
                    outlined.SetFloat(ShaderUtilities.ID_FaceDilate, 0.08f);
                    outlined.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.22f);
                    outlined.SetColor(ShaderUtilities.ID_OutlineColor, new Color(0f, 0f, 0f, 0.9f));
                }
                label.fontSharedMaterial = outlined;
            }
            return label;
        }

        private static void LayOut(Tag tag)
        {
            float nameW = Mathf.Ceil(PcKit.Width(tag.Name, tag.Shown)) + 2f;
            float line = Size + 6f;
            float first = nameW + tag.Rockets * (IconSize + 4f);
            float second = 0f;
            if (tag.Sky != null)
            {
                float lux = Mathf.Ceil(PcKit.Width(tag.Lux, tag.Lux.text)) + 2f;
                float rads = Mathf.Ceil(PcKit.Width(tag.Rads, tag.Rads.text)) + 2f;
                second = 2f * (IconSize + 3f) + lux + 10f + rads;
                Move(tag.Sky.GetChild(0), 0f, 0f);
                UiKit.Place(tag.Lux.rectTransform, IconSize + 3f, 0f, lux, IconSize);
                Move(tag.Sky.GetChild(2), IconSize + 13f + lux, 0f);
                UiKit.Place(tag.Rads.rectTransform, 2f * IconSize + 16f + lux, 0f, rads, IconSize);
            }
            tag.Width = Mathf.Max(first, second);
            tag.Height = line + (tag.Sky != null ? IconSize + 2f : 0f);
            tag.Box.sizeDelta = new Vector2(tag.Width, tag.Height);
            float x = (tag.Width - first) / 2f;
            UiKit.Place(tag.Name.rectTransform, x, 0f, nameW, line);
            for (int i = 0; i < tag.Rockets; i++)
            {
                Move(tag.Box.GetChild(1 + i), x + nameW + 4f + i * (IconSize + 4f), (line - IconSize) / 2f);
            }
            if (tag.Sky != null)
            {
                UiKit.Place(tag.Sky, (tag.Width - second) / 2f, line, second, IconSize);
            }
        }

        private static void Move(Transform icon, float x, float y) => ((RectTransform)icon).anchoredPosition = new Vector2(x + IconSize / 2f, -(y + IconSize / 2f));

        // ---- Where they stand ----

        private void Place()
        {
            taken.Clear();
            foreach (Tag tag in order)
            {
                Vector2 at = new Vector2(tag.MapPosition.x, tag.MapPosition.y) * scale;
                // A rocket's picture is about half a hex wide.
                float reach = (tag.Entity is Clustercraft ? 0.5f : 1.02f) * scale;
                Rect spot = Spot(tag, at, reach);
                taken.Add(spot);
                tag.Box.anchorMin = tag.Box.anchorMax = new Vector2(0.5f, 0.5f);
                tag.Box.pivot = Vector2.zero;
                tag.Box.anchoredPosition = spot.min;
            }
        }

        private Rect Spot(Tag tag, Vector2 at, float reach)
        {
            Rect below = new Rect(at.x - tag.Width / 2f, at.y - reach - tag.Height, tag.Width, tag.Height);
            Rect above = new Rect(below.x, at.y + reach, tag.Width, tag.Height);
            Rect right = new Rect(at.x + reach, at.y - tag.Height / 2f, tag.Width, tag.Height);
            Rect left = new Rect(at.x - reach - tag.Width, right.y, tag.Width, tag.Height);
            if (Free(below))
            {
                return below;
            }
            if (Free(above))
            {
                return above;
            }
            if (Free(right))
            {
                return right;
            }
            if (Free(left))
            {
                return left;
            }
            for (int i = 0; i < 12 && !Free(below); i++)
            {
                below.y -= tag.Height / 2f;
            }
            return below;
        }

        private bool Free(Rect spot)
        {
            foreach (Rect other in taken)
            {
                if (other.Overlaps(spot))
                {
                    return false;
                }
            }
            return true;
        }
    }
}
