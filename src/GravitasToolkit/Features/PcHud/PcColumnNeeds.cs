using System.Collections.Generic;
using GravitasToolkit.Features.SteamDeck.Hud;
using OniKit.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The column's Needs tab (mock "needsTab"): the colony diagnostics the game shows for the current asteroid (its own
    /// display settings: Always, or Alert only while alerting), worst first. Each row: a red triangle (bad,
    /// Duplicant-threatening), an amber dot (milder warning) or a hollow ring (fine), the diagnostic's name and the value
    /// the game's diagnostics panel shows. Hovering shows the game's own tooltip for it, a click does what a click on the
    /// game's row does (cycles through what it is about). The tab's count is the number that warn.
    /// </summary>
    internal sealed class PcColumnNeeds
    {
        private const float RowPitch = 36f;

        private sealed class Row
        {
            public ColonyDiagnostic Diagnostic;
            public LocText Value;
        }

        private readonly List<ColonyDiagnostic> list = new List<ColonyDiagnostic>();
        private readonly List<Row> rows = new List<Row>();
        private int signature;

        public int Warnings(int world) => PcColumnData.Needs(world, list);

        private int Signature(int world)
        {
            PcColumnData.Needs(world, list);
            int n = world;
            foreach (ColonyDiagnostic d in list)
            {
                n = n * 31 + d.id.GetHashCode();
                n = n * 31 + (DeckColumn.Warns(d) ? (int)d.LatestResult.opinion : 99);
            }
            return n;
        }

        public void Draw(RectTransform content, List<LocText> faint)
        {
            PcTheme t = PcKit.T;
            rows.Clear();
            int world = ClusterManager.Instance.activeWorldId;
            signature = Signature(world);
            float width = content.sizeDelta.x;
            float height = content.sizeDelta.y;
            if (list.Count == 0)
            {
                faint.Add(PcKit.Label(content, "None", PcColumnText.NoNeeds, 20f, 0f, width - 40f, 22f, 15f, t.T3));
                return;
            }
            int fit = Mathf.Max(1, Mathf.FloorToInt((height - 4f) / RowPitch));
            int shown = Mathf.Min(fit, list.Count);
            for (int i = 0; i < shown; i++)
            {
                rows.Add(DrawRow(content, list[i], i * RowPitch, width, faint));
            }
            if (shown < list.Count)
            {
                faint.Add(PcKit.Label(content, "More", string.Format(PcColumnText.MoreRows, list.Count - shown), 20f, shown * RowPitch, width - 40f, 22f, 14f, t.T3, true));
            }
            Refresh(world);
        }

        private Row DrawRow(RectTransform content, ColonyDiagnostic d, float y, float width, List<LocText> faint)
        {
            PcTheme t = PcKit.T;
            RectTransform rt = PcKit.Rect(content, d.id, 14f, y, width - 32f, 32f);
            Image back = UiKit.Image(rt, Color.clear, PcShapes.Fill(t.RadiusS, 0f), true);
            bool warns = DeckColumn.Warns(d);
            bool danger = warns && PcColumnData.IsDanger(d.LatestResult.opinion);
            if (danger)
            {
                PcColumnMarks.Danger(rt, 1f, 8f, 16f);
            }
            else if (warns)
            {
                PcColumnMarks.Attention(rt, 4.5f, 11.5f, 9f);
            }
            else
            {
                PcColumnMarks.Ok(rt, 3.5f, 10.5f, 11f);
            }
            LocText name = PcKit.Label(rt, "Name", DeckColumn.Name(d), 28f, 5f, width - 32f - 28f - 130f, 22f, 16f, warns ? t.T1 : t.T2, true);
            if (!warns)
            {
                faint.Add(name);
            }
            LocText value = PcKit.Label(rt, "Value", string.Empty, width - 32f - 150f, 5f, 146f, 22f, 15.5f,
                danger ? t.DangerText : warns ? t.Att : t.T3, true, false, TextAlignmentOptions.Right);
            if (!warns)
            {
                faint.Add(value);
            }
            PcButton press = rt.gameObject.AddComponent<PcButton>();
            press.Back = back;
            press.Plain = true;
            press.Refresh();
            ColonyDiagnosticScreen.DiagnosticRow gameRow = GameRow(d);
            if (gameRow != null)
            {
                if (gameRow.tooltip != null)
                {
                    PcMirror.Tip(rt.gameObject, gameRow.tooltip);
                }
                GameObject button = gameRow.button != null ? gameRow.button.gameObject : null;
                press.Clicked = () => PcMirror.Press(button);
            }
            return new Row { Diagnostic = d, Value = value };
        }

        private static ColonyDiagnosticScreen.DiagnosticRow GameRow(ColonyDiagnostic d)
        {
            ColonyDiagnosticScreen screen = ColonyDiagnosticScreen.Instance;
            if (screen == null)
            {
                return null;
            }
            foreach (ColonyDiagnosticScreen.DiagnosticRow row in screen.diagnosticRows)
            {
                if (row.diagnostic == d)
                {
                    return row;
                }
            }
            return null;
        }

        /// <summary>Values only; true when the list or a severity changed (the tab is drawn again).</summary>
        public bool Refresh(int world)
        {
            if (Signature(world) != signature)
            {
                return true;
            }
            foreach (Row row in rows)
            {
                string value = DeckColumn.Value(row.Diagnostic);
                UiKit.SetText(row.Value, string.IsNullOrEmpty(value) && !DeckColumn.Warns(row.Diagnostic) ? (string)PcColumnText.NeedsOk : value);
            }
            return false;
        }

        public void Forget()
        {
            rows.Clear();
            list.Clear();
            signature = 0;
        }
    }
}
