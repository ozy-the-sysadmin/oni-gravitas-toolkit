using System.Collections.Generic;
using GravitasToolkit.Core;
using TMPro;
using UnityEngine;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// The layout's own glyph for a game action (the Steam Input origin it is bound to), as a sprite for badges or as a
    /// TMP sprite tag for text, so a Steam rebind moves the glyph with the button.
    /// Every sprite of the game's controller sheets points at the sheet's first glyph (the Deck's A), so the game's
    /// <c>&lt;sprite="Sheet" index=N&gt;</c> draws that glyph for any N. Text uses a repaired copy of the sheet instead,
    /// whose sprite N draws glyph N. An action bound to a trigger and to a back button shows the trigger.
    /// </summary>
    internal static class DeckGlyphs
    {
        private const string SpriteTag = "<sprite=\"";
        private const string SheetPrefix = "GravitasToolkit";
        private static readonly Dictionary<string, bool> repairedSheets = new Dictionary<string, bool>();
        private static readonly Dictionary<global::Action, Sprite> sprites = new Dictionary<global::Action, Sprite>();

        private static bool SteamReady
        {
            get
            {
                SteamInputInterpreter steam = KInputManager.steamInputInterpreter;
                return steam != null && steam.Initialized && steam.NumOfISteamInputs > 0;
            }
        }

        /// <summary>The glyph sprite of an action's button, or null when Steam Input has no controller (cached; <see cref="Forget"/>).</summary>
        public static Sprite Sprite(global::Action action)
        {
            if (sprites.TryGetValue(action, out Sprite sprite))
            {
                return sprite;
            }
            sprite = null;
            if (SteamReady)
            {
                try
                {
                    sprite = TriggerSprite(action) ?? KInputManager.steamInputInterpreter.GetActionSprite(action, true);
                }
                catch (System.Exception e)
                {
                    Log.WarnOnce("SteamDeck.GlyphSprite", e);
                }
            }
            sprites[action] = sprite;
            return sprite;
        }

        /// <summary>Forgets the cached sprites (another controller, a rebind, leaving the colony).</summary>
        public static void Forget()
        {
            sprites.Clear();
            DeckLayout.Forget();
        }

        /// <summary>The layout's glyph tag for an action, or its key in brackets when Steam Input is not running.</summary>
        public static string Glyph(global::Action action)
        {
            if (SteamReady)
            {
                string glyph = TriggerGlyph(action) ?? KInputManager.steamInputInterpreter.GetActionGlyph(action);
                if (!string.IsNullOrEmpty(glyph))
                {
                    return Repaired(glyph);
                }
            }
            KKeyCode key = GameUtil.ActionToBinding(action).mKeyCode;
            return key == KKeyCode.None ? "[" + action + "]" : "[" + GameUtil.GetKeycodeLocalized(key) + "]";
        }

        /// <summary>The trigger's glyph tag when <paramref name="action"/> is on a trigger, else null.</summary>
        private static string TriggerGlyph(global::Action action)
        {
            int index = TriggerIndex(action, out string sheet);
            return index < 0 ? null : SpriteTag + sheet + "\" index=" + index + ">";
        }

        /// <summary>The trigger's sprite when <paramref name="action"/> is on a trigger, else null.</summary>
        private static Sprite TriggerSprite(global::Action action)
        {
            int index = TriggerIndex(action, out string sheet);
            if (index < 0)
            {
                return null;
            }
            Sprite[] sheetSprites = Resources.LoadAll<Sprite>("Sprite Assets/" + sheet);
            return index < sheetSprites.Length ? sheetSprites[index] : null;
        }

        /// <summary>The index in the game's glyph sheet of the trigger <paramref name="action"/> is on, or -1.</summary>
        private static int TriggerIndex(global::Action action, out string sheet)
        {
            sheet = string.Empty;
            try
            {
                Steamworks.EInputActionOrigin origin = DeckLayout.TriggerOrigin(action);
                if (origin == Steamworks.EInputActionOrigin.k_EInputActionOrigin_None)
                {
                    return -1;
                }
                int offset = 0;
                KInputManager.steamInputInterpreter.GetControllerTypeForGlyphLookup(ref offset, ref sheet);
                return string.IsNullOrEmpty(sheet) ? -1 : (int)origin - offset;
            }
            catch (System.Exception e)
            {
                Log.WarnOnce("SteamDeck.TriggerGlyph", e);
                return -1;
            }
        }

        /// <summary>The game's glyph tag, pointed at the repaired copy of its sheet when there is one.</summary>
        internal static string Repaired(string glyph)
        {
            if (!glyph.StartsWith(SpriteTag, System.StringComparison.Ordinal))
            {
                return glyph;
            }
            int end = glyph.IndexOf('"', SpriteTag.Length);
            if (end < 0)
            {
                return glyph;
            }
            string sheet = glyph.Substring(SpriteTag.Length, end - SpriteTag.Length);
            return RepairSheet(sheet) ? SpriteTag + SheetPrefix + sheet + glyph.Substring(end) : glyph;
        }

        /// <summary>
        /// Makes, once per sheet, a copy whose sprite i uses glyph i, registered with TMP under the prefixed name (the
        /// game's own sheet is left as it is). False when the sheet is not shaped as expected.
        /// </summary>
        private static bool RepairSheet(string sheet)
        {
            if (repairedSheets.TryGetValue(sheet, out bool done))
            {
                return done;
            }
            done = false;
            try
            {
                TMP_SpriteAsset source = Resources.Load<TMP_SpriteAsset>(TMP_Settings.defaultSpriteAssetPath + sheet);
                if (source != null && source.spriteCharacterTable.Count == source.spriteGlyphTable.Count)
                {
                    TMP_SpriteAsset copy = Object.Instantiate(source);
                    copy.name = SheetPrefix + sheet;
                    copy.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    List<TMP_SpriteCharacter> list = copy.spriteCharacterTable;
                    for (int i = 0; i < list.Count; i++)
                    {
                        list[i].glyphIndex = (uint)i;
                    }
                    copy.UpdateLookupTables();
                    int hash = TMP_TextUtilities.GetHashCode(copy.name);
                    copy.hashCode = hash;
                    MaterialReferenceManager.AddSpriteAsset(hash, copy);
                    done = true;
                }
            }
            catch (System.Exception e)
            {
                Log.WarnOnce("SteamDeck.GlyphSheet", e);
            }
            repairedSheets[sheet] = done;
            return done;
        }
    }
}
