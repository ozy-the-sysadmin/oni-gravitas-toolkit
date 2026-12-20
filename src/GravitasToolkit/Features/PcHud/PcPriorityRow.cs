using System;
using OniKit.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Above the tools block, right-aligned: the priority of the errands the tool in hand makes (mock sf.js prioPanel,
    /// variant A): "PRIORITY", then 1-9 and the top-priority "!!" in one row, the chosen one lit. Shown while the game
    /// shows its own priority screen for a tool (the tools that make prioritised errands open it; Cancel, Disinfect and
    /// Disconnect do not) and no building is in hand. A click sets the game's priority screen as its own buttons do, so
    /// the tool reads the same value. Publishes <see cref="PcLayout.RightStackTop"/>.
    /// Replaces: the tool menu's priority screen (shrunk; it keeps working).
    /// </summary>
    internal sealed class PcPriorityRow : PcPart
    {
        private const float RefreshSeconds = 0.1f;
        private const float Height = 64f;
        private const float NumbersLeft = 96f;
        private const float CellPitch = 40f;
        private const float CellSize = 36f;
        private const float TopWidth = 42f;
        private const float PanelWidth = 10f + 9f * CellPitch + 46f + 12f + NumbersLeft;

        private RectTransform panel;
        private readonly PcPriorityCell[] cells = new PcPriorityCell[10];
        private float nextRefresh;
        private bool shown;
        private PrioritySetting shownPriority;
        // The game's tool filter ("Tool Filter", under the tool menu) as the game placed it.
        private Transform movedFilter;
        private Vector3 filterPosition;
        private Vector3 filterScale;

        public override string Name => "PriorityRow";

        public override void HideGameParts(Action<Component> hide)
        {
            if (ToolMenu.Instance != null && ToolMenu.Instance.PriorityScreen != null)
            {
                hide(ToolMenu.Instance.PriorityScreen);
            }
        }

        public override void Build(RectTransform root)
        {
            float y = PcLayout.BarTop - PcLayout.Gap - Height;
            panel = PcKit.Panel(root, "PriorityRow", PcLayout.Right - PanelWidth, y, PanelWidth, Height);
            PcKit.Label(panel, "Label", PcToolsText.PriorityLabel.ToString(), 14f, 25f, NumbersLeft - 18f, 14f, 13.5f, PcKit.T.T3, true);
            for (int i = 0; i < 9; i++)
            {
                cells[i] = Cell(new PrioritySetting(PriorityScreen.PriorityClass.basic, i + 1), (i + 1).ToString(),
                    NumbersLeft + i * CellPitch, CellSize, string.Format(STRINGS.UI.PRIORITYSCREEN.BASIC, i + 1), false);
            }
            cells[9] = Cell(new PrioritySetting(PriorityScreen.PriorityClass.topPriority, 1), PcToolsText.TopPriorityMark,
                NumbersLeft + 9 * CellPitch, TopWidth, STRINGS.UI.PRIORITYSCREEN.TOP_PRIORITY, true);
            shown = true;
            PcLayout.RightStackTop = y;
            PcLayout.RightStackLeft = PcLayout.Right - PanelWidth;
            shownPriority = new PrioritySetting(PriorityScreen.PriorityClass.idle, -1);
            nextRefresh = 0f;
            Refresh();
        }

        private PcPriorityCell Cell(PrioritySetting priority, string text, float x, float w, string tooltip, bool top)
        {
            PcTheme t = PcKit.T;
            RectTransform rt = PcKit.Rect(panel, "Priority" + text, x, 14f, w, CellSize);
            PcPriorityCell cell = rt.gameObject.AddComponent<PcPriorityCell>();
            cell.Back = UiKit.Image(rt, Color.clear, PcShapes.Fill(7f, 0f), true);
            if (top)
            {
                cell.Ring = UiKit.Image(UiKit.Fill(rt, "Ring"), PcTheme.A(t.Danger, 0.5f), PcShapes.Outline(7f, 0f, 1f));
            }
            cell.Text = PcKit.Label(rt, "Text", text, 0f, 0f, w, CellSize, 17f, top ? t.DangerText : t.T2, true, false, TextAlignmentOptions.Center);
            cell.Priority = priority;
            cell.Top = top;
            PcKit.Tip(rt.gameObject, tooltip);
            cell.Refresh();
            return cell;
        }

        /// <summary>The game's priority screen is up for the tool in hand.</summary>
        private static bool Wanted()
        {
            ToolMenu menu = ToolMenu.Instance;
            if (menu == null || menu.PriorityScreen == null || !menu.PriorityScreen.gameObject.activeSelf || PcHudLayer.BuildingInHand)
            {
                return false;
            }
            InterfaceTool tool = PcHudLayer.ToolInHand;
            return tool != null && !(tool is CancelTool);
        }

        public override void Tick()
        {
            if (panel == null || Time.unscaledTime < nextRefresh)
            {
                return;
            }
            nextRefresh = Time.unscaledTime + RefreshSeconds;
            Refresh();
            PlaceFilter();
        }

        /// <summary>
        /// Keeps the game's tool filter (bottom-right pivot) 12 units above the right stack: over the priority row when it
        /// shows, else over the tools block. Where the game put it, it covers the priority row.
        /// </summary>
        private void PlaceFilter()
        {
            RectTransform root = PcHudLayer.Root;
            ToolParameterMenu filter = ToolMenu.Instance != null ? ToolMenu.Instance.toolParameterMenu : null;
            if (root == null || filter == null || !filter.gameObject.activeInHierarchy)
            {
                return;
            }
            Transform rt = filter.transform;
            if (movedFilter != rt)
            {
                RestoreFilter();
                movedFilter = rt;
                filterPosition = rt.localPosition;
                filterScale = rt.localScale;
            }
            Vector3 scale = filterScale * PcLayout.GameShrink;
            if (rt.localScale != scale)
            {
                rt.localScale = scale;
            }
            Vector3 target = root.TransformPoint(new Vector3(root.rect.xMin + PcLayout.Right, root.rect.yMax - (PcLayout.RightStackTop - PcLayout.Gap), 0f));
            if ((rt.position - target).sqrMagnitude > 0.01f)
            {
                rt.position = target;
            }
        }

        private void RestoreFilter()
        {
            if (movedFilter != null)
            {
                movedFilter.localPosition = filterPosition;
                movedFilter.localScale = filterScale;
            }
            movedFilter = null;
        }

        private void Refresh()
        {
            bool want = Wanted();
            if (want != shown)
            {
                shown = want;
                panel.gameObject.SetActive(want);
                PcLayout.RightStackTop = want ? PcLayout.BarTop - PcLayout.Gap - Height : PcLayout.BarTop;
                PcLayout.RightStackLeft = want ? PcLayout.Right - PanelWidth : PcLayout.Right;
            }
            if (!want)
            {
                return;
            }
            PrioritySetting priority = ToolMenu.Instance.PriorityScreen.GetLastSelectedPriority();
            if (priority == shownPriority)
            {
                return;
            }
            shownPriority = priority;
            foreach (PcPriorityCell cell in cells)
            {
                cell.On = cell.Priority == priority;
            }
        }

        public override void Forget()
        {
            RestoreFilter();
            PcLayout.RightStackTop = PcLayout.BarTop;
            PcLayout.RightStackLeft = PcLayout.Right;
            panel = null;
            Array.Clear(cells, 0, cells.Length);
        }
    }

    /// <summary>
    /// One priority cell (mock .pr span): faint at rest, lit as a light chip with dark text when chosen; the top
    /// priority cell is tinted with the theme's danger colour. A click sets the game's priority screen.
    /// </summary>
    internal sealed class PcPriorityCell : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public Image Back;
        public Image Ring;
        public LocText Text;
        public PrioritySetting Priority;
        public bool Top;
        private bool on;
        private bool hover;

        public bool On
        {
            get => on;
            set
            {
                if (on != value)
                {
                    on = value;
                    Refresh();
                }
            }
        }

        public void Refresh()
        {
            PcTheme t = PcKit.T;
            if (Top)
            {
                Back.color = PcTheme.A(t.Danger, on ? 0.5f : hover ? 0.32f : 0.22f);
                Text.color = on ? t.OnDanger : t.DangerText;
                return;
            }
            Back.color = on ? t.T1 : PcTheme.A(t.Ink, hover ? 0.12f : 0.05f);
            Text.color = on ? t.OnLight : hover ? t.T1 : t.T2;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            hover = true;
            Refresh();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hover = false;
            Refresh();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
            {
                return;
            }
            try
            {
                ToolMenu menu = ToolMenu.Instance;
                if (menu != null && menu.PriorityScreen != null)
                {
                    menu.PriorityScreen.SetScreenPriority(Priority);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PcHud.Priority", e);
            }
        }
    }
}
