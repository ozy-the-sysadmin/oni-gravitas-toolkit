using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The second hair layer of an Extra Duplicants hairstyle: the game draws all hair as one picture over the head and
    /// body, so in the front view the part of a hairstyle outside the head (and below the mouth in the middle of the
    /// face) is an effect sprite (gt_hairlayer_kanim) that follows the hair's snap point
    /// (<see cref="KBatchedAnimTracker"/>) behind the body. The back and profile views are the game's own hair symbol,
    /// which holds the whole hairstyle there (from behind also drawn over the torso, <see cref="HairBackOrder"/>): each Duplicant is its own anim batch, drawn at a depth set by the batch's
    /// id, so a separate anim cannot sit between two Duplicants; this layer is behind every one.
    /// The view is the frame of snapto_hair in the Duplicant's current animation frame: 0 front, 1 back, 2 profile;
    /// some anims (incapacitated, drowning, out of reach) ask for frame 3, past the symbol's 3 frames, which draws
    /// snapto_hair_always frame 0, the front of the hair (MinionIdentity.OnSpawn overrides it with the hair symbol);
    /// others (eating at a table, sleeping in a bed) draw snapto_hair_always itself, frame 0.
    /// Under a hat it follows snapto_hat_hair and plays the style's "_front_hat" anim, cut to what fits under a hat; with
    /// neither shown (helmets, suits) it hides.
    /// Not saved: added again when the Duplicant spawns (<see cref="ExtraDuplicants"/>).
    /// </summary>
    internal sealed class HairLayer : MonoBehaviour
    {
        internal const string HairPrefix = "hair_gt_";
        private const string LayerAnim = "gt_hairlayer_kanim";
        private static readonly KAnimHashedString SnapHair = "snapto_hair";
        private static readonly KAnimHashedString SnapHatHair = "snapto_hat_hair";
        private static readonly KAnimHashedString SnapHairAlways = "snapto_hair_always";

        /// <summary>
        /// Depth offset from the Duplicant (anim z: larger is further away): past the batch offset of up to 0.01 that
        /// KAnimBatchManager.Render adds to every batch, so the layer is behind its own body whatever the batch ids.
        /// </summary>
        private const float Behind = 0.011f;

        private static readonly KAnimHashedString[] HairSymbols = { SnapHair, SnapHatHair, SnapHairAlways };

        /// <summary>snapto_hair frames that draw the front of the hair.</summary>
        private const int FrontFrame = 0, FrontFrameAlways = 3;
        private static readonly HashedString HairAlways = "snapto_hair_always";

        private KBatchedAnimController body;
        private KBatchedAnimController layer;
        private KBatchedAnimTracker tracker;
        private bool? shownHat;
        private bool ui;
        private KAnimHashedString trackedSymbol;
        private string[] animNames;

        /// <summary>
        /// Seen in game: a Duplicant whose hair comes from a mod anim was not drawn after a load or a print while the
        /// game stayed paused, until its symbol overrides were applied again once the load had finished (at Start, or 3
        /// frames later, was too early). They are re-applied at these frame counts after Start.
        /// </summary>
        private static readonly int[] RefreshAt = { 3, 30, 90, 240 };
        private int framesSinceStart, nextRefresh;
        private SymbolOverrideController overrides;
        private int followedVersion = -1, followedShown;

        /// <summary>
        /// A hair accessory was put on: give a Duplicant wearing one of ours the layer, turn it off otherwise. Also a UI
        /// body with its own accessorizer (the skills screen's full-body Duplicant, FullBodyUIMinionWidget).
        /// </summary>
        internal static void Update(Accessorizer accessorizer, Accessory hair)
        {
            if (accessorizer.GetComponent<MinionIdentity>() == null
                && (!accessorizer.TryGetComponent(out KBatchedAnimController anim) || anim.materialType != KAnimBatchGroup.MaterialType.UI))
            {
                return;
            }
            if (Attach(accessorizer.gameObject, hair))
            {
                FollowHair(accessorizer, hair);
            }
        }

        /// <summary>
        /// A Duplicant's portrait (CrewPortrait: schedule, vitals, ...) copies the hair symbol onto its own UI anim without an
        /// accessorizer: it gets the layer of the hairstyle it shows (the portrait is reused for other Duplicants).
        /// </summary>
        /// <param name="inFront">For a body anim that paints its own background (an event popup's scene): drawn behind
        /// the body, the layer would be hidden.</param>
        internal static void UpdatePortrait(KBatchedAnimController portrait, Accessory hair, bool inFront = false)
        {
            if (portrait != null && hair != null && Attach(portrait.gameObject, hair) && inFront)
            {
                portrait.GetComponent<HairLayer>().drawInFront = true;
            }
        }

        private bool drawInFront;

        /// <summary>Gives the layer to a body wearing one of our hairstyles, turns it off otherwise; false when there was none to touch.</summary>
        private static bool Attach(GameObject go, Accessory hair)
        {
            HairLayer existing = go.GetComponent<HairLayer>();
            bool ours = hair.Id.StartsWith(HairPrefix, System.StringComparison.Ordinal) && Assets.TryGetAnim(LayerAnim, out _);
            if (!ours)
            {
                existing?.SetStyle(null);
                return existing != null;
            }
            (existing ?? go.AddComponent<HairLayer>()).SetStyle(hair.Id.Substring(HairPrefix.Length));
            return true;
        }

        /// <summary>
        /// MinionIdentity.OnSpawn copies the hair into two more symbols (priority 1): snapto_hair_always, drawn by the
        /// anims that ask for snapto_hair frame 3, and snapto_hat_hair. A hairstyle put on after that (a loaded colony's
        /// stand-in replaced, another hairstyle) would leave the old hair there; they follow it here.
        /// </summary>
        private static void FollowHair(Accessorizer accessorizer, Accessory hair)
        {
            SymbolOverrideController overrides = accessorizer.GetComponent<SymbolOverrideController>();
            if (overrides == null || overrides.GetSymbolOverrideIdx(HairAlways, 1) < 0)
            {
                return;
            }
            overrides.AddSymbolOverride(HairAlways, hair.symbol, 1);
            AccessorySlot hatHair = Db.Get().AccessorySlots.HatHair;
            Accessory hatVersion = hatHair.Lookup("hat_" + hair.Id);
            if (hatVersion != null)
            {
                overrides.AddSymbolOverride(hatHair.targetSymbolId, hatVersion.symbol, 1);
            }
        }

        private void SetStyle(string id)
        {
            animNames = id == null ? null : new[] { id + "_front", id + "_front_hat" };
            shownHat = null;
            followedVersion = -1;
        }

        private void Start()
        {
            body = GetComponent<KBatchedAnimController>();
            if (body == null)
            {
                enabled = false;
                return;
            }
            overrides = GetComponent<SymbolOverrideController>();
            ui = body.materialType == KAnimBatchGroup.MaterialType.UI;
            layer = ui ? CreateUiLayer() : CreateWorldLayer();
            layer.name = "gt_hairlayer";
            if (!ui)
            {
                tracker = layer.gameObject.AddComponent<KBatchedAnimTracker>();
                tracker.symbol = SnapHair;
                tracker.synchronizeEnabledState = false;
                tracker.fadeOut = false;
            }
            trackedSymbol = SnapHair;
            layer.enabled = false;
        }

        /// <summary>
        /// An effect anim draws with the Simple material, whose shader ignores the highlight colour (selection and hover):
        /// the layer takes the Default material, as buildings do, set before the anim wakes up.
        /// </summary>
        private KBatchedAnimController CreateWorldLayer()
        {
            KBatchedAnimController anim = FXHelpers.CreateEffect(LayerAnim, transform.GetPosition(), transform, false, Grid.SceneLayer.Move, true);
            anim.materialType = KAnimBatchGroup.MaterialType.Default;
            anim.gameObject.SetActive(true);
            return anim;
        }

        /// <summary>
        /// A Duplicant drawn in a UI canvas (Printing Pod and new-colony cards) needs a UI anim beside it: a world effect is
        /// never drawn there, and a canvas draws in sibling order, so the layer is the body's sibling, placed before it.
        /// </summary>
        private KBatchedAnimController CreateUiLayer()
        {
            var go = new GameObject(LayerAnim, typeof(RectTransform));
            go.SetActive(false);
            var rt = (RectTransform)go.transform;
            var bodyRt = (RectTransform)transform;
            rt.SetParent(bodyRt.parent, false);
            rt.anchorMin = bodyRt.anchorMin;
            rt.anchorMax = bodyRt.anchorMax;
            rt.pivot = bodyRt.pivot;
            rt.anchoredPosition = bodyRt.anchoredPosition;
            rt.sizeDelta = bodyRt.sizeDelta;
            rt.localScale = bodyRt.localScale;
            go.AddComponent<UnityEngine.UI.LayoutElement>().ignoreLayout = true;
            var anim = go.AddComponent<KBatchedAnimController>();
            anim.materialType = KAnimBatchGroup.MaterialType.UI;
            anim.animScale = body.animScale;
            anim.setScaleFromAnim = body.setScaleFromAnim;
            anim.animOverrideSize = body.animOverrideSize;
            anim.AnimFiles = new[] { Assets.GetAnim(LayerAnim) };
            batchSlot = FreeBatchSlots.Count > 0 ? FreeBatchSlots.Pop() : usedBatchSlots++;
            anim.SetBatchGroupOverride(LayerAnim + batchSlot);
            go.SetActive(true);
            return anim;
        }

        /// <summary>
        /// Each layer in a canvas has a batch of its own: a canvas renderer draws the whole batch of its anim, and up to 30
        /// anims of one group share a batch, so in a list every row's hair was drawn again by the rows after it, over the
        /// hats. (A Duplicant's body has its own batch already.) The game never frees a batch set, so the numbers that name
        /// them are used again.
        /// </summary>
        private int batchSlot = -1;
        private static readonly System.Collections.Generic.Stack<int> FreeBatchSlots = new System.Collections.Generic.Stack<int>();
        private static int usedBatchSlots;

        /// <summary>
        /// Turned off, a UI anim's canvas renderer keeps the last picture it was given (KBatchedAnimCanvasRenderer only
        /// stops updating it), so the picture is cleared too.
        /// </summary>
        private void Hide()
        {
            layer.enabled = false;
            if (ui && layer.TryGetComponent(out CanvasRenderer canvas))
            {
                canvas.Clear();
            }
        }

        /// <summary>The layer is the body's sibling: a portrait whose body alone is turned off would leave its hair on screen.</summary>
        private void OnDisable()
        {
            if (ui && layer != null)
            {
                Hide();
            }
        }

        private void OnDestroy()
        {
            if (batchSlot >= 0)
            {
                FreeBatchSlots.Push(batchSlot);
            }
            if (layer != null)
            {
                Util.KDestroyGameObject(layer.gameObject);
            }
        }

        private void LateUpdate()
        {
            if (layer == null || body == null)
            {
                return;
            }
            try
            {
                // ApplyOverrides asserts (the game's crash screen) on a body without a batch: one not drawn at the moment.
                if (nextRefresh < RefreshAt.Length && ++framesSinceStart >= RefreshAt[nextRefresh] && body.GetBatch() != null)
                {
                    nextRefresh++;
                    overrides?.ApplyOverrides();
                    body.SetDirty();
                }
                FollowInBackView();
                // The hair symbol the current frame draws (a symbol's visibility flag says nothing of whether the frame has it).
                KAnimHashedString symbol = default;
                int frame = -1;
                if (animNames != null)
                {
                    foreach (KAnimHashedString candidate in HairSymbols)
                    {
                        frame = body.GetSymbolVisiblity(candidate) ? CurrentFrameOf(candidate) : -1;
                        if (frame >= 0)
                        {
                            symbol = candidate;
                            break;
                        }
                    }
                }
                // Front view only, and only while the body itself is drawn: right after a load a Duplicant can have
                // no animation yet.
                bool show = (frame == FrontFrame || frame == FrontFrameAlways && symbol == SnapHair) && body.enabled && body.IsVisible() && body.CurrentAnim != null && body.GetBatch() != null;
                if (layer.enabled != show)
                {
                    if (show)
                    {
                        layer.enabled = true;
                    }
                    else
                    {
                        Hide();
                    }
                    // A re-enabled anim has a new batch instance: its transform is set again.
                    canvasMatrix = default;
                }
                if (!show)
                {
                    return;
                }
                // The hover highlight and overlay tints are set on the body only; the layer is part of the same picture.
                layer.HighlightColour = body.HighlightColour;
                layer.TintColour = body.TintColour;
                layer.OverlayColour = body.OverlayColour;
                if (symbol != trackedSymbol)
                {
                    trackedSymbol = symbol;
                    if (tracker != null)
                    {
                        tracker.symbol = symbol;
                    }
                }
                if (!ui)
                {
                    Vector3 p = layer.transform.GetPosition();
                    float z = transform.GetPosition().z + Behind;
                    if (p.z != z)
                    {
                        p.z = z;
                        layer.transform.SetPosition(p);
                        // Paused, KBatchedAnimUpdater does not update the layer, so the move would not reach its batch
                        // (right after a load the hair stayed in front of the hat until the game ran).
                        layer.UpdateAnim(0f);
                    }
                }
                bool hat = symbol == SnapHatHair;
                if (hat != shownHat)
                {
                    shownHat = hat;
                    layer.Play(animNames[hat ? 1 : 0], KAnim.PlayMode.Loop);
                    canvasMatrix = default;
                }
                if (ui)
                {
                    PlaceInCanvas();
                    FollowInCanvas(symbol);
                }
            }
            catch (System.Exception e)
            {
                Log.WarnOnce("ExtraDuplicants.HairLayer.Update", e);
            }
        }

        /// <summary>Seen from behind: the hair over the torso follows the hair, the hat and the gear the Duplicant shows.</summary>
        private void FollowInBackView()
        {
            if (overrides == null || body.GetBatch() == null)
            {
                return;
            }
            int shown = HairBackOrder.Shown(body);
            if (overrides.version != followedVersion || shown != followedShown)
            {
                HairBackOrder.Follow(body, overrides, animNames != null);
                followedVersion = overrides.version;
                followedShown = shown;
            }
        }

        /// <summary>
        /// In a canvas the layer keeps the body's rectangle (a parent's mask clips by it) and is drawn at the hair symbol by
        /// its batch's transform. KBatchedAnimTracker would move the rectangle to the symbol's canvas-centred coordinates,
        /// off the body (an event popup's layer sat in a corner of the screen).
        /// </summary>
        private void FollowInCanvas(KAnimHashedString symbol)
        {
            var rt = (RectTransform)layer.transform;
            var bodyRt = (RectTransform)transform;
            if (rt.anchoredPosition != bodyRt.anchoredPosition || rt.sizeDelta != bodyRt.sizeDelta || rt.localScale != bodyRt.localScale)
            {
                rt.anchorMin = bodyRt.anchorMin;
                rt.anchorMax = bodyRt.anchorMax;
                rt.pivot = bodyRt.pivot;
                rt.anchoredPosition = bodyRt.anchoredPosition;
                rt.sizeDelta = bodyRt.sizeDelta;
                rt.localScale = bodyRt.localScale;
            }
            Matrix2x3 local = body.GetSymbolLocalTransform(new HashedString(symbol.HashValue), out bool visible);
            if (!visible)
            {
                return;
            }
            Matrix2x3 matrix = body.GetTransformMatrix(new Vector2(layer.animWidth * layer.animScale, -layer.animHeight * layer.animScale)) * local;
            if (matrix != canvasMatrix)
            {
                canvasMatrix = matrix;
                layer.GetBatchInstanceData()?.SetOverrideTransformMatrix(matrix);
                layer.SetDirty();
            }
        }

        private Matrix2x3 canvasMatrix;

        /// <summary>Just before the body in its canvas, which draws children in order.</summary>
        private void PlaceInCanvas()
        {
            int bodyIdx = transform.GetSiblingIndex(), layerIdx = layer.transform.GetSiblingIndex();
            int want = drawInFront ? bodyIdx + 1 : bodyIdx - 1;
            if (layerIdx != want)
            {
                layer.transform.SetSiblingIndex(drawInFront ? (layerIdx < bodyIdx ? bodyIdx : bodyIdx + 1) : (layerIdx < bodyIdx ? bodyIdx - 1 : bodyIdx));
            }
        }

        /// <summary>The frame of <paramref name="symbol"/> in the body's current animation frame, -1 when absent.</summary>
        private int CurrentFrameOf(KAnimHashedString symbol)
        {
            KAnimBatch batch = body.GetBatch();
            int frameIdx = body.GetCurrentFrameIndex();
            if (batch == null || frameIdx < 0 || !batch.group.data.TryGetFrame(frameIdx, out KAnim.Anim.Frame frame))
            {
                return -1;
            }
            var elements = batch.group.data.frameElements;
            for (int i = 0; i < frame.numElements; i++)
            {
                int k = frame.firstElementIdx + i;
                if (k < elements.Count && elements[k].symbol == symbol)
                {
                    return elements[k].frame;
                }
            }
            return -1;
        }
    }
}
