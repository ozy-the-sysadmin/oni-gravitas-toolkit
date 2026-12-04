using System.Collections.Generic;
using System.Text;
using GravitasToolkit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// The bar at the bottom of the screen that says what the buttons do right now, with the layout's own glyphs (the
    /// game's TMP sprite sheets, as its tooltips show them). One label on the overlay canvas, rebuilt only when what it
    /// says changes.
    /// Every sprite of the game's controller sheets points at the sheet's first glyph (the Deck's A), so the game's
    /// <c>&lt;sprite="Sheet" index=N&gt;</c> draws that glyph for any N. The bar names a repaired copy of the sheet instead,
    /// whose sprite N draws glyph N (glyph N of the sheet is the cell of Resources sprite N).
    /// </summary>
    internal static class DeckHints
    {
        private const float BottomOffset = 70f;
        private const int FontSize = 15;

        private static readonly StringBuilder text = new StringBuilder(256);
        private static GameObject root;
        private static LocText label;
        private static CanvasGroup group;
        private static object shownFor;
        private static bool dirty = true;
        private static bool failed;

        private const string SpriteTag = "<sprite=\"";
        private const string SheetPrefix = "GravitasToolkit";
        private static readonly Dictionary<string, bool> repairedSheets = new Dictionary<string, bool>();

        /// <summary>The bar's current text (rich text with glyphs), for tests.</summary>
        internal static string Shown => root != null && root.activeSelf && label != null ? label.text : string.Empty;

        /// <summary>Asks for the text to be built again on the next frame (a mode opened or changed, options changed).</summary>
        public static void Refresh()
        {
            dirty = true;
        }

        public static void Tick()
        {
            object state = State(out bool faded);
            if (!dirty && state == shownFor)
            {
                return;
            }
            dirty = false;
            shownFor = state;
            if (state == null)
            {
                if (root != null)
                {
                    root.SetActive(false);
                }
                return;
            }
            if (!EnsureBuilt())
            {
                return;
            }
            text.Clear();
            Compose(state);
            UiKit.SetText(label, text.ToString());
            group.alpha = faded ? 0.6f : 1f;
            root.SetActive(true);
        }

        /// <summary>What the bar shows for (a mode, a marker object for the other states), or null when hidden.</summary>
        private static object State(out bool faded)
        {
            faded = false;
            HintBarMode setting = Options.Instance.SteamDeckHints;
            // The bar sits on the overlay canvas, above the game's screens: it never covers a modal one (Duplicant
            // pick, pause menu, Printing Pod, dialogs). The wheels are drawn by the mod, not as screens.
            if (setting == HintBarMode.Off || !SteamDeck.Engaged || Game.Instance == null || ModalScreens.AnyShown())
            {
                return null;
            }
            if (DeckInput.Mode != null)
            {
                return DeckInput.Mode;
            }
            if (DeckInput.AreaWaitsForConfirm)
            {
                return AreaState;
            }
            if (DeckPanel.Walking)
            {
                return PanelState;
            }
            if (setting == HintBarMode.Always && Options.Instance.SteamDeckWheels)
            {
                faded = true;
                return IdleState;
            }
            return null;
        }

        private static readonly object AreaState = new object();
        private static readonly object PanelState = new object();
        private static readonly object IdleState = new object();

        private static void Compose(object state)
        {
            if (state is IDeckMode mode)
            {
                mode.Hints();
            }
            else if (state == AreaState)
            {
                Add(global::Action.MouseLeft, DeckText.CONFIRM);
                Add(global::Action.MouseRight, DeckText.CANCEL);
            }
            else if (state == PanelState)
            {
                Add(global::Action.AnalogCamera, DeckText.PANEL_MOVE);
                Add(global::Action.MouseLeft, DeckText.PANEL_PRESS);
            }
            else
            {
                Add(global::Action.CopyBuilding, DeckText.HOLD_BUILD);
                Add(global::Action.Dig, DeckText.HOLD_TOOLS);
                Add(global::Action.RotateBuilding, DeckText.HOLD_OVERLAYS);
                Add(global::Action.ManageSkills, DeckText.HOLD_MENUS);
            }
        }

        /// <summary>Appends one item: the action's glyph and what it does.</summary>
        public static void Add(global::Action action, string what)
        {
            if (text.Length > 0)
            {
                text.Append("<space=1.4em>");
            }
            text.Append(Glyph(action)).Append(' ').Append(what);
        }

        /// <summary>The layout's glyph for an action, or its key in brackets when Steam Input is not running.</summary>
        public static string Glyph(global::Action action)
        {
            SteamInputInterpreter steam = KInputManager.steamInputInterpreter;
            if (steam != null && steam.Initialized && steam.NumOfISteamInputs > 0)
            {
                string glyph = steam.GetActionGlyph(action);
                if (!string.IsNullOrEmpty(glyph))
                {
                    return Repaired(glyph);
                }
            }
            KKeyCode key = GameUtil.ActionToBinding(action).mKeyCode;
            return key == KKeyCode.None ? "[" + action + "]" : "[" + GameUtil.GetKeycodeLocalized(key) + "]";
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
                    List<TMP_SpriteCharacter> sprites = copy.spriteCharacterTable;
                    for (int i = 0; i < sprites.Count; i++)
                    {
                        sprites[i].glyphIndex = (uint)i;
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

        private static bool EnsureBuilt()
        {
            if (root != null)
            {
                return true;
            }
            GameScreenManager screens = GameScreenManager.Instance;
            if (failed || screens == null || screens.ssOverlayCanvas == null)
            {
                return false;
            }
            try
            {
                Build(screens.ssOverlayCanvas.transform);
                return true;
            }
            catch (System.Exception e)
            {
                failed = true;
                Log.WarnOnce("SteamDeck.HintsBuild", e);
                Forget();
                return false;
            }
        }

        private static void Build(Transform canvas)
        {
            root = new GameObject("GravitasToolkitDeckHints", typeof(RectTransform));
            root.SetActive(false);
            root.layer = canvas.gameObject.layer;
            RectTransform rect = (RectTransform)root.transform;
            rect.SetParent(canvas, false);
            rect.SetAsLastSibling();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, BottomOffset);
            group = root.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            Image back = root.AddComponent<Image>();
            back.sprite = UiGlyphs.Pill;
            back.type = Image.Type.Sliced;
            back.color = UiPalette.WithAlpha(UiPalette.Footer, 0.88f);
            back.raycastTarget = false;
            HorizontalLayoutGroup layout = root.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(18, 18, 6, 7);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            ContentSizeFitter fitter = root.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            label = UiKit.Text(root.transform, "Text", string.Empty, UiText.Body(FontSize, UiPalette.Soft));
            label.richText = true;
            label.overflowMode = TMPro.TextOverflowModes.Overflow;
        }

        /// <summary>Drops the bar (its canvas goes with the colony).</summary>
        public static void Forget()
        {
            if (root != null)
            {
                Object.Destroy(root);
            }
            root = null;
            label = null;
            group = null;
            shownFor = null;
            dirty = true;
        }
    }
}
