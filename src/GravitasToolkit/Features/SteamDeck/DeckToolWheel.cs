using System.Collections.Generic;
using GravitasToolkit.Core;
using GravitasToolkit.Features.SteamDeck.Hud;
using UnityEngine;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// X hold: the player's favourite tools (as many as marked, in the game's order) and All. The centre is the tool last picked
    /// here (Dig until another is). A pick puts the tool in hand as the tool menu does. L1 / R1 step the one tool priority
    /// the game shares between its tools, 1 to 9 then Top Priority. Both rings end with Blueprints when that feature is on
    /// (its button sits in the game's tool row, which the Deck interface hides), the Sandbox switch when the colony
    /// allows sandbox, and the Debug switch when the game runs with debug enabled: the game's own buttons for them are in
    /// the top-left row the Deck interface hides, and Debug has no button but Backspace.
    /// </summary>
    internal sealed class ToolWheel : WheelMode
    {
        private const float FirstRadius = 166f;
        private const float AllRadius = 190f;
        private const int TopPriority = 10;
        private const int DefaultPriority = 5;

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
            AddSwitches(items);
            if (level == 0)
            {
                items.Add(new WheelItem { IsAll = true, Name = DeckText.ALL_TOOLS, Label = DeckText.ALL });
                Show(items, FirstRadius, hot == -2 ? items.Count - 1 : hot);
                return;
            }
            Show(items, AllRadius, hot);
        }

        // ---- Sandbox and Debug switches ----

        private const string SandboxId = "switch:sandbox";
        private const string DebugId = "switch:debug";
        private const string BlueprintsId = "switch:blueprints";

        /// <summary>A slot after the tools: never a favourite, no priority.</summary>
        private static bool IsSwitch(object id) => (string)id == SandboxId || (string)id == DebugId || (string)id == BlueprintsId;

        private static void AddSwitches(List<WheelItem> items)
        {
            if (Features.Blueprints.BlueprintsFeature.IsActive)
            {
                items.Add(new WheelItem
                {
                    Icon = Features.Blueprints.Ui.BpIcons.Blueprint,
                    Name = Features.Blueprints.Ui.BlueprintsUiText.ButtonName,
                    Id = BlueprintsId,
                    Choose = Features.Blueprints.Ui.BpHost.ToolbarClicked,
                });
            }
            if (SaveGame.Instance != null && SaveGame.Instance.sandboxEnabled)
            {
                items.Add(new WheelItem
                {
                    Icon = SandboxSprite(),
                    Name = DeckText.SANDBOX_MODE,
                    Sub = Game.Instance.SandboxModeActive ? DeckText.SWITCH_ON : DeckText.SWITCH_OFF,
                    Id = SandboxId,
                    Choose = ToggleSandbox,
                });
            }
            if (DebugHandler.enabled)
            {
                items.Add(new WheelItem
                {
                    Icon = DebugSprite,
                    Name = DeckText.DEBUG_MODE,
                    Sub = DebugOn ? DeckText.SWITCH_ON : DeckText.SWITCH_OFF,
                    Id = DebugId,
                    Choose = ToggleDebug,
                });
            }
        }

        /// <summary>The game's sandbox button's picture (not among the named sprites).</summary>
        private static Sprite SandboxSprite()
        {
            TopLeftControlScreen top = TopLeftControlScreen.Instance;
            if (top != null && top.sandboxToggle != null)
            {
                foreach (UnityEngine.UI.Image image in top.sandboxToggle.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                {
                    if (image.name == "FG" && image.sprite != null)
                    {
                        return image.sprite;
                    }
                }
            }
            return null;
        }

        private static Sprite DebugSprite => UiGlyphs.Make("DeckDebug", p =>
        {
            p.Disc(8f, 9.5f, 4f);
            p.Disc(8f, 4.2f, 2.2f);
            p.Line(4f, 7f, 1.5f, 5f, 1.4f);
            p.Line(12f, 7f, 14.5f, 5f, 1.4f);
            p.Line(3.8f, 10f, 1f, 10f, 1.4f);
            p.Line(12.2f, 10f, 15f, 10f, 1.4f);
            p.Line(4.5f, 12.5f, 2f, 15f, 1.4f);
            p.Line(11.5f, 12.5f, 14f, 15f, 1.4f);
        }, 48);

        /// <summary>The game's debug mode is on while its paint screen shows (Backspace shows or hides both).</summary>
        private static bool DebugOn => DebugPaintElementScreen.Instance != null && DebugPaintElementScreen.Instance.gameObject.activeSelf;

        /// <summary>As the game's sandbox button.</summary>
        private static void ToggleSandbox()
        {
            Game.Instance.SandboxModeActive = !Game.Instance.SandboxModeActive;
            KMonoBehaviour.PlaySound(GlobalAssets.GetSound(Game.Instance.SandboxModeActive ? "SandboxTool_Toggle_On" : "SandboxTool_Toggle_Off"));
            TopLeftControlScreen.Instance?.UpdateSandboxToggleState();
        }

        /// <summary>As the game's Backspace (DebugHandler, Action.DebugToggle), which a controller cannot press.</summary>
        private static void ToggleDebug()
        {
            if (Game.Instance != null)
            {
                SaveGame.Instance.worldGenSpawner.SpawnEverything();
            }
            InterfaceTool.ToggleConfig(global::Action.DebugToggle);
            if (DebugPaintElementScreen.Instance == null)
            {
                return;
            }
            bool wasOn = DebugPaintElementScreen.Instance.gameObject.activeSelf;
            DebugPaintElementScreen.Instance.gameObject.SetActive(!wasOn);
            if (DebugElementMenu.Instance != null && DebugElementMenu.Instance.root.activeSelf)
            {
                DebugElementMenu.Instance.root.SetActive(false);
            }
            DebugBaseTemplateButton.Instance.gameObject.SetActive(!wasOn);
            PropertyTextures.FogOfWarScale = wasOn ? 0 : 1;
            CameraController.Instance?.EnableFreeCamera(!wasOn);
            DebugHandler.RevealFogOfWar = !DebugHandler.RevealFogOfWar;
            Game.Instance.Trigger((int)GameHashes.ClusterFogOfWarRevealed);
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
                Id = tool.toolName,
                Choose = () => Pick(tool),
            };
        }

        private void Pick(ToolMenu.ToolInfo tool)
        {
            ToolMenu.ToolInfo centre = DeckOverlays.LastTool;
            if (OpenedByHold && centre == tool && tool.toolName != "DigTool")
            {
                DeckNudges.Show(DeckNudges.XCentre, string.Format(DeckText.NUDGE_X_CENTRE, UiText.Plain(tool.text)));
            }
            Choose(tool);
            DeckOverlays.SetLastTool(tool);
        }

        private static void Choose(ToolMenu.ToolInfo tool)
        {
            ToolMenu.Instance.ChooseTool(tool);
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
            if (IsSwitch(aimed.Id))
            {
                hub.Sub = aimed.Sub;
                return hub;
            }
            string toolName = (string)aimed.Id;
            if (favouriteNote)
            {
                hub.Sub = string.Format(favourites.Contains(toolName) ? DeckText.FAVOURITE_COUNT : DeckText.FAVOURITES_COUNT, favourites.Count);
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
            if (IsSwitch(item.Id))
            {
                return;
            }
            string toolName = (string)item.Id;
            favourites.Toggle(toolName, Level == 0);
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
