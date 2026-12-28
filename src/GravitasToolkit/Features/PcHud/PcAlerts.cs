using System;
using System.Collections.Generic;
using System.Text;
using GravitasToolkit.Core;
using OniKit.Ui;
using TMPro;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Top-left, under the time panel: the alerts as one calm list (mock "alerts"). One row per entry of the game's own
    /// notification list (<see cref="NotificationScreen"/> groups notifications by title; its entries are read, never
    /// copied), danger first, then attention, then the rest, each in the game's order. A row: a bar at the left edge
    /// (red for danger, amber otherwise), a triangle or a dot, the title, "2 / 58 ›" when the alert has several targets,
    /// and the count (left out for a single one). A click does what a click on the game's row does (<c>NotificationScreen.OnClick</c>: the next
    /// target is focused and selected, a custom callback runs); the tooltip is the game's row tooltip. Under the
    /// mouse the count gives way to a crossed eye (hide this kind always) and a × (dismiss), as on the game's own rows
    /// with the Hide alerts option on; a right click dismisses too. An alert the game lets close has its × either way.
    /// The game's messages (printables, achievements, tutorial videos) are summed up in one footer line, "News 7 · ...":
    /// a click opens the next one as the game does, × dismisses them all as the game's own × does. Finished researches have a
    /// line of their own, by name: a click opens Research on the first (<see cref="PcMessages"/>). Alerts past the limit
    /// (an option) are a "+n" on that line: a click lists as many as the screen holds, "show less" folds them back.
    /// When the Hide alerts option hides some kinds, a second footer line "2 hidden · show" lists them to show again.
    /// Replaces: the game's <see cref="NotificationScreen"/>, shrunk so it keeps receiving and sorting notifications.
    /// The list is rebuilt only when what it shows changes (checked four times a second, without allocating).
    /// </summary>
    internal sealed class PcAlerts : PcPart
    {
        private const float X = PcLayout.Margin;
        internal const float Width = 480f;
        private const float Pitch = 46f;
        /// <summary>Rows the list may always take, even over an open build category.</summary>
        private const int SureRows = 10;
        private const int ShortRows = 2;
        private const float RefreshSeconds = 0.25f;

        private RectTransform holder;
        private RectTransform panel;
        private RectTransform hiddenPopup;
        private bool popupOpen;
        private bool unfolded;
        private int signature = int.MinValue;
        private float nextRefresh;

        internal static float Top => PcLayout.Margin + 118f + 14f;

        public override string Name => "Alerts";

        public override void HideGameParts(Action<Component> hide)
        {
            hide(NotificationScreen.Instance);
        }

        public override void Build(RectTransform root)
        {
            holder = root;
            popupOpen = unfolded = false;
            signature = Signature();
            Draw();
        }

        public override void Tick()
        {
            if (holder == null || Time.unscaledTime < nextRefresh)
            {
                return;
            }
            nextRefresh = Time.unscaledTime + RefreshSeconds;
            int now = Signature();
            if (now != signature)
            {
                signature = now;
                Draw();
            }
        }

        public override void Forget()
        {
            holder = panel = hiddenPopup = null;
            popupOpen = unfolded = false;
            signature = int.MinValue;
        }

        // ---- What the game's list holds ----

        private static List<NotificationScreen.Entry> Entries()
        {
            NotificationScreen screen = NotificationScreen.Instance;
            return screen != null ? screen.entries : null;
        }

        private static bool IsNews(NotificationScreen.Entry entry)
        {
            return entry.notifications[0].Type == NotificationType.Messages;
        }

        private static bool IsResearch(NotificationScreen.Entry entry) => entry.notifications.TrueForAll(PcMessages.IsResearch);

        private static int HiddenCount => HideAlerts.On ? HideAlerts.Hidden.Count : 0;

        /// <summary>Rows that fit above the bottom bar, or the open build category, with its footer lines.</summary>
        private static int Room => Mathf.Max(SureRows, Mathf.FloorToInt((PcLayout.LeftStackTop - Top - 120f) / Pitch));

        /// <summary>Rows listed while the list is folded.</summary>
        private static int Folded => PcLayout.AlertsShort ? ShortRows : Mathf.Min(Options.Instance.PcHudAlertRows, Room);

        private int Limit => unfolded && !PcLayout.AlertsShort ? Room : Folded;

        /// <summary>A number that changes when a row, a count, the limit, a target step, the news or the hidden kinds change.</summary>
        private int Signature()
        {
            unchecked
            {
                int n = PcLayout.AlertsShort ? 19 : 17;
                List<NotificationScreen.Entry> entries = Entries();
                if (entries != null)
                {
                    foreach (NotificationScreen.Entry e in entries)
                    {
                        int count = e.notifications.Count;
                        if (count == 0)
                        {
                            continue;
                        }
                        n = n * 31 + (e.notifications[0].titleText ?? string.Empty).GetHashCode();
                        n = n * 31 + count;
                        n = n * 31 + e.clickIdx % count;
                        n = n * 31 + (e.label != null ? e.label.transform.GetSiblingIndex() : 0);
                    }
                }
                n = n * 31 + HiddenCount;
                n = n * 31 + (popupOpen ? 1 : 0);
                n = n * 31 + (unfolded ? 1 : 0);
                n = n * 31 + Limit;
                return n;
            }
        }

        private static int Rank(NotificationType type)
        {
            switch (type)
            {
                case NotificationType.Bad:
                case NotificationType.DuplicantThreatening:
                    return 0;
                case NotificationType.BadMinor:
                case NotificationType.Tutorial:
                case NotificationType.MessageImportant:
                    return 1;
                default:
                    return 2;
            }
        }

        // ---- Drawing ----

        private void Draw()
        {
            if (panel != null)
            {
                UnityEngine.Object.Destroy(panel.gameObject);
                panel = null;
            }
            if (hiddenPopup != null)
            {
                UnityEngine.Object.Destroy(hiddenPopup.gameObject);
                hiddenPopup = null;
            }
            List<NotificationScreen.Entry> rows = new List<NotificationScreen.Entry>();
            List<NotificationScreen.Entry> news = new List<NotificationScreen.Entry>();
            NotificationScreen.Entry research = null;
            List<NotificationScreen.Entry> entries = Entries();
            if (entries != null)
            {
                foreach (NotificationScreen.Entry e in entries)
                {
                    if (e.notifications.Count == 0)
                    {
                        continue;
                    }
                    if (IsResearch(e))
                    {
                        research = e;
                        continue;
                    }
                    (IsNews(e) ? news : rows).Add(e);
                }
            }
            rows.Sort((a, b) =>
            {
                int r = Rank(a.notifications[0].Type).CompareTo(Rank(b.notifications[0].Type));
                return r != 0 ? r : Sibling(a).CompareTo(Sibling(b));
            });
            if (!PcLayout.AlertsShort && rows.Count <= Folded)
            {
                unfolded = false;
            }
            bool foldable = unfolded && !PcLayout.AlertsShort && rows.Count > Folded;
            int max = Limit;
            int more = Mathf.Max(0, rows.Count - max);
            if (more > 0)
            {
                rows.RemoveRange(max, more);
            }
            int hidden = PcLayout.AlertsShort ? 0 : HiddenCount;
            int footerLines = (news.Count > 0 || more > 0 || foldable ? 1 : 0) + (research != null ? 1 : 0) + (hidden > 0 ? 1 : 0);
            if (rows.Count == 0 && footerLines == 0)
            {
                PcLayout.AlertsBottom = PcLayout.Margin + 118f;
                return;
            }
            float footerTop = rows.Count > 0 ? 14f + rows.Count * Pitch : 0f;
            float height = footerLines == 0 ? 12f + rows.Count * Pitch : footerTop + 10f + footerLines * 30f + 6f;
            panel = PcKit.Panel(holder, "Alerts", X, Top, Width, height, PcPanelKind.Alerts);
            bool strips = T.Strip.a > 0f;
            for (int i = 0; i < rows.Count; i++)
            {
                DrawRow(rows[i], strips ? i * Pitch : 8f + i * Pitch);
            }
            float y = footerTop + 10f;
            if (strips)
            {
                for (int i = 0; i < footerLines; i++)
                {
                    UiKit.Image(PcKit.Rect(panel, "Strip", 0f, y - 4f + i * 30f, Width, 29f), T.StripLow, PcShapes.Fill(T.RadiusS, 0f));
                }
            }
            else if (rows.Count > 0)
            {
                PcKit.Rule(panel, "Rule", 16f, footerTop, Width - 32f, 1f);
            }
            if (research != null)
            {
                DrawResearch(research, y);
                y += 30f;
            }
            if (news.Count > 0 || more > 0 || foldable)
            {
                float moreWidth = more > 0 || foldable ? DrawMore(more, foldable, news.Count > 0, y) : 0f;
                if (news.Count > 0)
                {
                    DrawNews(news, y, Width - 24f - 30f - moreWidth);
                }
                y += 30f;
            }
            if (hidden > 0)
            {
                DrawHidden(hidden, y);
            }
            PcLayout.AlertsBottom = Top + height;
        }

        private static int Sibling(NotificationScreen.Entry e) => e.label != null ? e.label.transform.GetSiblingIndex() : 0;

        private static PcTheme T => PcKit.T;

        private void DrawRow(NotificationScreen.Entry entry, float y)
        {
            PcTheme t = PcKit.T;
            bool strip = t.Strip.a > 0f;
            Notification first = entry.notifications[0];
            int rank = Rank(first.Type);
            int count = entry.notifications.Count;
            float w = strip ? Width : Width - 16f;
            RectTransform row = PcKit.Rect(panel, "Row", strip ? 0f : 8f, y, w, strip ? 44f : 42f);
            Image(row);
            PcButton button = row.gameObject.AddComponent<PcButton>();
            button.Back = row.GetComponent<UnityEngine.UI.Image>();
            button.Plain = true;
            if (strip)
            {
                button.RestColour = t.Strip;
                button.HoverColour = Color.Lerp(t.Strip, Color.white, 0.12f);
            }
            button.Clicked = () => Click(entry);
            if (HideAlerts.On)
            {
                string title = first.titleText;
                button.RightClicked = () => HideAlerts.Dismiss(title);
            }
            button.Refresh();
            // Severity: bar at the left edge, then a shape that carries the meaning without the colour.
            Color severity = rank == 0 ? t.Danger : rank == 1 ? t.Att : t.T3;
            if (!strip)
            {
                PcKit.Plate(row, "Bar", 0f, 6f, 4f, 30f, severity);
            }
            if (rank == 0)
            {
                PcKit.Icon(row, "Warn", PcGlyphs.Warn, 15f, 12f, 18f, 18f, t.Danger);
                PcKit.Icon(row, "WarnMark", PcGlyphs.WarnMark, 15f, 12f, 18f, 18f, t.OnDanger);
            }
            else if (rank == 1)
            {
                PcKit.Icon(row, "Dot", PcGlyphs.Dot, 19.5f, 16.5f, 9f, 9f, t.Att);
            }
            else
            {
                PcKit.Icon(row, "Ring", PcGlyphs.Ring, 19f, 16f, 10f, 10f, t.T3);
            }
            float countX = w - 14f - 44f;
            float textRight = w - 14f;
            GameObject stepperObject = null;
            GameObject countObject = null;
            if (count > 1)
            {
                LocText countLabel = PcKit.Label(row, "Count", count.ToString(), countX, 9f, 44f, 26f, 19f, t.T1, true, false, TextAlignmentOptions.Right);
                countLabel.overflowMode = TextOverflowModes.Overflow;
                countObject = countLabel.gameObject;
                string step = string.Format((string)PcAlertsText.Stepper, entry.clickIdx % count + 1, count) + " ›";
                LocText stepper = PcKit.Label(row, "Stepper", step, countX - 96f, 11f, 92f, 20f, 14f, t.T3, false, false, TextAlignmentOptions.Right);
                textRight = countX - 6f - PcKit.Width(stepper, step) - 8f;
                stepperObject = stepper.gameObject;
            }
            RectTransform actions = DrawActions(row, entry, w);
            if (actions != null)
            {
                textRight = Mathf.Min(textRight, actions.anchoredPosition.x - 6f);
            }
            PcKit.Label(row, "Title", UiText.Plain(first.titleText), 44f, 10f, textRight - 44f, 24f, 17.5f, t.T1, true);
            if (actions != null)
            {
                row.gameObject.AddComponent<PcHover>().Changed = over =>
                {
                    actions.gameObject.SetActive(over);
                    if (countObject != null)
                    {
                        countObject.SetActive(!over);
                        stepperObject.SetActive(!over);
                    }
                };
            }
            ToolTip gameTip = entry.label != null && entry.label.TryGetComponent(out HierarchyReferences refs) ? refs.TryGetReference<ToolTip>("ToolTip") : null;
            if (gameTip != null)
            {
                PcMirror.Tip(row.gameObject, gameTip);
            }
        }

        /// <summary>The row's hide and dismiss buttons, at its right end, off until the row is hovered. Null when it has none.</summary>
        private RectTransform DrawActions(RectTransform row, NotificationScreen.Entry entry, float rowWidth)
        {
            const float Size = 30f, Gap = 2f;
            Notification first = entry.notifications[0];
            string title = first.titleText;
            bool hide = HideAlerts.On && !string.IsNullOrEmpty(title);
            bool gameDismiss = first.showDismissButton;
            if (!hide && !gameDismiss)
            {
                return null;
            }
            float width = hide ? 2f * Size + Gap : Size;
            RectTransform actions = PcKit.Rect(row, "Actions", rowWidth - 8f - width, 6f, width, Size);
            if (hide)
            {
                Action(actions, "Hide", 0f, Size, HideAlerts.EyeSlash, HideAlerts.HideTip(UiText.Plain(title)), () => HideAlerts.Hide(title));
            }
            Action(actions, "Dismiss", width - Size, Size, PcGlyphs.Cross, HideAlerts.DismissTip, () =>
            {
                if (gameDismiss && entry.label != null && entry.label.TryGetComponent(out HierarchyReferences refs))
                {
                    refs.GetReference<UnityEngine.UI.Button>("DismissButton").onClick.Invoke();
                }
                else
                {
                    HideAlerts.Dismiss(title);
                }
            });
            actions.gameObject.SetActive(false);
            return actions;
        }

        private void Action(RectTransform parent, string name, float x, float size, Sprite icon, string tip, System.Action click)
        {
            PcButton button = PcKit.Button(parent, name, x, 0f, size, size, icon, 16f, null, tip, () =>
            {
                click();
                nextRefresh = 0f;
            });
            button.IconTint = PcKit.T.T1;
            button.Refresh();
        }

        private static UnityEngine.UI.Image Image(RectTransform rt)
        {
            return UiKit.Image(rt, Color.clear, PcShapes.Fill(PcKit.T.RadiusS, 0f), true);
        }

        /// <summary>The game's own click on the entry: next target focused and selected, or the custom callback.</summary>
        private static void Click(NotificationScreen.Entry entry)
        {
            NotificationScreen screen = NotificationScreen.Instance;
            if (screen != null && entry.notifications.Count > 0)
            {
                screen.OnClick(entry);
            }
        }

        /// <summary>"+n", which lists more alerts, or "show less"; before the news' × when there is news. Returns its width.</summary>
        private float DrawMore(int more, bool foldable, bool beforeDismiss, float y)
        {
            string text = more > 0 ? "+" + more : string.Empty;
            if (foldable)
            {
                text += (more > 0 ? " · " : string.Empty) + (string)PcAlertsText.ShowLess;
            }
            RectTransform line = PcKit.Rect(panel, "More", 12f, y - 4f, Width - 24f, 30f);
            LocText label = PcKit.Label(line, "Text", text, 6f, 4f, 200f, 22f, 15f, T.StripText);
            float w = PcKit.Width(label, text) + 12f;
            UiKit.Place(line, beforeDismiss ? Width - 12f - 30f - w : 12f, y - 4f, w, 30f);
            // While the building card needs the room, the list stays short.
            if (!PcLayout.AlertsShort && (foldable || Room > Folded))
            {
                Image(line);
                PcButton toggle = line.gameObject.AddComponent<PcButton>();
                toggle.Back = line.GetComponent<UnityEngine.UI.Image>();
                toggle.Plain = true;
                toggle.Clicked = () =>
                {
                    unfolded = !unfolded;
                    nextRefresh = 0f;
                };
                toggle.Refresh();
                if (!foldable)
                {
                    PcKit.Tip(line.gameObject, PcAlertsText.MoreTip);
                }
            }
            return w;
        }

        private void DrawNews(List<NotificationScreen.Entry> news, float y, float width)
        {
            int total = 0;
            foreach (NotificationScreen.Entry e in news)
            {
                total += e.notifications.Count;
            }
            StringBuilder sb = new StringBuilder((string)PcAlertsText.News).Append(' ').Append(total);
            for (int i = 0; i < news.Count; i++)
            {
                sb.Append(i == 0 ? " · " : ", ");
                int n = news[i].notifications.Count;
                if (n > 1)
                {
                    sb.Append(n).Append(' ');
                }
                sb.Append(UiText.Plain(news[i].notifications[0].titleText));
            }
            DrawFooter("News", sb.ToString(), PcAlertsText.NewsTip, y, width, PcMessages.OpenNext, DismissNews, PcAlertsText.NewsDismiss);
        }

        /// <summary>The finished researches, the next to open first.</summary>
        private void DrawResearch(NotificationScreen.Entry research, float y)
        {
            int count = research.notifications.Count;
            StringBuilder sb = new StringBuilder(UiText.Plain(research.notifications[0].titleText));
            if (count > 1)
            {
                sb.Append(' ').Append(count);
            }
            StringBuilder tip = new StringBuilder();
            for (int i = 0; i < count; i++)
            {
                string tech = UiText.Plain(((ResearchCompleteMessage)((MessageNotification)research.notifications[i]).message).tech.Get()?.Name);
                sb.Append(i == 0 ? " · " : ", ").Append(tech);
                tip.Append("• ").Append(tech).Append('\n');
            }
            tip.Append(PcMessagesText.ClickToOpen);
            DrawFooter("Research", sb.ToString(), tip.ToString(), y, Width - 24f - 30f, () => OpenResearch(research), () => Dismiss(research), HideAlerts.DismissTip);
        }

        private static void OpenResearch(NotificationScreen.Entry research)
        {
            if (NotificationScreen.Instance != null && research.notifications.Count > 0)
            {
                NotificationScreen.Instance.ShowMessage((MessageNotification)research.notifications[0]);
            }
        }

        /// <summary>A line of messages: a click opens the next one, its × dismisses them all.</summary>
        private void DrawFooter(string name, string text, string tip, float y, float width, System.Action click, System.Action dismissAll, string dismissTip)
        {
            PcTheme t = PcKit.T;
            RectTransform line = PcKit.Rect(panel, name, 12f, y - 4f, width, 30f);
            Image(line);
            PcButton open = line.gameObject.AddComponent<PcButton>();
            open.Back = line.GetComponent<UnityEngine.UI.Image>();
            open.Plain = true;
            open.Clicked = click;
            open.Refresh();
            PcKit.Tip(line.gameObject, tip);
            PcKit.Label(line, "Text", text, 6f, 4f, width - 12f, 22f, 15f, t.StripText);
            RectTransform x = PcKit.Rect(panel, "Dismiss", Width - 12f - 28f, y - 3f, 28f, 28f);
            Image(x);
            PcButton dismiss = x.gameObject.AddComponent<PcButton>();
            dismiss.Back = x.GetComponent<UnityEngine.UI.Image>();
            dismiss.Plain = true;
            dismiss.Clicked = dismissAll;
            dismiss.Refresh();
            PcKit.Icon(x, "Cross", PcGlyphs.Cross, 7f, 7f, 14f, 14f, t.StripText);
            PcKit.Tip(x.gameObject, dismissTip);
        }

        /// <summary>As the game's × on a message row: each message leaves the messenger and its notification is cleared.</summary>
        private static void DismissNews()
        {
            List<NotificationScreen.Entry> entries = Entries();
            if (entries == null)
            {
                return;
            }
            foreach (NotificationScreen.Entry e in entries.FindAll(e => e.notifications.Count > 0 && IsNews(e) && !IsResearch(e)))
            {
                Dismiss(e);
            }
        }

        private static void Dismiss(NotificationScreen.Entry entry)
        {
            foreach (Notification n in entry.notifications.ToArray())
            {
                if (n is MessageNotification message && Messenger.Instance != null)
                {
                    Messenger.Instance.RemoveMessage(message.message);
                }
                n.Clear();
            }
        }

        private void DrawHidden(int hidden, float y)
        {
            PcTheme t = PcKit.T;
            RectTransform line = PcKit.Rect(panel, "Hidden", 12f, y - 4f, Width - 24f, 30f);
            Image(line);
            PcButton toggle = line.gameObject.AddComponent<PcButton>();
            toggle.Back = line.GetComponent<UnityEngine.UI.Image>();
            toggle.Plain = true;
            toggle.Clicked = () =>
            {
                popupOpen = !popupOpen;
            };
            toggle.On = popupOpen;
            toggle.Refresh();
            string count = HideAlerts.HiddenCount(hidden);
            LocText label = PcKit.Label(line, "Count", count + " ·", 6f, 4f, 300f, 22f, 15f, t.StripText);
            // The measured width leaves out a space at the end: the gap is added.
            float w = PcKit.Width(label, count + " ·") + 4f;
            PcKit.Label(line, "Show", PcAlertsText.HiddenShow, 6f + w, 4f, 120f, 22f, 15f, t.T2);
            if (popupOpen)
            {
                DrawHiddenPopup(y);
            }
        }

        /// <summary>The hidden kinds, each with Show, beside the panel (nothing of the list is covered).</summary>
        private void DrawHiddenPopup(float lineY)
        {
            using PcTheme.Scope onPage = PcTheme.On(PcSurface.Page);
            PcTheme t = PcKit.T;
            IReadOnlyList<string> kinds = HideAlerts.Hidden;
            const float W = 400f, RowH = 40f;
            float h = 12f + kinds.Count * RowH;
            hiddenPopup = PcKit.Panel(holder, "HiddenAlerts", X + Width + 10f, Top + lineY - 8f, W, h, PcPanelKind.Solid);
            for (int i = 0; i < kinds.Count; i++)
            {
                string kind = kinds[i];
                float y = 6f + i * RowH;
                PcKit.Label(hiddenPopup, "Name" + i, UiText.Plain(kind), 16f, y + 8f, W - 120f, 24f, 16f, t.T1);
                RectTransform b = PcKit.Rect(hiddenPopup, "Show" + i, W - 96f, y + 5f, 80f, 30f);
                Image(b);
                PcButton show = b.gameObject.AddComponent<PcButton>();
                show.Back = b.GetComponent<UnityEngine.UI.Image>();
                show.Clicked = () => HideAlerts.Show(kind);
                PcKit.OnButton(show);
                using (PcTheme.On(PcSurface.Button))
                {
                    PcKit.Label(b, "Text", PcAlertsText.Show, 0f, 3f, 80f, 24f, 15f, T.T1, true, false, TextAlignmentOptions.Center);
                }
            }
        }
    }
}
