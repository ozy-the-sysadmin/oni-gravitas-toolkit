using System.Collections.Generic;
using System.Linq;
using GravitasToolkit.Core;
using OniKit.Ui;
using TMPro;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// A research is done: a panel rises from the build block and says what it unlocks. A click on a building takes it in hand
    /// as the build search does; anywhere else opens Research on that technology. Nothing here starts or queues a research:
    /// with an empty queue it only offers to open the window. It never lies over a window, an open build category or list, or
    /// the card of the building in hand: it waits, or steps aside and comes back. The game's own message has the sound.
    /// </summary>
    internal sealed class PcResearchNotice : PcPart
    {
        /// <summary>Enough for a player who comes back to several; the alerts keep them all.</summary>
        private const int MaxQueued = 8;

        private static readonly Rising notice = new Rising();

        public override string Name => "ResearchNotice";

        public override PcSurface Surface => PcSurface.Page;

        public override bool Stands => !PcLayout.StarmapOpen;

        /// <summary>A research was finished in this colony, now.</summary>
        public static void Done(Tech tech)
        {
            if (PcHudLayer.Shown && notice.Count < MaxQueued)
            {
                notice.Add(tech);
            }
        }

        public static void Drop() => notice.Clear();

        public override void Build(RectTransform root) => notice.Holder = root;

        public override void Forget() => notice.PutAway();

        private sealed class Rising : Notice<Tech>
        {
            private const float MinWidth = 560f;
            private const float Side = 16f;
            private const float TilesTop = 72f;
            private const float TileGap = 6f;
            private const float Picture = 54f;
            private const float MoreWidth = 62f;
            private const float Rise = 70f;
            private const int MostTiles = 5;

            /// <summary>With fewer than this, a name stands beside its picture, not under it.</summary>
            private const int FewTiles = 3;

            public RectTransform Holder;
            private RectTransform panel;
            private CanvasGroup group;
            private RectTransform time;
            private float top;

            protected override string Name => "PcHud.ResearchNotice";

            protected override float HoldSeconds => 7f;

            protected override RectTransform Panel => panel;

            protected override bool InTheWay => PcLayout.WindowOpen || PcLayout.BuildOpen || PcHudLayer.BuildingInHand || PcLayout.StarmapOpen;

            protected override bool Held => Holder == null || InTheWay || PauseScreen.Instance != null && PauseScreen.Instance.gameObject.activeInHierarchy;

            protected override bool Same(Tech a, Tech b) => a == b;

            /// <summary>The interface is drawn again or goes: the one shown comes back with it.</summary>
            public void PutAway()
            {
                StepAside();
                Holder = null;
            }

            protected override void Destroy()
            {
                UiKit.Destroy(panel);
                panel = null;
            }

            protected override void Place(float shown, float left)
            {
                panel.anchoredPosition = new Vector2(PcLayout.Margin, -(top + (1f - shown) * Rise));
                group.alpha = shown;
                time.anchorMax = new Vector2(left, 1f);
            }

            private static Sprite Glyph => Assets.GetSprite("OverviewUI_research_nav_icon");

            protected override bool Build(Tech tech)
            {
                PcResearchData.Entry entry = PcResearchData.Current.Of(tech);
                if (entry == null)
                {
                    return false;
                }
                using PcTheme.Scope onPage = PcTheme.On(PcSurface.Page);
                PcTheme t = PcKit.T;
                float w = Mathf.Max(PcLayout.SearchWidth + 20f, MinWidth);
                panel = PcKit.Panel(Holder, "Research", PcLayout.Margin, 0f, w, 100f, PcPanelKind.Solid);
                PcHoverCard.Cover(panel);
                group = panel.gameObject.AddComponent<CanvasGroup>();
                PcButton all = panel.gameObject.AddComponent<PcButton>();
                all.Silent = true;
                all.Clicked = () => Open(tech);
                PcKit.Tip(panel.gameObject, PcMessagesText.ClickToOpen);

                bool band = PcKit.Band(panel, w, TilesTop, t.Button) != null;
                using (PcTheme.On(band ? PcSurface.Title : PcSurface.Page))
                {
                    PcTheme top = PcKit.T;
                    PcKit.Icon(panel, "Icon", Glyph, Side, 15f, 44f, 44f, top.T1);
                    float textX = Side + 44f + 13f, textW = w - textX - 56f;
                    PcKit.Label(panel, "Done", PcMessagesText.ResearchDone, textX, 16f, textW, 16f, 14f, top.Pos, true);
                    LocText name = PcKit.Label(panel, "Name", string.Empty, textX, 35f, textW, 30f, 28f, top.T0, false, true);
                    PcKit.SetFitted(name, entry.Name, textW, 28f, 22f, 30f);
                    PcButton close = PcKit.Button(panel, "Close", w - 13f - 30f, 13f, 30f, 30f, PcGlyphs.Cross, 15f, null, null, Dismiss);
                    close.IconTint = top.T2;
                    if (band)
                    {
                        close.RestColour = top.ButtonOver;
                    }
                    close.Refresh();
                }

                float y = band ? TilesTop + Side - 4f : TilesTop;
                if (entry.Unlocks.Count > 0)
                {
                    y += DrawUnlocks(tech, entry.Unlocks, y, w - 2f * Side);
                }
                if (QueueEmpty)
                {
                    y += entry.Unlocks.Count > 0 ? 12f : 0f;
                    LocText empty = PcKit.Label(panel, "Empty", PcMessagesText.QueueEmpty, Side, y, w, 36f, 15.5f, t.Att, true);
                    empty.overflowMode = TextOverflowModes.Overflow;
                    PcWindow.TextButton(panel, PcMessagesText.OpenResearch, null, w - Side, y, true, () => Open(null), out PcButton open);
                    open.Silent = true;
                    y += 36f;
                }
                float h = y + Side;
                top = PcLayout.BarTop - 10f - h;
                UiKit.Place(panel, PcLayout.Margin, top, w, h);

                // The time left, along the bottom inside the corners.
                float inset = Mathf.Max(t.Radius, t.Cut);
                time = UiKit.Fill(PcKit.Rect(panel, "Time", inset, h - 5f, w - 2f * inset, 4f), "Left");
                UiKit.Image(time, t.Pos);
                return true;
            }

            private float DrawUnlocks(Tech tech, List<PcResearchData.Unlock> unlocks, float y, float w)
            {
                PcTheme t = PcKit.T;
                int shown = Mathf.Min(unlocks.Count, MostTiles), more = unlocks.Count - shown;
                bool few = shown < FewTiles;
                float room = more > 0 ? w - MoreWidth - TileGap : w;
                float tileW = (room - (shown - 1) * TileGap) / shown;
                float textW = few ? tileW - 12f - Picture - 12f - 12f : tileW - 12f;
                float most = few ? 16.5f : 14.5f;
                bool oneLine = unlocks.Take(shown).All(unlock => UiText.Width(unlock.Name, UiText.Body(15, t.T0, true)) * most / 15f <= textW);
                float nameH = few ? Picture : oneLine ? 22f : 44f;
                float h = few ? Picture + 10f : 8f + Picture + 5f + nameH + 5f;
                float size = PcKit.SizeFor(panel, unlocks.Take(shown).Select(unlock => (unlock.Name, textW, nameH)), most, -14f);
                for (int i = 0; i < shown; i++)
                {
                    PcResearchData.Unlock unlock = unlocks[i];
                    BuildingDef def = Placeable(unlock);
                    RectTransform tile = Tile(i * (tileW + TileGap), y, tileW, h, def != null ? () => Take(def, tech) : (System.Action)(() => Open(tech)));
                    PcKit.Icon(tile, "Picture", unlock.Icon, few ? 12f : (tileW - Picture) / 2f, few ? 5f : 8f, Picture, Picture);
                    LocText name = PcKit.Label(tile, "Name", string.Empty, few ? 12f + Picture + 12f : 6f, few ? 5f : 8f + Picture + 5f, textW, nameH,
                        size, t.T0, true, false, few ? TextAlignmentOptions.Left : TextAlignmentOptions.Top);
                    name.lineSpacing = -14f;
                    PcKit.SetLines(name, unlock.Name, false);
                    string hint = def != null ? PcMessagesText.ClickToBuild : PcMessagesText.ClickToOpen;
                    PcKit.Tip(tile.gameObject, unlock.Station != null ? string.Format(PcMessagesText.MadeAt, unlock.Station) + "\n" + hint : hint);
                }
                if (more > 0)
                {
                    RectTransform rest = Tile(w - MoreWidth, y, MoreWidth, h, () => Open(tech));
                    PcKit.Label(rest, "More", "+" + more, 0f, 0f, MoreWidth, h, 18f, t.T2, true, false, TextAlignmentOptions.Center);
                    PcKit.Tip(rest.gameObject, string.Join("\n", unlocks.Skip(shown).Select(unlock => "• " + unlock.Name)));
                }
                return h;
            }

            private RectTransform Tile(float x, float y, float w, float h, System.Action click)
            {
                PcTheme t = PcKit.T;
                RectTransform rt = PcKit.Rect(panel, "Tile", Side + x, y, w, h);
                PcWindow.Clickable(rt, PcTheme.A(t.Ink, 0.055f), PcTheme.A(t.Ink, 0.15f), t.RadiusS, click).Refresh();
                return rt;
            }

            /// <summary>The building, when it could be placed now.</summary>
            private static BuildingDef Placeable(PcResearchData.Unlock unlock)
            {
                BuildingDef def = unlock.Item != null ? Assets.GetBuildingDef(unlock.Item) : null;
                return def != null && PcBuildBlock.AllOffered().Contains(def) && PcBuildBlock.Buildable(def) ? def : null;
            }

            /// <summary>Nothing is being researched, there is something left to, and Research opens (it does not in a colony without a station).</summary>
            private static bool QueueEmpty => ManagementMenu.Instance.ResearchAvailable() && Research.Instance.GetActiveResearch() == null && Db.Get().Techs.resources.Exists(tech => !tech.IsComplete());

            private void Take(BuildingDef def, Tech tech)
            {
                if (!Standing)
                {
                    return;
                }
                if (!PcBuildBlock.Buildable(def))
                {
                    // The last of its material went meanwhile.
                    Open(tech);
                    return;
                }
                Leave();
                PcBuildBlock.Take(def);
            }

            private void Open(Tech tech)
            {
                if (Standing)
                {
                    Leave();
                    if (ManagementMenu.Instance.ResearchAvailable())
                    {
                        ManagementMenu.Instance.OpenResearch(tech?.Id);
                    }
                }
            }
        }
    }
}
