using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The second hair layer of an Extra Duplicants hairstyle: the game draws all hair as one picture over the head and
    /// body, so a hairstyle's other parts are an effect sprite (gt_hairlayer_kanim) that follows the hair's snap point
    /// (<see cref="KBatchedAnimTracker"/>) at its own depth. Which part shows follows the frame of snapto_hair in the
    /// Duplicant's current animation frame (0 front, 1 back, 2 profile):
    ///  front    the hair outside the head (and below the mouth in the middle of the face), behind the whole body;
    ///  back     the whole hairstyle, in front of the whole Duplicant (the game's hair layer stays empty);
    ///  profile  the whole hairstyle, in front of the Duplicant (the game's hair layer stays empty).
    /// Under a hat it follows snapto_hat_hair; with neither shown (helmets, suits) it hides.
    /// Not saved: added again when the Duplicant spawns (<see cref="ExtraDuplicants"/>).
    /// </summary>
    internal sealed class HairLayer : MonoBehaviour
    {
        internal const string HairPrefix = "hair_gt_";
        private const string LayerAnim = "gt_hairlayer_kanim";
        private static readonly string[] Views = { "_front", "_back", "_profile" };
        private static readonly KAnimHashedString SnapHair = "snapto_hair";
        private static readonly KAnimHashedString SnapHatHair = "snapto_hat_hair";

        /// <summary>Depth offsets from the Duplicant (anim z: larger is further away).</summary>
        private const float Behind = 0.004f, InFront = -0.004f;

        private KBatchedAnimController body;
        private KBatchedAnimController layer;
        private KBatchedAnimTracker tracker;
        private int shownView = -1;
        private KAnimHashedString trackedSymbol;
        private string[] animNames;

        /// <summary>
        /// Seen in game: a Duplicant whose hair comes from a mod anim was not drawn after a load or a print while the
        /// game stayed paused, until its symbol overrides were applied again once the load had finished (at Start, or 3
        /// frames later, was too early). They are re-applied at these frame counts after Start.
        /// </summary>
        private static readonly int[] RefreshAt = { 3, 30, 90, 240 };
        private int framesSinceStart, nextRefresh;

        /// <summary>A hair accessory was put on: give a Duplicant wearing one of ours the layer, turn it off otherwise.</summary>
        internal static void Update(Accessorizer accessorizer, Accessory hair)
        {
            if (accessorizer.GetComponent<MinionIdentity>() == null)
            {
                return;
            }
            HairLayer existing = accessorizer.GetComponent<HairLayer>();
            bool ours = hair.Id.StartsWith(HairPrefix, System.StringComparison.Ordinal) && Assets.TryGetAnim(LayerAnim, out _);
            if (!ours)
            {
                if (existing != null)
                {
                    existing.SetStyle(null);
                }
                return;
            }
            (existing ?? accessorizer.gameObject.AddComponent<HairLayer>()).SetStyle(hair.Id.Substring(HairPrefix.Length));
        }

        private void SetStyle(string id)
        {
            animNames = id == null ? null : new[] { id + Views[0], id + Views[1], id + Views[2] };
            shownView = -1;
        }

        private void Start()
        {
            body = GetComponent<KBatchedAnimController>();
            if (body == null)
            {
                enabled = false;
                return;
            }
            layer = FXHelpers.CreateEffect(LayerAnim, transform.GetPosition(), transform, false, Grid.SceneLayer.Move);
            layer.name = "gt_hairlayer";
            tracker = layer.gameObject.AddComponent<KBatchedAnimTracker>();
            tracker.symbol = SnapHair;
            tracker.synchronizeEnabledState = false;
            tracker.fadeOut = false;
            trackedSymbol = SnapHair;
            layer.enabled = false;

        }

        private void OnDestroy()
        {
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
                if (nextRefresh < RefreshAt.Length && ++framesSinceStart >= RefreshAt[nextRefresh])
                {
                    nextRefresh++;
                    GetComponent<SymbolOverrideController>()?.ApplyOverrides();
                    body.SetDirty();
                }
                KAnimHashedString symbol = body.GetSymbolVisiblity(SnapHair) ? SnapHair
                    : body.GetSymbolVisiblity(SnapHatHair) ? SnapHatHair : default;
                int view = symbol.IsValid() && animNames != null ? CurrentFrameOf(symbol) : -1;
                // Only while the body itself is drawn: right after a load a Duplicant can have no animation yet.
                bool show = view >= 0 && body.enabled && body.IsVisible() && body.CurrentAnim != null && body.GetBatch() != null;
                if (layer.enabled != show)
                {
                    layer.enabled = show;
                }
                if (!show)
                {
                    return;
                }
                if (symbol != trackedSymbol)
                {
                    trackedSymbol = symbol;
                    tracker.symbol = symbol;
                }
                view = Mathf.Clamp(view, 0, 2);
                if (view != shownView)
                {
                    shownView = view;
                    layer.Play(animNames[view], KAnim.PlayMode.Loop);
                    Vector3 p = layer.transform.GetPosition();
                    p.z = transform.GetPosition().z + (view == 0 ? Behind : InFront);
                    layer.transform.SetPosition(p);
                }
            }
            catch (System.Exception e)
            {
                Log.WarnOnce("ExtraDuplicants.HairLayer.Update", e);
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
