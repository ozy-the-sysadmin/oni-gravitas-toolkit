using System.Collections.Generic;
using GravitasToolkit.Features.NewColony;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// The sun on the starmap's centre hex. A point-of-interest-layer entity (the asteroid layer is read as a world by
    /// much of the game's starmap code) that is never saved: <see cref="SpaceSun"/> makes it for a colony with a star on
    /// load and removes it when the option goes off, so a save without the mod has an empty centre hex. The starmap draws
    /// entities from kanims only; the sun has none and adds its picture to its visualizer when shown.
    /// </summary>
    internal sealed class SunEntity : ClusterGridEntity
    {
        /// <summary>The picture's diameter in starmap units (neighbouring hexes are √3 apart), for the widest star.</summary>
        private const float Diameter = 2.9f;

        private static readonly List<AnimConfig> NoAnims = new List<AnimConfig>();

        public StarClass Star = StarClass.Yellow;

        private Image picture;

        public override string Name => string.Format(SpaceText.SunNameFormat, SpaceArt.StarName(Star));

        public override EntityLayer Layer => EntityLayer.POI;

        public override List<AnimConfig> AnimConfigs => NoAnims;

        public override bool IsVisible => true;

        public override ClusterRevealLevel IsVisibleInFOW => ClusterRevealLevel.Visible;

        public override Sprite GetUISprite() => SpaceArt.Sun(Star, 116);

        public override void OnClusterMapIconShown(ClusterRevealLevel levelUsed)
        {
            try
            {
                if (levelUsed != ClusterRevealLevel.Visible || ClusterMapScreen.Instance == null)
                {
                    return;
                }
                ClusterMapVisualizer vis = ClusterMapScreen.Instance.GetEntityVisAnim(this);
                if (vis == null || vis.animContainer == null)
                {
                    return;
                }
                if (picture == null)
                {
                    GameObject go = new GameObject("GravitasToolkitSun", typeof(RectTransform), typeof(Image));
                    RectTransform rt = go.GetComponent<RectTransform>();
                    rt.SetParent(vis.animContainer, false);
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.localPosition = Vector3.zero;
                    picture = go.GetComponent<Image>();
                    picture.raycastTarget = false;
                    picture.preserveAspect = true;
                }
                Sprite sprite = SpaceArt.Sun(Star);
                picture.sprite = sprite;
                // The pictures keep their relative sizes (the blue-white star is the widest file, 604 px).
                float d = Diameter * (sprite != null ? sprite.rect.width / 604f : 1f);
                picture.rectTransform.sizeDelta = new Vector2(d, sprite != null ? d * sprite.rect.height / sprite.rect.width : d);
            }
            catch (System.Exception e)
            {
                Log.WarnOnce("Space.SunPicture", e);
            }
        }
    }
}
