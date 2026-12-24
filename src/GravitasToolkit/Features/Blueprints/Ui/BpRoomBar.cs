using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;
using UnityEngine.UI;
using T = GravitasToolkit.Features.Blueprints.Ui.BlueprintsUiText;

namespace GravitasToolkit.Features.Blueprints.Ui
{
    /// <summary>
    /// The edit room's own bar, top left where the colony's clock was: the blueprint's name, the tools the game has no
    /// button for here, the layers they take, and the way out.
    /// </summary>
    internal static class BpRoomBar
    {
        private const float Width = 560f;
        private const float TitleH = 26f;
        private const float RowH = 32f;
        private const float NoteH = 22f;
        private const float Pad = 6f;
        private const float Gap = 4f;
        private const float ButtonH = 26f;

        private static BpEditRoom room;
        private static RectTransform bar;
        private static UiButton move;
        private static UiButton remove;
        private static UiButton cut;
        private static UiButton undo;
        private static UiButton copy;
        private static UiButton save;
        private static UiButton all;
        private static readonly List<UiButton> layers = new List<UiButton>();
        private static RectTransform noteRow;
        private static LocText note;
        private static string message;
        private static bool discardAsked;
        private static int toolChanged = -1;

        public static void Show(BpEditRoom opened)
        {
            room = opened;
            message = room.UnknownParts > 0 ? string.Format(T.RoomUnknownFormat, room.UnknownParts) : null;
            discardAsked = false;
            Build();
            toolChanged = Game.Instance.Subscribe((int)GameHashes.ActiveToolChanged, data => Refresh());
            Refresh();
        }

        public static void Hide()
        {
            if (toolChanged >= 0 && Game.Instance != null)
            {
                Game.Instance.Unsubscribe(toolChanged);
            }
            if (bar != null)
            {
                Object.Destroy(bar.gameObject);
            }
            Forget();
        }

        public static void Forget()
        {
            toolChanged = -1;
            bar = null;
            room = null;
            copy = null;
            layers.Clear();
        }

        private static void Build()
        {
            bar = UiKit.Rect(BpHost.Root, "BlueprintsRoom");
            UiKit.Panel(bar, Color.black, true);
            RectTransform inner = UiKit.Fill(bar, "Inner", 2f, 2f, 2f, 2f);
            UiKit.Panel(inner, UiPalette.Win, true);
            float width = Width - 4f;

            RectTransform title = UiKit.Rect(inner, "Title");
            UiKit.Place(title, 0f, 0f, width, TitleH);
            UiKit.Image(title, UiPalette.Pink, null, true);
            UiKit.Icon(title, "Icon", BpIcons.Blueprint, Color.white, 7f, 5f, 16f);
            LocText name = UiKit.Text(title, "Name", room.Title.ToUpperInvariant(), UiText.Head(15, UiPalette.Text, true));
            UiKit.Stretch(name.rectTransform, 29f, 0f, 8f, 0f);

            float y = TitleH + 3f;
            float x = Pad;
            move = Tool(inner, "Move", T.RoomMove, BpRoomTool.Icon(BpRoomToolMode.Move), ref x, y, () => Pick(BpRoomToolMode.Move), T.RoomMoveTooltip);
            remove = Tool(inner, "Remove", T.RoomRemove, BpRoomTool.Icon(BpRoomToolMode.Remove), ref x, y, () => Pick(BpRoomToolMode.Remove), T.RoomRemoveTooltip);
            cut = Tool(inner, "Cut", STRINGS.UI.StripLinkFormatting(STRINGS.UI.TOOLS.DISCONNECT.NAME), UiArt.Named("icon_action_disconnect"), ref x, y, PickCut, T.RoomCutTooltip);
            undo = UiButton.Create(inner, "Undo", null, UiGlyphs.Undo, x, y, 30f, ButtonH, () => BpHost.Guard("RoomUndo", room.Undo), T.UndoKeyTooltip, UiButtonKind.Blue, 12);

            y += RowH;
            UiKit.Rule(inner, "Rule", 0f, y - 2f, width, 1f, BpColors.Line);
            y += 1f;
            x = Pad;
            all = UiButton.Create(inner, "All", T.All, null, x, y, 36f, ButtonH, () => Layers(BpRoomTool.AllLayers), T.RoomLayers + ": " + T.All, UiButtonKind.Blue, 13);
            x += 36f + Gap;
            foreach (BlueprintLayer layer in BlueprintLayers.BuildOrder)
            {
                BlueprintLayer picked = layer;
                layers.Add(UiButton.Create(inner, "Layer", null, BpIcons.Layer(layer), x, y, 28f, ButtonH, () => Layers(() => BpRoomTool.ToggleLayer(picked)),
                    string.Format(T.RoomLayerTooltipFormat, BlueprintLayers.DisplayName(layer)), UiButtonKind.Blue, 12));
                x += 28f + 3f;
            }

            x = width - Pad;
            save = Action(inner, "Save", T.Save, ref x, y, () => Finish(BpHost.SaveRoom), UiButtonKind.Pink);
            if (BpHost.Viewer != null && BpHost.Viewer.Entry != null)
            {
                copy = Action(inner, "Copy", T.SaveAsCopy, ref x, y, () => Finish(BpHost.SaveRoomCopy), UiButtonKind.Blue);
            }
            Action(inner, "Cancel", T.Cancel, ref x, y, Cancel, UiButtonKind.Blue);

            noteRow = UiKit.Rect(inner, "Note");
            UiKit.Place(noteRow, 0f, y + RowH - 2f, width, NoteH);
            UiKit.Image(noteRow, BpColors.WarnBar);
            note = UiKit.Text(noteRow, "Text", string.Empty, UiText.Body(12, BpColors.WarnBarText));
            UiKit.Stretch(note.rectTransform, 8f, 0f, 8f, 0f);
        }

