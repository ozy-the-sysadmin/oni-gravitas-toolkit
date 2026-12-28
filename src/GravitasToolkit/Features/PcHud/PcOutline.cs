using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The dark line around texts written right over the colony, as the game has on its own. A copy of the font's material,
    /// one for each font: the font's own is shared by the whole game.
    /// </summary>
    internal static class PcOutline
    {
        private const float Width = 0.22f;
        private const float Thicker = 0.16f;

        private static readonly Dictionary<TMP_FontAsset, Material> materials = new Dictionary<TMP_FontAsset, Material>();

        public static void Apply(TMP_Text label)
        {
            TMP_FontAsset font = label.font;
            if (font == null || font.material == null)
            {
                return;
            }
            if (!materials.TryGetValue(font, out Material material) || material == null)
            {
                material = new Material(font.material) { name = font.material.name + " (PC interface)", hideFlags = HideFlags.HideAndDontSave };
                material.SetFloat(ShaderUtilities.ID_FaceDilate, Thicker);
                material.SetFloat(ShaderUtilities.ID_OutlineWidth, Width);
                material.SetColor(ShaderUtilities.ID_OutlineColor, new Color(0f, 0f, 0f, 0.95f));
                // The game's title font leaves little room for the line; the shadow under the letters goes further.
                material.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                material.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.9f));
                material.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
                material.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, 0f);
                material.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.45f);
                material.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.1f);
                materials[font] = material;
            }
            label.fontSharedMaterial = material;
            label.extraPadding = true;
        }
    }
}
