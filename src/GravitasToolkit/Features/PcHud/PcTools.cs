using System;
using System.Collections.Generic;
using GravitasToolkit.Features.Blueprints;
using GravitasToolkit.Features.Blueprints.Ui;
using OniKit.Ui;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Bottom-right: the tools (mock sf.js consoleBar, "tools"), in the game's own sections, icons only. The tools the
    /// game draws large (Dig, Cancel, Deconstruct, Priority) as big buttons while they fit between the overlays and the
    /// right edge, else as a 2 x 2 group; the others as the game lays them out, alternately bottom and top row, so a
    /// modded tool joins at the end; a divider and Blueprints, only while this mod's Blueprints feature is on. Key in
    /// the corner, the game's tooltip, the active tool lit. A click goes through the game's tool menu (the same call its
    /// own button makes), so the tool, its sounds and its filter menu are the game's.
    /// Replaces: the game's row of basic tools (shrunk; the sandbox tools and the filter menu stay the game's).
    /// </summary>
    internal sealed class PcTools : PcPart
    {
        private const float RefreshSeconds = 0.1f;
        private const float StructureSeconds = 1f;

        private RectTransform panel;
        private readonly List<Entry> entries = new List<Entry>();
        private PcButton blueprints;
        private float nextRefresh;
        private float nextStructure;
        private int structure;

        private sealed class Entry
        {
            public ToolMenu.ToolCollection Collection;
            public PcButton Button;
        }

        public override string Name => "Tools";

        public override void HideGameParts(Action<Component> hide)
        {
            ToolMenu menu = ToolMenu.Instance;
            if (menu == null)
            {
                return;
            }
            Transform keep = OverlayLegend.Instance != null ? OverlayLegend.Instance.transform : null;
            foreach (ToolMenu.ToolCollection collection in menu.basicTools)
            {
                Transform row = RowOf(menu, collection);
                if (row != null)
                {
                    PcBarMetrics.HideExcept(hide, row, keep);
                    return;
                }
            }
        }

        /// <summary>The child of the tool menu that holds a collection's button (the basic tools' row).</summary>
        private static Transform RowOf(ToolMenu menu, ToolMenu.ToolCollection collection)
        {
            Transform t = collection.toggle != null ? collection.toggle.transform : null;
            while (t != null && t.parent != menu.transform)
            {
                t = t.parent;
            }
            return t;
        }

        private static bool Shown(ToolMenu.ToolCollection collection)
        {
            return collection.tools != null && collection.tools.Count > 0 && (collection.toggle == null || collection.toggle.activeSelf);
        }

        private static int Structure()
        {
            ToolMenu menu = ToolMenu.Instance;
            int n = BlueprintsFeature.IsActive ? 1 : 2;
            if (menu != null)
            {
                foreach (ToolMenu.ToolCollection collection in menu.basicTools)
                {
                    n = n * 31 + (Shown(collection) ? 1 : 2);
                }
            }
            return n;
        }

        public override void Build(RectTransform root)
        {
            entries.Clear();
            blueprints = null;
            ToolMenu menu = ToolMenu.Instance;
            List<ToolMenu.ToolCollection> main = new List<ToolMenu.ToolCollection>();
            List<ToolMenu.ToolCollection> minor = new List<ToolMenu.ToolCollection>();
            foreach (ToolMenu.ToolCollection collection in menu.basicTools)
            {
                if (Shown(collection))
                {
                    (collection.largeIcon ? main : minor).Add(collection);
                }
            }
            bool tight = PcLayout.Tight;
            float p = PcBarMetrics.Pitch, w = PcBarMetrics.Square, sg = PcBarMetrics.SectionGap, bpg = PcBarMetrics.BlueprintsGap;
            bool hasBlueprints = BlueprintsFeature.IsActive;
            int minorColumns = Mathf.Max(4, (minor.Count + 1) / 2);
            float minorW = minorColumns * p - (p - w);
            float bpW = hasBlueprints ? 1f + bpg + (tight ? w : PcBarMetrics.BigWidth) : 0f;
            float MainWidth(bool big) => big ? main.Count * PcBarMetrics.BigPitch - 4f : Mathf.Max(1, (main.Count + 1) / 2) * p - (p - w);
            float WidthOf(bool big) => 10f + MainWidth(big) + (minor.Count > 0 ? sg + minorW : 0f) + (hasBlueprints ? bpg + bpW : 0f) + 10f;
            float avail = PcLayout.Right - (PcLayout.OverlaysRight + PcLayout.Gap);
            bool bigMain = !tight && WidthOf(true) <= avail;
            float width = WidthOf(bigMain);
            float left = PcLayout.Right - width;
            panel = PcKit.Panel(root, "Tools", left, PcLayout.BarTop, width, PcLayout.BarHeight);
            float x = 10f;
            for (int i = 0; i < main.Count; i++)
            {
                if (bigMain)
                {
                    Add(main[i], x + i * PcBarMetrics.BigPitch, PcLayout.Row1, PcBarMetrics.BigWidth, PcBarMetrics.TallHeight, 44f, true);
                }
                else
                {
                    Add(main[i], x + (i / 2) * p, i % 2 == 0 ? PcLayout.Row1 : PcLayout.Row2, w, PcLayout.RowHeight, 26f, false);
                }
            }
            x += MainWidth(bigMain);
            if (minor.Count > 0)
            {
                x += sg;
                // As the game lays them out: first on the bottom row, then the top, alternately.
                for (int i = 0; i < minor.Count; i++)
                {
                    Add(minor[i], x + (i / 2) * p, i % 2 == 0 ? PcLayout.Row2 : PcLayout.Row1, w, PcLayout.RowHeight, tight ? 28f : 31f, false);
                }
                x += minorW;
            }
            if (hasBlueprints)
            {
                PcKit.Rule(panel, "BlueprintsDivider", x + bpg, 14f, 1f, PcLayout.BarHeight - 28f);
                float bw = tight ? w : PcBarMetrics.BigWidth;
                blueprints = PcKit.Button(panel, "Blueprints", x + 2f * bpg + 1f, PcLayout.Row1, bw, PcBarMetrics.TallHeight, BpIcons.Blueprint,
                    tight ? 30f : 44f, null, BlueprintsUiText.ButtonName, OnBlueprints);
            }
            PcLayout.ToolsLeft = left;
            structure = Structure();
            nextStructure = Time.unscaledTime + StructureSeconds;
            nextRefresh = 0f;
            Refresh();
        }

        private void Add(ToolMenu.ToolCollection collection, float x, float y, float w, float h, float icon, bool big)
        {
            Sprite sprite = string.IsNullOrEmpty(collection.icon) ? null : Assets.GetSprite(collection.icon);
            string name = UiText.Plain(collection.text);
            PcButton button = PcKit.Button(panel, "Tool" + entries.Count, x, y, w, h, sprite, icon, null, name, () => Choose(collection));
            global::Action hotkey = collection.hotkey != global::Action.NumActions ? collection.hotkey : collection.tools[0].hotkey;
            string key = PcBarKeys.Short(hotkey, out Modifier modifier);
            PcBarKeys.Corner(button.transform, key, modifier, w, big, false);
            ToolTip gameTip = collection.toggle != null ? collection.toggle.GetComponent<ToolTip>() : null;
            if (gameTip != null)
            {
                PcMirror.Tip(button.gameObject, gameTip);
            }
            entries.Add(new Entry { Collection = collection, Button = button });
        }

        /// <summary>What the game's tool button does on a click (ToolMenu's toggle handler).</summary>
        private static void Choose(ToolMenu.ToolCollection collection)
        {
            ToolMenu menu = ToolMenu.Instance;
            if (menu == null)
            {
                return;
            }
            if (menu.currentlySelectedCollection == collection && collection.tools.Count >= 1 && PlayerController.Instance != null
                && PlayerController.Instance.ActiveTool != null)
            {
                KMonoBehaviour.PlaySound(GlobalAssets.GetSound(PlayerController.Instance.ActiveTool.GetDeactivateSound()));
            }
            menu.ChooseCollection(collection);
        }

        private static void OnBlueprints()
        {
            BpHost.ToolbarClicked();
        }

        private static bool BlueprintsOn => BpHost.SelectorVisible || BpHost.ViewerOpen || BpCaptureTool.IsActive || BpHost.Placing;

        public override void Tick()
        {
            if (panel == null)
            {
                return;
            }
            float now = Time.unscaledTime;
            if (now >= nextStructure)
            {
                nextStructure = now + StructureSeconds;
                if (Structure() != structure)
                {
                    PcHudLayer.RebuildSoon();
                    return;
                }
            }
            if (now >= nextRefresh)
            {
                nextRefresh = now + RefreshSeconds;
                Refresh();
            }
        }

        private void Refresh()
        {
            ToolMenu menu = ToolMenu.Instance;
            ToolMenu.ToolInfo tool = menu != null ? menu.currentlySelectedTool : null;
            bool inHand = tool != null && PlayerController.Instance != null && !(PlayerController.Instance.ActiveTool is SelectTool);
            foreach (Entry entry in entries)
            {
                entry.Button.On = inHand && tool.collection == entry.Collection;
            }
            if (blueprints != null)
            {
                blueprints.On = BlueprintsOn;
            }
        }

        public override void Forget()
        {
            panel = null;
            blueprints = null;
            entries.Clear();
        }
    }
}
