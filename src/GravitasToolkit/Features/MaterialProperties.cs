using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using STRINGS;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Shows a material's thermal conductivity, specific heat capacity and melting point where the player
    /// picks the material for a building, so materials can be compared without opening the database.
    ///
    /// The material selector gets its texts from two GameUtil helpers that nothing else calls with a Tag:
    ///  - GetMaterialTooltips(Tag) builds each material button's tooltip ("name" then "    • modifier" lines).
    ///  - CollectMaterialDescriptors(Tag, list) fills the "Resource Effects" pane of the selected material;
    ///    the feature adds to it only while MaterialSelector.SetEffects is running (it also knows the building
    ///    there, so the conductivity tooltip can give the building's own value for insulated buildings).
    /// In both, the game's own lines stay first and untouched, and the feature's lines follow as a separate
    /// "Material Properties" group, so the usual information stays where players expect it.
    /// The overheat and decor modifiers are already listed by the game in both places.
    ///
    /// Selectors appear in the build menu, the rocket module screen and the change-material panel of an
    /// existing building. The game rebuilds the pane only when the selected material changes; the build menu
    /// destroys its buttons between buildings, but the change-material panel keeps them (and the selection)
    /// from one building to the next, so a postfix on MaterialSelector.ConfigureScreen re-runs SetEffects for
    /// the kept selection and the building-specific line is never stale. Toggling the option re-describes the
    /// selectors that are open, and button tooltips are rebuilt on every ConfigureScreen.
    /// </summary>
    [FeatureInfo(FeatureCategory.Information, "sprite:ui_element_poperties|sprite:icon_thermal_conductivity", IdeaBy = "mesi", IdeaMod = "Material Selection Properties")]
    internal sealed class MaterialProperties : Feature
    {
        private static LocString BuiltConductivityTooltip = "\n\nBuilt as {0}, its conductivity is {1}";
        private const string HeatCodexId = "HEAT";
        private const string TooltipBullet = "\n    • ";
        // Bold, as the game's "<b>Resource Effects:</b>" header just above it.
        private static LocString PanelHeader = "<b>Material Properties:</b>";
        private static LocString PanelHeaderTooltip = "Physical properties of this material, with units as in the database";
        private static LocString TooltipHeader = "Material Properties:";

        private static MaterialProperties instance;

        /// <summary>The selector whose SetEffects is running, so only that call to CollectMaterialDescriptors is extended.</summary>
        private static MaterialSelector describing;

        /// <summary>Every selector that has described a material (a handful of UI objects), for a refresh on toggle.</summary>
        private static readonly List<MaterialSelector> knownSelectors = new List<MaterialSelector>();

        /// <summary>Button tooltip lines per material; element data never changes, the temperature unit can.</summary>
        private readonly Dictionary<Tag, string> tooltipLines = new Dictionary<Tag, string>();
        private GameUtil.TemperatureUnit tooltipUnit;

        public MaterialProperties()
        {
            instance = this;
        }

        public override string Id => "MaterialProperties";

        public override string[] ConflictingMods => new[] { "MaterialSelectionProperties" };

        public override bool IsWanted(Options options) => options.MaterialProperties;

        protected override void InstallPatches()
        {
            // Spawned objects are destroyed without OnCleanUp when the colony is left.
            ForgetOnSceneLoad(knownSelectors.Clear);
            Postfix(AccessTools.Method(typeof(GameUtil), nameof(GameUtil.GetMaterialTooltips), new[] { typeof(Tag) }),
                nameof(GetMaterialTooltips_Postfix), "GameUtil.GetMaterialTooltips(Tag)");
            Postfix(AccessTools.Method(typeof(GameUtil), nameof(GameUtil.CollectMaterialDescriptors), new[] { typeof(Tag), typeof(List<Descriptor>) }),
                nameof(CollectMaterialDescriptors_Postfix), "GameUtil.CollectMaterialDescriptors(Tag, List<Descriptor>)");
            Prefix(AccessTools.Method(typeof(MaterialSelector), nameof(MaterialSelector.SetEffects)),
                nameof(SetEffects_Prefix), "MaterialSelector.SetEffects");
            Finalizer(AccessTools.Method(typeof(MaterialSelector), nameof(MaterialSelector.SetEffects)),
                nameof(SetEffects_Finalizer), "MaterialSelector.SetEffects");
            Postfix(AccessTools.Method(typeof(MaterialSelector), nameof(MaterialSelector.ConfigureScreen)),
                nameof(ConfigureScreen_Postfix), "MaterialSelector.ConfigureScreen");
        }

        protected override void OnActiveChanged()
        {
            tooltipLines.Clear();
            for (int i = knownSelectors.Count - 1; i >= 0; i--)
            {
                MaterialSelector selector = knownSelectors[i];
                if (selector == null)
                {
                    knownSelectors.RemoveAt(i);
                }
                else if (selector.gameObject.activeInHierarchy)
                {
                    selector.ConfigureMaterialTooltips();
                    Redescribe(selector, updatePanel: true);
                }
            }
        }

        private static void SetEffects_Prefix(MaterialSelector __instance)
        {
            describing = __instance;
            if (!knownSelectors.Contains(__instance))
            {
                knownSelectors.Add(__instance);
            }
        }

        // The change-material panel reconfigures the same selector for another building and keeps the selection,
        // so SetEffects (which names the building) would not run again.
        private static void ConfigureScreen_Postfix(MaterialSelector __instance)
        {
            try
            {
                if (instance.Active)
                {
                    Redescribe(__instance, updatePanel: false);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("MaterialProperties.ConfigureScreen", e);
            }
        }

        /// <summary>Rebuilds the "Resource Effects" pane for the selection kept by the selector, if it is still one of its buttons.</summary>
        private static void Redescribe(MaterialSelector selector, bool updatePanel)
        {
            Tag current = selector.CurrentSelectedElement;
            if (!current.IsValid || !selector.ElementToggles.TryGetValue(current, out KToggle toggle)
                || toggle == null || toggle != selector.selectedToggle)
            {
                return;
            }
            bool hasDescription = selector.MaterialDescriptionPane != null && selector.MaterialDescriptionPane.activeSelf;
            selector.HasCurrentSelectedElementADescription = selector.SetEffects(current) | hasDescription;
            // Only hide a container left empty; it may be hidden on purpose (the build menu's collapsed info).
            if (updatePanel && selector.DescriptorsPanel != null && selector.DescriptorsPanel.activeSelf
                && !selector.HasCurrentSelectedElementADescription)
            {
                selector.DescriptorsPanel.SetActive(false);
            }
        }

        private static void SetEffects_Finalizer()
        {
            describing = null;
        }

        private static void GetMaterialTooltips_Postfix(Tag tag, ref string __result)
        {
            try
            {
                if (!instance.Active || __result == null)
                {
                    return;
                }
                string lines = instance.GetTooltipLines(tag);
                if (lines.Length == 0)
                {
                    return;
                }
                // After the game's lines, as a group of their own: a blank line and a sub-header, the way the
                // game itself sets its significant properties apart below the modifiers.
                __result = __result.TrimEnd('\n') + "\n\n" + TooltipHeader + lines;
            }
            catch (Exception e)
            {
                Log.WarnOnce("MaterialProperties.Tooltip", e);
            }
        }

        private static void CollectMaterialDescriptors_Postfix(Tag tag, List<Descriptor> results)
        {
            try
            {
                MaterialSelector selector = describing;
                if (selector == null || !instance.Active || results == null)
                {
                    return;
                }
                Element element = ElementLoader.GetElement(tag);
                if (element == null)
                {
                    return;
                }
                // The game's own lines stay first, as players know them: SetEffects put its "Resource Effects"
                // header at [0] and the game added its effect lines after it. Ours follow as a group of their
                // own under a header of the same kind. With no game lines, the game would hide the pane; the
                // lone "Resource Effects" header is then replaced by ours rather than left empty above it.
                Descriptor header = default(Descriptor);
                header.SetupDescriptor(PanelHeader, PanelHeaderTooltip);
                if (results.Count <= 1)
                {
                    results.Clear();
                }
                results.Add(header);
                BuildingDef def = BuildingOf(selector);

                // Written as the game's own Properties tab writes them (AdditionalDetailsPanel): the value in the
                // line, the value with its unit in the line's tooltip. With units in the line, conductivity wrapped
                // in the build menu's narrow pane. The button tooltip uses the same lines.
                string conductivity = FormatSmall(GameUtil.GetDisplayThermalConductivity(element.thermalConductivity));
                string conductivityTip = ((string)UI.ELEMENTAL.THERMALCONDUCTIVITY.TOOLTIP)
                    .Replace("{THERMAL_CONDUCTIVITY}", FormatConductivity(element.thermalConductivity))
                    .Replace("{TEMPERATURE_UNIT}", GameUtil.GetTemperatureUnitSuffix());
                if (def != null && def.ThermalConductivity != 1f)
                {
                    conductivityTip += string.Format(BuiltConductivityTooltip, UI.StripLinkFormatting(def.Name),
                        FormatConductivity(element.thermalConductivity * def.ThermalConductivity));
                }
                results.Add(Line(string.Format(UI.ELEMENTAL.THERMALCONDUCTIVITY.NAME, conductivity), conductivityTip));

                string heat = GameUtil.GetDisplaySHC(element.specificHeatCapacity).ToString("0.000");
                string heatTip = ((string)UI.ELEMENTAL.SHC.TOOLTIP)
                    .Replace("{SPECIFIC_HEAT_CAPACITY}", GameUtil.GetFormattedSHC(element.specificHeatCapacity))
                    .Replace("{TEMPERATURE_UNIT}", GameUtil.GetTemperatureUnitSuffix());
                results.Add(Line(string.Format(UI.ELEMENTAL.SHC.NAME, heat), heatTip));

                if (HasMeltingPoint(element))
                {
                    string melt = GameUtil.GetFormattedTemperature(element.highTemp);
                    results.Add(Line(string.Format(UI.ELEMENTAL.MELTINGPOINT.NAME, melt),
                        string.Format(UI.ELEMENTAL.MELTINGPOINT.TOOLTIP, melt)));
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("MaterialProperties.Effects", e);
            }
        }

        private string GetTooltipLines(Tag tag)
        {
            if (tooltipUnit != GameUtil.temperatureUnit)
            {
                tooltipLines.Clear();
                tooltipUnit = GameUtil.temperatureUnit;
            }
            if (tooltipLines.TryGetValue(tag, out string lines))
            {
                return lines;
            }
            lines = string.Empty;
            Element element = ElementLoader.GetElement(tag);
            if (element != null)
            {
                // The same text as the pane's lines.
                lines = TooltipBullet + Keyword(string.Format(UI.ELEMENTAL.THERMALCONDUCTIVITY.NAME, FormatSmall(GameUtil.GetDisplayThermalConductivity(element.thermalConductivity))))
                    + TooltipBullet + Keyword(string.Format(UI.ELEMENTAL.SHC.NAME, GameUtil.GetDisplaySHC(element.specificHeatCapacity).ToString("0.000")));
                if (HasMeltingPoint(element))
                {
                    lines += TooltipBullet + Keyword(string.Format(UI.ELEMENTAL.MELTINGPOINT.NAME, GameUtil.GetFormattedTemperature(element.highTemp)));
                }
            }
            tooltipLines[tag] = lines;
            return lines;
        }

        private static Descriptor Line(string text, string tooltip)
        {
            Descriptor line = default(Descriptor);
            line.SetupDescriptor(Link(text), tooltip);
            line.IncreaseIndent();
            return line;
        }

        /// <summary>"Name: value" with the name in the keyword style the game uses for Decor and Overheat in button tooltips.</summary>
        private static string Keyword(string line)
        {
            int colon = line.IndexOf(':');
            return colon <= 0 ? line : UI.PRE_KEYWORD + line.Substring(0, colon) + UI.PST_KEYWORD + line.Substring(colon);
        }

        /// <summary>
        /// "Name: value" with the name as a codex link, as the game writes its Decor and Overheat rows in this
        /// pane (pink). The game links thermal properties to its Heat page ("High Thermal Conductivity" -> HEAT).
        /// </summary>
        private static string Link(string line)
        {
            int colon = line.IndexOf(':');
            return colon <= 0 ? line : UI.FormatAsLink(line.Substring(0, colon), HeatCodexId) + line.Substring(colon);
        }

        internal static bool HasMeltingPoint(Element element)
        {
            return element.IsSolid && element.highTempTransition != null;
        }

        private static BuildingDef BuildingOf(MaterialSelector selector)
        {
            Recipe recipe = selector.activeRecipe;
            return recipe != null && Assets.TryGetPrefab(recipe.Result) != null ? recipe.GetBuildingDef() : null;
        }

        /// <summary>Conductivity in the player's unit, with the game's unit suffix.</summary>
        private static string FormatConductivity(float conductivity)
        {
            return FormatSmall(GameUtil.GetDisplayThermalConductivity(conductivity)) + " " + GameUtil.GetThermalConductivitySuffix();
        }

        /// <summary>The game's three decimals, but enough digits that insulators such as Insulite do not read 0.000.</summary>
        internal static string FormatSmall(float value)
        {
            return value != 0f && Math.Abs(value) < 0.001f ? value.ToString("0.######") : value.ToString("0.000");
        }
    }
}
