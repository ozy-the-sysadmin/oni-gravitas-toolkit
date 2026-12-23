using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Mirrors of the game's own widgets: a button of ours that presses the game's (so the game's logic, sounds and
    /// other mods' patches run), a tooltip of ours that shows the game's (rebuilt when shown), and the game's sprite of a
    /// widget. This is how parts show what other mods add to the game's rows without knowing them.
    /// </summary>
    internal static class PcMirror
    {
        private static PointerEventData pointer;

        /// <summary>Presses the game's widget as a left click would: pointer down, up, click (KButton, MultiToggle, KToggle...).</summary>
        public static void Press(GameObject target)
        {
            if (target == null || UnityEngine.EventSystems.EventSystem.current == null)
            {
                return;
            }
            if (pointer == null || pointer.GetType() != typeof(PointerEventData))
            {
                pointer = new PointerEventData(UnityEngine.EventSystems.EventSystem.current);
            }
            pointer.Reset();
            pointer.button = PointerEventData.InputButton.Left;
            pointer.clickCount = 1;
            pointer.eligibleForClick = true;
            pointer.pointerPress = target;
            pointer.rawPointerPress = target;
            pointer.pressPosition = pointer.position = KInputManager.GetMousePos();
            ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerClickHandler);
        }

        /// <summary>
        /// Gives <paramref name="ours"/> a tooltip that shows the game widget's tooltip, as the game builds it;
        /// <paramref name="update"/> brings the game's up to date first, for one the game leaves stale.
        /// </summary>
        public static ToolTip Tip(GameObject ours, ToolTip game, System.Action update = null)
        {
            if (ours == null || game == null)
            {
                return null;
            }
            ToolTip tip = ours.GetComponent<ToolTip>() ?? ours.AddComponent<ToolTip>();
            tip.OnToolTip = null;
            tip.OnComplexToolTip = () =>
            {
                update?.Invoke();
                return Copy(game);
            };
            tip.toolTipPosition = ToolTip.TooltipPosition.BottomCenter;
            tip.refreshWhileHovering = true;
            return tip;
        }

        private static List<Tuple<string, TextStyleSetting>> Copy(ToolTip game)
        {
            List<Tuple<string, TextStyleSetting>> lines = new List<Tuple<string, TextStyleSetting>>();
            if (game == null)
            {
                return lines;
            }
            if (game.OnToolTip != null || game.OnComplexToolTip != null)
            {
                game.RebuildDynamicTooltip();
            }
            for (int i = 0; i < game.multiStringCount; i++)
            {
                lines.Add(new Tuple<string, TextStyleSetting>(game.GetMultiString(i), game.GetStyleSetting(i)));
            }
            return lines;
        }

        /// <summary>
        /// The picture of a game widget: its child named "FG", "Icon" or "Image" if it has one, else the first image
        /// with a sprite that is not a button back.
        /// </summary>
        public static Sprite SpriteOf(Transform widget)
        {
            if (widget == null)
            {
                return null;
            }
            foreach (string name in IconNames)
            {
                Transform child = widget.Find(name);
                if (child != null && child.TryGetComponent(out Image image) && image.sprite != null)
                {
                    return image.sprite;
                }
            }
            foreach (Image image in widget.GetComponentsInChildren<Image>(true))
            {
                if (image.sprite != null && image.transform != widget && !IsBack(image.sprite.name))
                {
                    return image.sprite;
                }
            }
            return null;
        }

        private static readonly string[] IconNames = { "FG", "Icon", "Image", "icon" };

        private static bool IsBack(string sprite)
        {
            return sprite.StartsWith("web_", System.StringComparison.Ordinal) || sprite.StartsWith("skin_", System.StringComparison.Ordinal)
                || sprite.StartsWith("ui_buildmenu", System.StringComparison.Ordinal) || sprite == "white" || sprite == "iconWarning";
        }
    }
}
