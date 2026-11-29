using System;
using System.Collections.Generic;
using HarmonyLib;
using PeterHan.PLib.Options;
using GravitasToolkit.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Lets the player move interface panels: hold ALT and drag a panel with the left mouse button.
    /// ALT + right click puts a panel back. Positions are remembered between sessions.
    ///
    /// Why ALT is safe to use: the game only turns a mouse press into a game action when the held
    /// modifier keys match a key binding, and there is no binding for ALT + left mouse. So a press
    /// with ALT held never reaches the tools or the world. Only Unity's own UI events (buttons, scroll
    /// areas) would still react; they are switched off for the duration of the drag, the same way the
    /// game's drag tools do it (KScreenManager.SetEventSystemEnabled).
    ///
    /// What is moved is the screen (KScreen) under the cursor; for a modal dialog, its panel rather
    /// than the full-screen dimmer behind it. A panel that sits inside a layout group cannot be moved
    /// by itself (the layout would put it back), so the nearest ancestor outside any layout group is
    /// moved instead.
    ///
    /// A position is stored as an offset from where the game puts the panel, keyed by screen type.
    /// The game repositions some panels itself (on resize, when a menu is rebuilt...). The feature
    /// notices when a panel has settled somewhere other than where it left it, takes that as the
    /// game's new base position, and applies the offset again.
    /// </summary>
    [FeatureInfo(FeatureCategory.Interface, "sprite:drag-reorder-256|sprite:icon_gear", IdeaBy = "Swistak", IdeaMod = "DraggableUI")]
    internal sealed class DraggableUI : Feature
    {
        /// <summary>Frames between checks that remembered panels are still where they should be.</summary>
        private const int CheckInterval = 20;

        private static DraggableUI instance;

        /// <summary>A panel that currently has its remembered offset applied.</summary>
        private sealed class Placed
        {
            public RectTransform panel;
            public string key;
            public Vector2 expected;
            public Vector2 lastSeen;
        }

        private readonly Dictionary<int, Placed> placed = new Dictionary<int, Placed>();
        private readonly List<int> stale = new List<int>();
        private readonly List<RaycastResult> hits = new List<RaycastResult>();

        // The drag in progress.
        private RectTransform dragPanel;
        private RectTransform dragParent;
        private Camera dragCamera;
        private string dragKey;
        private Vector2 dragStartPointer;
        private Vector2 dragStartPosition;
        private Vector2 dragBaseOffset;
        private bool eventSystemDisabled;

        public DraggableUI()
        {
            instance = this;
        }

        public override string Id => "DraggableUI";

        public override string[] ConflictingMods => new[] { "Swistak.DraggableUI", "1870540864.Steam" };

        public override bool IsWanted(Options options) => options.DraggableUI;

        protected override void InstallPatches()
        {
            Ticker.Update += OnFrame;
        }

        protected override void OnActiveChanged()
        {
            if (!Active)
            {
                EndDrag(save: false);
                // Put every moved panel back where the game had it.
                foreach (Placed entry in placed.Values)
                {
                    if (entry.panel != null && Offsets.TryGetValue(entry.key, out float[] offset))
                    {
                        entry.panel.anchoredPosition -= ToVector(offset);
                    }
                }
                placed.Clear();
            }
        }

        private static Dictionary<string, float[]> Offsets
        {
            get
            {
                Options options = Options.Instance;
                if (options.PanelOffsets == null)
                {
                    options.PanelOffsets = new Dictionary<string, float[]>();
                }
                return options.PanelOffsets;
            }
        }

        private static Vector2 ToVector(float[] offset)
        {
            return offset != null && offset.Length == 2 ? new Vector2(offset[0], offset[1]) : Vector2.zero;
        }

        private static bool AltHeld()
        {
            return Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
        }

        private void OnFrame()
        {
            if (!Active)
            {
                return;
            }
            if (dragPanel != null || eventSystemDisabled)
            {
                ContinueDrag();
                return;
            }
            if (AltHeld() && KInputManager.isFocused)
            {
                if (Input.GetMouseButtonDown(0))
                {
                    BeginDrag();
                    return;
                }
                if (Input.GetMouseButtonDown(1))
                {
                    ResetUnderCursor();
                    return;
                }
            }
            if (Time.frameCount % CheckInterval == 0)
            {
                ApplyRemembered();
            }
        }

        // ---- Finding what to move ---------------------------------------------------------------

        /// <summary>The panel under the cursor that may be moved, with the key it is remembered by.</summary>
        private bool FindPanelUnderCursor(out RectTransform panel, out string key)
        {
            panel = null;
            key = null;
            // Qualified: the game has its own, unrelated, global class called EventSystem.
            UnityEngine.EventSystems.EventSystem eventSystem = UnityEngine.EventSystems.EventSystem.current;
            if (eventSystem == null)
            {
                return false;
            }
            PointerEventData pointer = new PointerEventData(eventSystem) { position = KInputManager.GetMousePos() };
            hits.Clear();
            eventSystem.RaycastAll(pointer, hits);
            foreach (RaycastResult hit in hits)
            {
                if (hit.gameObject == null)
                {
                    continue;
                }
                Canvas canvas = hit.gameObject.GetComponentInParent<Canvas>();
                if (canvas == null || canvas.rootCanvas.renderMode == RenderMode.WorldSpace)
                {
                    continue;
                }
                KScreen screen = OwningScreen(hit.gameObject);
                if (screen != null && TryGetPanel(screen, out panel, out key))
                {
                    hits.Clear();
                    return true;
                }
            }
            hits.Clear();
            return false;
        }

        /// <summary>The screen an element belongs to, skipping screens that are parts of a larger panel.</summary>
        private static KScreen OwningScreen(GameObject element)
        {
            KScreen screen = element.GetComponentInParent<KScreen>();
            while (screen != null && (screen is SideScreenContent || screen is PriorityScreen
                || screen is ProductInfoScreen || screen is UserMenuScreen))
            {
                Transform parent = screen.transform.parent;
                screen = parent != null ? parent.GetComponentInParent<KScreen>() : null;
            }
            return screen;
        }

        private static bool TryGetPanel(KScreen screen, out RectTransform panel, out string key)
        {
            panel = screen.transform as RectTransform;
            key = null;
            if (panel == null)
            {
                return false;
            }
            if (screen.IsModal())
            {
                // A modal screen covers the whole display with a dimmer called "background"; move its dialog instead.
                RectTransform dialog = null;
                for (int i = 0; i < panel.childCount; i++)
                {
                    Transform child = panel.GetChild(i);
                    if (child.gameObject.activeSelf && child.name != "background" && child is RectTransform rect)
                    {
                        dialog = rect;
                        break;
                    }
                }
                if (dialog == null)
                {
                    return false;
                }
                panel = dialog;
            }
            else
            {
                // A layout group positions its children itself; move the first ancestor that is free.
                for (int depth = 0; depth < 4; depth++)
                {
                    RectTransform parent = panel.parent as RectTransform;
                    if (parent == null || parent.GetComponent<Canvas>() != null || parent.GetComponent<LayoutGroup>() == null)
                    {
                        break;
                    }
                    panel = parent;
                }
            }
            if (panel.parent as RectTransform == null)
            {
                return false;
            }
            key = KeyFor(panel);
            return true;
        }

        /// <summary>Panel keys by instance id: built once per panel, as TryGetPanel runs every few frames.</summary>
        private static readonly Dictionary<int, string> keyCache = new Dictionary<int, string>();

        /// <summary>
        /// The key a panel's offset is remembered by: its path under its canvas. Not the screen type, because the
        /// moved panel is often a group shared by several screens (TopRight holds the world selector, overlay menu
        /// and diagnostics), and the screen that was grabbed is not always in the screen stack when the remembered
        /// positions are put back (the world selector never is).
        /// </summary>
        private static string KeyFor(RectTransform panel)
        {
            int id = panel.GetInstanceID();
            if (keyCache.TryGetValue(id, out string key))
            {
                return key;
            }
            if (keyCache.Count > 256)
            {
                keyCache.Clear();
            }
            System.Text.StringBuilder path = new System.Text.StringBuilder(panel.name);
            for (Transform parent = panel.parent; parent != null; parent = parent.parent)
            {
                path.Insert(0, '/').Insert(0, parent.name);
                if (parent.GetComponent<Canvas>() != null)
                {
                    break;
                }
            }
            key = path.Replace("(Clone)", string.Empty).ToString();
            keyCache.Add(id, key);
            return key;
        }

        private static bool PointerInParent(RectTransform parent, Camera camera, out Vector2 local)
        {
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, KInputManager.GetMousePos(), camera, out local);
        }

        // ---- Dragging ---------------------------------------------------------------------------

        private void BeginDrag()
        {
            if (!FindPanelUnderCursor(out RectTransform panel, out string key))
            {
                return;
            }
            Canvas canvas = panel.GetComponentInParent<Canvas>();
            Camera camera = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.rootCanvas.worldCamera
                : null;
            RectTransform parent = (RectTransform)panel.parent;
            if (!PointerInParent(parent, camera, out Vector2 pointer))
            {
                return;
            }
            dragPanel = panel;
            dragParent = parent;
            dragCamera = camera;
            dragKey = key;
            dragStartPointer = pointer;
            dragStartPosition = panel.anchoredPosition;
            dragBaseOffset = placed.ContainsKey(panel.GetInstanceID()) && Offsets.TryGetValue(key, out float[] offset)
                ? ToVector(offset)
                : Vector2.zero;
            // No button click or scroll while the panel is being moved.
            if (KScreenManager.Instance != null)
            {
                KScreenManager.Instance.SetEventSystemEnabled(false);
                eventSystemDisabled = true;
            }
        }

        private void ContinueDrag()
        {
            if (dragPanel == null || dragParent == null || !Input.GetMouseButton(0) || !KInputManager.isFocused)
            {
                EndDrag(save: dragPanel != null);
                return;
            }
            if (PointerInParent(dragParent, dragCamera, out Vector2 pointer))
            {
                dragPanel.anchoredPosition = dragStartPosition + (pointer - dragStartPointer);
            }
        }

        private void EndDrag(bool save)
        {
            if (eventSystemDisabled)
            {
                eventSystemDisabled = false;
                if (KScreenManager.Instance != null)
                {
                    KScreenManager.Instance.SetEventSystemEnabled(true);
                }
            }
            if (save && dragPanel != null)
            {
                Vector2 position = dragPanel.anchoredPosition;
                Vector2 offset = dragBaseOffset + (position - dragStartPosition);
                Offsets[dragKey] = new[] { offset.x, offset.y };
                placed[dragPanel.GetInstanceID()] = new Placed { panel = dragPanel, key = dragKey, expected = position, lastSeen = position };
                POptions.WriteSettings(Options.Instance);
            }
            dragPanel = null;
            dragParent = null;
            dragCamera = null;
            dragKey = null;
        }

        private void ResetUnderCursor()
        {
            if (!FindPanelUnderCursor(out RectTransform panel, out string key) || !Offsets.TryGetValue(key, out float[] offset))
            {
                return;
            }
            if (placed.Remove(panel.GetInstanceID()))
            {
                panel.anchoredPosition -= ToVector(offset);
            }
            Offsets.Remove(key);
            POptions.WriteSettings(Options.Instance);
        }

        // ---- Keeping remembered positions -------------------------------------------------------

        private void ApplyRemembered()
        {
            Dictionary<string, float[]> offsets = Offsets;
            if (offsets.Count == 0 || KScreenManager.Instance == null)
            {
                return;
            }
            // Panels that no longer exist (their colony or dialog was closed).
            stale.Clear();
            foreach (KeyValuePair<int, Placed> pair in placed)
            {
                if (pair.Value.panel == null)
                {
                    stale.Add(pair.Key);
                }
            }
            foreach (int id in stale)
            {
                placed.Remove(id);
            }

            List<KScreen> screens = KScreenManager.Instance.screenStack;
            for (int i = 0; i < screens.Count; i++)
            {
                KScreen screen = screens[i];
                if (screen == null || !screen.isActiveAndEnabled || !TryGetPanel(screen, out RectTransform panel, out string key)
                    || !offsets.TryGetValue(key, out float[] saved))
                {
                    continue;
                }
                Vector2 offset = ToVector(saved);
                Vector2 position = panel.anchoredPosition;
                int id = panel.GetInstanceID();
                if (!placed.TryGetValue(id, out Placed entry))
                {
                    // First sighting: it is where the game put it.
                    panel.anchoredPosition = position + offset;
                    placed.Add(id, new Placed { panel = panel, key = key, expected = position + offset, lastSeen = position + offset });
                }
                else if (position != entry.expected)
                {
                    // The game moved it. Wait until it has stopped (it may be animating), then offset from there.
                    if (position == entry.lastSeen)
                    {
                        panel.anchoredPosition = position + offset;
                        entry.expected = position + offset;
                        entry.lastSeen = entry.expected;
                    }
                    else
                    {
                        entry.lastSeen = position;
                    }
                }
            }
        }
    }
}