        private static UiButton Tool(RectTransform parent, string name, string label, Sprite icon, ref float x, float y, System.Action click, string tip)
        {
            float w = Mathf.Min(UiButton.WidthFor(label, 13, 60f, true), 112f);
            UiButton button = UiButton.Create(parent, name, label, icon, x, y, w, ButtonH, click, tip, UiButtonKind.Blue, 13);
            x += w + Gap;
            return button;
        }

        /// <summary>A button laid out from the right.</summary>
        private static UiButton Action(RectTransform parent, string name, string label, ref float x, float y, System.Action click, UiButtonKind kind)
        {
            float w = Mathf.Min(UiButton.WidthFor(label, 13, 56f), 110f);
            x -= w;
            UiButton button = UiButton.Create(parent, name, label, null, x, y, w, ButtonH, click, null, kind, 13);
            x -= Gap;
            return button;
        }

        public static void Refresh()
        {
            if (bar == null || room == null)
            {
                return;
            }
            bool boxTool = BpRoomTool.IsActive || BlueprintPlacer.Instance.IsPlacing;
            move.On = boxTool && BpRoomTool.Does == BpRoomToolMode.Move;
            remove.On = boxTool && BpRoomTool.Does == BpRoomToolMode.Remove;
            cut.On = PlayerController.Instance.ActiveTool is DisconnectTool;
            undo.Disabled = !room.CanUndo;
            save.Disabled = room.Empty || (BpHost.Viewer != null && BpHost.Viewer.Entry != null && !room.CanUndo);
            if (copy != null)
            {
                copy.Disabled = room.Empty;
            }
            all.On = BpRoomTool.Layers == BlueprintLayers.All;
            for (int i = 0; i < layers.Count; i++)
            {
                layers[i].On = !all.On && BlueprintLayers.Contains(BpRoomTool.Layers, BlueprintLayers.BuildOrder[i]);
            }
            string text = discardAsked ? (string)T.RoomDiscard : message;
            noteRow.gameObject.SetActive(text != null);
            UiKit.SetText(note, text ?? string.Empty);
            UiKit.Place(bar, 8f, 8f, Width, 4f + TitleH + 2f * RowH + 2f + (text != null ? NoteH : 0f));
        }

        private static void Pick(BpRoomToolMode mode)
        {
            Clear();
            if (BpRoomTool.IsActive && BpRoomTool.Does == mode)
            {
                SelectTool.Instance.Activate();
            }
            else if (!room.Working || BlueprintPlacer.Instance.IsPlacing)
            {
                BpRoomTool.Activate(mode);
            }
        }

        private static void PickCut()
        {
            Clear();
            if (PlayerController.Instance.ActiveTool is DisconnectTool)
            {
                SelectTool.Instance.Activate();
            }
            else
            {
                PlayerController.Instance.ActivateTool(DisconnectTool.Instance);
            }
        }

        private static void Layers(System.Action change)
        {
            Clear();
            change();
            Refresh();
        }

        private static void Clear()
        {
            message = null;
            discardAsked = false;
            Refresh();
        }

        /// <summary>One line under the bar, until the next click on it.</summary>
        public static void Say(string text)
        {
            message = text;
            discardAsked = false;
            Refresh();
        }

        private static void Finish(System.Action<BpEditRoom> how)
        {
            if (room.Working || BpHost.DialogOpen)
            {
                return;
            }
            Clear();
            BpHost.Guard("RoomSave", () => how(room));
        }

        /// <summary>Asks once when something would be lost.</summary>
        private static void Cancel()
        {
            if (BpHost.DialogOpen)
            {
                return;
            }
            if (room.CanUndo && !discardAsked)
            {
                discardAsked = true;
                Refresh();
                return;
            }
            room.Leave();
        }

        /// <summary>Escape with no tool, selection or overlay left to close.</summary>
        public static void Escape()
        {
            if (room != null)
            {
                Cancel();
            }
        }
    }
}
