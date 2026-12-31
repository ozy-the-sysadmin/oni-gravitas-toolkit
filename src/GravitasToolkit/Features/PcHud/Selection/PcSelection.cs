using System;
using System.Collections.Generic;
using System.Linq;
using GravitasToolkit.Core;
using OniKit.Ui;
using STRINGS;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The selection card: what is selected, beside the right column (in its place on a small screen, the column steps
    /// aside). Name, state, tabs, and the game's buttons for it at the bottom. The game's details panel stays open and
    /// keeps choosing what applies to the object; it is only out of sight, and what the card does not draw itself is
    /// borrowed from it (<see cref="PcEmbed"/>), so nothing the game or another mod offers there is lost.
    /// </summary>
    internal sealed class PcSelection : PcPart
    {
        private enum Tab
        {
            Overview,
            Settings,
            Errands,
            Skills,
            About,
            Details,
            Material,
            Look,

            /// <summary>From here on, the tabs added to the game's panel, by their place in <see cref="PcGamePanel.Added"/>.</summary>
            Added,
        }

        private const float CardWidth = 480f;
        private const float RefreshSeconds = 0.25f;
        /// <summary>From this screen width on, the resources column keeps its place above the card.</summary>
        private const float RoomForColumn = 2000f;

        /// <summary>The card's tallest where the column stands above it.</summary>
        private const float TallestUnderColumn = 800f;
        private const float ActionHeight = 62f;
        private const float ActionText = 13.5f;
        private const float ActionLine = 18f;
        private const float TabIconSize = 24f;

        /// <summary>The game's "Storing: 1 / 2 kg" (Storage.capacityStatusItem): the card has it under Stored.</summary>
        private const string StoredStatus = "StorageLocker";

        private readonly PcEmbed body = new PcEmbed();
        private readonly PcSecondCard second = new PcSecondCard();
        private readonly List<Tab> tabs = new List<Tab>();

        /// <summary>A material, a loose item or a building site: with nothing to set and no vitals, its properties are the Overview and only the text about it is under Details.</summary>
        private bool plain;
        private readonly PcSelectionErrands errands = new PcSelectionErrands();
        private RectTransform root;
        private RectTransform card;
        private RectTransform embedHolder;
        private RectTransform content;
        private UiScroll scroll;
        private PcPage head;
        private PcPage page;
        private PcPage foot;
        private GameObject target;

        /// <summary>Its card went wrong: the game's own panel shows until something else is selected.</summary>
        private GameObject failed;
        private Tab tab;
        private List<SideScreenContent> drawn;
        private Tag tabOf;
        private bool renaming;
        private int shape;
        private float bodyHeight;
        private float ownHeight;
        private float nextRefresh;

        private const float HeadHeight = 112f;

        /// <summary>Tallest the card was for this target: it grows upwards and never shrinks, so its tabs stay under the pointer.</summary>
        private float tallest;

        private static WindowMove move;
        /// <summary>Left edge of the card's own place.</summary>
        private float dockX;

        private static PcTheme T => PcTheme.Current;

        /// <summary>The card as drawn now, or null.</summary>
        public static RectTransform Card { get; private set; }

        /// <summary>The card stands where it opens: in the bottom right corner, as the game's own panel.</summary>
        private static bool Docked => Card != null && !move.Moved;

        /// <summary>Top of the card in its own place, else the bottom of the screen: the column ends above it.</summary>
        public static float DockTop => Docked && !PcLayout.ListInColumn ? -Card.anchoredPosition.y : PcLayout.Height;

        /// <summary>Where the card ends: above the bar and what stands on it (sandbox tools, the priority row).</summary>
        private static float Lowest => Mathf.Min(PcLayout.BarTop, PcLayout.RightStackTop) - PcLayout.Gap;

        /// <summary>Room for the card's height. A wide screen keeps the column above it; on a small one a tall card takes its place.</summary>
        private static float Room
        {
            get
            {
                float all = Lowest - PcColumn.Top;
                bool shares = PcLayout.Width >= RoomForColumn && !PcLayout.ListInColumn && !move.Moved;
                return shares ? Mathf.Min(TallestUnderColumn, all - PcLayout.Gap - PcColumn.MinHeight) : all;
            }
        }

        /// <summary>Left edge of the card in its own place where it reaches further than the column, else of the column.</summary>
        public static float DockLeft => Docked ? Mathf.Min(PcLayout.ColumnLeft, Card.anchoredPosition.x) : PcLayout.ColumnLeft;

        private static DetailsScreen Game => DetailsScreen.Instance;

        public override string Name => "Selection";

        public override PcSurface Surface => PcSurface.Page;

        public override void HideGameParts(Action<Component> hide)
        {
            if (failed == null && !PcStarmap.Broken)
            {
                hide(Game);
            }
        }

        public override void Build(RectTransform holder) => root = holder;

        /// <summary>The object whose details the game shows, or null.</summary>
        private static GameObject Selected => Game != null && Game.gameObject.activeInHierarchy && Game.target != null ? Game.target : null;

        public override void Tick()
        {
            if (failed != null && failed == Selected)
            {
                return;
            }
            failed = null;
            try
            {
                Follow(PcLayout.WindowOpen || PcStarmap.Serves || PcStarmap.Broken ? null : Selected);
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        /// <summary>The card without its production part first; the game's own panel if that is not it.</summary>
        private void Fail(Exception e)
        {
            Log.WarnOnce("PcHud.Selection", e);
            if (PcProduction.GiveUp(target) || PcPlanter.GiveUp(target))
            {
                Redraw();
                return;
            }
            failed = Selected;
            Close();
            PcHudLayer.GiveBack(this);
        }

        /// <summary>Drawn again by a control in it.</summary>
        private void Redraw()
        {
            try
            {
                Draw();
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        private void Follow(GameObject now)
        {
            // Not "!=": a target that is destroyed (dug up, eaten, dead) equals null there, and its card would stay.
            if (!ReferenceEquals(now, target))
            {
                Close();
                target = now;
                if (now != null)
                {
                    Open();
                }
                return;
            }
            if (target == null)
            {
                return;
            }
            if (Input.GetMouseButtonUp(0))
            {
                // Rows a click opens get the theme's colours at once.
                nextRefresh = 0f;
                return;
            }
            if (Time.unscaledTime < nextRefresh)
            {
                body.Skin.Tick();
                second.Tick();
                return;
            }
            nextRefresh = Time.unscaledTime + RefreshSeconds;
            if (Shape() != shape)
            {
                if (!PcHold.Holds(card) && !PcHold.Holds(second.Card) && !PcProduction.Stepping)
                {
                    Draw();
                }
                return;
            }
            head.Refresh();
            page.Refresh();
            foot.Refresh();
            FitEmbedded();
            second.Fit();
        }

        private void Open()
        {
            renaming = false;
            PcSettings.Reset();
            PcMaterialFacts.Reset();
            // A natural tile, a gas or a liquid has none: its material.
            Tag kind = target.TryGetComponent(out KPrefabID id) ? id.PrefabTag : PcMatter.Of(target)?.tag ?? Tag.Invalid;
            ListTabs();
            if (kind != tabOf || !tabs.Contains(tab))
            {
                tab = tabs[0];
            }
            tabOf = kind;
            tallest = 0f;
            Draw();
        }

        private void Close()
        {
            body.GiveBack();
            second.Drop();
            PcGamePanel.Release();
            UiKit.Destroy(card);
            Card = card = embedHolder = content = null;
            scroll = null;
            page = head = foot = null;
            target = null;
        }

        public override void Forget()
        {
            failed = null;
            Close();
            root = null;
        }

        // ---- Tabs ----

        private bool IsPerson => target.TryGetComponent(out MinionIdentity _);

        /// <summary>A finished building: its first page has all there is to do and know, unless a long list fills it.</summary>
        private bool OnePage => PcDetails.Serves(target) && !PcSettings.FillPage();

        private static bool Offers(DetailsScreen.SidescreenTabTypes type) => Game.CanObjectDisplayTabOfType(Game.target, type);

        private void ListTabs()
        {
            tabs.Clear();
            plain = false;
            bool settings = PcSettings.Screens().Count > 0;
            if (IsPerson)
            {
                tabs.AddRange(new[] { Tab.Overview, Tab.Errands, Tab.Skills, Tab.About });
                if (settings)
                {
                    tabs.Add(Tab.Settings);
                }
            }
            else if (OnePage)
            {
                tabs.Add(Tab.Settings);
                if (errands.Any(target))
                {
                    tabs.Add(Tab.Errands);
                }
            }
            else
            {
                bool alive = target.TryGetComponent(out CreatureBrain _) || Klei.AI.ModifiersExtensions.GetAmounts(target) != null && !target.TryGetComponent(out Building _) || PcVent.Serves(target);
                alive &= !PcMatter.Serves(target);
                if (PcAssign.OnItem(target))
                {
                    alive = true;
                    settings = PcSettings.Screens().Any(screen => screen.GetType() != typeof(AssignableSideScreen));
                }
                if (alive)
                {
                    tabs.Add(Tab.Overview);
                    settings &= !PcSettings.OnlyButtons() && PcSettings.Screens().Exists(screen => !(screen is LoreBearerSideScreen));
                }
                // One of the two: what there is to set stands on the Overview.
                if (settings && !alive)
                {
                    tabs.Add(Tab.Settings);
                }
                plain = !settings && !alive && !PcDetails.Serves(target);
                if (plain)
                {
                    tabs.Add(Tab.Overview);
                }
                else if (!settings && !alive)
                {
                    tabs.Add(Tab.Details);
                }
                // With nothing to set, only what has errands waiting shows the tab.
                if (PcGamePanel.Valid(PcGamePanel.Chores, target) && (settings && !PcPod.Serves(target) || errands.Any(target)))
                {
                    tabs.Add(Tab.Errands);
                }
                if (settings || alive || plain)
                {
                    tabs.Add(Tab.Details);
                }
                if (!PcDetails.Serves(target) && Offers(DetailsScreen.SidescreenTabTypes.Material))
                {
                    tabs.Add(Tab.Material);
                }
            }
            if (Offers(DetailsScreen.SidescreenTabTypes.Blueprints))
            {
                tabs.Add(Tab.Look);
            }
            for (int i = 0; i < PcGamePanel.Added.Count; i++)
            {
                if (PcGamePanel.Valid(PcGamePanel.Added[i], target))
                {
                    tabs.Add(Tab.Added + i);
                }
            }
        }

        private static string AddedId(Tab of) => PcGamePanel.Added[of - Tab.Added];

        private string TabName(Tab of)
        {
            if (of >= Tab.Added)
            {
                return PcGamePanel.TabName(AddedId(of));
            }
            switch (of)
            {
                case Tab.Overview: return PcSelectionText.Overview;
                case Tab.Settings: return IsPerson ? (string)PcSelectionText.Equipment : PcSettings.TabName();
                case Tab.Errands: return PcSelectionText.Errands;
                case Tab.Skills: return PcSelectionText.Skills;
                case Tab.About: return PcSelectionText.About;
                case Tab.Material: return PcSelectionText.Material;
                case Tab.Look: return PcSelectionText.Look;
                default: return PcSelectionText.Details;
            }
        }

        /// <summary>The game fills what this tab needs.</summary>
        private void Prepare()
        {
            switch (tab)
            {
                case Tab.Overview when !plain:
                    PcGamePanel.Keep(target, PcGamePanel.Info);
                    break;
                case Tab.About:
                    PcGamePanel.Keep(target, PcGamePanel.Person, PcGamePanel.Properties);
                    break;
                case Tab.Skills:
                    PcGamePanel.Keep(target, PcGamePanel.Person);
                    break;
                case Tab.Settings when OnePage:
                case Tab.Overview:
                case Tab.Details:
                    PcGamePanel.Keep(target, PcGamePanel.Properties, PcGamePanel.Info);
                    break;
                default:
                    if (tab >= Tab.Added)
                    {
                        PcGamePanel.Keep(target, AddedId(tab));
                    }
                    else
                    {
                        PcGamePanel.Keep(target);
                    }
                    break;
            }
            DetailsScreen.SidescreenTabTypes side = tab == Tab.Material ? DetailsScreen.SidescreenTabTypes.Material
                : tab == Tab.Look ? DetailsScreen.SidescreenTabTypes.Blueprints : DetailsScreen.SidescreenTabTypes.Config;
            if (Game.selectedSidescreenTabID != side)
            {
                Game.SelectSideScreenTab(side);
            }
        }

        private int SettingsShape()
        {
            int n = 1;
            n = n * 31 + PcSettings.ButtonShape(target);
            foreach (SideScreenContent screen in PcSettings.Screens())
            {
                n = (n * 31 + screen.GetInstanceID()) * 31 + PcSettings.Shape(screen, target);
            }
            foreach (Tag tag in PcSettings.Stored(target))
            {
                n += tag.GetHash() * (PcSettings.HasCondition(target, tag) ? 3 : 1);
            }
            if (PcProduction.Serves(target))
            {
                n = n * 31 + PcProduction.Shape(target);
            }
            return n;
        }

        /// <summary>A number that changes when the card must be drawn again (not when a value in it changes).</summary>
        private int Shape()
        {
            Prepare();
            ListTabs();
            int n = tab.GetHashCode();
            foreach (Tab one in tabs)
            {
                n = n * 31 + (int)one;
            }
            n = n * 31 + target.GetProperName().GetHashCode();
            foreach (KIconButtonMenu.ButtonInfo button in Actions())
            {
                n = n * 31 + (button.text ?? string.Empty).GetHashCode() + (button.isInteractable ? 1 : 0);
            }
            n = n * 31 + StatusShape() + (PcSettings.Prioritised(target) ? 1 : 0);
            switch (tab)
            {
                case Tab.Overview when !plain: n = (n * 31 + PcGamePanel.Shape(PcGamePanel.Info)) * 31 + (IsPerson ? errands.ShapeNext(target) : SettingsShape()); break;
                case Tab.Skills: n = n * 31 + PcGamePanel.Shape(PcGamePanel.Person); break;
                case Tab.About: n = (n * 31 + PcGamePanel.Shape(PcGamePanel.Person)) * 31 + PcGamePanel.Shape(PcGamePanel.Properties); break;
                case Tab.Settings when !OnePage:
                    n = n * 31 + SettingsShape();
                    if (PcDetails.Serves(target))
                    {
                        n = n * 31 + PcCircuit.Shape(target);
                    }
                    break;
                case Tab.Settings:
                case Tab.Overview:
                case Tab.Details:
                    n = (n * 31 + PcGamePanel.Shape(PcGamePanel.Properties)) * 31 + PcGamePanel.Shape(PcGamePanel.Info);
                    if (tab == Tab.Settings)
                    {
                        n = (n * 31 + SettingsShape()) * 31 + errands.ShapeWaiting(target);
                    }
                    if (PcDetails.Serves(target))
                    {
                        n = n * 31 + PcDetails.Shape(target);
                    }
                    break;
                case Tab.Errands: n = n * 31 + errands.Shape(target); break;
            }
            if (tab >= Tab.Added)
            {
                n = n * 31 + PcPerks.Shape(target);
            }
            n = n * 31 + PcInside.Shape(target);
            if (PcVent.Serves(target))
            {
                n = (n * 31 + PcVent.Shape(target)) * 31 + PcSettings.ButtonShape(target);
            }
            if (PcPod.Serves(target))
            {
                n = n * 31 + PcPod.Shape();
            }
            return (n * 31 + (Game.sideScreen2.activeSelf ? 1 : 0)) * 31 + Mathf.RoundToInt(Lowest + PcLayout.Width) + (PcLayout.ListInColumn ? 1 : 0) + (move != null && move.Moved ? 2 : 0);
        }

        // ---- Drawing ----

        private void Draw()
        {
            using PcTheme.Scope onPage = PcTheme.On(PcSurface.Page);
            float offset = scroll != null ? scroll.Offset : 0f;
            body.GiveBack();
            PcSettings.HoldSearch(root);
            second.Drop();
            UiKit.Destroy(card);
            embedHolder = null;
            ListTabs();
            if (!tabs.Contains(tab))
            {
                tab = tabs[0];
            }
            Prepare();
            dockX = (PcLayout.ListInColumn ? PcLayout.ColumnLeft - PcLayout.Gap : PcLayout.Right) - CardWidth;
            Card = card = PcKit.Panel(root, "Card", dockX, PcColumn.Top, CardWidth, 200f, PcPanelKind.Solid);
            PcHoverCard.Cover(card);
            move = WindowMove.Title(card, HeadHeight, "Card");
            move.Placed = () => second.Follow();
            RectTransform band = PcKit.Band(card, CardWidth, HeadHeight);
            using (PcTheme.On(band != null ? PcSurface.Title : PcSurface.Page))
            {
                head = new PcPage(card, CardWidth);
                DrawHeader();
            }
            if (band != null)
            {
                band.sizeDelta = new Vector2(band.sizeDelta.x, head.Y - T.Edge);
            }
            if (PcPod.Serves(target))
            {
                BelowBand();
                PcPod.DrawPrintables(card, head, target, CardWidth);
            }
            float above = head.Y;
            DrawStrip();
            if (PcVent.Serves(target) && PcSettings.OnlyButtons() && PcSettings.ButtonShape(target) != 0)
            {
                if (head.Y == above)
                {
                    BelowBand();
                }
                PcSettings.DrawButtons(head, target, Redraw, true);
                head.Space(6f);
            }
            if (PcInside.Serves(target))
            {
                if (head.Y == above && !PcPod.Serves(target))
                {
                    BelowBand();
                }
                PcInside.Draw(card, head, target, CardWidth, () => shape = 0);
            }
            float top = tabs.Count > 1 ? DrawTabs(head.Y) : DrawNoTabs(head.Y);
            float bottom = FootHeight();
            float room = Room - top - bottom;
            scroll = UiScroll.Create(card, "Body", 0f, top, CardWidth, room);
            PcKit.ThemeScrollbar(scroll);
            content = scroll.Content;
            page = new PcPage(content, CardWidth - UiScroll.BarWidth);
            PcSideCard.Begin();
            bool onePage = OnePage;
            DrawBody();
            bool side = PcSideCard.End();
            if (onePage && !OnePage)
            {
                // A setting only the game can show, seen for the first time: it gets the page.
                Draw();
                return;
            }
            page.Space(12f);
            ownHeight = page.Y;
            FitEmbedded();
            scroll.SetOffset(PcMaterialFacts.Opened(out float at) ? at : offset + PcProduction.Shift());
            PcProduction.Reveal(scroll);
            PcPlanter.Reveal(scroll);
            second.Draw(root, card, page.Width - 20f, Lowest);
            if (second.Card != null)
            {
                // The game's own list took the place.
                PcSideCard.Close();
            }
            else if (side)
            {
                second.DrawOwn(root, card, CardWidth, Lowest, (own, top2) => PcSideCard.DrawHead(own, top2, CardWidth, Redraw), PcSideCard.Draw);
            }
            PcSettings.DropHeldSearch(root);
            if (second.Card == null && tab >= Tab.Added && PcPerks.OpenOn(target))
            {
                second.DrawOwn(root, card, CardWidth, Lowest, (own, top2) => PcPerks.DrawHead(own, top2, CardWidth, Redraw), own => PcPerks.Draw(own, Redraw));
            }
            if (second.Card == null && (tab == Tab.Details || tab == Tab.Settings) && PcCircuit.Open && PcDetails.Serves(target) && PcCircuit.Of(target) != ushort.MaxValue)
            {
                GameObject of = target;
                second.DrawOwn(root, card, CardWidth, Lowest, (own, top2) => PcCircuit.DrawHead(own, top2, of, CardWidth, Redraw), own => PcCircuit.Draw(own, of, Redraw));
            }
            shape = Shape();
            nextRefresh = Time.unscaledTime + RefreshSeconds;
        }

        /// <summary>The card is as tall as its content, up to the bottom bar.</summary>
        private void FitEmbedded()
        {
            using PcTheme.Scope onPage = PcTheme.On(PcSurface.Page);
            float embedded = embedHolder != null ? body.Fit() : 0f;
            if (embedHolder != null)
            {
                body.Skin.Scan();
                body.Skin.Tick();
            }
            float all = ownHeight + embedded + (embedded > 0f ? 12f : 0f);
            if (Mathf.Abs(all - bodyHeight) < 1f && scroll.ContentHeight == all)
            {
                return;
            }
            bodyHeight = all;
            scroll.ContentHeight = all;
            if (embedHolder != null)
            {
                embedHolder.sizeDelta = new Vector2(embedHolder.sizeDelta.x, embedded);
            }
            RectTransform view = (RectTransform)scroll.transform;
            float top = -view.anchoredPosition.y;
            float bottom = FootHeight();
            float h = Mathf.Min(move.Moved ? all : Mathf.Max(all, tallest - top - bottom), Room - top - bottom);
            view.sizeDelta = new Vector2(view.sizeDelta.x, h);
            tallest = top + h + bottom;
            card.sizeDelta = new Vector2(CardWidth, tallest);
            card.anchoredPosition = new Vector2(dockX, -(move.Moved ? PcColumn.Top : Lowest - tallest));
            DrawFoot(top + h);
        }

        private void DrawHeader()
        {
            RectTransform portrait = PcKit.Rect(card, "Portrait", 18f, 16f, 82f, 82f);
            UiKit.Image(portrait, T.Portrait, PcShapes.Fill(12f, 0f), true);
            if (target.TryGetComponent(out Building building))
            {
                // The game's Information, which the card leaves out.
                PcKit.Tip(portrait.gameObject, building.DescFlavour + "\n\n" + building.Desc);
            }
            Tuple<Sprite, Color> picture = Picture();
            using (PcTheme.On(PcSurface.Page))
            {
                PcKit.Icon(portrait, "Picture", picture?.first, 6f, 6f, 70f, 70f, picture?.second);
            }

            float right = CardWidth - 14f - 32f;
            HeadButton(right, PcGlyphs.Cross, PcSelectionText.Close, Game.DeselectAndClose);
            if (Game.CodexEntryButton.isInteractable)
            {
                right -= 37f;
                HeadButton(right, Assets.GetSprite("OverviewUI_database_icon"), PcSelectionText.Database, Game.CodexEntryButton_OnClick);
            }
            if (Game.PinResourceButton.gameObject.activeSelf)
            {
                right -= 37f;
                HeadButton(right, PcGlyphs.Lens, PcSelectionText.FindResource, Game.PinResourceButton_OnClick);
            }
            bool nameable = Game.TabTitle.userEditable;
            if (nameable && !renaming)
            {
                right -= 37f;
                HeadButton(right, PcGlyphs.Pen, PcSelectionText.Rename, () =>
                {
                    renaming = true;
                    Draw();
                });
            }
            float nameW = right - 114f - 10f;
            string name = UiText.Plain(target.GetProperName());
            if (renaming)
            {
                RectTransform box = PcKit.Rect(card, "Rename", 110f, 18f, nameW + 4f, 38f);
                UiKit.Image(box, T.FieldBack(0.4f), PcShapes.Fill(8f, 0f), true);
                UiKit.Image(UiKit.Fill(box, "Edge"), T.Focus, PcShapes.Outline(8f, 0f, 1.5f));
                TMP_InputField field = PcPage.Field(box, name, string.Empty, 40, 8f, nameW - 12f, 38f, TextAlignmentOptions.Left);
                field.onEndEdit.Listen(typed =>
                {
                    if (renaming && target != null)
                    {
                        renaming = false;
                        Game.OnNameChanged(typed.Trim());
                        shape = 0;
                    }
                });
                field.ActivateInputField();
            }
            else
            {
                LocText title = PcKit.Label(card, "Name", string.Empty, 114f, 16f, nameW, 44f, 31f, T.T0, false, true);
                PcKit.SetFitted(title, name, nameW, 31f, 23f, 50f);
            }
            float subW = CardWidth - 114f - 18f;
            LocText sub = PcKit.Label(card, "Subtitle", string.Empty, 114f, 66f, subW, 24f, 16f, T.T2);
            string shown = null;
            head.Every(() =>
            {
                string text = Subtitle();
                if (text != shown)
                {
                    shown = text;
                    PcKit.SetFitted(sub, text, subW, 16f, 13f, 34f);
                }
            });
            if (HasState)
            {
                DrawState(subW);
                head.Space(6f);
            }
            head.Space(HeadHeight);
        }

        private bool HasState => !IsPerson && (PcProduction.Serves(target) || PcVent.Serves(target) || PcSite.Serves(target) || PcCritter.Serves(target) || PcDetails.HasState(target));

        private string State(out Color colour)
        {
            return target != null && PcProduction.Serves(target) ? PcProduction.State(target, out colour) : target != null && PcVent.Serves(target) ? PcVent.State(target, out colour)
                : target != null && PcSite.Serves(target) ? PcSite.State(target, out colour) : target != null && PcCritter.Serves(target) ? PcCritter.State(target, out colour) : PcDetails.State(target, out colour);
        }

        /// <summary>What a building or a vent is at: a dot and a word under its name.</summary>
        private void DrawState(float w)
        {
            Image dot = PcKit.Icon(card, "StateDot", PcGlyphs.Dot, 114f, 94f, 10f, 10f);
            LocText label = PcKit.Label(card, "StateText", string.Empty, 131f, 88f, w - 17f, 22f, 16f, T.T2, true);
            string shown = null;
            head.Every(() =>
            {
                string text = State(out Color colour);
                dot.color = label.color = colour;
                if (text != shown)
                {
                    shown = text;
                    UiKit.SetText(label, text);
                }
            });
        }

        private void HeadButton(float x, Sprite icon, string tooltip, System.Action click)
        {
            PcButton button = PcKit.Button(card, tooltip, x, 14f, 32f, 32f, icon, 17f, null, tooltip, click);
            button.IconTint = T.T2;
            button.Refresh();
        }

        private Tuple<Sprite, Color> Picture()
        {
            if (target.TryGetComponent(out MinionIdentity who))
            {
                return new Tuple<Sprite, Color>(PcPlaces.Face(who), Color.white);
            }
            // The marks of an order have no picture of their own: the order's sign.
            Tag id = target.TryGetComponent(out KPrefabID kind) ? kind.PrefabTag : Tag.Invalid;
            string sign = id == MovePickupablePlacerConfig.ID ? "action_control" : id == DigPlacerConfig.ID ? "icon_action_dig" : id == MopPlacerConfig.ID ? "icon_action_mop" : null;
            if (sign != null)
            {
                return new Tuple<Sprite, Color>(Assets.GetSprite(sign), T.T1);
            }
            ICellSelectionProxy cell = target.GetComponent<ICellSelectionProxy>();
            return cell != null && cell.Element != null ? Def.GetUISprite(cell.Element) : Def.GetUISprite(target);
        }

        private string Subtitle()
        {
            if (target == null)
            {
                return string.Empty;
            }
            if (target.TryGetComponent(out MinionResume resume))
            {
                return resume.AvailableSkillpoints > 0 ? string.Format(PcSelectionText.PointsToSpend, resume.AvailableSkillpoints) : resume.GetSkillsSubtitle();
            }
            if (PcMatter.Serves(target))
            {
                return PcMatter.Subtitle(target);
            }
            if (PcSite.Serves(target))
            {
                return PcSelectionText.BuildingSite;
            }
            ICellSelectionProxy cell = target.GetComponent<ICellSelectionProxy>();
            if (cell != null && cell.Element != null)
            {
                return UiText.Plain(cell.Element.GetMaterialCategoryTag().ProperName());
            }
            if (!target.TryGetComponent(out PrimaryElement material) || material.Element == null)
            {
                return UiText.Plain(Game.TabTitle.subtextText != null ? Game.TabTitle.subtextText.text : string.Empty);
            }
            string temperature = GameUtil.GetFormattedTemperature(material.Temperature);
            if (target.TryGetComponent(out CreatureBrain _))
            {
                string nature = target.HasTag(GameTags.Creatures.Wild) ? CREATURES.MODIFIERS.WILD.NAME : CREATURES.MODIFIERS.TAME.NAME;
                // A critter's temperature is among its vitals.
                return PcCritter.Serves(target) ? nature : string.Format(PcSelectionText.Subtitle, nature, temperature);
            }
            int pile = PcAssign.PileSize(target);
            string what = pile > 1 ? string.Format(PcSelectionText.InPile, pile) : target.TryGetComponent(out Pickupable _) ? GameUtil.GetFormattedMass(material.Mass) : UiText.Plain(material.Element.name);
            return string.Format(PcSelectionText.Subtitle, what, temperature);
        }

        // ---- State ----

        /// <summary>What is wrong with it; for a Duplicant the worst, or without trouble what they are doing.</summary>
        private void DrawStrip()
        {
            if (!IsPerson)
            {
                DrawProblems();
                return;
            }
            StatusItemGroup.Entry? worst = Worst();
            if (worst != null)
            {
                StatusItemGroup.Entry entry = worst.Value;
                bool danger = IsDanger(entry);
                Strip(danger ? PcTheme.A(T.Danger, 0.17f) : PcTheme.A(T.Att, 0.13f), danger ? T.Danger : T.Att, null, entry.GetName, null, danger, () => entry.OnClick(), entry.item.GetTooltip(entry.data));
            }
            else if (errands.Current(target) != null)
            {
                Strip(PcTheme.A(T.Ink, 0.05f), Color.clear, () => errands.CurrentIcon(target), () => errands.Current(target), () => errands.Shift(target), false, null, null);
            }
        }

        private static bool IsDanger(StatusItemGroup.Entry entry) => entry.item.notificationType == NotificationType.Bad || entry.item.notificationType == NotificationType.DuplicantThreatening;

        private static bool IsProblem(StatusItemGroup.Entry entry) => IsDanger(entry) || entry.item.notificationType == NotificationType.BadMinor;

        private StatusItemGroup Group => target.TryGetComponent(out KSelectable selectable) ? selectable.GetStatusItemGroup() : null;

        /// <summary>
        /// Its states that no other part of the card tells: the problems (in the box under the header), or the others (under
        /// Details), in the game's order.
        /// </summary>
        private List<StatusItemGroup.Entry> States(bool problems)
        {
            List<StatusItemGroup.Entry> states = new List<StatusItemGroup.Entry>();
            StatusItemGroup group = Group;
            bool orders = PcProduction.Serves(target);
            bool pod = PcPod.Serves(target), building = PcDetails.Serves(target), vent = PcVent.Serves(target), matter = PcMatter.Serves(target), site = PcSite.Serves(target), critter = PcCritter.Serves(target);
            bool stored = PcSettings.Screens().Any(screen => screen is CapacityControlSideScreen);
            for (int i = 0; group != null && i < group.Count; i++)
            {
                StatusItemGroup.Entry entry = group[i];
                if (IsProblem(entry) == problems && !entry.item.showInHoverCardOnly && !(stored && entry.item.Id == StoredStatus) && !(pod && PcPod.Tells(entry.item)) && !(orders && PcProduction.Tells(target, entry))
                    && !(matter && PcMatter.Tells(entry.item)) && !(site && PcSite.Tells(entry.item)) && !(critter && PcCritter.Tells(target, entry)) && !(!problems && (building && PcDetails.Tells(target, entry.item) || vent && PcVent.Tells(entry.item))))
                {
                    states.Add(entry);
                }
            }
            return states.OrderBy(entry => problems ? IsDanger(entry) ? 0 : 1 : entry.category != null && entry.category.Id == "Main" ? 0 : 1).ToList();
        }

        private void BelowBand() => head.Space(T.Band.a > 0f ? 14f : 0f);

        /// <summary>All that is wrong with it in one box, the dangers first.</summary>
        private void DrawProblems()
        {
            List<StatusItemGroup.Entry> problems = States(true);
            if (problems.Count == 0)
            {
                return;
            }
            if (!PcPod.Serves(target))
            {
                BelowBand();
            }
            const float x = 14f, textX = 44f;
            float w = CardWidth - 28f;
            Color edge = IsDanger(problems[0]) ? T.Danger : T.Att;
            RectTransform box = PcKit.Rect(card, "State", x, head.Y, w, 10f);
            UiKit.Image(box, PcTheme.A(edge, IsDanger(problems[0]) ? 0.17f : 0.13f), PcShapes.Fill(T.RadiusS, 0f), true);
            float y = 4f;
            foreach (StatusItemGroup.Entry entry in problems)
            {
                RectTransform row = PcKit.Rect(box, "Problem", 3f, y, w - 6f, 10f);
                LocText label = PcKit.Label(row, "Text", string.Empty, textX - 3f, 0f, w - textX - 12f, 20f, 17f, T.T0, true);
                label.textWrappingMode = TextWrappingModes.Normal;
                label.overflowMode = TextOverflowModes.Overflow;
                string first = PcSite.Problem(target, entry);
                UiKit.SetText(label, first);
                float textH = Mathf.Ceil(label.GetPreferredValues(first, w - textX - 12f, 0f).y);
                float h = textH + 12f;
                UiKit.Place(row, 3f, y, w - 6f, h);
                UiKit.Place(label.rectTransform, textX - 3f, 6f, w - textX - 12f, textH);
                PcButton button = row.gameObject.AddComponent<PcButton>();
                button.Back = UiKit.Image(row, Color.clear, PcShapes.Fill(8f, 0f), true);
                button.RestColour = Color.clear;
                button.HoverColour = entry.item.statusItemClickCallback != null ? PcTheme.A(T.Ink, 0.08f) : Color.clear;
                button.Clicked = entry.item.statusItemClickCallback != null ? entry.OnClick : (System.Action)null;
                if (IsDanger(entry))
                {
                    PcColumnMarks.Danger(row, 10f, (h - 22f) / 2f, 22f);
                }
                else
                {
                    PcColumnMarks.Attention(row, 16f, (h - 10f) / 2f, 10f);
                }
                ToolTip tip = row.gameObject.AddOrGet<ToolTip>();
                tip.OnToolTip = () => entry.item.GetTooltip(entry.data);
                head.Every(() => UiKit.SetText(label, PcSite.Problem(target, entry)));
                y += h;
            }
            box.sizeDelta = new Vector2(w, y + 4f);
            PcKit.Plate(box, "Edge", 0f, 0f, 3f, y + 4f, edge);
            head.Space(y + 16f);
        }

        /// <summary>The states that are no problem, as lines; those the game lets the player click stay buttons.</summary>
        private void DrawStates()
        {
            List<StatusItemGroup.Entry> states = States(false);
            if (states.Count == 0)
            {
                return;
            }
            page.Section(PcSelectionText.Status);
            foreach (StatusItemGroup.Entry entry in states)
            {
                RectTransform row = PcGamePanel.TextRow(page, entry.GetName(), entry.GetName, entry.item.statusItemClickCallback != null ? entry.OnClick : (System.Action)null);
                ToolTip tip = row.gameObject.AddOrGet<ToolTip>();
                tip.OnToolTip = () => entry.item.GetTooltip(entry.data);
            }
        }

        private StatusItemGroup.Entry? Worst()
        {
            StatusItemGroup group = Group;
            StatusItemGroup.Entry? worst = null;
            for (int i = 0; group != null && i < group.Count; i++)
            {
                StatusItemGroup.Entry entry = group[i];
                if (IsDanger(entry))
                {
                    return entry;
                }
                if (worst == null && entry.item.notificationType == NotificationType.BadMinor)
                {
                    worst = entry;
                }
            }
            return worst;
        }

        private int StatusShape()
        {
            if (IsPerson)
            {
                StatusItemGroup.Entry? worst = Worst();
                return worst != null ? worst.Value.item.Id.GetHashCode() : errands.Current(target) != null ? 1 : 0;
            }
            int n = 0;
            foreach (StatusItemGroup.Entry entry in States(true))
            {
                n = n * 31 + entry.item.Id.GetHashCode();
            }
            if (tab == Tab.Details || tab == Tab.Overview || tab == Tab.Settings && OnePage)
            {
                foreach (StatusItemGroup.Entry entry in States(false))
                {
                    n = n * 31 + entry.item.Id.GetHashCode();
                }
            }
            return n;
        }

        private void Strip(Color back, Color edge, Func<Sprite> icon, Func<string> text, Func<string> small, bool danger, System.Action click, string tooltip)
        {
            BelowBand();
            const float x = 14f;
            float w = CardWidth - 28f;
            float textX = icon != null ? 54f : 44f;
            RectTransform rt = PcKit.Rect(card, "State", x, head.Y, w, 10f);
            LocText label = PcKit.Label(rt, "Text", string.Empty, textX, 0f, w - textX - 12f, 20f, 17f, T.T0, true);
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            string first = UiText.Plain(text());
            UiKit.SetText(label, first);
            float textH = Mathf.Ceil(label.GetPreferredValues(first, w - textX - 12f, 0f).y);
            float h = textH + (small != null ? 24f : 0f) + 18f;
            UiKit.Place(rt, x, head.Y, w, h);
            UiKit.Place(label.rectTransform, textX, 9f, w - textX - 12f, textH);
            Image fill = UiKit.Image(rt, back, PcShapes.Fill(T.RadiusS, 0f), true);
            if (edge.a > 0f)
            {
                PcKit.Plate(rt, "Edge", 0f, 0f, 3f, h, edge);
                if (danger)
                {
                    PcColumnMarks.Danger(rt, 13f, (h - 22f) / 2f, 22f);
                }
                else
                {
                    PcColumnMarks.Attention(rt, 18f, (h - 10f) / 2f, 10f);
                }
            }
            if (icon != null)
            {
                Image picture = PcKit.Icon(rt, "Icon", icon(), 14f, (h - 28f) / 2f, 28f, 28f);
                head.Every(() =>
                {
                    picture.sprite = icon();
                    picture.enabled = picture.sprite != null;
                });
            }
            LocText under = small != null ? PcKit.Label(rt, "Small", small(), textX, 9f + textH + 3f, w - textX - 12f, 20f, 15f, T.T2) : null;
            head.Every(() =>
            {
                UiKit.SetText(label, UiText.Plain(text() ?? string.Empty));
                if (under != null)
                {
                    UiKit.SetText(under, small());
                }
            });
            if (click != null)
            {
                PcButton button = rt.gameObject.AddComponent<PcButton>();
                button.Back = fill;
                button.RestColour = back;
                button.HoverColour = PcTheme.A(back, back.a + 0.08f);
                button.Clicked = click;
            }
            PcKit.Tip(rt.gameObject, tooltip);
            head.Space(h + 12f);
        }

        // ---- Tabs row ----

        /// <summary>One page has no tabs, only the line above it.</summary>
        private float DrawNoTabs(float y)
        {
            if (T.Band.a <= 0f)
            {
                PcKit.Rule(card, "TabsRule", 0f, y, CardWidth, 1f);
            }
            return y + 1f;
        }

        private void Open(Tab picked)
        {
            tab = picked;
            scroll.SetOffset(0f);
            Draw();
        }

        private float DrawTabs(float y)
        {
            if (T.Band.a <= 0f)
            {
                PcKit.Rule(card, "TabsRule", 0f, y, CardWidth, 1f);
            }
            const float size = 16.5f;
            float gap = 22f;
            float total = tabs.Sum(one => UiText.Width(TabName(one), UiText.Body(17, T.T0, true)) + gap) - gap;
            // With no room for all names, an added tab shows its picture, as the game does beside the name.
            bool icons = total - 12f * (tabs.Count - 1) > CardWidth - 40f;
            if (icons)
            {
                total -= tabs.Where(one => one >= Tab.Added).Sum(one => UiText.Width(TabName(one), UiText.Body(17, T.T0, true)) - TabIconSize);
            }
            if (total > CardWidth - 40f)
            {
                gap = Mathf.Max(10f, gap - (total - CardWidth + 40f) / (tabs.Count - 1));
            }
            float x = 20f;
            foreach (Tab one in tabs)
            {
                Tab picked = one;
                bool on = one == tab;
                bool added = one >= Tab.Added;
                Sprite icon = added && icons ? PcGamePanel.TabIcon(AddedId(one)) : null;
                float w = icon != null ? TabIconSize : UiText.Width(TabName(one), UiText.Body(17, T.T0, true));
                const float side = 6f;
                RectTransform rt = PcKit.Rect(card, "Tab " + TabName(one), x - side, y + 1f, w + 2f * side, 42f);
                PcButton button = rt.gameObject.AddComponent<PcButton>();
                button.Back = UiKit.Image(rt, Color.clear, null, true);
                button.RestColour = Color.clear;
                button.HoverColour = PcTheme.A(T.Ink, 0.06f);
                button.Clicked = () => Open(picked);
                if (icon != null)
                {
                    PcKit.Icon(rt, "Icon", icon, side, (42f - TabIconSize) / 2f, TabIconSize, TabIconSize, on ? T.T0 : T.T2);
                }
                else
                {
                    PcKit.Label(rt, "Text", TabName(one), side, 0f, w + 6f, 42f, size, on ? T.T0 : T.T2, true).overflowMode = TextOverflowModes.Overflow;
                }
                if (added)
                {
                    PcMirror.Tip(rt.gameObject, PcGamePanel.TabTip(AddedId(one)));
                }
                if (on)
                {
                    PcKit.Plate(rt, "On", 6f, 39f, w, 3f, T.Acc);
                }
                x += w + gap;
            }
            PcKit.Rule(card, "TabsEnd", 0f, y + 43f, CardWidth, 1f);
            return y + 44f;
        }

        // ---- Pages ----

        private void DrawBody()
        {
            switch (tab)
            {
                case Tab.Overview when PcVent.Serves(target):
                    PcVent.Draw(page, target);
                    DrawStates();
                    if (!PcSettings.OnlyButtons() && !DrawSettings())
                    {
                        BorrowSettings();
                    }
                    break;
                case Tab.Overview when PcAssign.OnItem(target):
                    bool whole = DrawSettings();
                    PcAssign.Draw(page, target, Redraw);
                    if (!whole)
                    {
                        BorrowSettings();
                    }
                    break;
                case Tab.Overview when PcCritter.Serves(target):
                    bool mine = DrawSettings();
                    PcCritter.Draw(page, target);
                    DrawStates();
                    PcCritter.DrawMore(page, target);
                    if (!mine)
                    {
                        BorrowSettings();
                    }
                    break;
                case Tab.Overview when PcSite.Serves(target):
                    PcSite.Draw(page, target, DrawOther);
                    break;
                case Tab.Overview when PcMatter.Serves(target):
                    PcMatter.Draw(page, target);
                    DrawOther();
                    break;
                case Tab.Overview when plain:
                    DrawProperties();
                    DrawInfo();
                    break;
                case Tab.Overview:
                    float empty = page.Y;
                    bool all = IsPerson || DrawSettings();
                    PcGamePanel.DrawVitals(page, target, Redraw);
                    if (IsPerson)
                    {
                        errands.DrawNext(page, target);
                    }
                    DrawInfo();
                    if (all && page.Y == empty)
                    {
                        // A seed: nothing but the game's text about it.
                        PcGamePanel.Draw(page, PcGamePanel.Panel<SimpleInfoScreen>(PcGamePanel.Info).infoPanel);
                    }
                    if (!all)
                    {
                        BorrowSettings();
                    }
                    break;
                case Tab.Settings when OnePage:
                    bool ours = true;
                    PcDetails.Draw(page, target, Redraw, () =>
                    {
                        errands.DrawFirst(page, target, () => Open(Tab.Errands));
                        ours = DrawSettings();
                    }, DrawOther);
                    if (!ours)
                    {
                        BorrowSettings();
                    }
                    break;
                case Tab.Settings:
                    if (PcDetails.Serves(target))
                    {
                        PcDetails.DrawShort(page, target, Redraw);
                    }
                    if (!DrawSettings())
                    {
                        BorrowSettings();
                    }
                    break;
                case Tab.Errands:
                    errands.Draw(page, target);
                    break;
                case Tab.Skills:
                    DrawSkills();
                    break;
                case Tab.About:
                    MinionPersonalityPanel person = PcGamePanel.Panel<MinionPersonalityPanel>(PcGamePanel.Person);
                    foreach (CollapsibleDetailContentPanel section in PcGamePanel.Sections(PcGamePanel.Person))
                    {
                        if (section != person.attributesPanel && section != person.resumePanel)
                        {
                            PcGamePanel.Draw(page, section);
                        }
                    }
                    CollapsibleDetailContentPanel immune = PcGamePanel.Panel<AdditionalDetailsPanel>(PcGamePanel.Properties).immuneSystemPanel;
                    if (immune.gameObject.activeSelf)
                    {
                        PcGamePanel.Draw(page, immune);
                    }
                    break;
                case Tab.Details when PcDetails.Serves(target):
                    PcDetails.Draw(page, target, Redraw, null, DrawOther);
                    break;
                case Tab.Details when PcSite.Serves(target):
                    if (!plain)
                    {
                        PcSite.Draw(page, target, DrawOther);
                    }
                    PcSite.DrawAbout(page);
                    break;
                case Tab.Details when PcMatter.Serves(target):
                    if (!plain)
                    {
                        PcMatter.Draw(page, target);
                        DrawOther();
                    }
                    PcMatter.DrawAbout(page, target);
                    break;
                case Tab.Details:
                    if (!plain)
                    {
                        DrawProperties();
                    }
                    CollapsibleDetailContentPanel about = PcGamePanel.Panel<SimpleInfoScreen>(PcGamePanel.Info).infoPanel;
                    if (about.gameObject.activeSelf)
                    {
                        PcGamePanel.Draw(page, about);
                    }
                    if (!tabs.Contains(Tab.Overview) || PcVent.Serves(target) || PcAssign.OnItem(target))
                    {
                        DrawInfo();
                    }
                    break;
                case Tab.Material:
                    Borrow(DetailsScreen.SidescreenTabTypes.Material);
                    break;
                case Tab.Look:
                    Borrow(DetailsScreen.SidescreenTabTypes.Blueprints);
                    break;
                default:
                    Borrow((RectTransform)PcGamePanel.Panel<TargetPanel>(AddedId(tab)).transform, PcGamePanel.Width, true);
                    break;
            }
        }

        private void DrawProperties()
        {
            foreach (CollapsibleDetailContentPanel section in PcGamePanel.Sections(PcGamePanel.Properties))
            {
                PcGamePanel.Draw(page, section);
            }
        }

        /// <summary>
        /// The game's Status panel without what the card shows elsewhere: vitals (meters), the description (Details, or About),
        /// the states in our own list, without the problems. A Duplicant's many states go last.
        /// </summary>
        private void DrawInfo()
        {
            bool person = IsPerson;
            SimpleInfoScreen info = PcGamePanel.Panel<SimpleInfoScreen>(PcGamePanel.Info);
            foreach (CollapsibleDetailContentPanel section in PcGamePanel.Sections(PcGamePanel.Info).OrderBy(section => person && section == info.statusItemPanel))
            {
                if (section == info.statusItemPanel && !person)
                {
                    if (!PcVent.Serves(target))
                    {
                        DrawStates();
                    }
                }
                else if (section != info.vitalsPanel && section != info.infoPanel)
                {
                    PcGamePanel.Draw(page, section);
                }
            }
        }

        /// <summary>After a page of ours: the states and sections of the game's Status panel it does not have.</summary>
        private void DrawOther()
        {
            DrawStates();
            SimpleInfoScreen info = PcGamePanel.Panel<SimpleInfoScreen>(PcGamePanel.Info);
            foreach (CollapsibleDetailContentPanel section in PcGamePanel.Sections(PcGamePanel.Info))
            {
                Transform rooms = section == info.infoPanel ? section.Content.Find("RoomClass") : null;
                if (rooms != null && rooms.gameObject.activeSelf)
                {
                    // "Category:" and its lines.
                    string[] lines = UiText.Plain(rooms.GetComponentInChildren<LocText>().text).Trim().Split('\n');
                    string kinds = string.Join(", ", lines.Skip(1).Select(line => line.Trim().TrimStart('•').Trim()));
                    page.Section(null);
                    page.Row(lines[0].TrimEnd(':'), () => kinds);
                }
                else if (section != info.statusItemPanel && section != info.vitalsPanel && !PcDetails.Replaces(info, section, target))
                {
                    PcGamePanel.Draw(page, section);
                }
            }
        }

        private void DrawSkills()
        {
            MinionPersonalityPanel person = PcGamePanel.Panel<MinionPersonalityPanel>(PcGamePanel.Person);
            foreach (CollapsibleDetailContentPanel section in new[] { person.attributesPanel, person.resumePanel })
            {
                if (section.gameObject.activeSelf)
                {
                    PcGamePanel.Draw(page, section);
                }
            }
            page.Section(null);
            page.Button(PcSelectionText.OpenSkills, null, true, () => ManagementMenu.Instance.OpenSkills(target.GetComponent<MinionIdentity>()));
        }

        /// <summary>The settings drawn in the card's look; false when one is left that only the game can show (<see cref="BorrowSettings"/>).</summary>
        private bool DrawSettings()
        {
            List<SideScreenContent> screens = PcSettings.Screens();
            drawn = screens.OrderBy(PcSettings.Order).Where(screen => PcSettings.Draw(page, screen, target, Redraw)).ToList();
            PcSettings.Borrows(screens.Except(drawn));
            return drawn.Count == screens.Count;
        }

        /// <summary>The game's own controls for the settings left, at the end of the page.</summary>
        private void BorrowSettings()
        {
            Borrow(DetailsScreen.SidescreenTabTypes.Config);
            foreach (SideScreenContent screen in drawn)
            {
                body.Hide(screen.transform);
            }
        }

        private void Borrow(DetailsScreen.SidescreenTabTypes type) => Borrow((RectTransform)Game.GetTabOfType(type).bodyInstance.transform, PcEmbed.GameWidth, false);

        private void Borrow(RectTransform piece, float gameWidth, bool readOnly)
        {
            page.Space(12f);
            embedHolder = PcKit.Rect(content, "Borrowed", 10f, page.Y, page.Width - 20f, 10f);
            body.Take(piece, embedHolder, page.Width - 20f, gameWidth, readOnly);
        }

        // ---- Priority and actions ----

        private const float PriorityHeight = 46f;

        /// <summary>What stays at the bottom on every tab: the priority, where it has one, and the game's buttons.</summary>
        private float FootHeight()
        {
            float actions = ActionsHeight();
            return PcSettings.Prioritised(target) ? PriorityHeight + Mathf.Max(actions, 12f) : actions;
        }

        /// <summary>The game's buttons for what is selected.</summary>
        internal static List<KIconButtonMenu.ButtonInfo> Actions()
        {
            UserMenuScreen menu = RootMenu.Instance != null ? RootMenu.Instance.userMenu : null;
            List<KIconButtonMenu.ButtonInfo> actions = menu != null && menu.selected == Game.target ? new List<KIconButtonMenu.ButtonInfo>(menu.buttonInfos) : new List<KIconButtonMenu.ButtonInfo>();
            if (Game.target != null && Game.target.TryGetComponent(out MinionIdentity who))
            {
                actions.Add(ScreenButton(ManagementMenu.Instance.jobsInfo, () => PcPrioritiesWindow.OpenOn(who)));
                actions.Add(ScreenButton(ManagementMenu.Instance.scheduleInfo, () => PcScheduleWindow.OpenOn(who)));
            }
            return actions;
        }

        private static KIconButtonMenu.ButtonInfo ScreenButton(ManagementMenu.ManagementMenuToggleInfo screen, System.Action open)
        {
            return new KIconButtonMenu.ButtonInfo(screen.icon, PcScreensBar.TitleCase(UiText.Plain(screen.text)), open);
        }

        /// <summary>As many in a row as leave their names on one line.</summary>
        private static int PerRow(List<KIconButtonMenu.ButtonInfo> actions)
        {
            int count = actions.Count;
            if (count <= 3 || count == 6)
            {
                return Mathf.Min(count, 3);
            }
            if (count > 5)
            {
                return 4;
            }
            float widest = actions.Max(ActionTextWidth);
            return widest < ActionWidth(count) - 6f ? count : 3;
        }

        private static float ActionsHeight()
        {
            List<KIconButtonMenu.ButtonInfo> actions = Actions();
            return actions.Count == 0 ? 0f : Mathf.Ceil(actions.Count / (float)PerRow(actions)) * (RowHeight(actions) + 7f) + 17f;
        }

        private static float ActionWidth(int perRow) => (CardWidth - 28f - 7f * (perRow - 1)) / perRow;

        /// <summary>All buttons are taller when a name needs two lines.</summary>
        private static float RowHeight(List<KIconButtonMenu.ButtonInfo> actions)
        {
            float room = ActionWidth(PerRow(actions)) - 6f;
            return ActionHeight + (actions.Any(action => ActionTextWidth(action) > room) ? ActionLine : 0f);
        }

        private static float ActionTextWidth(KIconButtonMenu.ButtonInfo action) => UiText.Width(UiText.Plain(action.text), UiText.Body(14, T.T2, true)) * ActionText / 14f;

        private void DrawFoot(float y)
        {
            Transform old = card.Find("Actions");
            if (old != null)
            {
                old.SetParent(null, false);
                UnityEngine.Object.Destroy(old.gameObject);
            }
            List<KIconButtonMenu.ButtonInfo> actions = Actions();
            float height = FootHeight();
            RectTransform bar = PcKit.Rect(card, "Actions", 0f, y, CardWidth, height);
            foot = new PcPage(bar, CardWidth);
            if (height == 0f)
            {
                return;
            }
            PcKit.Rule(bar, "Rule", 0f, 0f, CardWidth, 1f);
            float top = 12f;
            if (PcSettings.Prioritised(target))
            {
                foot.Space(top);
                PcSettings.DrawPriority(foot, target);
                top += PriorityHeight;
            }
            if (actions.Count == 0)
            {
                return;
            }
            int perRow = PerRow(actions);
            float w = ActionWidth(perRow);
            float h = RowHeight(actions);
            // The game puts the button used least (deconstruct) first; at the end it is out of the way.
            List<KIconButtonMenu.ButtonInfo> order = actions.Where(a => !IsRemoval(a)).Concat(actions.Where(IsRemoval)).ToList();
            for (int i = 0; i < order.Count; i++)
            {
                DrawAction(bar, order[i], 14f + (i % perRow) * (w + 7f), top + (i / perRow) * (h + 7f), w, h);
            }
        }

        private static bool IsRemoval(KIconButtonMenu.ButtonInfo action) => action.iconName == "action_deconstruct";

        private static void DrawAction(RectTransform bar, KIconButtonMenu.ButtonInfo action, float x, float y, float w, float h)
        {
            RectTransform rt = PcKit.Rect(bar, "Action " + action.text, x, y, w, h);
            PcButton button = rt.gameObject.AddComponent<PcButton>();
            button.Back = UiKit.Image(rt, Color.clear, PcShapes.Fill(T.RadiusS, 0f), true);
            // A theme with buttons of its own on a page has them here too.
            bool own = T.Section.a > 0f && action.isInteractable;
            button.RestColour = own ? T.Button : PcTheme.A(T.Ink, action.isInteractable ? 0.055f : 0.02f);
            button.HoverColour = own ? T.ButtonOver : PcTheme.A(T.Ink, action.isInteractable ? 0.14f : 0.02f);
            using PcTheme.Scope on = PcTheme.On(own ? PcSurface.Button : PcSurface.Page);
            button.Clicked = action.isInteractable ? action.onClick : null;
            button.Refresh();
            float alpha = action.isInteractable ? 1f : 0.4f;
            PcKit.Icon(rt, "Icon", string.IsNullOrEmpty(action.iconName) ? null : Assets.GetSprite(action.iconName), (w - 24f) / 2f, 8f, 24f, 24f, PcTheme.A(T.T0, alpha));
            LocText label = PcKit.Label(rt, "Text", string.Empty, 3f, 34f, w - 6f, h - 36f, ActionText, PcTheme.A(IsRemoval(action) ? T.Bad : T.T2, alpha), true, false, TextAlignmentOptions.Center);
            PcKit.SetLines(label, UiText.Plain(action.text), false);
            PcKit.Tip(rt.gameObject, action.onToolTip != null ? action.onToolTip() : action.GetTooltipText());
        }
    }
}
