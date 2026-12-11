using System;
using System.Collections.Generic;
using System.IO;
using GravitasToolkit.Features.NewColony;
using PeterHan.PLib.UI;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// The sun pictures (owner-approved edits of the game's sun), shipped as files in the mod's space\ folder:
    /// sun_&lt;class&gt;.png for the starmaps, _116 for the Space sheet's tiles, _32 for chips and the toolbar.
    /// Loaded once on first use; a missing file gives the game's own "sun" sprite.
    /// </summary>
    internal static class SpaceArt
    {
        private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        private static string folder;

        public static string ClassName(StarClass star)
        {
            switch (star)
            {
                case StarClass.Red: return "red";
                case StarClass.Blue: return "blue";
                default: return "yellow";
            }
        }

        /// <summary>size 0: the full picture; 116 or 32: the small copies.</summary>
        public static Sprite Sun(StarClass star, int size = 0)
        {
            string file = "sun_" + ClassName(star) + (size > 0 ? "_" + size : "") + ".png";
            if (cache.TryGetValue(file, out Sprite sprite) && sprite != null)
            {
                return sprite;
            }
            sprite = null;
            try
            {
                if (folder == null)
                {
                    folder = Path.Combine(Path.GetDirectoryName(typeof(SpaceArt).Assembly.Location) ?? "", "space");
                }
                string path = Path.Combine(folder, file);
                if (File.Exists(path))
                {
                    sprite = PUIUtils.LoadSpriteFile(path);
                    if (sprite != null)
                    {
                        sprite.name = file;
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Space.Art." + file, e);
            }
            if (sprite == null)
            {
                sprite = Assets.GetSprite("sun");
            }
            cache[file] = sprite;
            return sprite;
        }

        public static string StarName(StarClass star)
        {
            switch (star)
            {
                case StarClass.Red: return SpaceText.StarRed;
                case StarClass.Yellow: return SpaceText.StarYellow;
                case StarClass.Blue: return SpaceText.StarBlue;
                default: return SpaceText.StarNone;
            }
        }

        /// <summary>"35k" for 35000, "120k", "62" (rads stay whole numbers).</summary>
        public static string Short(float value)
        {
            if (value >= 1000f)
            {
                float k = value / 1000f;
                return k.ToString(Mathf.Approximately(k, Mathf.Round(k)) ? "0" : "0.#") + "k";
            }
            return Mathf.RoundToInt(value).ToString();
        }
    }
}
