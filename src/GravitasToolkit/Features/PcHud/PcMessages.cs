using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using OniKit.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The window of the game's messages, beside the alerts: skill points, a new planetoid, tutorials with their video,
    /// Database entries, and any other as text. The game makes its own window (<see cref="MessageDialogFrame"/>) as always,
    /// which is shrunk to nothing while ours stands for it: × and Next, "Show tutorials" and the video are the game's, whoever
    /// closes the game's closes ours, and when ours fails the game's shows.
    /// A finished research has none: it opens Research (<see cref="OpenResearch"/>), and Next passes over it.
    /// </summary>
    internal sealed class PcMessages : PcPart
    {
        private const float Width = 560f;
        private const float HeadHeight = 76f;
        private const float Side = 24f;
        private const float Foot = 20f;
        private const float TextSize = 17f;
        private const float RefreshSeconds = 0.25f;

        private static PcMessages part;

        /// <summary>The game's window ours stands for, its message, and the size it had.</summary>
        private static MessageDialogFrame frame;
        private static Message message;
        private static Vector3 frameScale;

        /// <summary>The Duplicants a window about skill points names.</summary>
        private static readonly List<string> skilled = new List<string>();

        private RectTransform holder;
        private RectTransform window;
        private int waiting;
        private float nextRefresh;

        private static PcTheme T => PcTheme.Current;

        public override string Name => "Messages";

        public override PcSurface Surface => PcSurface.Page;

        /// <summary>The window, x right and y down from the screen's top left; empty when there is none.</summary>
        public static Rect WindowRect
        {
            get
            {
                RectTransform rt = part?.window;
                return rt != null ? new Rect(rt.anchoredPosition.x, -rt.anchoredPosition.y, rt.sizeDelta.x, rt.sizeDelta.y) : default;
            }
        }

        public override void Build(RectTransform root)
        {
            holder = root;
            part = this;
            if (frame != null)
            {
                Draw();
            }
        }

        public override void Tick()
        {
            if (window == null)
            {
                return;
            }
            if (frame == null)
            {
                Remove();
                return;
            }
            if (Time.unscaledTime < nextRefresh || PcHold.Holds(window))
            {
                return;
            }
            nextRefresh = Time.unscaledTime + RefreshSeconds;
            if (Waiting() != waiting)
            {
                Draw();
            }
        }

        /// <summary>The interface goes, or is drawn again: the game's window shows until ours does.</summary>
        public override void Forget()
        {
            Remove();
            holder = null;
            part = null;
            if (frame != null)
            {
                frame.transform.localScale = frameScale;
            }
        }

        private void Remove()
        {
            UiKit.Destroy(window);
            window = null;
        }

        // ---- The game's messages ----

        /// <summary>
        /// A finished research opens Research on it, and its message is gone as the game's window would have it. False: not a
        /// research, or our window cannot show it.
        /// </summary>
        public static bool OpenResearch(MessageNotification mn)
        {
            if (!(mn.message is ResearchCompleteMessage done) || ManagementMenu.Instance == null || !PcWindows.Replaces(ManagementMenu.Instance.researchScreen)
                || !ManagementMenu.Instance.ResearchAvailable()
                || !ManagementMenu.Instance.OpenResearch(done.tech.Get()?.Id))
            {
                return false;
            }
            Done(mn);
            return true;
        }

        private static void Done(MessageNotification mn)
        {
            Messenger.Instance.RemoveMessage(mn.message);
            mn.Clear();
        }

        /// <summary>The game made a window for this message: ours takes its place. Not for one that another mod draws its own way.</summary>
        public static void Show(MessageDialogFrame made, Message about)
        {
            if (made == null || made.Message != about || made == frame || part == null || part.Failed || about is ResearchCompleteMessage)
            {
                return;
            }
            MessageDialog dialog = made.GetComponentInChildren<MessageDialog>(true);
            if (dialog == null || dialog.GetType().Assembly != typeof(MessageDialog).Assembly)
            {
                return;
            }
            frame = made;
            message = about;
            frameScale = made.transform.localScale;
            try
            {
                if (about is SkillMasteredMessage points)
                {
                    TakeSkilled(points);
                }
                part.Draw();
            }
            catch (Exception e)
            {
                Log.WarnOnce("PcHud.Message", e);
                part.Remove();
                made.transform.localScale = frameScale;
                frame = null;
            }
        }

        /// <summary>Every Duplicant with new points stands in one window: the other messages about points are read with it.</summary>
        private static void TakeSkilled(SkillMasteredMessage first)
        {
            skilled.Clear();
            skilled.Add(first.minionName);
            foreach (Notification n in NotificationScreen.Instance.notifications.FindAll(n => n is MessageNotification mn && mn.message is SkillMasteredMessage && mn.message != first))
            {
                MessageNotification other = (MessageNotification)n;
                string name = ((SkillMasteredMessage)other.message).minionName;
                if (!skilled.Contains(name))
                {
                    skilled.Add(name);
                }
                Done(other);
            }
        }

        public static bool IsResearch(Notification n) => n is MessageNotification mn && mn.message is ResearchCompleteMessage;

        /// <summary>A message for this window (or that opens something else, as the colony's report does): not a research.</summary>
        private static bool IsNews(Notification n) => n.Type == NotificationType.Messages && n is MessageNotification && !IsResearch(n);

        private static int Waiting()
        {
            int count = 0;
            foreach (Notification n in NotificationScreen.Instance.notifications)
            {
                count += IsNews(n) ? 1 : 0;
            }
            return count;
        }

        /// <summary>Opens the oldest message, as the game's own button does, research apart.</summary>
        public static void OpenNext()
        {
            Notification next = NotificationScreen.Instance.notifications.Find(IsNews);
            if (next != null)
            {
                NotificationScreen.Instance.ShowMessage((MessageNotification)next);
            }
        }

        private void Close()
        {
            if (frame != null)
            {
                frame.OnClickClose();
            }
            frame = null;
            Remove();
        }

        // ---- Drawing ----

        private void Draw()
        {
            using PcTheme.Scope onPage = PcTheme.On(PcSurface.Page);
            Remove();
            waiting = Waiting();
            nextRefresh = Time.unscaledTime + RefreshSeconds;
            frame.transform.localScale = Vector3.zero;

            float left = PcLayout.Margin + PcAlerts.Width + 14f, top = PcAlerts.Top;
            window = PcKit.Panel(holder, "Message", left, top, Width, 200f, PcPanelKind.Solid);
            PcHoverCard.Cover(window);
            WindowMove.Title(window, HeadHeight - 8f, "Message");
            PcMessageScreen screen = window.gameObject.AddComponent<PcMessageScreen>();
            screen.Close = Close;
            screen.ConsumeMouseScroll = true;
            screen.Activate();

            float w = Width - 2f * Side;
            RectTransform body = PcKit.Rect(window, "Body", Side, HeadHeight, w, 10f);
            System.Action act = null;
            string actName = null;
            string title = UiText.Plain(message.GetTitle());
            float h;
            if (message is SkillMasteredMessage && DrawSkilled(body, w) is float rows && rows > 0f)
            {
                title = PcMessagesText.SkillPoints;
                h = rows;
            }
            else if (message is WorldDetectedMessage found && ClusterManager.Instance.GetWorld(found.worldID) is WorldContainer world)
            {
                h = DrawWorld(body, w, world);
                actName = PcMessagesText.ShowOnStarmap;
                act = () => ShowOnStarmap(world.GetComponent<ClusterGridEntity>());
            }
            else
            {
                h = message is TutorialMessage ? DrawVideo(body, w) : 0f;
                float room = PcLayout.BarTop - 14f - top - HeadHeight - 74f - h;
                h += DrawText(body, h, w, room);
                if (message is CodexUnlockedMessage entry && !string.IsNullOrEmpty(entry.GetLockId()) && CodexCache.GetEntryForLock(entry.GetLockId()) != null)
                {
                    actName = STRINGS.MISC.NOTIFICATIONS.POIRESEARCHUNLOCKCOMPLETE.BUTTON_VIEW_LORE;
                    act = () => ManagementMenu.Instance.OpenCodexToLockId(entry.GetLockId(), true);
                }
            }
            h += HeadHeight;
            if (act != null || waiting > 0 || message is TutorialMessage)
            {
                h = DrawFoot(h + 18f, w, act, actName);
            }
            h += Foot;
            window.sizeDelta = new Vector2(Width, h);
            RectTransform band = PcKit.Band(window, Width, HeadHeight - 12f);
            using PcTheme.Scope titled = PcTheme.On(band != null ? PcSurface.Title : PcSurface.Page);
            float up = band != null ? 8f : 0f;
            LocText head = PcKit.Label(window, "Title", string.Empty, Side, 18f - up, Width - Side - 74f, 40f, 27f, T.T0, false, true);
            PcKit.SetFitted(head, title, Width - Side - 74f, 27f, 21f, 50f);
            PcButton close = PcKit.Button(window, "Close", Width - 18f - 36f, 20f - up, 36f, 36f, PcGlyphs.Cross, 18f, null, null, Close);
            close.IconTint = T.T2;
            close.Refresh();
        }

        /// <summary>A line for each Duplicant with points; 0 when none of them is here any more.</summary>
        private float DrawSkilled(RectTransform body, float w)
        {
            const float Row = 52f, RowGap = 6f;
            float y = 0f;
            foreach (MinionIdentity who in Components.LiveMinionIdentities.Items)
            {
                if (!skilled.Contains(who.GetProperName()) || !who.TryGetComponent(out MinionResume resume))
                {
                    continue;
                }
                RectTransform row = PcKit.Rect(body, "Duplicant", 0f, y, w, Row);
                PcWindow.Clickable(row, PcTheme.A(T.Ink, 0.055f), PcTheme.A(T.Ink, 0.14f), T.RadiusS, () =>
                {
                    Close();
                    ManagementMenu.Instance.OpenSkills(who);
                }).Refresh();
                PcKit.Tip(row.gameObject, PcMessagesText.OpenSkills);
                PcKit.Icon(row, "Face", PcPlaces.Face(who), 8f, 6f, 40f, 40f);
                PcKit.Label(row, "Name", UiText.Plain(who.GetProperName()), 60f, 0f, w - 130f, Row, 16.5f, T.T0, true);
                PcKit.Label(row, "Points", resume.AvailableSkillpoints.ToString(), w - 72f, 0f, 58f, Row, 16f, T.T2, true, false, TextAlignmentOptions.Right);
                y += Row + RowGap;
            }
            return y > 0f ? y - RowGap : 0f;
        }

        private static float DrawWorld(RectTransform body, float w, WorldContainer world)
        {
            const float Size = 84f;
            PcKit.Icon(body, "Planetoid", world.TryGetComponent(out ClusterGridEntity entity) ? entity.GetUISprite() : null, 0f, 0f, Size, Size);
            LocText name = PcKit.Label(body, "Name", string.Empty, Size + 16f, 0f, w - Size - 16f, Size, 29f, T.T0, false, true);
            PcKit.SetFitted(name, UiText.Plain(world.GetProperName()), w - Size - 16f, 29f, 24f, Size);
            return Size;
        }

        private static void ShowOnStarmap(ClusterGridEntity entity)
        {
            if (entity != null && ManagementMenu.Instance.OpenClusterMap())
            {
                ClusterMapScreen.Instance.SetTargetFocusPosition(entity.Location);
                if (entity.TryGetComponent(out KSelectable selectable))
                {
                    ClusterMapSelectTool.Instance.Select(selectable);
                }
            }
        }

        /// <summary>The first picture of the tutorial's video, from the game's own hidden window; a click plays it as there.</summary>
        private static float DrawVideo(RectTransform body, float w)
        {
            VideoWidget video = frame.GetComponentInChildren<VideoWidget>(true);
            if (video == null || video.renderTexture == null)
            {
                return 0f;
            }
            float h = Mathf.Round(w * 9f / 16f);
            RectTransform box = PcKit.Rect(body, "Video", 0f, 0f, w, h);
            UiKit.Image(box, Color.black, PcShapes.Fill(T.RadiusS, 0f), true);
            box.gameObject.AddComponent<Mask>();
            RawImage picture = UiKit.Fill(box, "Picture").gameObject.AddComponent<RawImage>();
            picture.texture = video.renderTexture;
            picture.raycastTarget = false;
            // Over the picture, whatever the theme: dark with a white sign.
            RectTransform play = PcKit.Rect(box, "Play", (w - 74f) / 2f, (h - 74f) / 2f, 74f, 74f);
            Image disc = UiKit.Image(play, new Color(0.04f, 0.05f, 0.08f, 0.78f), PcGlyphs.Disc);
            PcKit.Icon(play, "Sign", PcGlyphs.Play1, 22f, 20f, 34f, 34f, Color.white);
            PcButton button = box.gameObject.AddComponent<PcButton>();
            button.Clicked = video.Clicked;
            button.Hovered = over => disc.color = new Color(0.04f, 0.05f, 0.08f, over ? 0.95f : 0.78f);
            PcKit.Tip(box.gameObject, PcMessagesText.PlayVideo);
            return h + 16f;
        }

        /// <summary>The message as the game wrote it, its links working; it scrolls when the screen has no room for it.</summary>
        private static float DrawText(RectTransform body, float y, float w, float room)
        {
            string text = (message.GetMessageBody() ?? string.Empty).Trim();
            if (text.Length == 0)
            {
                return 0f;
            }
            LocText label = PcKit.Label(body, "Text", string.Empty, 0f, y, w, 40f, TextSize, T.T1, false, false, TextAlignmentOptions.TopLeft);
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            label.richText = true;
            label.lineSpacing = 12f;
            label.AllowLinks = true;
            UiKit.SetText(label, text);
            float h = Mathf.Ceil(label.GetPreferredValues(label.text, w, 0f).y);
            if (h > room)
            {
                UiScroll scroll = UiScroll.Create(body, "Scroll", 0f, y, w + 12f, room);
                PcKit.ThemeScrollbar(scroll);
                label.transform.SetParent(scroll.Content, false);
                h = Mathf.Ceil(label.GetPreferredValues(label.text, w - 8f, 0f).y);
                UiKit.Place(label.rectTransform, 0f, 0f, w - 8f, h);
                scroll.ContentHeight = h;
                return room;
            }
            UiKit.Place(label.rectTransform, 0f, y, w, h);
            return h;
        }

        /// <summary>What to do about it at the left, the next message at the right.</summary>
        private float DrawFoot(float y, float w, System.Action act, string actName)
        {
            PcKit.Rule(window, "Rule", Side, y, w, 1f);
            y += 16f;
            if (act != null)
            {
                PcWindow.TextButton(window, actName, null, Side, y, false, () =>
                {
                    Close();
                    act();
                }, out _);
            }
            else if (message is TutorialMessage)
            {
                System.Action turn = () =>
                {
                    frame.OnClickDontShowAgain();
                    Draw();
                };
                PcWindow.Switch(window, Side + 46f, y + 5f, Tutorial.ShouldShowTutorials, turn, null);
                RectTransform name = PcKit.Rect(window, "SwitchName", Side + 46f + 11f, y, 220f, 36f);
                PcWindow.Clickable(name, Color.clear, Color.clear, 0f, turn).Refresh();
                PcKit.Label(name, "Text", PcMessagesText.ShowTutorials, 0f, 0f, 220f, 36f, 16f, T.T1, true);
            }
            if (waiting > 0)
            {
                PcWindow.TextButton(window, string.Format(PcMessagesText.Next, waiting), null, Side + w, y, true, () =>
                {
                    Close();
                    OpenNext();
                }, out _);
            }
            return y + 36f;
        }
    }

    /// <summary>The message window's place in the screen stack: Esc closes it before what lies under it.</summary>
    internal sealed class PcMessageScreen : KScreen
    {
        public System.Action Close;

        public override float GetSortKey() => 35f;

        public override void OnKeyDown(KButtonEvent e)
        {
            if (!KInputManager.currentControllerIsGamepad && !e.Consumed && e.TryConsume(global::Action.Escape))
            {
                Close();
                return;
            }
            base.OnKeyDown(e);
        }

        public override void OnKeyUp(KButtonEvent e)
        {
            // A right click on it must not close what lies under it.
            if (GetMouseOver)
            {
                e.TryConsume(global::Action.MouseRight);
            }
            base.OnKeyUp(e);
        }
    }
}
