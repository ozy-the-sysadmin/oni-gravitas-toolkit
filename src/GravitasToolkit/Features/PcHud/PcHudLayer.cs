using System;
using System.Collections.Generic;
using OniKit.Ui;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The PC interface's layer on the game's overlay canvas, just under the pause menu's layer, sized in design units
    /// (<see cref="PcLayout"/>). It builds the parts, ticks them and puts the game's own pieces back when it goes (option
    /// off, Deck interface on, colony left). The game's pieces it replaces are shrunk to nothing, never deactivated or
    /// destroyed, as the Steam Deck interface does.
    /// The root is a <see cref="KScreen"/> in the screen stack that consumes the mouse wheel while the mouse is over one of
    /// the panels (else the camera zooms under them) and lets its scroll areas take it.
    /// </summary>
    internal static class PcHudLayer
    {
        private const string RootName = "GravitasToolkitPcHud";
        private const float CheckSeconds = 0.5f;

        /// <summary>Every block, in build order (later ones may read edges the earlier ones published in <see cref="PcLayout"/>).</summary>
        private static readonly List<PcPart> parts = new List<PcPart>
        {
            // Its names lie on the map, under every panel.
            new PcStarmapMap(),
            new PcTimePanel(),
            new PcAlerts(),
            new PcScreensBar(),
            new PcBuildBlock(),
            new PcOverlays(),
            new PcTools(),
            new PcPriorityRow(),
            new PcCard(),
            new PcGamePieces(),
            new PcResearchNotice(),
            new PcColumn(),
            new PcSelection(),
            new PcStarmap(),
            new PcWindows(),
            new PcMessages(),
            new PcPopups(),
            new PcHoverCard(),
            new PcTooltips(),
        };

        private struct HiddenPiece
        {
            public Vector3 Scale;
            public PcPart Owner;
            /// <summary>A screen that is its own canvas, whose scale the game sets: it is switched off instead.</summary>
            public Canvas Canvas;
        }

        private static readonly Dictionary<Transform, HiddenPiece> hidden = new Dictionary<Transform, HiddenPiece>();
        private static readonly List<Transform> scratch = new List<Transform>();

        /// <summary>Each part's own full-size container under the root (dropped with the part if it throws).</summary>
        private static readonly Dictionary<PcPart, RectTransform> holders = new Dictionary<PcPart, RectTransform>();

        private static RectTransform canvas;
        private static RectTransform root;
        private static PcHudScreen screen;
        private static bool failed;
        private static float nextCheck;
        private static Vector2 builtFor;
        private static float builtScale;
        private static string builtTheme;
        private static PcPart hiding;
        private static bool rebuildSoon;

        public static bool Shown => root != null;

        /// <summary>The layer's root (design units), for popups of the parts.</summary>
        internal static RectTransform Root => root;

        /// <summary>The root screen: a part with a text field sets it editing while the field has focus (hotkeys stop).</summary>
        internal static KScreen Screen => screen;

        private static bool Wanted
        {
            get
            {
                return PcHud.Serves && Game.Instance != null && Game.Instance.GameStarted()
                    && GameScreenManager.Instance != null && GameScreenManager.Instance.ssOverlayCanvas != null
                    && TopLeftControlScreen.Instance != null;
            }
        }

        public static void Tick()
        {
            bool wanted = !failed && Wanted;
            if (wanted != Shown)
            {
                if (wanted)
                {
                    Build();
                }
                else
                {
                    Forget();
                }
            }
            if (!Shown)
            {
                return;
            }
            try
            {
                if (Time.unscaledTime >= nextCheck)
                {
                    nextCheck = Time.unscaledTime + CheckSeconds;
                    if (NeedsRebuild())
                    {
                        Forget();
                        Build();
                        return;
                    }
                    HideAll();
                }
                PcTyping.Tick();
                foreach (PcPart part in parts)
                {
                    if (!part.Failed)
                    {
                        // Inline, not through Run: a delegate per part per frame would allocate.
                        try
                        {
                            bool stands = part.Stands;
                            if (part.Away == stands)
                            {
                                // Only when it changes: a part may switch its container itself meanwhile.
                                part.Away = !stands;
                                holders[part].gameObject.SetActive(stands);
                            }
                            if (stands)
                            {
                                using (PcTheme.On(part.Surface))
                                {
                                    part.Tick();
                                }
                            }
                        }
                        catch (Exception e)
                        {
                            Drop(part, e);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                failed = true;
                Log.WarnOnce("PcHud.Tick", e);
                Forget();
            }
        }

        private static void Build()
        {
            try
            {
                canvas = (RectTransform)GameScreenManager.Instance.ssOverlayCanvas.transform;
                RectTransform rt = UiKit.Rect(canvas, RootName);
                rt.gameObject.layer = canvas.gameObject.layer;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                Transform front = canvas.Find("MiddleCenter - InFrontOfEverything");
                rt.SetSiblingIndex(front != null ? front.GetSiblingIndex() : canvas.childCount - 1);
                root = rt;
                Fit();
                screen = rt.gameObject.AddComponent<PcHudScreen>();
                screen.ConsumeMouseScroll = true;
                screen.Activate();
                builtTheme = PcTheme.Key;
                rebuildSoon = false;
                PcLayout.Set(root.rect.size);
                HideAll();
                foreach (PcPart part in parts)
                {
                    if (!part.Failed)
                    {
                        RectTransform holder = UiKit.Fill(root, "Part" + part.Name);
                        holders[part] = holder;
                        part.Away = false;
                        Run(part, () => part.Build(holder));
                    }
                }
                nextCheck = Time.unscaledTime + CheckSeconds;
            }
            catch (Exception e)
            {
                failed = true;
                Log.WarnOnce("PcHud.Build", e);
                Forget();
            }
        }

        /// <summary>Runs a part's step; a part that throws is dropped alone and gives back what it hid.</summary>
        private static void Run(PcPart part, System.Action step)
        {
            try
            {
                using (PcTheme.On(part.Surface))
                {
                    step();
                }
            }
            catch (Exception e)
            {
                Drop(part, e);
            }
        }

        private static void Drop(PcPart part, Exception e)
        {
            part.Failed = true;
            Log.WarnOnce("PcHud." + part.Name, e);
            Run(part.Forget);
            GiveBack(part);
            if (holders.TryGetValue(part, out RectTransform holder) && holder != null)
            {
                UnityEngine.Object.Destroy(holder.gameObject);
            }
            holders.Remove(part);
        }

        private static void Run(System.Action step)
        {
            try
            {
                step();
            }
            catch (Exception e)
            {
                Log.WarnOnce("PcHud.Forget", e);
            }
        }

        /// <summary>Sizes the root to the canvas in design units: one unit = canvas scale / its 1440p value.</summary>
        private static void Fit()
        {
            builtFor = canvas.rect.size;
            float k = PcLayout.CanvasUnitsPerDesign(builtFor);
            PcLayout.GameShrink = PcLayout.ReferenceCanvasScale / k;
            builtScale = UserScale();
            root.sizeDelta = builtFor * k;
            root.localScale = Vector3.one / k;
        }

        private static float UserScale()
        {
            KCanvasScaler scaler = canvas != null ? canvas.GetComponentInParent<KCanvasScaler>() : null;
            return scaler != null ? scaler.GetUserScale() : 1f;
        }

        private static bool NeedsRebuild()
        {
            return rebuildSoon || canvas == null || canvas.rect.size != builtFor || !Mathf.Approximately(UserScale(), builtScale) || PcTheme.Key != builtTheme;
        }

        private static void HideAll()
        {
            foreach (PcPart part in parts)
            {
                if (!part.Failed)
                {
                    hiding = part;
                    Run(part, () => part.HideGameParts(Hide));
                }
            }
            hiding = null;
        }

        private static void Hide(Component piece)
        {
            if (piece == null)
            {
                return;
            }
            Transform t = piece.transform;
            if (!hidden.TryGetValue(t, out HiddenPiece kept))
            {
                kept = new HiddenPiece { Scale = t.localScale, Owner = hiding, Canvas = piece.TryGetComponent(out Canvas own) && own.isRootCanvas ? own : null };
                hidden[t] = kept;
            }
            if (kept.Canvas != null)
            {
                kept.Canvas.enabled = false;
                return;
            }
            t.localScale = Vector3.zero;
        }

        /// <summary>Shows again what a part (null: every part) kept from drawing.</summary>
        internal static void GiveBack(PcPart owner)
        {
            scratch.Clear();
            foreach (KeyValuePair<Transform, HiddenPiece> piece in hidden)
            {
                if (owner == null || piece.Value.Owner == owner)
                {
                    if (piece.Key != null)
                    {
                        if (piece.Value.Canvas != null)
                        {
                            piece.Value.Canvas.enabled = true;
                        }
                        else
                        {
                            piece.Key.localScale = piece.Value.Scale;
                        }
                    }
                    scratch.Add(piece.Key);
                }
            }
            foreach (Transform t in scratch)
            {
                hidden.Remove(t);
            }
            scratch.Clear();
        }

        /// <summary>The starmap's own panel, names and tooltips again: those who hid them see that ours failed and leave them.</summary>
        internal static void GiveBackStarmap()
        {
            foreach (PcPart part in parts)
            {
                if (part is PcStarmapMap || part is PcSelection)
                {
                    GiveBack(part);
                }
            }
        }

        /// <summary>A part saw the game's lists change (an entry came or went): everything is rebuilt at the next check.</summary>
        internal static void RebuildSoon()
        {
            rebuildSoon = true;
        }

        /// <summary>Gives back everything the game had and drops the interface.</summary>
        public static void Forget()
        {
            GiveBack(null);
            hidden.Clear();
            PcTyping.Forget();
            foreach (PcPart part in parts)
            {
                Run(part.Forget);
            }
            holders.Clear();
            if (root != null)
            {
                UnityEngine.Object.Destroy(root.gameObject);
            }
            root = canvas = null;
            screen = null;
        }

        /// <summary>Leaving the colony: a failed part or layer is tried again in the next one.</summary>
        public static void OnSceneLeft()
        {
            Forget();
            failed = false;
            foreach (PcPart part in parts)
            {
                part.Failed = false;
            }
        }

        // ---- What the player has in hand, shared by the parts ----

        /// <summary>A building is in hand (placing it, or drawing a line of it).</summary>
        public static bool BuildingInHand
        {
            get
            {
                InterfaceTool tool = PlayerController.Instance != null ? PlayerController.Instance.ActiveTool : null;
                return tool is BuildTool || tool is PrebuildTool || tool is BaseUtilityBuildTool;
            }
        }

        /// <summary>The building in hand, or null.</summary>
        public static BuildingDef DefInHand
        {
            get
            {
                ProductInfoScreen info = PlanScreen.Instance != null ? PlanScreen.Instance.ProductInfoScreen : null;
                return BuildingInHand && info != null ? info.currentDef : null;
            }
        }

        /// <summary>A tool other than selection and building is in hand (dig, cancel, priority...).</summary>
        public static InterfaceTool ToolInHand
        {
            get
            {
                InterfaceTool tool = PlayerController.Instance != null ? PlayerController.Instance.ActiveTool : null;
                return tool == null || tool is SelectTool || BuildingInHand ? null : tool;
            }
        }
    }

    /// <summary>
    /// The layer's root in the screen stack: takes the mouse wheel over the panels, and the keys while the player types
    /// (<see cref="PcTyping"/>; editing puts it on top of the stack, where it takes every key press); draws nothing itself.
    /// </summary>
    internal sealed class PcHudScreen : KScreen
    {
        public override void OnKeyUp(KButtonEvent e)
        {
            if (isEditing)
            {
                e.Consumed = true;
                return;
            }
            base.OnKeyUp(e);
        }
    }
}
