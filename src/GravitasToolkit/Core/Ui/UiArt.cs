using System;
using System.Collections.Generic;
using UnityEngine;

namespace GravitasToolkit.Core.Ui
{
    /// <summary>The game's sprites by name, looked up once (a miss is remembered as null).</summary>
    internal static class UiArt
    {
        private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        public static Sprite Named(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }
            string key = "spr:" + name;
            if (cache.TryGetValue(key, out Sprite s))
            {
                return s;
            }
            try
            {
                s = Assets.GetSprite(name);
            }
            catch (Exception)
            {
                s = null;
            }
            cache[key] = s;
            return s;
        }

        /// <summary>The "ui" symbol of an anim (landmarks).</summary>
        public static Sprite Anim(string anim)
        {
            if (string.IsNullOrEmpty(anim))
            {
                return null;
            }
            string key = "anim:" + anim;
            if (cache.TryGetValue(key, out Sprite s))
            {
                return s;
            }
            try
            {
                s = Assets.TryGetAnim(anim, out KAnimFile file) && file != null ? Def.GetUISpriteFromMultiObjectAnim(file) : null;
            }
            catch (Exception)
            {
                s = null;
            }
            cache[key] = s;
            return s;
        }
    }
}
