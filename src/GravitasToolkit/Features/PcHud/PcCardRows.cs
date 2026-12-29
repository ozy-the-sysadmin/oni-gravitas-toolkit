using System.Collections.Generic;
using Database;
using OniKit.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The building card's lower rows. The stats table, as wide as the grid: two halves of three tiles (left the
    /// material: conductivity, heat capacity, melting point, and its radiation absorption where radiation exists; right
    /// this building made of it: overheat, in store, to build, and the radiation it blocks for tiles and doors), or three
    /// thirds of two rows on the compact card. Every cell keeps a slot for a stat's mark, so labels start on one line and
    /// numbers end on one; the stats that matter for the building are tinted. Then the look (the owned looks only,
    /// counted "N of owned", chosen in a grid popup) and the build priority (1-9 and top priority) with rotate.
    /// </summary>
    internal sealed partial class PcCard
    {
        private const string DefaultFacade = "DEFAULT_FACADE";
        private const int LookColumns = 5;
        private const float LookTileH = 132f;
        private const float LookPitch = LookTileH + 6f;

        private RectTransform statsBox;
        private RectTransform lookBox;
        private RectTransform popup;
        private LocText storeValue;
        private LocText storeUnit;
        private LocText enoughValue;
        private string shownFacade;
        private PrioritySetting shownPriority;
        private readonly Image[] priorityPlates = new Image[10];
        private readonly LocText[] priorityTexts = new LocText[10];

        private void ForgetRows()
        {
            statsBox = null;
            lookBox = null;
            storeValue = storeUnit = enoughValue = null;
            for (int i = 0; i < priorityPlates.Length; i++)
            {
                priorityPlates[i] = null;
                priorityTexts[i] = null;
            }
        }

        // ---- Stats ----

        private float RowH => compact ? 26f : 24f;

        private float Stats(float y)
        {
            int rows = compact ? 2 : data.Radiation ? 4 : 3;
            statsBox = PcKit.Rect(card, "Stats", Pad, y, GridW, rows * RowH);
            DrawStats();
            return y + rows * RowH;
        }

        private void DrawStats()
        {
            if (statsBox == null)
            {
                return;
            }
            UiKit.DestroyChildren(statsBox);
            storeValue = storeUnit = enoughValue = null;
            PcCardMaterial m = Chosen;
            if (m == null)
            {
                return;
            }
            float h = RowH;
            if (compact)
            {
                float cw = (GridW - 12f) / 3f;
                Cell(PcStat.Conductivity, m, 0f, 0f, cw);
                Cell(PcStat.Overheat, m, 0f, h, cw);
                Cell(PcStat.HeatCapacity, m, cw + 6f, 0f, cw);
                Cell(PcStat.Stock, m, cw + 6f, h, cw);
                Cell(PcStat.Melt, m, 2f * (cw + 6f), 0f, cw);
                if (data.Radiation)
                {
                    Cell(data.Blocker ? PcStat.Blocks : PcStat.Absorption, m, 2f * (cw + 6f), h, cw);
                }
                else
                {
                    EnoughCell(2f * (cw + 6f), h, cw);
                }
                return;
            }
            float half = (GridW - 6f) / 2f;
            Cell(PcStat.Conductivity, m, 0f, 0f, half);
            Cell(PcStat.HeatCapacity, m, 0f, h, half);
            Cell(PcStat.Melt, m, 0f, 2f * h, half);
            Cell(PcStat.Overheat, m, half + 6f, 0f, half);
            Cell(PcStat.Stock, m, half + 6f, h, half);
            EnoughCell(half + 6f, 2f * h, half);
            if (data.Radiation)
            {
                Cell(PcStat.Absorption, m, 0f, 3f * h, half);
                if (data.Blocker)
                {
                    Cell(PcStat.Blocks, m, half + 6f, 3f * h, half);
                }
            }
        }

        private void Cell(PcStat stat, PcCardMaterial m, float x, float y, float w)
        {
            bool has = data.Format(stat, m, out string value, out string unit);
            bool lit = data.Lit.Contains(stat);
            CellAt(x, y, w, PcCardData.StatName(stat), value, unit, lit ? PcCardGlyphs.Of(stat) : null, !has, out LocText v, out LocText u);
            if (stat == PcStat.Stock)
            {
                storeValue = v;
                storeUnit = u;
                v.color = StoreColour(m);
            }
        }

        private void EnoughCell(float x, float y, float w)
        {
            int count = EnoughFor();
            CellAt(x, y, w, PcCardText.EnoughFor, count.ToString("N0"), string.Empty, null, false, out enoughValue, out _);
            enoughValue.color = count > 0 ? PcKit.T.T1 : PcKit.T.Danger;
        }

        /// <summary>Mark slot | label | number (right) | unit; a lit cell is tinted, nothing moves.</summary>
        private void CellAt(float x, float y, float w, string label, string value, string unit, Sprite mark, bool empty,
            out LocText valueText, out LocText unitText)
        {
            PcTheme t = PcKit.T;
            float h = RowH;
            float slot = compact ? 16f : 18f;
            float valueW = compact ? 54f : 76f;
            float unitW = compact ? 26f : 38f;
            float padR = compact ? 4f : 6f;
            bool lit = mark != null;
            if (lit)
            {
                Image tint = PcKit.Plate(statsBox, "Lit", x, y + 1f, w, h - 2f, PcTheme.A(t.Pos, 0.10f));
                tint.sprite = PcShapes.Fill(6f, 0f);
                PcKit.Icon(statsBox, "Mark", mark, x + 4f + (slot - 13f) / 2f, y + (h - 13f) / 2f, 13f, 13f, t.Pos);
            }
            float labelX = x + 4f + slot + 4f;
            float unitX = x + w - padR - unitW;
            float valueX = unitX - 4f - valueW;
            NeverCut(Text(statsBox, "Key", label, labelX, y, valueX - labelX - 4f, h, compact ? 13.5f : 15f, lit ? t.T1 : t.T2, lit));
            valueText = Text(statsBox, "Value", value, valueX, y, valueW, h, empty ? (compact ? 13.5f : 15f) : compact ? 16f : 17.5f,
                empty ? t.T3 : lit ? t.Pos : t.T1, !empty, TextAlignmentOptions.Right);
            NeverCut(valueText);
            unitText = Text(statsBox, "Unit", unit, unitX, y + 1f, unitW, h, compact ? 12f : 13.5f, t.T3, true);
        }

        /// <summary>A one-line stat text that shrinks to its box instead of ending in an ellipsis (it changes with the material).</summary>
        private static void NeverCut(LocText label)
        {
            label.overflowMode = TextOverflowModes.Overflow;
            label.fontSizeMax = label.fontSize;
            label.fontSizeMin = Mathf.Max(9f, label.fontSize - 5f);
            label.enableAutoSizing = true;
        }

        private void RefreshStoreCell()
        {
            PcCardMaterial m = Chosen;
            if (storeValue == null || m == null)
            {
                return;
            }
            string value = PcCardData.Amount(m.Tag, m.Stock, out string unit);
            if (storeValue.text != value)
            {
                UiKit.SetText(storeValue, value);
                UiKit.SetText(storeUnit, unit);
            }
            storeValue.color = StoreColour(m);
            if (enoughValue != null)
            {
                int count = EnoughFor();
                UiKit.SetText(enoughValue, count.ToString("N0"));
                enoughValue.color = count > 0 ? PcKit.T.T1 : PcKit.T.Danger;
            }
        }

        private static Color StoreColour(PcCardMaterial m) => m.Enough ? PcKit.T.T1 : PcKit.T.Danger;

        // ---- Look ----

        /// <summary>The default look and the unlocked ones, in the game's order (the facade panel's).</summary>
        private List<string> Looks()
        {
            var looks = new List<string> { DefaultFacade };
            if (shownDef.AvailableFacades != null)
            {
                var ids = new List<string>(shownDef.AvailableFacades);
                ids.Sort();
                foreach (string id in ids)
                {
                    PermitResource permit = Db.Get().Permits.TryGet(id);
                    if (permit != null && permit.IsUnlocked())
                    {
                        looks.Add(id);
                    }
                }
            }
            return looks;
        }

        private static string CurrentFacade
        {
            get
            {
                FacadeSelectionPanel panel = Info != null ? Info.FacadeSelectionPanel : null;
                string id = panel != null ? panel.SelectedFacade : null;
                return string.IsNullOrEmpty(id) ? DefaultFacade : id;
            }
        }

        private string LookName(string id)
        {
            if (id == DefaultFacade)
            {
                return data.Name;
            }
            BuildingFacadeResource facade = Db.GetBuildingFacades().TryGet(id);
            return facade != null ? Strip(facade.Name) : id;
        }

        private static string Strip(string text) => STRINGS.UI.StripLinkFormatting(text ?? string.Empty);

        private Sprite LookSprite(string id)
        {
            if (id == DefaultFacade)
            {
                return shownDef.GetUISprite();
            }
            return Db.GetBuildingFacades().TryGet(id) != null ? Def.GetFacadeUISprite(id) : null;
        }

        private float LookRow(float y)
        {
            SectionLabel(card, PcCardText.Look, y, 40f);
            lookBox = PcKit.Rect(card, "Look", 0f, y, W, 40f);
            DrawLook();
            return y + 40f;
        }

        private void DrawLook()
        {
            if (lookBox == null)
            {
                return;
            }
            UiKit.DestroyChildren(lookBox);
            PcTheme t = PcKit.T;
            List<string> looks = Looks();
            string current = CurrentFacade;
            shownFacade = current;
            int index = Mathf.Max(0, looks.IndexOf(current));
            string count = string.Format(PcCardText.LookCount, index + 1, looks.Count);
            float countW = UiText.Width(count, UiText.Body(15, t.T1));
            if (compact)
            {
                float bw = 6f + 40f + 8f + countW + 8f + 18f;
                PcButton button = Clickable(lookBox, "Looks", Pad, 2f, bw, 36f, false, looks.Count > 1 ? (System.Action)TogglePopup : null,
                    LookName(current));
                button.On = popup != null;
                PcKit.Icon(button.transform, "Look", LookSprite(current), 6f, 3f, 40f, 30f);
                Text(button.transform, "Count", count, 54f, 0f, countW + 4f, 36f, 15f, t.T1, true);
                PcKit.Icon(button.transform, "Chevron", PcGlyphs.Chevron, bw - 20f, 13f, 10f, 10f, t.T2);
                return;
            }
            PcKit.Icon(lookBox, "Look", LookSprite(current), ContentX, 0f, 52f, 40f);
            float bwFull = 14f + countW + 6f + 22f;
            Text(lookBox, "Name", LookName(current), ContentX + 64f, 0f, ContentRight - bwFull - 12f - ContentX - 64f, 40f, 16f, t.T1, true);
            PcButton open = Clickable(lookBox, "Looks", ContentRight - bwFull, 2f, bwFull, 36f, false,
                looks.Count > 1 ? (System.Action)TogglePopup : null, null);
            open.On = popup != null;
            Text(open.transform, "Count", count, 14f, 0f, countW + 4f, 36f, 15f, looks.Count > 1 ? t.T1 : t.T3, true);
            PcKit.Icon(open.transform, "Chevron", PcGlyphs.Chevron, bwFull - 22f, 13f, 10f, 10f, t.T2);
        }

        private void PollLook()
        {
            if (lookBox != null && CurrentFacade != shownFacade)
            {
                DrawLook();
            }
        }

        private void SetLook(string id)
        {
            FacadeSelectionPanel panel = Info != null ? Info.FacadeSelectionPanel : null;
            if (panel != null)
            {
                panel.SelectedFacade = id;
            }
            ClosePopup();
            DrawLook();
        }

        private void TogglePopup()
        {
            if (popup != null)
            {
                ClosePopup();
                DrawLook();
                return;
            }
            OpenPopup();
            DrawLook();
        }

        private void ClosePopup()
        {
            if (popup != null)
            {
                UnityEngine.Object.Destroy(popup.gameObject);
            }
            popup = null;
        }

        /// <summary>The owned looks as a grid: beside the card when the screen has room, else over it, bottoms aligned.</summary>
        private void OpenPopup()
        {
            PcTheme t = PcKit.T;
            List<string> looks = Looks();
            string current = CurrentFacade;
            const float pw = 680f;
            bool beside = X + W + 12f + pw <= PcLayout.ColumnLeft - 12f;
            float px = beside ? X + W + 12f : X;
            float bottom = shownBottom;
            float maxH = bottom - (PcLayout.Margin + 140f);
            int rowsAll = (looks.Count + LookColumns - 1) / LookColumns;
            int rowsFit = Mathf.Max(1, Mathf.FloorToInt((maxH - 16f - 30f - 14f - 16f + 6f) / LookPitch));
            int rows = Mathf.Clamp(rowsAll, 1, rowsFit);
            float gh = rows * LookPitch - 6f;
            float h = 16f + 30f + 14f + gh + 16f;
            popup = PcKit.Panel(holder, "Looks", px, bottom - h, pw, h, PcPanelKind.Solid);
            LocText title = Text(popup, "Title", PcCardText.LookTitle, 18f, 16f, 200f, 30f, 24f, t.T0, false, TextAlignmentOptions.Left, true);
            float tw = PcKit.Width(title, PcCardText.LookTitle);
            Text(popup, "Owned", string.Format(PcCardText.LooksOwned, looks.Count), 18f + tw + 12f, 16f, 200f, 30f, 15f, t.T3, true);
            PcButton close = Clickable(popup, "Close", pw - 18f - 32f, 15f, 32f, 32f, false, TogglePopup, PcCardText.Close);
            PcKit.Icon(close.transform, "Cross", PcGlyphs.Cross, 8f, 8f, 16f, 16f, t.T2);
            UiScroll scroll = UiScroll.Create(popup, "Grid", 18f, 60f, pw - 36f + 12f, gh);
            PcKit.ThemeScrollbar(scroll);
            float tileW = (pw - 36f - (LookColumns - 1) * 6f) / LookColumns;
            for (int i = 0; i < looks.Count; i++)
            {
                string id = looks[i];
                PcButton tile = Clickable(scroll.Content, "Look", (i % LookColumns) * (tileW + 6f), (i / LookColumns) * LookPitch, tileW, LookTileH, false,
                    () => SetLook(id), null);
                tile.Plain = false;
                tile.On = id == current;
                PcKit.Icon(tile.transform, "Image", LookSprite(id), (tileW - 96f) / 2f, 8f, 96f, 72f);
                LocText name = Text(tile.transform, "Name", LookName(id), 4f, 84f, tileW - 8f, 40f, 13f, t.T1, true, TextAlignmentOptions.Center);
                name.textWrappingMode = TextWrappingModes.Normal;
            }
            scroll.ContentHeight = rowsAll * LookPitch - 6f;
            scroll.SetOffset(Mathf.Max(0f, (looks.IndexOf(current) / LookColumns - 1) * LookPitch));
        }

        // ---- Priority and rotate ----

        private float PriorityRow(float y)
        {
            SectionLabel(card, PcCardText.Priority, y, 40f);
            RectTransform row = PcKit.Rect(card, "Priority", 0f, y, W, 40f);
            RotateButton(row, ContentRight);
            PriorityButtons(row, ContentX, 3f, 34f, 38f);
            return y + 40f;
        }

        /// <summary>The compact card's last line: the look button, the priority (tight) and rotate.</summary>
        private float CompactFooter(float y)
        {
            lookBox = PcKit.Rect(card, "Look", 0f, y, W, 40f);
            DrawLook();
            RectTransform row = PcKit.Rect(card, "Priority", 0f, y, W, 40f);
            float right = RotateButton(row, ContentRight);
            PriorityButtons(row, right - 8f - (9f * 33f + 30f), 5f, 30f, 33f);
            return y + 40f;
        }

        /// <summary>Rotate with its key, when the building in hand turns; returns the left edge it leaves free.</summary>
        private float RotateButton(RectTransform row, float right)
        {
            BuildTool tool = BuildTool.Instance;
            if (tool == null || PlayerController.Instance == null || PlayerController.Instance.ActiveTool != tool || !tool.CanRotate())
            {
                return right;
            }
            PcTheme t = PcKit.T;
            string key = PcKeys.Of(global::Action.RotateBuilding);
            float keyW = Mathf.Max(24f, 12f + key.Length * 8f);
            float w = 10f + 18f + 8f + keyW + 8f;
            PcButton button = Clickable(row, "Rotate", right - w, 2f, w, 36f, false, () => tool.TryRotate(), PcCardText.Rotate);
            PcKit.Icon(button.transform, "Glyph", UiGlyphs.Redo, 10f, 9f, 18f, 18f, t.T1);
            if (key.Length > 0)
            {
                PcKit.KeyCap(button.transform, key, 36f, 6f);
            }
            return right - w;
        }

        private void PriorityButtons(RectTransform row, float x, float y, float size, float pitch)
        {
            PcTheme t = PcKit.T;
            for (int i = 0; i < 10; i++)
            {
                int value = i + 1;
                bool top = i == 9;
                PcButton button = Clickable(row, "Priority", x + i * pitch, y, size, size, false, () => SetPriority(value),
                    top ? PcCardText.TopPriority.ToString() : null);
                button.Plain = button.Silent = true;
                Image plate = PcKit.Plate(button.transform, "Plate", 0f, 0f, size, size, Color.clear);
                plate.transform.SetAsFirstSibling();
                priorityPlates[i] = plate;
                priorityTexts[i] = Text(button.transform, "Value", top ? "!!" : value.ToString(), 0f, 0f, size, size, compact ? 15f : 16f, t.T1, true,
                    TextAlignmentOptions.Center);
            }
            PollPriority(true);
        }

        private static PriorityScreen GamePriority
        {
            get
            {
                MaterialSelectionPanel panel = Info != null ? Info.materialSelectionPanel : null;
                return panel != null ? panel.PriorityScreen : null;
            }
        }

        private static void SetPriority(int value)
        {
            PriorityScreen screen = GamePriority;
            if (screen == null)
            {
                return;
            }
            PrioritySetting picked = value == 10 ? new PrioritySetting(PriorityScreen.PriorityClass.topPriority, 1)
                : new PrioritySetting(PriorityScreen.PriorityClass.basic, value);
            screen.SetScreenPriority(picked);
            PriorityScreen.PlayPriorityConfirmSound(picked);
        }

        private void PollPriority(bool force = false)
        {
            PriorityScreen screen = GamePriority;
            if (screen == null || priorityPlates[0] == null)
            {
                return;
            }
            PrioritySetting p = screen.GetLastSelectedPriority();
            if (!force && p == shownPriority)
            {
                return;
            }
            shownPriority = p;
            PcTheme t = PcKit.T;
            int on = p.priority_class == PriorityScreen.PriorityClass.topPriority ? 9 : Mathf.Clamp(p.priority_value, 1, 9) - 1;
            for (int i = 0; i < 10; i++)
            {
                bool top = i == 9;
                bool lit = i == on;
                priorityPlates[i].color = top ? (lit ? t.Danger : PcTheme.A(t.DangerDeep, 0.7f)) : lit ? t.T0 : PcTheme.A(t.Ink, 0.06f);
                priorityTexts[i].color = top ? t.OnDanger : lit ? t.OnLight : t.T1;
            }
        }
    }
}
