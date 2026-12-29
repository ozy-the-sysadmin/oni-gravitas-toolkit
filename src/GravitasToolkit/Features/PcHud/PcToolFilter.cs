using System.Collections.Generic;
using GravitasToolkit.Features.RandomLooks;
using OniKit.Ui;
using TMPro;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Over the priority row: what the tool in hand works on, the game's tool filter as buttons in its order. One is lit
    /// where the game allows one, a tick box each where it allows several (Dig). A click is the game's own, so the tool
    /// reads the same filter. The Randomise Looks tool has its Undo here too. Part of <see cref="PcPriorityRow"/>.
    /// </summary>
    internal sealed class PcToolFilter
    {
        private const float ChipHeight = 32f, Pitch = 38f, Gap = 6f, Pad = 10f, Box = 16f;

        private sealed class Choice
        {
            public ToolParameterMenu.ToggleData Data;
            public PcButton Button;
            public LocText Text;
            public GameObject Tick;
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
            panel = PcKit.Panel(root, "ToolFilter", PcLayout.Right - PcPriorityRow.PanelWidth, 0f, PcPriorityRow.PanelWidth, 0f);
            PcKit.Label(panel, "Label", PcToolsText.FilterLabel, 14f, 12f, PcPriorityRow.NumbersLeft - 18f, ChipHeight, 13.5f, t.T3, true);
            float x = PcPriorityRow.NumbersLeft, y = 12f;
            foreach (ToolParameterMenu.ToggleData data in built)
            {
                string key = "STRINGS.UI.TOOLS.FILTERLAYERS." + data.name, layer = data.name;
                Choice choice = new Choice { Data = data };
                choice.Button = Chip(UiText.Plain(Strings.Get(key + ".NAME")), Strings.TryGet(key + ".TOOLTIP", out StringEntry tip) ? tip.String : null, data.isToggleInclusive ? Box + 7f : 0f, ref x, ref y, out choice.Text,
                    () => Menu.TryClickToggle(layer));
                if (data.isToggleInclusive)
                {
                    RectTransform box = PcKit.Rect(choice.Button.transform, "Box", Pad, (ChipHeight - Box) / 2f, Box, Box);
                    UiKit.Image(box, t.T2, PcShapes.Outline(4f, 0f, 1.5f));
                    choice.Tick = PcKit.Icon(box, "Tick", UiGlyphs.Check, 2f, 2f, Box - 4f, Box - 4f, t.T0).gameObject;
                }
                Paint(choice);
                choices.Add(choice);
            }
            if (undo != null)
            {
                Chip(undo, RandomLooksFeature.UndoTooltip, 0f, ref x, ref y, out LocText text, RandomLooksFeature.OnUndo);
                text.color = t.T1;
            }
            height = y + ChipHeight + 12f;
            panel.sizeDelta = new Vector2(PcPriorityRow.PanelWidth, height);
            panel.anchoredPosition = new Vector2(panel.anchoredPosition.x, -(bottom - PcLayout.Gap - height));
        }

        private PcButton Chip(string name, string tip, float before, ref float x, ref float y, out LocText text, System.Action click)
        {
            float right = PcPriorityRow.PanelWidth - 12f;
            PcButton button = PcKit.Button(panel, "Filter " + name, x, y, 100f, ChipHeight, null, 0f, null, tip, () =>
            {
                click();
                Refresh(bottom);
            });
            text = PcKit.Label(button.transform, "Name", name, Pad + before, 0f, 80f, ChipHeight, 15f, PcKit.T.T1, true, false, TextAlignmentOptions.Left);
            float room = right - PcPriorityRow.NumbersLeft, wide = Mathf.Min(room, 2f * Pad + before + Mathf.Ceil(PcKit.Width(text, name)) + 1f);
            if (x + wide > right)
            {
                x = PcPriorityRow.NumbersLeft;
                y += Pitch;
            }
            RectTransform rt = (RectTransform)button.transform;
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(wide, ChipHeight);
            text.rectTransform.sizeDelta = new Vector2(wide - 2f * Pad - before + 2f, ChipHeight);
            x += wide + Gap;
            button.Plain = true;
            button.RestColour = PcTheme.A(PcKit.T.Ink, 0.05f);
            button.HoverColour = PcTheme.A(PcKit.T.Ink, 0.12f);
            button.Refresh();
            return button;
        }

        private static void Paint(Choice choice)
        {
            PcTheme t = PcKit.T;
            ToolParameterMenu.ToggleData data = choice.Data;
            choice.Shown = data.state;
            bool off = data.state == ToolParameterMenu.ToggleState.Disabled, lit = data.IsOn && !data.isToggleInclusive;
            choice.Button.RestColour = lit ? t.T1 : PcTheme.A(t.Ink, off ? 0.02f : 0.05f);
            choice.Button.HoverColour = lit ? t.T1 : PcTheme.A(t.Ink, off ? 0.02f : 0.12f);
            choice.Button.Refresh();
            choice.Text.color = lit ? t.OnLight : off ? t.T3 : data.isToggleInclusive && !data.IsOn ? t.T2 : t.T1;
            if (choice.Tick != null)
            {
                choice.Tick.SetActive(data.IsOn);
            }
        }
    }
}
