using System.Collections.Generic;
using GravitasToolkit.Core;
using GravitasToolkit.Features.SteamDeck.Hud;
using HarmonyLib;
using UnityEngine;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// X hold: the player's favourite tools (up to six, in the game's order) and All. The centre is the tool last picked
    /// here (Dig until another is). A pick puts the tool in hand as the tool menu does. L1 / R1 step the one tool priority
    /// the game shares between its tools, 1 to 9 then Top Priority.
    /// </summary>
    internal sealed class ToolWheel : WheelMode
    {
        private const float FirstRadius = 166f;
        private const float AllRadius = 190f;
        private const int TopPriority = 10;
        private const int DefaultPriority = 5;

        /// <summary>ToolMenu.ChooseTool is private; it is what the tool menu's own buttons call.</summary>
        private static System.Action<ToolMenu, ToolMenu.ToolInfo> chooseTool;

        private readonly DeckFavouriteList<string> favourites;
        private bool favouriteNote;

        public ToolWheel(global::Action opener, bool tapped)
            : base(opener, "Tools", tapped)
        {
            favourites = new DeckFavouriteList<string>(DeckFavourites.Tools());
            GoTo(0, -1);
        }

        protected override void Fill(int level, int hot)
        {
            List<WheelItem> items = new List<WheelItem>();
            foreach (ToolMenu.ToolInfo tool in DeckOverlays.BasicTools())
            {
                if (level > 0 || favourites.Contains(tool.toolName) || Dimmed(tool.toolName))
                {
                    items.Add(Item(tool, level));
                }
            }
            if (level == 0)
            {
                items.Add(new WheelItem { IsAll = true, Name = DeckText.ALL_TOOLS, Label = DeckText.ALL });
                Show(items, FirstRadius, hot == -2 ? items.Count - 1 : hot);
                return;
            }
            Show(items, AllRadius, hot);
        }

        /// <summary>A favourite taken out while the wheel is open stays in its place, faint.</summary>
        private readonly HashSet<string> dimmed = new HashSet<string>();

        private bool Dimmed(string toolName) => dimmed.Contains(toolName);

        private WheelItem Item(ToolMenu.ToolInfo tool, int level)
        {
            return new WheelItem
            {
                Icon = Assets.GetSprite(tool.icon),
                Name = UiText.Plain(tool.text),
                Favourite = level > 0 && favourites.Contains(tool.toolName),
                Dimmed = level == 0 && Dimmed(tool.toolName),
                Key = tool.toolName == "DigTool" ? global::Action.Dig : tool.toolName == "CancelTool" ? global::Action.ManageResources : global::Action.NumActions,
                Id = tool.toolName,
                Choose = () => Pick(tool),
            };
        }

        private void Pick(ToolMenu.ToolInfo tool)
        {
            ToolMenu.ToolInfo centre = DeckOverlays.LastTool;
            if (ChosenByRelease && centre == tool && tool.toolName != "DigTool")
            {
                DeckNudges.Show(DeckNudges.XCentre, string.Format(DeckText.NUDGE_X_CENTRE, UiText.Plain(tool.text)));
            }
            Choose(tool);
            DeckOverlays.SetLastTool(tool);
        }

        private static void Choose(ToolMenu.ToolInfo tool)
        {
            if (chooseTool == null)
            {
                chooseTool = AccessTools.MethodDelegate<System.Action<ToolMenu, ToolMenu.ToolInfo>>(AccessTools.Method(typeof(ToolMenu), "ChooseTool"));
            }
            chooseTool(ToolMenu.Instance, tool);
        }

        protected override void Centre()
        {
            ToolMenu.ToolInfo tool = DeckOverlays.LastTool;
            if (tool != null)
            {
                Choose(tool);
            }
        }

        /// <summary>Tools that never use the priority show none.</summary>
        private static bool UsesPriority(string toolName)
        {
            return toolName != "CancelTool" && toolName != "DisinfectTool" && toolName != "DisconnectTool";
        }

        protected override WheelHub Hub(WheelItem aimed)
        {
            WheelHub hub = new WheelHub
            {
                Crumb = Level > 0 ? string.Format(DeckText.CRUMB, (string)DeckText.HOLD_TOOLS, (string)DeckText.ALL) : (string)DeckText.HOLD_TOOLS,
            };
            global::Action[] priorityKeys = { global::Action.ZoomOut, global::Action.ZoomIn };
            if (aimed == null)
            {
                ToolMenu.ToolInfo centre = DeckOverlays.LastTool;
                hub.Icon = centre != null ? Assets.GetSprite(centre.icon) : null;
                hub.Big = centre != null ? UiText.Plain(centre.text) : string.Empty;
                hub.Sub = PriorityText();
                hub.SubKeys = priorityKeys;
                return hub;
            }
            if (aimed.IsAll)
            {
                hub.Big = DeckText.ALL_TOOLS;
                hub.Sub = DeckOverlays.BasicTools().Count.ToString();
                return hub;
            }
            hub.Big = aimed.Name;
            string toolName = (string)aimed.Id;
            if (favouriteNote)
            {
                hub.Sub = string.Format(favourites.Contains(toolName) ? DeckText.FAVOURITE_COUNT : DeckText.FAVOURITES_COUNT, favourites.Count, DeckFavourites.Max);
                hub.SubKeys = new[] { global::Action.BuildingCancel };
            }
            else if (UsesPriority(toolName))
            {
                hub.Sub = PriorityText();
                hub.SubKeys = priorityKeys;
            }
            return hub;
        }

        protected override void ToggleFavourite(WheelItem item)
        {
            string toolName = (string)item.Id;
            if (!favourites.Toggle(toolName, Level == 0))
            {
                View.Shake(View.Hot);
                DeckWheels.PlaySound("Negative");
                favouriteNote = true;
                RefreshHub();
                View.WarnSub();
                return;
            }
            if (Level == 0)
            {
                if (favourites.Contains(toolName))
                {
                    dimmed.Remove(toolName);
                }
                else
                {
                    dimmed.Add(toolName);
                }
                item.Dimmed = dimmed.Contains(toolName);
            }
            else
            {
                item.Favourite = favourites.Contains(toolName);
            }
            favouriteNote = true;
            DeckWheels.PlaySound("HUD_Click");
            RefreshHub();
        }

        // ---- Priority ----

        /// <summary>The tools' priority: 1 to 9, or 10 for Top Priority.</summary>
        private static int Priority()
        {
            PrioritySetting setting = ToolMenu.Instance.PriorityScreen.GetLastSelectedPriority();
            if (setting.priority_class == PriorityScreen.PriorityClass.topPriority)
            {
                return TopPriority;
            }
            return setting.priority_class == PriorityScreen.PriorityClass.basic && setting.priority_value >= 1 ? setting.priority_value : DefaultPriority;
        }

        private static string PriorityText()
        {
            int value = Priority();
            return value == TopPriority ? (string)DeckText.TOP_PRIORITY : string.Format(DeckText.PRIORITY, value);
        }

        protected override void Alt(bool up)
        {
            int value = Priority() + (up ? 1 : -1);
            if (value < 1 || value > TopPriority)
            {
                AtEnd();
                return;
            }
            PrioritySetting setting = value == TopPriority
                ? new PrioritySetting(PriorityScreen.PriorityClass.topPriority, 1)
                : new PrioritySetting(PriorityScreen.PriorityClass.basic, value);
            ToolMenu.Instance.PriorityScreen.SetScreenPriority(setting, play_sound: true);
            if (value == 1 || value == TopPriority)
            {
                AtEnd();
            }
        }

        protected override void Closed()
        {
            if (favourites.Changed)
            {
                // The ring shows the game's order; the stored list keeps the player's.
                DeckFavourites.SetTools(favourites.Ids);
                DeckFavourites.Save();
            }
        }
    }
}
