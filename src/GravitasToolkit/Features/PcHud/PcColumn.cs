using System;
using System.Collections.Generic;
using OniKit.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The right column (mock "rightColumn"): one panel under the screens bar. The asteroid strip (every discovered
    /// asteroid in the game's world-hotkey order, the current one ringed in the accent, a red triangle or an amber dot
    /// for the worst diagnostic, the hotkey under each; a click switches as the game's world selector does), the
    /// current asteroid's name and Duplicant count, the rockets landed on, orbiting or flying to it, then three tabs:
    /// Pinned (<see cref="PcColumnPinned"/>), Critters &amp; plants (<see cref="PcColumnLife"/>) and Needs
    /// (<see cref="PcColumnNeeds"/>). With a single asteroid (base game) the strip is left out.
    /// At rest (mouse elsewhere) the panel is thin glass with its faint texts raised to the secondary colour, so the
    /// values stay readable over the world; under the mouse it is full glass.
    /// It ends above what stands over the bar on the right (the priority row while a tool is active,
    /// <see cref="PcLayout.RightStackTop"/>) and shrinks or grows when that moves.
    /// Replaces: the world selector, the colony diagnostics and the pinned resources panels (shrunk; the pinned panel
    /// is not read, the diagnostics panel's rows are read for their values).
    /// </summary>
    internal sealed class PcColumn : PcPart
    {
        public const float Width = 392f;
        private const float Top = 92f;
        private const float MaxHeight = 942f;
        private const float RefreshSeconds = 1f;
        private const int MaxRockets = 3;

        internal enum Tab
        {
            Pinned,
            Life,
            Needs,
        }

        private RectTransform holder;
        private RectTransform panel;
        private Image fill;
        private RectTransform content;
        private Tab tab = Tab.Pinned;
        private bool hovered;
        private float nextRefresh;
        private int structure;
        private float builtHeight;
        private readonly List<int> asteroids = new List<int>();
        private readonly List<PcColumnData.Rocket> rockets = new List<PcColumnData.Rocket>();
        private readonly List<LocText> faint = new List<LocText>();
        private readonly List<LocText> rockStatus = new List<LocText>();
        private LocText dupes;
        private LocText[] tabCounts = new LocText[3];
        private Image needsDot;
        private readonly PcColumnPinned pinned = new PcColumnPinned();
        private readonly PcColumnLife life = new PcColumnLife();
        private readonly PcColumnNeeds needs = new PcColumnNeeds();

        public override string Name => "Column";

        public override void HideGameParts(Action<Component> hide)
        {
            hide(WorldSelector.Instance);
            hide(ColonyDiagnosticScreen.Instance);
            hide(PinnedResourcesPanel.Instance);
        }

        public override void Build(RectTransform root)
        {
            holder = root;
            Draw();
        }

        private WorldContainer World => ClusterManager.Instance != null ? ClusterManager.Instance.activeWorld : null;

        private float Height => Mathf.Max(260f, Mathf.Min(MaxHeight, PcLayout.RightStackTop - 12f - Top));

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
            PcKit.Label(panel, "World", world != null ? world.GetProperName() : string.Empty, 18f, y, Width - 160f, 36f, 28f, t.T0, false, true);
            dupes = PcKit.Label(panel, "Dupes", string.Empty, Width - 156f, y + 8f, 140f, 22f, 14.5f, t.T3, true, false, TextAlignmentOptions.Right);
            faint.Add(dupes);
            y += 44f;
            foreach (PcColumnData.Rocket r in rockets)
            {
                DrawRocket(r, y);
                y += 30f;
            }
            y += 6f;
            DrawTabs(y);
            y += 52f;
            content = PcKit.Rect(panel, "Content", 0f, y, Width, height - y - 8f);
            switch (tab)
            {
                case Tab.Life:
                    life.Draw(content, faint);
                    break;
                case Tab.Needs:
                    needs.Draw(content, faint);
                    break;
                default:
                    pinned.Draw(content, faint);
                    break;
            }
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
                Image back = UiKit.Image(cell, here ? PcTheme.A(t.Acc, 0.26f) : Color.clear, PcShapes.Fill(t.RadiusS, 0f), true);
                UiKit.Image(UiKit.Fill(cell, "Ring"), here ? t.Acc : Color.clear, PcShapes.Outline(t.RadiusS, 0f, 2f));
                float icon = Mathf.Min(28f, cw - 4f);
                PcKit.Icon(cell, "Icon", entity != null ? entity.GetUISprite() : null, (cw - icon) / 2f, 6f, icon, icon);
                string key = i < 10 ? KeyOf(global::Action.SwitchActiveWorld1 + i) : string.Empty;
                LocText keyLabel = PcKit.Label(cell, "Key", key, 0f, 36f, cw, 16f, 13f, t.T2, true, false, TextAlignmentOptions.Center);
                keyLabel.overflowMode = TextOverflowModes.Overflow;
                ColonyDiagnostic.DiagnosticResult.Opinion worst = PcColumnData.Worst(id);
                if (worst < ColonyDiagnostic.DiagnosticResult.Opinion.Normal && worst != ColonyDiagnostic.DiagnosticResult.Opinion.Unset)
                {
                    if (PcColumnData.IsDanger(worst))
                    {
                        PcColumnMarks.Danger(cell, cw - 14f, -3f, 15f);
                    }
                    else
                    {
                        PcColumnMarks.Attention(cell, cw - 12f, 1f, 10f);
                    }
                }
                PcButton button = cell.gameObject.AddComponent<PcButton>();
                button.Back = here ? null : back;
                button.Plain = true;
                int target = id;
                button.Clicked = () => GoTo(target);
                if (!here)
                {
                    button.Refresh();
                }
                if (w != null)
                {
                    PcKit.Tip(cell.gameObject, w.GetProperName());
                }
            }
        }

        /// <summary>The world hotkey compacted for the cell ("` + 1" -> "`1"; a longer modifier is kept as the game writes it).</summary>
        private static string KeyOf(global::Action action)
        {
            string text = GameUtil.GetActionString(action);
            int plus = text.LastIndexOf(" + ", StringComparison.Ordinal);
            if (plus == 1)
            {
                text = text.Substring(0, 1) + text.Substring(plus + 3);
            }
            return text;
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
            PcKit.Label(row, "Name", r.Craft.Name, 40f, 3f, Width - 20f - 46f - statusW, 22f, 14.5f, t.T1, true);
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
            RectTransform bar = PcKit.Rect(panel, "Tabs", 8f, y, Width - 16f, 40f);
            PcKit.Rule(bar, "Line", 0f, 39f, Width - 16f, 1f);
            string[] names = { PcColumnText.TabPinned, PcColumnText.TabLife, PcColumnText.TabNeeds };
            float x = 0f;
            RectTransform[] tabs = new RectTransform[3];
            for (int i = 0; i < 3; i++)
            {
                Tab which = (Tab)i;
                bool on = which == tab;
                RectTransform rt = PcKit.Rect(bar, "Tab" + i, x, 0f, 100f, 40f);
                LocText label = PcKit.Label(rt, "Name", names[i], 11f, 10f, 200f, 20f, 15f, on ? t.T0 : t.T2, true);
                label.overflowMode = TextOverflowModes.Overflow;
                float w = PcKit.Width(label, names[i]);
                float cx = 11f + w + (i == 2 ? 7f : 6f);
                if (i == 2)
                {
                    needsDot = PcKit.Icon(rt, "Dot", PcGlyphs.Dot, cx, 15.5f, 9f, 9f, t.Att);
                    cx += 13f;
                }
                LocText count = PcKit.Label(rt, "Count", string.Empty, cx, 10f, 40f, 20f, 15f, i == 2 ? t.Att : t.T3, i == 2, false);
                count.overflowMode = TextOverflowModes.Overflow;
                tabCounts[i] = count;
                if (i != 2)
                {
                    faint.Add(count);
                }
                float tw = cx + 28f + 11f;
                rt.sizeDelta = new Vector2(tw, 40f);
                tabs[i] = rt;
                UiKit.Image(rt, Color.clear, null, true);
                if (on)
                {
                    UiKit.Image(PcKit.Rect(rt, "Under", 0f, 38f, tw, 2f), t.Acc);
                }
                else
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
            if (fill != null)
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
            UiKit.SetText(tabCounts[0], PcColumnPinned.Count(world).ToString());
            UiKit.SetText(tabCounts[1], life.Total(world.id).ToString());
            int warn = needs.Warnings(world.id);
            UiKit.SetText(tabCounts[2], warn > 0 ? warn.ToString() : string.Empty);
            if (needsDot != null)
            {
                needsDot.enabled = warn > 0;
            }
            bool redraw;
            switch (tab)
            {
                case Tab.Life:
                    redraw = life.Refresh(world.id);
                    break;
                case Tab.Needs:
                    redraw = needs.Refresh(world.id);
                    break;
                default:
                    redraw = pinned.Refresh(world);
                    break;
            }
            if (redraw)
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
            pinned.Forget();
            life.Forget();
            needs.Forget();
            PcColumnData.Forget();
        }
    }

    /// <summary>Reports the mouse entering and leaving a panel (children included): no per-frame check.</summary>
    internal sealed class PcHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Action<bool> Changed;

        public void OnPointerEnter(PointerEventData eventData) => Changed?.Invoke(true);

        public void OnPointerExit(PointerEventData eventData) => Changed?.Invoke(false);
    }

    /// <summary>The severity marks: a red triangle with its mark (danger), an amber dot (attention), a hollow ring (ok).</summary>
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

        public static void Ok(Transform parent, float x, float y, float size)
        {
            PcKit.Icon(parent, "Ok", PcGlyphs.Ring, x, y, size, size, PcKit.T.T3);
        }
    }
}
