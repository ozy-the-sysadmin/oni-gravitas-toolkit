using System;
using System.Collections.Generic;
using GravitasToolkit.Features.SteamDeck.Hud;
using OniKit.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The right column (mock "rightColumn"): one panel under the screens bar and the overlays. The asteroid strip (every discovered
    /// asteroid in the game's world-hotkey order, the current one ringed in the accent, a red triangle or an amber dot
    /// for the worst diagnostic, the hotkey under each; a click switches as the game's world selector does), the
    /// current asteroid's name and Duplicant count, the rockets landed on, orbiting or flying to it, then three tabs:
    /// Resources, Critters and Plants (<see cref="PcColumnList"/>: what the player pinned, everything behind "See all").
    /// With a single asteroid (base game) the strip is left out.
    /// At rest (mouse elsewhere) the panel is thin glass with its faint texts raised to the secondary colour, so the
    /// values stay readable over the world; under the mouse it is full glass.
    /// It ends above what stands over the bar on the right (the priority row while a tool is active,
    /// <see cref="PcLayout.RightStackTop"/>) and above the selection card or the game's details panel (<see cref="PcLayout.DetailsTop"/>), and shrinks or grows when that moves.
    /// Replaces: the world selector, the colony diagnostics and the pinned resources panels (shrunk). The
    /// diagnostics are left to the alerts and the strip's marks (owner's decision, 2026-12-23: no "Needs" tab).
    /// </summary>
    internal sealed class PcColumn : PcPart
    {
        public const float Width = 392f;
        internal const float Top = PcLayout.UnderScreens + PcLayout.OverlaysHeight + 8f;
        private const float MaxHeight = 942f;
        private const float RefreshSeconds = 1f;
        private const int MaxRockets = 3;

        internal enum Tab
        {
            Resources,
            Critters,
            Plants,
        }

        private RectTransform holder;
        private RectTransform panel;
        private Image fill;
        private RectTransform content;
        private RectTransform backing;
        private Tab tab = Tab.Resources;
        private bool hovered;
        private float nextRefresh;
        private int structure;
        private float builtHeight;
        private readonly List<int> asteroids = new List<int>();
        private readonly List<PcColumnData.Rocket> rockets = new List<PcColumnData.Rocket>();
        private readonly List<LocText> faint = new List<LocText>();
        private readonly List<LocText> rockStatus = new List<LocText>();
        private LocText dupes;
        /// <summary>The pinnable lists, by tab.</summary>
        private readonly PcColumnList[] lists = { new PcResourceList(), new PcCritterList(), new PcPlantList() };

        public override string Name => "Column";

        public override PcSurface Surface => PcSurface.Open;

        public override bool Stands => !PcStarmap.Serves;

        public override void HideGameParts(Action<Component> hide)
        {
            hide(WorldSelector.Instance);
            hide(ColonyDiagnosticScreen.Instance);
            hide(PinnedResourcesPanel.Instance);
        }

        public override void Build(RectTransform root)
        {
            holder = root;
            foreach (PcColumnList list in lists)
            {
                list.Redraw = Draw;
            }
            Draw();
        }

        private WorldContainer World => ClusterManager.Instance != null ? ClusterManager.Instance.activeWorld : null;

        internal const float MinHeight = 290f;

        private static float Room => Mathf.Min(PcLayout.RightStackTop, PcLayout.DetailsTop) - PcLayout.Gap - Top;

        private float Height => Mathf.Clamp(Room, MinHeight, MaxHeight);

        /// <summary>A number that changes when the column's frame must be drawn again (world, asteroids, rockets, tab, room).</summary>
        private int Structure()
        {
            WorldContainer world = World;
            int n = world != null ? world.id + 1 : 0;
            PcColumnData.Asteroids(asteroids);
            foreach (int id in asteroids)
            {
                // The strip's marks follow each asteroid's worst diagnostic.
                n = n * 31 + id;
                n = n * 31 + (asteroids.Count > 1 ? (int)PcColumnData.Worst(id) : 0);
            }
            n = n * 31 + (asteroids.Count <= 1 && world != null ? (int)PcColumnData.Worst(world.id) : 0);
            PcColumnData.Rockets(world, rockets, MaxRockets);
            n = n * 31 + rockets.Count;
            foreach (PcColumnData.Rocket r in rockets)
            {
                n = n * 31 + r.Craft.GetInstanceID();
            }
            n = n * 31 + (int)tab;
            n = n * 31 + Mathf.RoundToInt(Height);
            return n;
        }

        private void Draw()
        {
            if (panel != null)
            {
                UnityEngine.Object.Destroy(panel.gameObject);
            }
            faint.Clear();
            rockStatus.Clear();
            PcTheme t = PcKit.T;
            structure = Structure();
            WorldContainer world = World;
            float height = builtHeight = Height;
            float x = PcLayout.Right - Width;
            PcLayout.ColumnLeft = x;
            panel = PcKit.Panel(holder, "Column", x, Top, Width, height, hovered ? PcPanelKind.Glass : PcPanelKind.Rest, out fill);
            PcHover hover = panel.gameObject.AddComponent<PcHover>();
            hover.Changed = OnHover;
            float y = 10f;
            if (asteroids.Count > 1)
            {
                DrawAsteroids(world);
                y = 66f;
            }
            else
            {
                y = 6f;
            }
            // Name and Duplicants.
            bool band = t.Band.a > 0f;
            if (band)
            {
                RectTransform strip = PcKit.Rect(panel, "NameBand", 0f, y + 1f, Width, 36f);
                UiKit.Image(strip, t.Band, PcShapes.Fill(t.RadiusS, 0f));
                PcKit.PieceFrame(strip);
            }
            LocText name = PcKit.Label(panel, "World", world != null ? world.GetProperName() : string.Empty, band ? 12f : 18f, y, Width - 160f, 36f, band ? 23f : 28f, t.T0, false, true);
            if (asteroids.Count <= 1 && world != null)
            {
                // No strip of asteroids to carry the mark.
                RectTransform mark = PcKit.Rect(panel, "Warnings", name.rectTransform.anchoredPosition.x + Mathf.Min(name.preferredWidth, Width - 184f) + 6f, y + 8f, 22f, 22f);
                DrawMark(mark, world.id, 1f, 2f);
            }
            dupes = PcKit.Label(panel, "Dupes", string.Empty, Width - (band ? 152f : 156f), y + 8f, 140f, 22f, 14.5f, band ? t.T0 : t.T3, true, false, TextAlignmentOptions.Right);
            if (!band)
            {
                faint.Add(dupes);
            }
            y += 44f;
            // From under the name's band to the end of the list (FitToContent), behind all that stands there.
            backing = t.Backing.a > 0f ? PcKit.Rect(panel, "Backing", 0f, y - 8f, Width, 0f) : null;
            if (backing != null)
            {
                UiKit.Image(backing, t.Backing);
                backing.SetAsFirstSibling();
            }
            foreach (PcColumnData.Rocket r in rockets)
            {
                DrawRocket(r, y);
                y += 30f;
            }
            y += 6f;
            DrawTabs(y);
            y += 52f;
            content = PcKit.Rect(panel, "Content", 0f, y, Width, height - y - 8f);
            lists[(int)tab].Draw(content, faint);
            FitToContent(y, height);
            ApplyRest();
            Refresh();
        }

        /// <summary>Ends the panel 14 below its lowest content (the mock's column is as tall as what it lists).</summary>
        private void FitToContent(float contentTop, float height)
        {
            float bottom = 0f;
            foreach (RectTransform child in content)
            {
                if (child.gameObject.activeSelf)
                {
                    bottom = Mathf.Max(bottom, -child.anchoredPosition.y + child.rect.height);
                }
            }
            float fitted = Mathf.Min(height, contentTop + bottom + 14f);
            panel.sizeDelta = new Vector2(panel.sizeDelta.x, fitted);
            content.sizeDelta = new Vector2(content.sizeDelta.x, fitted - contentTop - 8f);
            if (backing != null)
            {
                backing.sizeDelta = new Vector2(backing.sizeDelta.x, fitted + backing.anchoredPosition.y);
            }
        }

        private void DrawAsteroids(WorldContainer current)
        {
            PcTheme t = PcKit.T;
            // The mock's 9 asteroids share 372 units; fewer keep its pitch (about 46) from the left.
            float pitch = Mathf.Min(46f, (Width - 20f) / asteroids.Count);
            for (int i = 0; i < asteroids.Count; i++)
            {
                int id = asteroids[i];
                WorldContainer w = ClusterManager.Instance.GetWorld(id);
                ClusterGridEntity entity = w != null ? w.GetComponent<ClusterGridEntity>() : null;
                bool here = current != null && id == current.id;
                float cx = 10f + i * pitch;
                float cw = pitch - 2f;
                RectTransform cell = PcKit.Rect(panel, "Asteroid" + i, cx, 10f, cw, 54f);
                Image back = UiKit.Image(cell, here ? t.Lit : Color.clear, PcShapes.Fill(t.RadiusS, 0f), true);
                UiKit.Image(UiKit.Fill(cell, "Ring"), here ? t.LitRing : Color.clear, PcShapes.Outline(t.RadiusS, 0f, 2f));
                float icon = Mathf.Min(t.Keys ? 28f : 34f, cw - 4f);
                PcKit.Icon(cell, "Icon", entity != null ? entity.GetUISprite() : null, (cw - icon) / 2f, t.Keys ? 6f : (54f - icon) / 2f, icon, icon);
                string key = i < 10 && t.Keys ? PcKeys.Of(global::Action.SwitchActiveWorld1 + i) : string.Empty;
                LocText keyLabel = PcKit.Label(cell, "Key", key, 0f, 36f, cw, 16f, 13f, t.T2, true, false, TextAlignmentOptions.Center);
                keyLabel.overflowMode = TextOverflowModes.Overflow;
                Mark(cell, PcColumnData.Worst(id), cw - 14f, -3f);
                PcButton button = cell.gameObject.AddComponent<PcButton>();
                button.Back = here ? null : back;
                button.Plain = true;
                int target = id;
                button.Clicked = () => GoTo(target);
                button.RightClicked = () =>
                {
                    if (HideAlerts.On)
                    {
                        PcColumnData.HideWarnings(target);
                    }
                };
                if (!here)
                {
                    button.Refresh();
                }
                if (w != null)
                {
                    cell.gameObject.AddOrGet<ToolTip>().OnToolTip = () => AsteroidTip(w);
                }
            }
        }

        private static bool Mark(Transform parent, ColonyDiagnostic.DiagnosticResult.Opinion worst, float x, float y)
        {
            if (worst >= ColonyDiagnostic.DiagnosticResult.Opinion.Normal || worst == ColonyDiagnostic.DiagnosticResult.Opinion.Unset)
            {
                return false;
            }
            if (PcColumnData.IsDanger(worst))
            {
                PcColumnMarks.Danger(parent, x, y, 15f);
            }
            else
            {
                PcColumnMarks.Attention(parent, x + 2f, y + 4f, 10f);
            }
            return true;
        }

        /// <summary>The mark by itself, with what the asteroid's button says and does.</summary>
        private static void DrawMark(RectTransform box, int world, float x, float y)
        {
            if (!Mark(box, PcColumnData.Worst(world), x, y))
            {
                return;
            }
            Image back = UiKit.Image(box, Color.clear, null, true);
            PcButton button = box.gameObject.AddComponent<PcButton>();
            button.Back = back;
            button.Plain = true;
            button.HoverColour = Color.clear;
            button.RightClicked = () =>
            {
                if (HideAlerts.On)
                {
                    PcColumnData.HideWarnings(world);
                }
            };
            box.gameObject.AddOrGet<ToolTip>().OnToolTip = () => AsteroidTip(ClusterManager.Instance.GetWorld(world));
        }

        /// <summary>Its name, and why it is marked.</summary>
        private static string AsteroidTip(WorldContainer world)
        {
            if (world == null)
            {
                return string.Empty;
            }
            List<ColonyDiagnostic> warnings = PcColumnData.Warnings(world.id);
            string tip = world.GetProperName();
            foreach (ColonyDiagnostic d in warnings)
            {
                tip += "\n• " + DeckColumn.Name(d) + ": " + DeckColumn.Message(d.LatestResult.GetFormattedMessage());
            }
            return warnings.Count > 0 && HideAlerts.On ? tip + "\n\n" + PcColumnText.HideWarnings : tip;
        }

        private static void GoTo(int id)
        {
            ClusterManager cm = ClusterManager.Instance;
            if (cm == null || id == cm.activeWorldId)
            {
                return;
            }
            WorldContainer world = cm.GetWorld(id);
            if (world != null && world.IsDiscovered)
            {
                // As the world hotkeys do (CameraController.OnKeyDown).
                ManagementMenu.Instance?.CloseClusterMap();
                CameraController.Instance.ActiveWorldStarWipe(id);
            }
        }

        private void DrawRocket(PcColumnData.Rocket r, float y)
        {
            PcTheme t = PcKit.T;
            RectTransform row = PcKit.Rect(panel, "Rocket", 10f, y, Width - 20f, 28f);
            UiKit.Image(row, Color.clear, PcShapes.Fill(t.RadiusS, 0f), true);
            PcKit.Icon(row, "Icon", r.Craft.GetUISprite(), 6f, 4f, 24f, 20f);
            float statusW = 150f;
            float nameW = Width - 20f - 46f - statusW;
            LocText name = PcKit.Label(row, "Name", string.Empty, 40f, 0f, nameW, 28f, 14.5f, t.T1, true);
            PcKit.SetFitted(name, r.Craft.Name, nameW, 14.5f, 11.5f, 28f);
            LocText status = PcKit.Label(row, "Status", r.Status, Width - 20f - statusW - 6f, 4f, statusW, 20f, 13.5f, r.Moving ? t.Pos : t.T3, true, false, TextAlignmentOptions.Right);
            rockStatus.Add(status);
            if (!r.Moving)
            {
                faint.Add(status);
            }
            Clustercraft craft = r.Craft;
            PcButton button = row.gameObject.AddComponent<PcButton>();
            button.Back = row.GetComponent<Image>();
            button.Plain = true;
            button.Clicked = () =>
            {
                // As the game's world selector's rocket rows: to the rocket's interior.
                WorldContainer inside = craft != null && craft.ModuleInterface != null ? craft.ModuleInterface.GetInteriorWorld() : null;
                if (inside != null && inside.IsDiscovered)
                {
                    GoTo(inside.id);
                }
            };
            button.Refresh();
        }

        private void DrawTabs(float y)
        {
            PcTheme t = PcKit.T;
            bool filled = t.Tabs.a > 0f;
            if (filled)
            {
                RectTransform strip = PcKit.Rect(panel, "TabBand", 0f, y + 1f, Width, 38f);
                UiKit.Image(strip, t.Tabs, PcShapes.Fill(t.RadiusS, 0f));
                PcKit.PieceFrame(strip);
            }
            RectTransform bar = PcKit.Rect(panel, "Tabs", 8f, y, Width - 16f, 40f);
            if (!filled)
            {
                PcKit.Rule(bar, "Line", 0f, 39f, Width - 16f, 1f);
            }
            string[] names = { PcColumnText.TabResources, PcColumnText.TabCritters, PcColumnText.TabPlants };
            float x = 0f;
            RectTransform[] tabs = new RectTransform[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                Tab which = (Tab)i;
                bool on = which == tab;
                RectTransform rt = PcKit.Rect(bar, "Tab" + i, x, 0f, 100f, 40f);
                LocText label = PcKit.Strong(rt, "Name", names[i], 11f, 10f, 200f, 20f, 15f, 17f, on ? t.T0 : filled ? t.T1 : t.T2);
                label.overflowMode = TextOverflowModes.Overflow;
                float w = PcKit.Width(label, names[i]);
                float tw = 11f + w + 11f;
                rt.sizeDelta = new Vector2(tw, 40f);
                tabs[i] = rt;
                UiKit.Image(rt, Color.clear, null, true);
                if (on)
                {
                    RectTransform under = PcKit.Rect(rt, "Under", 0f, filled ? 3f : 38f, tw, filled ? 34f : 2f);
                    UiKit.Image(under, filled ? t.TabOn : t.Acc);
                    under.SetAsFirstSibling();
                }
                else if (!filled)
                {
                    faint.Add(label);
                }
                PcButton button = rt.gameObject.AddComponent<PcButton>();
                button.Plain = true;
                button.Clicked = () =>
                {
                    if (tab != which)
                    {
                        tab = which;
                        Draw();
                    }
                };
                x += tw;
            }
            Squeeze(tabs, x - (Width - 16f));
        }

        /// <summary>Takes <paramref name="excess"/> units off the tabs' side padding (longer names, translations).</summary>
        private static void Squeeze(RectTransform[] tabs, float excess)
        {
            if (excess <= 0f)
            {
                return;
            }
            float side = Mathf.Min(9f, excess / (2f * tabs.Length));
            float x = 0f;
            foreach (RectTransform rt in tabs)
            {
                foreach (RectTransform child in rt)
                {
                    if (child.name == "Under")
                    {
                        child.sizeDelta = new Vector2(child.sizeDelta.x - 2f * side, child.sizeDelta.y);
                    }
                    else
                    {
                        child.anchoredPosition -= new Vector2(side, 0f);
                    }
                }
                rt.sizeDelta = new Vector2(rt.sizeDelta.x - 2f * side, rt.sizeDelta.y);
                rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
                x += rt.sizeDelta.x;
            }
        }

        private void OnHover(bool over)
        {
            if (hovered == over)
            {
                return;
            }
            hovered = over;
            ApplyRest();
        }

        /// <summary>Rest: thin glass, faint texts raised to the secondary colour; hovered: full glass, faint texts faint.</summary>
        private void ApplyRest()
        {
            PcTheme t = PcKit.T;
            if (fill != null && !t.PanelOf("Column", out _))
            {
                fill.color = PcKit.PanelColour(hovered ? PcPanelKind.Glass : PcPanelKind.Rest);
            }
            Color c = hovered ? t.T3 : t.T2;
            foreach (LocText label in faint)
            {
                if (label != null)
                {
                    label.color = c;
                }
            }
        }

        public override void Tick()
        {
            if (panel == null)
            {
                return;
            }
            // On a small screen the selection card or the details panel leaves no room: it is what the player asked for, the column steps aside.
            bool fits = !PcLayout.WindowOverColumn && !PcLayout.ListInColumn && (Room >= MinHeight || PcLayout.DetailsTop >= PcLayout.Height);
            if (holder.gameObject.activeSelf != fits)
            {
                holder.gameObject.SetActive(fits);
            }
            if (!fits)
            {
                return;
            }
            // The room changes at once when the priority row comes or goes (a tool picked or dropped).
            if (!Mathf.Approximately(Height, builtHeight))
            {
                Draw();
                return;
            }
            if (Time.unscaledTime < nextRefresh)
            {
                return;
            }
            nextRefresh = Time.unscaledTime + RefreshSeconds;
            if (Structure() != structure)
            {
                Draw();
                return;
            }
            Refresh();
        }

        private void Refresh()
        {
            WorldContainer world = World;
            if (world == null)
            {
                return;
            }
            int n = Components.LiveMinionIdentities.GetWorldItems(world.id).Count;
            UiKit.SetText(dupes, n == 0 ? string.Empty : n == 1 ? (string)PcColumnText.OneDuplicant : string.Format(PcColumnText.Duplicants, n));
            for (int i = 0; i < rockets.Count && i < rockStatus.Count; i++)
            {
                UiKit.SetText(rockStatus[i], rockets[i].Status);
            }
            if (lists[(int)tab].Refresh(world.id))
            {
                Draw();
            }
        }

        public override void Forget()
        {
            panel = null;
            holder = null;
            content = null;
            fill = null;
            faint.Clear();
            rockStatus.Clear();
            foreach (PcColumnList list in lists)
            {
                list.Forget();
            }
            PcColumnData.Forget();
        }
    }

    /// <summary>Reports the mouse entering and leaving a panel (children included): no per-frame check.</summary>
    internal sealed class PcHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private readonly PcSurface surface = PcTheme.Surface;
        public Action<bool> Changed;

        public void OnPointerEnter(PointerEventData eventData)
        {
            using PcTheme.Scope on = PcTheme.On(surface);
            Changed?.Invoke(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            using PcTheme.Scope on = PcTheme.On(surface);
            Changed?.Invoke(false);
        }
    }

    /// <summary>The severity marks: a red triangle with its mark (danger), an amber dot (attention).</summary>
    internal static class PcColumnMarks
    {
        public static void Danger(Transform parent, float x, float y, float size)
        {
            PcTheme t = PcKit.T;
            PcKit.Icon(parent, "Danger", PcGlyphs.Warn, x, y, size, size, t.Danger);
            PcKit.Icon(parent, "DangerMark", PcGlyphs.WarnMark, x, y, size, size, t.OnDanger);
        }

        public static void Attention(Transform parent, float x, float y, float size)
        {
            PcKit.Icon(parent, "Attention", PcGlyphs.Dot, x, y, size, size, PcKit.T.Att);
        }
    }
}
