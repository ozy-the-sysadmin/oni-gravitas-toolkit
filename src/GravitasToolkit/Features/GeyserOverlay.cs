using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// An overlay that shows every geyser, vent and volcano of the active asteroid that is not under fog of war, buried
    /// or not, with its kind written under it and a thin outline in the colour of its state: erupting, active between
    /// eruptions, or dormant.
    ///
    /// Worldgen geysers only exist once their area is revealed (WorldGenSpawner spawns them then), so every one found
    /// is on known ground; one whose cells are all still hidden is skipped all the same. They are found in
    /// Components.Geysers (every Geyser) and Components.BuildingAttachPoints (the Aquatic pack's Reef Geyser and
    /// Underwater Vent, which are not Geysers but carry GameTags.GeyserFeature and an attach point).
    ///
    /// Drawing in front of rock: like the game's own overlays (OverlayModes.Power and others), the geyser goes to the
    /// MaskedOverlay Unity layer, which the camera then draws in full colour over the greyed world; and since depth is the
    /// z of an object's position, one step per Grid.SceneLayer, it also moves to FXFront2, in front of the tiles
    /// (KBatchedAnimController.SetSceneLayer). Both are undone when the overlay closes or the option is turned off, and
    /// the depth also while a save is written (the position is saved).
    ///
    /// The outline is eight copies of the geyser's animation on FXFront (MaskedOverlayBG), just behind it, each shifted a
    /// few screen pixels in one of eight directions and painted flat: black tint plus the state colour as highlight,
    /// which only the Default anim material honours. The copies are plain effects (EffectTemplateFx, never saved), keep
    /// to the geyser's animation, hide the symbols it hides (its research meter's), and are shifted again when the
    /// zoom changes. A moved anim only re-registers while it updates, which a paused game does not do, so each move is
    /// followed by SetSceneLayer and SetDirty. Labels reuse the power overlay's world-space label, like LogicLabels.
    ///
    /// The list and the states are refreshed a few times a second while the overlay is on; nothing runs otherwise.
    /// The overlay's registrations are made through Core/ModOverlay.cs: as a colony loads with the option on, or when it is
    /// turned on in game.
    /// </summary>
    [FeatureInfo(FeatureCategory.Information, "sprite:codexIconGeysers")]
    internal sealed class GeyserOverlay : Feature
    {
        public static readonly HashedString ModeId = new HashedString("GravitasToolkitGeysers");

        private const string ButtonIcon = "codexIconGeysers";
        private const float RefreshSeconds = 0.25f;
        private const Grid.SceneLayer FrontLayer = Grid.SceneLayer.FXFront2;
        private const Grid.SceneLayer OutlineLayer = Grid.SceneLayer.FXFront;

        /// <summary>Outline width in screen pixels.</summary>
        private const float OutlinePixels = 2.5f;

        /// <summary>Gap between the geyser's position (its bottom row's lower edge) and the label's top, in cells: the art hangs below it.</summary>
        private const float LabelGap = 0.7f;

        /// <summary>Smallest label text height on screen, in interface pixels (scaled with the game's interface scale).</summary>
        private const float LabelPixels = 13f;

        /// <summary>Text height of the power overlay's label at its own scale, in world units (measured on screen).</summary>
        internal const float LabelWorldHeight = 0.3f;

        // Player-visible text (STRINGS.GRAVITASTOOLKIT.GEYSER_OVERLAY).
        private static LocString ButtonText = "Geysers";
        private static LocString ButtonTooltip = "Shows every geyser, vent and volcano that is not under fog of war, even buried, with its kind and whether it is erupting.";
        private static LocString LegendTitle = "GEYSERS";
        private static LocString LegendErupting = "Erupting";
        private static LocString LegendActive = "Active";
        private static LocString LegendDormant = "Dormant";
        private static LocString LegendEruptingTooltip = "Erupting now.";
        private static LocString LegendActiveTooltip = "In its active period, between two eruptions (shown as Idle when hovered).";
        private static LocString LegendDormantTooltip = "Dormant: no eruption until its active period starts again.";

        private enum State : byte
        {
            Erupting,
            Active,
            Dormant,
        }

        private static readonly Color32[] StateColours =
        {
            new Color32(0x5f, 0xd3, 0x5f, 0xff),
            new Color32(0xf0, 0xc9, 0x3c, 0xff),
            new Color32(0xe0, 0x55, 0x4a, 0xff),
        };

        private static readonly Vector2[] Directions =
        {
            new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f),
            new Vector2(0.7071f, 0.7071f), new Vector2(-0.7071f, 0.7071f), new Vector2(0.7071f, -0.7071f), new Vector2(-0.7071f, -0.7071f),
        };

        /// <summary>One geyser on show.</summary>
        private sealed class Shown
        {
            public KBatchedAnimController anim;
            public Grid.SceneLayer layer;
            public float z;
            public int unityLayer;
            public bool placed;
            public readonly KBatchedAnimController[] outline = new KBatchedAnimController[8];
            public LocText label;
            public Vector3 labelScale;
            public State state;
            public bool seen;
        }

        private static GeyserOverlay instance;

        private static readonly ModOverlay overlay = new ModOverlay(ModeId, () => new Mode(), CellColour, ButtonIcon,
            () => ButtonText, () => ButtonTooltip, () => LegendTitle);

        // Unity layers the game's overlays draw in full colour over the greyed world (OverlayModes.Power and others).
        private static int geyserLayer;
        private static int outlineLayer;
        private static int cameraMask;

        private readonly Dictionary<KBatchedAnimController, Shown> shown = new Dictionary<KBatchedAnimController, Shown>();
        private readonly List<KBatchedAnimController> found = new List<KBatchedAnimController>();
        private readonly List<KBatchedAnimController> gone = new List<KBatchedAnimController>();
        private readonly List<Graphic> graphics = new List<Graphic>();
        private float lastRefresh = float.MinValue;
        private float lastOrtho = -1f;
        private float interfaceScale = 1f;
        private int lastWorld = -1;
        private bool on;

        public GeyserOverlay()
        {
            instance = this;
        }

        public override string Id => "GeyserOverlay";

        public override bool IsWanted(Options options) => options.GeyserOverlay;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(OverlayScreen), nameof(OverlayScreen.RegisterModes)),
                nameof(RegisterModes_Postfix), "OverlayScreen.RegisterModes");
            Postfix(AccessTools.Method(typeof(SimDebugView), nameof(SimDebugView.OnPrefabInit)),
                nameof(SimDebugView_OnPrefabInit_Postfix), "SimDebugView.OnPrefabInit");
            Postfix(AccessTools.Method(typeof(OverlayMenu), nameof(OverlayMenu.InitializeToggles)),
                nameof(InitializeToggles_Postfix), "OverlayMenu.InitializeToggles");
            Postfix(AccessTools.Method(typeof(OverlayLegend), nameof(OverlayLegend.OnSpawn)),
                nameof(OverlayLegend_OnSpawn_Postfix), "OverlayLegend.OnSpawn");
            // The geysers' positions are saved: put them back on their own layer while a save is written.
            BracketSave(() => instance.ApplyLayers(false), () => instance.ApplyLayers(instance.on));
            ForgetOnSceneLoad(() =>
            {
                instance.on = false;
                instance.shown.Clear();
            });
        }

        protected override void OnActiveChanged()
        {
            try
            {
                overlay.SetLive(Active);
            }
            catch (Exception e)
            {
                Log.WarnOnce("GeyserOverlay.SetLive", e);
            }
        }

        public override void OnOptionsChanged()
        {
            foreach (Shown entry in shown.Values)
            {
                RemoveLabel(entry);
                AddLabel(entry);
                Follow(entry, true);
            }
        }

        // ---- Registration (Core/ModOverlay.cs) ----------------------------------------------------

        private static void RegisterModes_Postfix(OverlayScreen __instance)
        {
            try
            {
                if (instance.Active)
                {
                    overlay.AtRegisterModes(__instance);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("GeyserOverlay.RegisterModes", e);
            }
        }

        private static void SimDebugView_OnPrefabInit_Postfix(SimDebugView __instance)
        {
            try
            {
                // The hover card then lists a geyser's status (erupting, idle, dormant) as in the normal view.
                overlay.AtSimDebugView(__instance, instance.Active);
            }
            catch (Exception e)
            {
                Log.WarnOnce("GeyserOverlay.SimDebugView", e);
            }
        }

        private static void InitializeToggles_Postfix(OverlayMenu __instance)
        {
            try
            {
                if (instance.Active)
                {
                    overlay.AtMenu(__instance);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("GeyserOverlay.InitializeToggles", e);
            }
        }

        private static void OverlayLegend_OnSpawn_Postfix(OverlayLegend __instance)
        {
            try
            {
                if (instance.Active)
                {
                    overlay.AtLegend(__instance);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("GeyserOverlay.OverlayLegend", e);
            }
        }

        private static Color CellColour(SimDebugView view, int cell) => Color.clear;

        // ---- The mode ---------------------------------------------------------------------------

        private sealed class Mode : OverlayModes.Mode
        {
            public override HashedString ViewMode() => ModeId;

            public override string GetSoundName() => "Harvest";

            public override void Enable()
            {
                try
                {
                    geyserLayer = LayerMask.NameToLayer("MaskedOverlay");
                    outlineLayer = LayerMask.NameToLayer("MaskedOverlayBG");
                    cameraMask = LayerMask.GetMask("MaskedOverlay", "MaskedOverlayBG");
                    Camera.main.cullingMask |= cameraMask;
                    // The select tool passes over what is on another layer than its own: the geysers could not be clicked.
                    SelectTool.Instance.SetLayerMask(SelectTool.Instance.GetDefaultLayerMask() | cameraMask);
                    instance.on = true;
                    instance.lastRefresh = float.MinValue;
                    instance.lastOrtho = -1f;
                    instance.Update();
                }
                catch (Exception e)
                {
                    Log.WarnOnce("GeyserOverlay.Enable", e);
                }
            }

            public override void Update()
            {
                try
                {
                    instance.Update();
                }
                catch (Exception e)
                {
                    Log.WarnOnce("GeyserOverlay.Update", e);
                }
            }

            public override void Disable()
            {
                try
                {
                    instance.on = false;
                    instance.HideAll();
                    Camera.main.cullingMask &= ~cameraMask;
                    SelectTool.Instance.ClearLayerMask();
                }
                catch (Exception e)
                {
                    Log.WarnOnce("GeyserOverlay.Disable", e);
                }
            }

            public override List<LegendEntry> GetCustomLegendData()
            {
                return new List<LegendEntry>
                {
                    new LegendEntry(LegendErupting, LegendEruptingTooltip, StateColours[(int)State.Erupting]),
                    new LegendEntry(LegendActive, LegendActiveTooltip, StateColours[(int)State.Active]),
                    new LegendEntry(LegendDormant, LegendDormantTooltip, StateColours[(int)State.Dormant]),
                };
            }
        }

        // ---- Showing (main thread) --------------------------------------------------------------

        private void Update()
        {
            if (!on || !Active || ClusterManager.Instance == null)
            {
                return;
            }
            float now = Time.unscaledTime;
            int world = ClusterManager.Instance.activeWorldId;
            if (world != lastWorld || now - lastRefresh >= RefreshSeconds)
            {
                if (world != lastWorld)
                {
                    HideAll();
                    lastWorld = world;
                }
                lastRefresh = now;
                Refresh(world);
            }
            float ortho = Camera.main != null ? Camera.main.orthographicSize : 0f;
            bool zoomed = ortho != lastOrtho;
            lastOrtho = ortho;
            if (zoomed)
            {
                GameObject canvas = GameScreenManager.Instance != null ? GameScreenManager.Instance.ssOverlayCanvas : null;
                interfaceScale = canvas != null && canvas.TryGetComponent(out KCanvasScaler scaler) ? scaler.GetCanvasScale() : 1f;
            }
            foreach (Shown entry in shown.Values)
            {
                Follow(entry, zoomed);
            }
        }

        private void Refresh(int world)
        {
            found.Clear();
            foreach (Geyser geyser in Components.Geysers.GetItems(world))
            {
                Add(geyser);
            }
            foreach (BuildingAttachPoint point in Components.BuildingAttachPoints.Items)
            {
                if (point != null && point.HasTag(GameTags.GeyserFeature) && point.GetMyWorldId() == world && !point.TryGetComponent(out Geyser _))
                {
                    Add(point);
                }
            }

            foreach (Shown entry in shown.Values)
            {
                entry.seen = false;
            }
            foreach (KBatchedAnimController anim in found)
            {
                if (!shown.TryGetValue(anim, out Shown entry))
                {
                    entry = Show(anim);
                    shown.Add(anim, entry);
                }
                entry.seen = true;
                State state = StateOf(anim.gameObject);
                if (state != entry.state)
                {
                    entry.state = state;
                    Paint(entry);
                }
            }
            gone.Clear();
            foreach (KeyValuePair<KBatchedAnimController, Shown> pair in shown)
            {
                if (!pair.Value.seen)
                {
                    gone.Add(pair.Key);
                }
            }
            foreach (KBatchedAnimController anim in gone)
            {
                Hide(shown[anim]);
                shown.Remove(anim);
            }
            gone.Clear();
            found.Clear();
        }

        private void Add(KMonoBehaviour feature)
        {
            if (feature != null && feature.TryGetComponent(out KBatchedAnimController anim) && AnyCellVisible(feature))
            {
                found.Add(anim);
            }
        }

        private static bool AnyCellVisible(KMonoBehaviour feature)
        {
            int origin = Grid.PosToCell(feature);
            if (!Grid.IsValidCell(origin))
            {
                return false;
            }
            if (Grid.IsVisible(origin))
            {
                return true;
            }
            if (feature.TryGetComponent(out OccupyArea area))
            {
                foreach (CellOffset offset in area.OccupiedCellsOffsets)
                {
                    int cell = Grid.OffsetCell(origin, offset);
                    if (Grid.IsValidCell(cell) && Grid.IsVisible(cell))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>The state machines: Geyser, BreathingGeyser (Reef Geyser), UnderwaterVent.</summary>
        private static State StateOf(GameObject go)
        {
            if (go.TryGetComponent(out Geyser geyser) && geyser.smi != null)
            {
                Geyser.StatesInstance smi = geyser.smi;
                if (smi.IsInsideState(smi.sm.erupt))
                {
                    return State.Erupting;
                }
                return smi.IsInsideState(smi.sm.dormant) ? State.Dormant : State.Active;
            }
            BreathingGeyser.Instance breathing = go.GetSMI<BreathingGeyser.Instance>();
            if (breathing != null)
            {
                if (breathing.IsInsideState(breathing.sm.active.exhale))
                {
                    return State.Erupting;
                }
                return breathing.IsInsideState(breathing.sm.active) ? State.Active : State.Dormant;
            }
            UnderwaterVent.Instance vent = go.GetSMI<UnderwaterVent.Instance>();
            if (vent != null)
            {
                if (vent.IsInsideState(vent.sm.on.erupting))
                {
                    return State.Erupting;
                }
                return vent.IsInsideState(vent.sm.on) ? State.Active : State.Dormant;
            }
            return State.Active;
        }

        private Shown Show(KBatchedAnimController anim)
        {
            Shown entry = new Shown
            {
                anim = anim,
                layer = anim.sceneLayer,
                z = anim.transform.GetPosition().z,
                unityLayer = anim.gameObject.layer,
                state = (State)255,
            };
            anim.SetSceneLayer(FrontLayer);
            anim.SetLayer(geyserLayer);
            for (int i = 0; i < entry.outline.Length; i++)
            {
                entry.outline[i] = MakeOutline(anim);
            }
            AddLabel(entry);
            return entry;
        }

        private void AddLabel(Shown entry)
        {
            if (!Options.Instance.GeyserOverlayNames || entry.anim == null)
            {
                return;
            }
            entry.label = MakeLabel(LabelFor(entry.anim));
            if (entry.label != null)
            {
                entry.labelScale = entry.label.rectTransform.localScale;
            }
        }

        private static void RemoveLabel(Shown entry)
        {
            if (entry.label != null)
            {
                UnityEngine.Object.Destroy(entry.label.gameObject);
            }
            entry.label = null;
        }

        private static string LabelFor(KBatchedAnimController anim)
        {
            // The kind ("Cool Steam Vent"), not the geyser's own generated name.
            KPrefabID id = anim.GetComponent<KPrefabID>();
            GameObject prefab = id != null ? Assets.GetPrefab(id.PrefabTag) : null;
            return STRINGS.UI.StripLinkFormatting(prefab != null ? prefab.GetProperName() : anim.gameObject.GetProperName());
        }

        private static KBatchedAnimController MakeOutline(KBatchedAnimController master)
        {
            GameObject prefab = Assets.GetPrefab(EffectConfigs.EffectTemplateId);
            KBatchedAnimController copy = GameUtil.KInstantiate(prefab, master.transform.GetPosition(), OutlineLayer).GetComponent<KBatchedAnimController>();
            copy.name = "GravitasToolkitGeyserOutline";
            copy.AnimFiles = master.AnimFiles;
            copy.FlipX = master.FlipX;
            copy.Offset = master.Offset;
            // Effects draw with the Simple material, which ignores the highlight colour that paints the copy flat.
            copy.materialType = KAnimBatchGroup.MaterialType.Default;
            copy.gameObject.SetActive(true);
            copy.SetLayer(outlineLayer);
            foreach (KAnimHashedString symbol in master.hiddenSymbolsSet)
            {
                copy.SetSymbolVisiblity(symbol, false);
            }
            copy.TintColour = new Color32(0, 0, 0, 255);
            if (master.CurrentAnim != null)
            {
                copy.Play(master.currentAnim, master.PlayMode);
                copy.SetElapsedTime(master.GetElapsedTime());
            }
            return copy;
        }

        private LocText MakeLabel(string text)
        {
            OverlayScreen screen = OverlayScreen.Instance;
            if (screen == null || screen.powerLabelPrefab == null || screen.powerLabelParent == null)
            {
                return null;
            }
            LocText label = Util.KInstantiateUI<LocText>(screen.powerLabelPrefab.gameObject, screen.powerLabelParent.gameObject);
            label.gameObject.name = "GravitasToolkitGeyserLabel";
            // The power overlay's label has a second text for the unit; it is not used here.
            for (int i = 0; i < label.transform.childCount; i++)
            {
                label.transform.GetChild(i).gameObject.SetActive(false);
            }
            // World-space UI that accepts raycasts swallows clicks meant for the world underneath.
            graphics.Clear();
            label.GetComponentsInChildren(true, graphics);
            foreach (Graphic graphic in graphics)
            {
                graphic.raycastTarget = false;
            }
            graphics.Clear();
            if (label.TryGetComponent(out ToolTip toolTip))
            {
                toolTip.enabled = false;
            }
            label.key = string.Empty;
            label.alignment = TextAlignmentOptions.Center;
            label.color = Color.white;
            label.SetText(text);
            label.gameObject.SetActive(true);
            return label;
        }

        private static void Paint(Shown entry)
        {
            Color32 colour = StateColours[(int)entry.state];
            foreach (KBatchedAnimController copy in entry.outline)
            {
                if (copy != null)
                {
                    copy.HighlightColour = colour;
                }
            }
        }

        /// <summary>Keeps the outline on the geyser's animation, and its width in pixels when the zoom changes.</summary>
        private void Follow(Shown entry, bool zoomed)
        {
            KBatchedAnimController master = entry.anim;
            if (master == null)
            {
                return;
            }
            HashedString anim = master.currentAnim;
            float elapsed = master.GetElapsedTime();
            bool place = zoomed || !entry.placed;
            entry.placed = true;
            float shift = OutlinePixels * 2f * lastOrtho / Mathf.Max(1, Screen.height);
            Vector3 position = master.transform.GetPosition();
            for (int i = 0; i < entry.outline.Length; i++)
            {
                KBatchedAnimController copy = entry.outline[i];
                if (copy == null)
                {
                    continue;
                }
                if (copy.currentAnim != anim && anim.IsValid)
                {
                    copy.Play(anim, master.PlayMode);
                }
                copy.SetElapsedTime(elapsed);
                if (place)
                {
                    copy.transform.SetPosition(new Vector3(position.x + Directions[i].x * shift, position.y + Directions[i].y * shift, Grid.GetLayerZ(OutlineLayer)));
                    // The anim only notices a moved transform while it updates, which a paused game does not do.
                    copy.SetSceneLayer(OutlineLayer);
                    copy.SetDirty();
                }
            }
            if (place && entry.label != null)
            {
                // The power overlay's label is sized in the world; zoomed out, it grows to stay readable.
                float wanted = LabelPixels * interfaceScale * 2f * lastOrtho / Mathf.Max(1, Screen.height);
                float scale = Mathf.Max(1f, wanted / LabelWorldHeight) * Options.Instance.GeyserOverlayNameSize / 100f;
                RectTransform rect = entry.label.rectTransform;
                rect.localScale = new Vector3(entry.labelScale.x * scale, entry.labelScale.y * scale, entry.labelScale.z);
                float half = LabelWorldHeight * scale * 0.5f;
                rect.SetPosition(new Vector3(position.x, position.y - LabelGap - half, OverlayScreen.Instance.powerLabelOffset.z));
            }
        }

        private void Hide(Shown entry)
        {
            Restore(entry);
            for (int i = 0; i < entry.outline.Length; i++)
            {
                if (entry.outline[i] != null)
                {
                    UnityEngine.Object.Destroy(entry.outline[i].gameObject);
                }
                entry.outline[i] = null;
            }
            RemoveLabel(entry);
        }

        private void HideAll()
        {
            foreach (Shown entry in shown.Values)
            {
                Hide(entry);
            }
            shown.Clear();
            lastWorld = -1;
        }

        /// <summary>Gives the geyser back its own layer and depth.</summary>
        private static void Restore(Shown entry)
        {
            KBatchedAnimController anim = entry.anim;
            if (anim == null)
            {
                return;
            }
            anim.SetSceneLayer(entry.layer);
            anim.SetLayer(entry.unityLayer);
            Vector3 position = anim.transform.GetPosition();
            if (position.z != entry.z)
            {
                position.z = entry.z;
                anim.transform.SetPosition(position);
            }
        }

        /// <summary>Puts the geysers on show back on their own layer, or in front again.</summary>
        private void ApplyLayers(bool front)
        {
            foreach (Shown entry in shown.Values)
            {
                if (front)
                {
                    if (entry.anim != null)
                    {
                        entry.anim.SetSceneLayer(FrontLayer);
                        entry.anim.SetLayer(geyserLayer);
                    }
                }
                else
                {
                    Restore(entry);
                }
            }
        }
    }
}
