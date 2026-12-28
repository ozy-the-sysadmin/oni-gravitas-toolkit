using System;
using System.Collections.Generic;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Core
{
    /// <summary>
    /// Text that wraps to the width its parent layout gives it. PLib labels never wrap; this one asks for a small
    /// preferred width and flexes, so a card's text column takes the room left and its height follows the lines
    /// (the width is set in the horizontal layout pass, before TMP is asked for its height).
    /// </summary>
    internal sealed class WrappedText : IUIComponent
    {
        private const float SmallPreferredWidth = 120f;

        public WrappedText(string name, string text, TextStyleSetting style)
        {
            Name = name;
            Text = text;
            Style = style;
        }

        public string Name { get; }

        public string Text { get; set; }

        public TextStyleSetting Style { get; set; }

        public event PUIDelegates.OnRealize OnRealize;

        public WrappedText AddOnRealize(PUIDelegates.OnRealize onRealize)
        {
            OnRealize += onRealize;
            return this;
        }

        public GameObject Build()
        {
            GameObject go = PUIElements.CreateUI(null, Name);
            LocText text = PUIElements.AddLocText(go, Style);
            text.alignment = TextAlignmentOptions.TopLeft;
            text.raycastTarget = false;
            text.SetText(string.IsNullOrEmpty(Text) ? " " : Text);
            LayoutElement size = go.AddComponent<LayoutElement>();
            size.minWidth = 0f;
            size.preferredWidth = SmallPreferredWidth;
            size.flexibleWidth = 1f;
            OnRealize?.Invoke(go);
            return go;
        }
    }

    /// <summary>Pointer events of a UI object as delegates (hover help, card clicks). Needs a raycast graphic on the
    /// object or a child; events from children bubble up to it.</summary>
    internal sealed class PointerRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public System.Action Enter;
        public System.Action Exit;
        public System.Action Click;

        public void OnPointerEnter(PointerEventData eventData)
        {
            Invoke(Enter, "Enter");
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            Invoke(Exit, "Exit");
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                Invoke(Click, "Click");
            }
        }

        private static void Invoke(System.Action action, string what)
        {
            if (action == null)
            {
                return;
            }
            try
            {
                action();
            }
            catch (Exception e)
            {
                Log.WarnOnce("OptionsScreen.Pointer" + what, e);
            }
        }
    }

    /// <summary>
    /// "Typing focuses search": a printable key pressed while no text field has focus starts a search with it.
    /// Lives on the options window, so it costs nothing while the window is closed.
    /// </summary>
    internal sealed class TypeToSearch : MonoBehaviour
    {
        public TMP_InputField Field;
        private bool moveCaretToEnd;

        private void Awake()
        {
            useGUILayout = false;
        }

        private void Update()
        {
            if (moveCaretToEnd && Field != null && Field.isFocused)
            {
                // The field only takes focus a frame after ActivateInputField.
                moveCaretToEnd = false;
                Field.MoveTextEnd(false);
            }
        }

        // Typed characters come from the IMGUI key events, the source TMP_InputField itself reads:
        // UnityEngine.Input.inputString is stripped from the shipped player (MissingMethodException).
        private void OnGUI()
        {
            Event key = Event.current;
            if (key == null || key.type != EventType.KeyDown || key.control != key.alt || key.command)
            {
                return;
            }
            char typed = key.character;
            if (typed == '\0' || char.IsControl(typed) || Field == null || Field.isFocused)
            {
                return;
            }
            try
            {
                UnityEngine.EventSystems.EventSystem events = UnityEngine.EventSystems.EventSystem.current;
                GameObject selected = events != null ? events.currentSelectedGameObject : null;
                if (selected != null && selected.TryGetComponent(out TMP_InputField other) && other.isFocused)
                {
                    return;
                }
                Field.text += typed;
                Field.ActivateInputField();
                moveCaretToEnd = true;
            }
            catch (Exception e)
            {
                Log.WarnOnce("OptionsScreen.TypeToSearch", e);
            }
        }
    }

    /// <summary>
    /// Card and tab icons, from the game's own sprites at run time. Every lookup walks an ordered chain (the chosen
    /// sprite or building, the fallbacks after it, the category's icon, then <see cref="Generic"/>) and never returns
    /// null. Names that did not resolve are collected and logged in one line per window by <see cref="ReportMissing"/>.
    /// </summary>
    internal static class OptionsIcons
    {
        private const string SpritePrefix = "sprite:";
        private const string BuildingPrefix = "building:";

        /// <summary>Sprites the game's own code looks up by these names (Def.GetUISprite, BuildMenu), so they exist.</summary>
        public const string Generic = "sprite:unknown|sprite:icon_categories_placeholder|sprite:icon_category_misc";

        public const string AllTab = "sprite:listIcon|sprite:ONI_mini_logo";

        /// <summary>The schedule's stopwatch.</summary>
        public const string NewsTab = "sprite:icon_schedule|sprite:icon_clock";

        /// <summary>The mod itself, among the features' icons.</summary>
        public const string Mod = "sprite:ONI_mini_logo";

        public const string Undo = "sprite:rotate_building";

        /// <summary>The research-type icons, as the game names them.</summary>
        public const string BetaTab = "sprite:research_type_beta_icon|sprite:icon_category_misc";
        public const string AlphaTab = "sprite:research_type_alpha_icon|sprite:icon_category_misc";

        private static readonly HashSet<string> missing = new HashSet<string>();
        private static readonly HashSet<string> reported = new HashSet<string>();
        private static Sprite blank;
        private static Sprite round;

        /// <summary>A white disc, sliced through its middle: a dot, or a pill when stretched.</summary>
        public static Sprite Round
        {
            get
            {
                if (round == null)
                {
                    const int size = 32;
                    Texture2D disc = new Texture2D(size, size, TextureFormat.RGBA32, false);
                    Color[] pixels = new Color[size * size];
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        float distance = new Vector2(i % size - (size - 1) / 2f, i / size - (size - 1) / 2f).magnitude;
                        pixels[i] = new Color(1f, 1f, 1f, Mathf.Clamp01(size / 2f - distance));
                    }
                    disc.SetPixels(pixels);
                    disc.Apply();
                    float edge = size / 2f - 1f;
                    round = Sprite.Create(disc, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(edge, edge, edge, edge));
                }
                return round;
            }
        }

        /// <summary>A round mark at <paramref name="corner"/> of a button, over its layout.</summary>
        public static GameObject AddDot(GameObject button, Vector2 corner, Vector2 offset, float size, Color colour)
        {
            GameObject dot = PUIElements.CreateUI(button, "Dot");
            Image image = dot.AddComponent<Image>();
            image.sprite = Round;
            image.color = colour;
            image.raycastTarget = false;
            dot.AddComponent<LayoutElement>().ignoreLayout = true;
            RectTransform rect = (RectTransform)dot.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = corner;
            rect.anchoredPosition = offset;
            rect.sizeDelta = new Vector2(size, size);
            return dot;
        }

        /// <summary>A feature card's icon: its own candidates, then its category's icon, then the generic one.</summary>
        public static Sprite ForFeature(string spec, FeatureCategory category, out Color tint)
        {
            return Resolve(out tint, spec, ForCategory(category), Generic);
        }

        /// <summary>A tab's icon: the tab's candidates, then the generic one.</summary>
        public static Sprite ForTab(string spec, out Color tint)
        {
            return Resolve(out tint, spec, Generic);
        }

        private static Sprite Resolve(out Color tint, params string[] specs)
        {
            foreach (string spec in specs)
            {
                if (string.IsNullOrEmpty(spec))
                {
                    continue;
                }
                foreach (string raw in spec.Split('|'))
                {
                    string candidate = raw.Trim();
                    if (candidate.Length == 0)
                    {
                        continue;
                    }
                    Sprite sprite = TryOne(candidate, out tint);
                    if (sprite != null)
                    {
                        return sprite;
                    }
                }
            }
            // Not even the game's "unknown" sprite: an invisible square keeps the layout and the null checks away.
            tint = Color.clear;
            if (blank == null)
            {
                Texture2D white = Texture2D.whiteTexture;
                blank = Sprite.Create(white, new Rect(0f, 0f, white.width, white.height), new Vector2(0.5f, 0.5f));
            }
            return blank;
        }

        private static Sprite TryOne(string candidate, out Color tint)
        {
            tint = Color.white;
            try
            {
                if (candidate.StartsWith(SpritePrefix, StringComparison.Ordinal))
                {
                    string name = candidate.Substring(SpritePrefix.Length);
                    Sprite sprite = Assets.GetSprite(name);
                    if (sprite == null)
                    {
                        // Not in Assets.Sprites: a sprite asset that is loaded under that name still serves.
                        sprite = PUITuning.Images.GetSpriteByName(name);
                    }
                    if (sprite != null)
                    {
                        return sprite;
                    }
                    missing.Add(candidate);
                    return null;
                }
                if (candidate.StartsWith(BuildingPrefix, StringComparison.Ordinal))
                {
                    // TryGetPrefab: a prefab missing without its DLC is no error.
                    GameObject prefab = Assets.TryGetPrefab(candidate.Substring(BuildingPrefix.Length));
                    if (prefab == null)
                    {
                        missing.Add(candidate + " (no prefab: DLC off?)");
                        return null;
                    }
                    global::Tuple<Sprite, Color> ui = Def.GetUISprite(prefab);
                    // Def.GetUISprite answers "unknown" (white or grey) when the prefab has no "ui" symbol: next candidate.
                    if (ui != null && ui.first != null && ui.second.a > 0f && ui.first != Assets.GetSprite("unknown"))
                    {
                        tint = ui.second;
                        return ui.first;
                    }
                    missing.Add(candidate + " (no ui sprite)");
                    return null;
                }
                missing.Add(candidate + " (unknown kind)");
            }
            catch (Exception e)
            {
                missing.Add(candidate + " (threw)");
                Log.WarnOnce("OptionsScreen.Icon." + candidate, e);
            }
            tint = Color.white;
            return null;
        }

        /// <summary>Logs, in one line, the icon names that failed and were not logged before. Call once per window.</summary>
        public static void ReportMissing()
        {
            List<string> fresh = null;
            foreach (string name in missing)
            {
                if (reported.Add(name))
                {
                    (fresh ?? (fresh = new List<string>())).Add(name);
                }
            }
            missing.Clear();
            if (fresh != null)
            {
                fresh.Sort(StringComparer.Ordinal);
                Log.Warn("options screen: icons not found, the next fallback was used: " + string.Join(", ", fresh.ToArray()));
            }
        }

        public static string ForCategory(FeatureCategory category)
        {
            switch (category)
            {
                case FeatureCategory.Duplicants: return "sprite:ic_dupe|sprite:codexIconDupes";
                case FeatureCategory.Buildings: return "sprite:codexIconBuildings";
                case FeatureCategory.Reworks: return "sprite:action_repair|sprite:icon_category_utilities";
                case FeatureCategory.Automation: return "sprite:icon_category_automation|sprite:overlay_logic";
                case FeatureCategory.Rooms: return "sprite:codexIconRooms|sprite:overlay_rooms";
                case FeatureCategory.Robots: return "sprite:icon_inventory_sweepys|sprite:icon_category_utilities";
                case FeatureCategory.Storage: return "sprite:ic_storage|sprite:icon_archetype_storage|building:StorageLocker";
                case FeatureCategory.Information: return "sprite:eye_icon|sprite:icon_display_screen_properties|sprite:ui_tips";
                case FeatureCategory.Interface: return "sprite:icon_gear";
                case FeatureCategory.WorldGeneration: return "sprite:Asteroid_sandstone|sprite:icon_asteroid_type";
                case FeatureCategory.Sandbox: return "sprite:sandbox_toggle|sprite:icon_category_misc";
                default: return "sprite:icon_category_misc";
            }
        }
    }

    /// <summary>
    /// A card icon on a rounded plate a little lighter than the card, so dark building art (the Mini-Pod) stays
    /// visible. The plate is the game's rounded button sprite, sliced, as on the game's own buttons.
    /// </summary>
    internal sealed class IconPlate : IUIComponent
    {
        public IconPlate(string name, Sprite sprite, Color tint, float plateSize, float inset, Color plateColour)
        {
            Name = name;
            Sprite = sprite;
            Tint = tint;
            PlateSize = plateSize;
            Inset = inset;
            PlateColour = plateColour;
        }

        public string Name { get; }

        public Sprite Sprite { get; }

        public Color Tint { get; }

        public float PlateSize { get; }

        public float Inset { get; }

        public Color PlateColour { get; }

        public event PUIDelegates.OnRealize OnRealize;

        public GameObject Build()
        {
            GameObject plate = PUIElements.CreateUI(null, Name);
            Image back = plate.AddComponent<Image>();
            back.sprite = PUITuning.Images.ButtonBorder;
            back.type = Image.Type.Sliced;
            back.color = PlateColour;
            back.raycastTarget = false;
            LayoutElement size = plate.AddComponent<LayoutElement>();
            size.minWidth = size.preferredWidth = PlateSize;
            size.minHeight = size.preferredHeight = PlateSize;
            size.flexibleWidth = size.flexibleHeight = 0f;
            GameObject icon = PUIElements.CreateUI(plate, "Image");
            Image image = icon.AddComponent<Image>();
            image.sprite = Sprite;
            image.color = Tint;
            image.preserveAspect = true;
            image.raycastTarget = false;
            RectTransform rect = (RectTransform)icon.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(Inset, Inset);
            rect.offsetMax = new Vector2(-Inset, -Inset);
            OnRealize?.Invoke(plate);
            return plate;
        }
    }

    /// <summary>
    /// A category tab: icon, name and count in one row. The count sits in a fixed-width right-aligned cell, and the
    /// name takes what is left and ends in an ellipsis when too long (the tooltip has it in full), so no label can
    /// push the count out of the button. Background, click sound and colours as a PLib PButton.
    /// </summary>
    internal sealed class TabButton : IUIComponent
    {
        public string Name { get; set; } = "Tab";

        public string Text { get; set; }

        public string ToolTip { get; set; }

        public Sprite Sprite { get; set; }

        public Color SpriteTint { get; set; } = Color.white;

        public float IconSize { get; set; } = 22f;

        public float CountWidth { get; set; } = 40f;

        public TextStyleSetting TextStyle { get; set; }

        public TextStyleSetting CountStyle { get; set; }

        public RectOffset Padding { get; set; } = new RectOffset(8, 8, 6, 6);

        public System.Action OnClick { get; set; }

        /// <summary>Set: the count is dark on a pill of this colour, as wide as its text.</summary>
        public Color? Pill { get; set; }

        /// <summary>The count's text, set after realisation.</summary>
        public LocText Count { get; private set; }

        public event PUIDelegates.OnRealize OnRealize;

        public TabButton AddOnRealize(PUIDelegates.OnRealize onRealize)
        {
            OnRealize += onRealize;
            return this;
        }

        public GameObject Build()
        {
            GameObject button = PUIElements.CreateUI(null, Name);
            KImage background = button.AddComponent<KImage>();
            UIDetours.COLOR_STYLE_SETTING.Set(background, PUITuning.Colors.ButtonBlueStyle);
            PButton.SetupButtonBackground(background);
            KButton kbutton = button.AddComponent<KButton>();
            System.Action click = OnClick;
            if (click != null)
            {
                kbutton.onClick += () => click();
            }
            PButton.SetupButton(kbutton, background);
            PUIElements.SetToolTip(button, ToolTip).SetActive(true);

            HorizontalLayoutGroup row = button.AddComponent<HorizontalLayoutGroup>();
            row.padding = Padding;
            row.spacing = 8f;
            row.childAlignment = TextAnchor.MiddleLeft;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;
            LayoutElement own = button.AddComponent<LayoutElement>();
            own.minWidth = 0f;
            own.flexibleWidth = 1f;

            if (Sprite != null)
            {
                GameObject icon = PUIElements.CreateUI(button, "Icon");
                Image image = icon.AddComponent<Image>();
                image.sprite = Sprite;
                image.color = SpriteTint;
                image.preserveAspect = true;
                image.raycastTarget = false;
                LayoutElement iconSize = icon.AddComponent<LayoutElement>();
                iconSize.minWidth = iconSize.preferredWidth = IconSize;
                iconSize.minHeight = iconSize.preferredHeight = IconSize;
                iconSize.flexibleWidth = 0f;
            }

            GameObject label = PUIElements.CreateUI(button, "Label");
            LocText labelText = PUIElements.AddLocText(label, TextStyle ?? PUITuning.Fonts.UILightStyle);
            labelText.alignment = TextAlignmentOptions.MidlineLeft;
            labelText.textWrappingMode = TextWrappingModes.NoWrap;
            // A long name (translations run longer) first shrinks to 70 %; only then is it cut (the tooltip has it whole).
            labelText.fontSizeMax = labelText.fontSize;
            labelText.fontSizeMin = Mathf.Max(8f, Mathf.Floor(labelText.fontSize * 0.7f));
            labelText.enableAutoSizing = true;
            labelText.overflowMode = TextOverflowModes.Ellipsis;
            labelText.raycastTarget = false;
            labelText.SetText(Text ?? string.Empty);
            LayoutElement labelSize = label.AddComponent<LayoutElement>();
            // Asks for little and flexes: the name gets whatever the icon and the count leave.
            labelSize.minWidth = 0f;
            labelSize.preferredWidth = 1f;
            labelSize.flexibleWidth = 1f;

            GameObject count = PUIElements.CreateUI(button, "Count");
            if (Pill.HasValue)
            {
                BuildPill(count);
                OnRealize?.Invoke(button);
                return button;
            }
            LocText countText = PUIElements.AddLocText(count, CountStyle ?? TextStyle ?? PUITuning.Fonts.UILightStyle);
            countText.alignment = TextAlignmentOptions.MidlineRight;
            countText.textWrappingMode = TextWrappingModes.NoWrap;
            countText.overflowMode = TextOverflowModes.Overflow;
            countText.raycastTarget = false;
            countText.SetText(" ");
            LayoutElement countSize = count.AddComponent<LayoutElement>();
            countSize.minWidth = countSize.preferredWidth = CountWidth;
            countSize.flexibleWidth = 0f;
            Count = countText;

            OnRealize?.Invoke(button);
            return button;
        }

        private void BuildPill(GameObject pill)
        {
            // Beside the layout: a sliced picture asks for the size of its corners.
            GameObject shape = PUIElements.CreateUI(pill, "Back");
            shape.AddComponent<LayoutElement>().ignoreLayout = true;
            RectTransform whole = (RectTransform)shape.transform;
            whole.anchorMin = Vector2.zero;
            whole.anchorMax = Vector2.one;
            whole.sizeDelta = whole.anchoredPosition = Vector2.zero;
            Image back = shape.AddComponent<Image>();
            back.sprite = OptionsIcons.Round;
            back.type = Image.Type.Sliced;
            back.pixelsPerUnitMultiplier = 2f;
            back.color = Pill.Value;
            back.raycastTarget = false;
            HorizontalLayoutGroup inside = pill.AddComponent<HorizontalLayoutGroup>();
            inside.padding = new RectOffset(7, 7, 1, 1);
            inside.childAlignment = TextAnchor.MiddleCenter;
            inside.childControlWidth = inside.childControlHeight = true;
            inside.childForceExpandWidth = inside.childForceExpandHeight = false;
            LocText text = PUIElements.AddLocText(PUIElements.CreateUI(pill, "Text"), CountStyle);
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            Count = text;
        }
    }
}
