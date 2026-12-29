using System;
using System.Collections.Generic;
using GravitasToolkit.Features.Blueprints;
using GravitasToolkit.Features.Blueprints.Ui;
using OniKit.Ui;
using TMPro;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Bottom-right: the tools (mock sf.js consoleBar, "tools"), in the game's own sections, icons only. The tools the
    /// game draws large (Dig, Cancel, Deconstruct, Priority) as big buttons while they fit between the build block and the
    /// right edge, else as a 2 x 2 group; the others as the game lays them out, alternately bottom and top row, so a
    /// modded tool joins at the end, then Blueprints while this mod's Blueprints feature is on. The last square of an odd
    /// number is as tall as both rows, so no hole is left. Key in the corner, the game's tooltip, the active tool lit. A click goes through the game's tool menu (the same call its
    /// own button makes), so the tool, its sounds and its filter menu are the game's.
    /// While sandbox mode is on, its tools are a second row above, in the same squares.
    /// Replaces: the game's rows of basic and sandbox tools (shrunk; the filter and the sandbox tools' settings stay the
    /// game's, placed by <see cref="PcGamePieces"/>).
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
        private bool sandbox;

        private sealed class Entry
        {
            public ToolMenu.ToolCollection Collection;
            public PcButton Button;
        }

        public override string Name => "Tools";

        public override PcSurface Surface => PcSurface.Open;

        public override bool Stands => !PcLayout.StarmapOpen;

        public override void HideGameParts(Action<Component> hide)
        {
            ToolMenu menu = ToolMenu.Instance;
            if (menu == null)
            {
                return;
            }
            Transform keep = OverlayLegend.Instance != null ? OverlayLegend.Instance.transform : null;
            HideRow(hide, menu, menu.basicTools, keep);
            HideRow(hide, menu, menu.sandboxTools, keep);
        }

        private static void HideRow(Action<Component> hide, ToolMenu menu, List<ToolMenu.ToolCollection> tools, Transform keep)
        {
            foreach (ToolMenu.ToolCollection collection in tools)
            {
                Transform row = RowOf(menu, collection);
                if (row != null)
                {
                    PcBarMetrics.HideExcept(hide, row, keep);
                    return;
                }
            }
        }

        private static bool SandboxOn => Game.Instance != null && Game.Instance.SandboxModeActive;

        /// <summary>The child of the tool menu that holds a collection's button (its row).</summary>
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
            float p = PcBarMetrics.Pitch, w = PcBarMetrics.Square, sg = PcBarMetrics.SectionGap;
            bool hasBlueprints = BlueprintsFeature.IsActive;
            int small = minor.Count + (hasBlueprints ? 1 : 0);
            float smallW = (small + 1) / 2 * p - (p - w);
            float MainWidth(bool big) => big ? main.Count * PcBarMetrics.BigPitch - 4f : Mathf.Max(1, (main.Count + 1) / 2) * p - (p - w);
            float WidthOf(bool big) => 10f + MainWidth(big) + (small > 0 ? sg + smallW : 0f) + 10f;
            float avail = PcLayout.Right - (PcLayout.BuildRight + PcLayout.Gap);
            bool bigMain = !tight && WidthOf(true) <= avail;
            float width = WidthOf(bigMain);
            float left = PcLayout.Right - width;
            panel = PcKit.Panel(root, "Tools", left, PcLayout.BarTop, width, PcLayout.BarHeight);
            float x = 10f;
            for (int i = 0; i < main.Count; i++)
            {
                if (bigMain)
                {
                    Add(panel, main[i], x + i * PcBarMetrics.BigPitch, PcLayout.Row1, PcBarMetrics.BigWidth, PcBarMetrics.TallHeight, 44f, true);
                }
                else
                {
                    bool tall = IsTall(i, main.Count);
                    Add(panel, main[i], x + (i / 2) * p, i % 2 == 0 ? PcLayout.Row1 : PcLayout.Row2, w, tall ? PcBarMetrics.TallHeight : PcLayout.RowHeight, tall ? 30f : 26f, false);
                }
            }
            x += MainWidth(bigMain) + sg;
            // As the game lays them out: first on the bottom row, then the top, alternately.
            for (int i = 0; i < small; i++)
            {
                bool tall = IsTall(i, small);
                float bx = x + (i / 2) * p, y = i % 2 == 0 && !tall ? PcLayout.Row2 : PcLayout.Row1;
                float h = tall ? PcBarMetrics.TallHeight : PcLayout.RowHeight, icon = tight ? 28f : tall ? 36f : 31f;
                if (i < minor.Count)
                {
                    Add(panel, minor[i], bx, y, w, h, icon, false);
                }
                else
                {
                    blueprints = PcKit.Button(panel, "Blueprints", bx, y, w, h, BpIcons.Blueprint, icon * PcKit.T.ToolIcon, null, BlueprintsUiText.ButtonName, OnBlueprints);
                    Diamond(blueprints, w, h);
                }
            }
            PcLayout.ToolsLeft = left;
            sandbox = SandboxOn;
            if (sandbox)
            {
                BuildSandbox(root, menu);
            }
            structure = Structure();
            nextStructure = Time.unscaledTime + StructureSeconds;
            nextRefresh = 0f;
            Refresh();
        }

        /// <summary>The last square of an odd number has its column to itself.</summary>
        private static bool IsTall(int index, int count) => index == count - 1 && count % 2 == 1;

        /// <summary>The sandbox tools in one row above the block, in the game's order.</summary>
        private void BuildSandbox(RectTransform root, ToolMenu menu)
        {
            List<ToolMenu.ToolCollection> tools = menu.sandboxTools.FindAll(Shown);
            if (tools.Count == 0)
            {
                return;
            }
            float p = PcBarMetrics.Pitch, w = PcBarMetrics.Square;
            float width = 20f + tools.Count * p - (p - w);
            float height = PcLayout.RowHeight + 2f * PcLayout.Row1;
            PcLayout.SandboxTop = PcLayout.BarTop - PcLayout.Gap - height;
            PcLayout.SandboxLeft = PcLayout.Right - width;
            RectTransform bar = PcKit.Panel(root, "Sandbox", PcLayout.SandboxLeft, PcLayout.SandboxTop, width, height);
            for (int i = 0; i < tools.Count; i++)
            {
                Add(bar, tools[i], 10f + i * p, PcLayout.Row1, w, PcLayout.RowHeight, PcLayout.Tight ? 26f : 29f, false);
            }
        }

        private void Add(RectTransform parent, ToolMenu.ToolCollection collection, float x, float y, float w, float h, float icon, bool big)
        {
            Sprite sprite = string.IsNullOrEmpty(collection.icon) ? null : Assets.GetSprite(collection.icon);
            string name = UiText.Plain(collection.text);
            PcButton button = PcKit.Button(parent, "Tool" + entries.Count, x, y, w, h, sprite, icon * PcKit.T.ToolIcon, null, name, () => Choose(collection));
            Diamond(button, w, big ? 68f : h, big);
            if (big && PcKit.T.ToolNames)
            {
                button.IconImage.rectTransform.anchoredPosition = new Vector2(w / 2f, -34f);
                LocText under = PcKit.Label(button.transform, "Name", string.Empty, -2f, h - 20f, w + 4f, 18f, 13.5f, PcKit.T.T0, false, true, TextAlignmentOptions.Center);
                PcKit.SetFitted(under, name, w + 4f, 13.5f, 10f, 19f);
            }
            global::Action hotkey = collection.hotkey != global::Action.NumActions ? collection.hotkey : collection.tools[0].hotkey;
            string key = PcBarKeys.Short(hotkey, out Modifier modifier);
            PcBarKeys.Corner(button.transform, key, modifier, w, big);
            ToolTip gameTip = collection.toggle != null ? collection.toggle.GetComponent<ToolTip>() : null;
            if (gameTip != null)
            {
                PcMirror.Tip(button.gameObject, gameTip);
            }
            entries.Add(new Entry { Collection = collection, Button = button });
        }

        /// <summary>The game's diamond behind a tool, in a theme that has it; the whole square still takes the click.</summary>
        private static void Diamond(PcButton button, float w, float h, bool big = false)
        {
            float size = big ? 66f : PcLayout.Tight ? 46f : 51f;
            PcKit.Art(button, PcKit.T.ToolArt, (w - size) / 2f, (h - size) / 2f, size);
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
            if (sandbox != SandboxOn)
            {
                PcHudLayer.RebuildSoon();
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
