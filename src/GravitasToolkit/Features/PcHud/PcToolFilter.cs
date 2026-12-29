using System.Collections.Generic;
using GravitasToolkit.Features.RandomLooks;
using OniKit.Ui;
using TMPro;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Over the priority row: what the tool in hand works on, the game's tool filter as its own list, in its order: a mark, the
    /// game's picture of the thing and its name. Round marks where the game allows one, tick boxes where it allows several
    /// (Dig). A click is the game's own, so the tool
    /// reads the same filter. The Randomise Looks tool has its Undo here too. Part of <see cref="PcPriorityRow"/>.
    /// </summary>
    internal sealed class PcToolFilter
    {
        private const float RowHeight = 32f, Edge = 8f, Head = 34f, Mark = 16f, MarkLeft = 10f, PictureLeft = 36f, Picture = 24f, NameLeft = 70f;
        private const float Narrowest = 230f;

        private sealed class Choice
        {
            public ToolParameterMenu.ToggleData Data;
            public PcButton Button;
            public LocText Text;
            public GameObject Tick;
            public UnityEngine.UI.Image Ring, Picture;
            public ToolParameterMenu.ToggleState Shown;
        }

        private readonly List<Choice> choices = new List<Choice>();
        private readonly RectTransform root;
        private RectTransform panel;
        private ToolParameterMenu.ToggleData[] built;
        private string undo;
        private float bottom, height;

        public PcToolFilter(RectTransform root)
        {
            this.root = root;
        }

        private static ToolParameterMenu Menu => ToolMenu.Instance != null ? ToolMenu.Instance.toolParameterMenu : null;

        /// <summary>Follows the game's filter, standing on <paramref name="edge"/>; returns the top of what is there now.</summary>
        public float Refresh(float edge)
        {
            ToolParameterMenu menu = Menu;
            ToolParameterMenu.ToggleData[] now = menu != null && menu.content.activeSelf && menu.widgets.Count > 0 ? menu.currentTogglesData : null;
            string back = now != null ? RandomLooksFeature.UndoText : null;
            if (now != built || back != undo || now != null && !Mathf.Approximately(edge, bottom))
            {
                built = now;
                undo = back;
                bottom = edge;
                Build();
            }
            foreach (Choice choice in choices)
            {
                if (choice.Shown != choice.Data.state)
                {
                    Paint(choice);
                }
            }
            return panel != null ? edge - PcLayout.Gap - height : edge;
        }

        private void Build()
        {
            choices.Clear();
            if (panel != null)
            {
                UnityEngine.Object.Destroy(panel.gameObject);
                panel = null;
            }
            if (built == null)
            {
                return;
            }
            PcTheme t = PcKit.T;
            panel = PcKit.Panel(root, "ToolFilter", 0f, 0f, Narrowest, 0f);
            PcKit.Label(panel, "Label", PcToolsText.FilterLabel, Edge + MarkLeft, 10f, Narrowest - 2f * Edge, 20f, 13.5f, t.T3, true);
            float y = Head, width = Narrowest;
            List<PcButton> rows = new List<PcButton>();
            foreach (ToolParameterMenu.ToggleData data in built)
            {
                string key = "STRINGS.UI.TOOLS.FILTERLAYERS." + data.name, layer = data.name;
                Choice choice = new Choice { Data = data };
                Tuple<Sprite, Color> picture = PictureOf(layer);
                choice.Button = Row(UiText.Plain(Strings.Get(key + ".NAME")), Strings.TryGet(key + ".TOOLTIP", out StringEntry tip) ? tip.String : null,
                    picture != null ? NameLeft : PictureLeft, y, ref width, out choice.Text, () => Menu.TryClickToggle(layer));
                RectTransform mark = PcKit.Rect(choice.Button.transform, "Mark", MarkLeft, (RowHeight - Mark) / 2f, Mark, Mark);
                choice.Ring = UiKit.Image(mark, t.T2, PcShapes.Outline(data.isToggleInclusive ? 4f : Mark / 2f, 0f, 1.5f));
                if (data.isToggleInclusive)
                {
                    choice.Tick = PcKit.Icon(mark, "Tick", UiGlyphs.Check, 2f, 2f, Mark - 4f, Mark - 4f, t.T0).gameObject;
                }
                else
                {
                    RectTransform dot = PcKit.Rect(mark, "Tick", 4f, 4f, Mark - 8f, Mark - 8f);
                    UiKit.Image(dot, t.T0, PcShapes.Fill(Mark / 2f - 4f, 0f));
                    choice.Tick = dot.gameObject;
                }
                if (picture != null)
                {
                    choice.Picture = PcKit.Icon(choice.Button.transform, "Picture", picture.first, PictureLeft, (RowHeight - Picture) / 2f, Picture, Picture, picture.second);
                }
                Paint(choice);
                choices.Add(choice);
                rows.Add(choice.Button);
                y += RowHeight;
            }
            if (undo != null)
            {
                y += Edge;
                rows.Add(Row(undo, RandomLooksFeature.UndoTooltip, MarkLeft, y, ref width, out LocText text, RandomLooksFeature.OnUndo));
                text.color = t.T1;
                rows[rows.Count - 1].RestColour = PcTheme.A(t.Ink, 0.07f);
                rows[rows.Count - 1].Refresh();
                y += RowHeight;
            }
            foreach (PcButton row in rows)
            {
                ((RectTransform)row.transform).sizeDelta = new Vector2(width - 2f * Edge, RowHeight);
            }
            height = y + Edge;
            panel.sizeDelta = new Vector2(width, height);
            panel.anchoredPosition = new Vector2(PcLayout.Right - width, -(bottom - PcLayout.Gap - height));
        }

        /// <summary>One line; the list grows to its longest name.</summary>
        private PcButton Row(string name, string tip, float nameLeft, float y, ref float width, out LocText text, System.Action click)
        {
            PcButton button = PcKit.Button(panel, "Filter " + name, Edge, y, Narrowest - 2f * Edge, RowHeight, null, 0f, null, tip, () =>
            {
                click();
                Refresh(bottom);
            });
            text = PcKit.Label(button.transform, "Name", name, nameLeft, 0f, 400f, RowHeight, 16f, PcKit.T.T1, true, false, TextAlignmentOptions.Left);
            float wide = Mathf.Ceil(PcKit.Width(text, name)) + 2f;
            text.rectTransform.sizeDelta = new Vector2(wide, RowHeight);
            width = Mathf.Max(width, 2f * Edge + nameLeft + wide + MarkLeft);
            button.Plain = true;
            button.RestColour = Color.clear;
            button.HoverColour = PcTheme.A(PcKit.T.Ink, 0.12f);
            button.Refresh();
            return button;
        }

        /// <summary>The game's picture of what a filter is about: its overlay, a building or the errand; null for "All".</summary>
        private static Tuple<Sprite, Color> PictureOf(string layer)
        {
            string building = null, sprite = null;
            switch (layer)
            {
                case "WIRES": sprite = "overlay_power"; break;
                case "LIQUIDPIPES": sprite = "overlay_liquidvent"; break;
                case "GASPIPES": sprite = "overlay_gasvent"; break;
                case "SOLIDCONDUITS": sprite = "overlay_conveyor"; break;
                case "LOGIC": sprite = "overlay_logic"; break;
                case "BUILDINGS": building = ManualGeneratorConfig.ID; break;
                case "BACKWALL": building = ExteriorWallConfig.ID; break;
                case "TILES":
                    if (PcHudLayer.ToolInHand is DigTool)
                    {
                        return Def.GetUISprite(SimHashes.SandStone.CreateTag());
                    }
                    building = TileConfig.ID;
                    break;
                case "NATURALBACKWALL": return Def.GetUISprite(SimHashes.Dirt.CreateTag());
                case "UPROOTPLANTS": sprite = "overlay_farming"; break;
                case "DIGPLACER":
                case "DIG": sprite = "icon_action_dig"; break;
                case "CLEANANDCLEAR":
                case "CLEAN": sprite = "icon_action_store"; break;
                case "CONSTRUCTION": sprite = "icon_errand_toggle"; break;
                case "OPERATE": sprite = "icon_errand_operate"; break;
                case "HARVEST_WHEN_READY": sprite = "icon_action_harvest"; break;
                case "DO_NOT_HARVEST": sprite = "icon_action_cancel"; break;
            }
            Sprite found = building != null ? Assets.GetBuildingDef(building)?.GetUISprite() : sprite != null ? Assets.GetSprite(sprite) : null;
            return found != null ? new Tuple<Sprite, Color>(found, Color.white) : null;
        }

        private static void Paint(Choice choice)
        {
            PcTheme t = PcKit.T;
            ToolParameterMenu.ToggleData data = choice.Data;
            choice.Shown = data.state;
            bool off = data.state == ToolParameterMenu.ToggleState.Disabled;
            choice.Button.RestColour = data.IsOn ? PcTheme.A(t.Ink, 0.1f) : Color.clear;
            choice.Button.HoverColour = off ? Color.clear : PcTheme.A(t.Ink, 0.12f);
            choice.Button.Refresh();
            choice.Text.color = off ? t.T3 : data.IsOn ? t.T0 : t.T1;
            choice.Ring.color = off ? PcTheme.A(t.T3, 0.5f) : data.IsOn ? t.T0 : t.T2;
            choice.Tick.SetActive(data.IsOn);
            if (choice.Picture != null)
            {
                Color colour = choice.Picture.color;
                colour.a = off ? 0.35f : 1f;
                choice.Picture.color = colour;
            }
        }
    }
}
