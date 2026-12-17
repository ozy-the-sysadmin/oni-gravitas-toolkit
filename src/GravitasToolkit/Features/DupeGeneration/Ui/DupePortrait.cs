using System;
using GravitasToolkit.Core;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.DupeGeneration.Ui
{
    /// <summary>
    /// The editor's portrait: the game's own blueprint-room backdrop and Duplicant preview, built exactly as the card builds
    /// them (CharacterContainer.SetAnimator: the MinionSelectPreview prefab, the card's backdrop anim), framed as on the card
    /// and scaled to the box. The outfit follows the edit live; a whole reroll or a new look rebuilds it. The look is drawn
    /// from the edited personality, not the stats' (which change only on OK). Falls back to a plain panel.
    /// </summary>
    internal sealed class DupePortrait
    {
        private const string StandardBackdrop = "crewselect_backdrop_kanim";
        private const string BionicBackdrop = "updated_crewSelect_bionic_backdrop_kanim";
        private const string SwimBackdrop = "crewselect_backdrop_swim_kanim";
        private const string BackdropLoop = "crewSelect_bg";

        private readonly CharacterContainer card;
        private readonly RectTransform box;
        private readonly Image plain;
        private RectTransform frame;
        private KBatchedAnimController anim;
        private KBatchedAnimController backdrop;
        private MinionStartingStats shown;
        private Personality shownPersonality;
        private string shownOutfit;
        private Rect backdropRect;
        private bool failed;

        /// <summary>Figure only (outfit tiles): no backdrop, framed on the Duplicant itself, whole figure in the box.</summary>
        private readonly bool figure;

        public RectTransform Box => box;

        /// <summary>The preview's anim controller (tests).</summary>
        public KBatchedAnimController Anim => anim;

        private DupePortrait(CharacterContainer card, RectTransform box, Image plain, bool figure)
        {
            this.card = card;
            this.box = box;
            this.plain = plain;
            this.figure = figure;
        }

        public static DupePortrait Create(Transform parent, CharacterContainer card, bool figure = false)
        {
            RectTransform box = UiKit.Rect(parent, "Portrait");
            Image plain = UiKit.Image(box, DupeColors.PortraitBlue, figure ? UiGlyphs.Rounded : null);
            // A stencil mask: the anims draw through KBatchedAnimCanvasRenderer, which is IMaskable (RectMask2D would not clip them).
            Mask mask = box.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = true;
            return new DupePortrait(card, box, plain, figure);
        }

        public void Place(float x, float y, float w, float h)
        {
            UiKit.Place(box, x, y, w, h);
            Frame();
        }

        /// <summary>
        /// Shows the Duplicant of <paramref name="stats"/> with the look of <paramref name="personality"/> in
        /// <paramref name="outfit"/>; cheap when only the outfit changed.
        /// </summary>
        public void Show(MinionStartingStats stats, Personality personality, DupeOutfitInfo outfit, bool bionic)
        {
            if (stats == null || personality == null || failed)
            {
                plain.color = bionic ? DupeColors.PortraitBionic : DupeColors.PortraitBlue;
                return;
            }
            try
            {
                if (stats != shown || personality != shownPersonality || anim == null)
                {
                    Build(stats, personality, bionic);
                    shownOutfit = "\u0001";
                }
                string id = outfit != null ? outfit.Id : null;
                if (anim != null && id != shownOutfit)
                {
                    stats.ApplyOutfit(personality, anim.gameObject, outfit != null ? outfit.Outfit : default);
                    shownOutfit = id;
                }
            }
            catch (Exception e)
            {
                failed = true;
                Log.WarnOnce("DupeUi.Portrait", e);
                Clear();
                plain.color = bionic ? DupeColors.PortraitBionic : DupeColors.PortraitBlue;
            }
        }

        private void Clear()
        {
            if (frame != null)
            {
                UnityEngine.Object.Destroy(frame.gameObject);
            }
            frame = null;
            anim = null;
            backdrop = null;
            shown = null;
            shownPersonality = null;
        }

        private void Build(MinionStartingStats stats, Personality personality, bool bionic)
        {
            Clear();
            shown = stats;
            shownPersonality = personality;
            plain.color = bionic ? DupeColors.PortraitBionic : DupeColors.PortraitBlue;
            if (card == null || card.contentBody == null)
            {
                return;
            }
            var body = (RectTransform)card.contentBody.transform;
            frame = UiKit.Rect(box, "Frame");
            frame.anchorMin = frame.anchorMax = new Vector2(0.5f, 0.5f);
            frame.pivot = body.pivot;
            frame.sizeDelta = body.rect.size;
            backdropRect = new Rect(body.rect.xMin, body.rect.yMin, body.rect.width, body.rect.height);
            if (card.bgAnimController != null && !figure)
            {
                // Where the card's backdrop sits relative to its content body, so ours is framed the same way.
                var corners = new Vector3[4];
                card.bgAnimController.rectTransform().GetWorldCorners(corners);
                Vector3 a = body.InverseTransformPoint(corners[0]);
                Vector3 b = body.InverseTransformPoint(corners[2]);
                Rect bgRect = backdropRect;
                if (Mathf.Abs(b.x - a.x) > 1f && Mathf.Abs(b.y - a.y) > 1f)
                {
                    bgRect = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
                }
                // The part of the backdrop the card shows is its PortraitContainer's mask (292 x 172 in U60), not the
                // backdrop's own 100 x 100 rect (kanims draw by animScale, beyond their rect): frame by that window.
                Mask window = card.bgAnimController.GetComponentInParent<Mask>();
                if (window != null)
                {
                    ((RectTransform)window.transform).GetWorldCorners(corners);
                    a = body.InverseTransformPoint(corners[0]);
                    b = body.InverseTransformPoint(corners[2]);
                    if (Mathf.Abs(b.x - a.x) > 1f && Mathf.Abs(b.y - a.y) > 1f)
                    {
                        backdropRect = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
                    }
                }
                // Cloned under an inactive frame and without the card's material: Instantiate copies the public uiMat
                // reference, and the clone's KBatchedAnimCanvasRenderer.SetBatch destroys "its" old material, which is
                // the card's own (the card's backdrop then threw NRE every frame in CopyPropertyBlockToMaterial).
                frame.gameObject.SetActive(false);
                GameObject bgGo = Util.KInstantiateUI(card.bgAnimController.gameObject, frame.gameObject);
                foreach (KBatchedAnimCanvasRenderer r in bgGo.GetComponentsInChildren<KBatchedAnimCanvasRenderer>(true))
                {
                    r.uiMat = null;
                }
                bgGo.SetActive(true);
                frame.gameObject.SetActive(true);
                var bgRt = (RectTransform)bgGo.transform;
                bgRt.anchorMin = bgRt.anchorMax = frame.pivot;
                bgRt.pivot = new Vector2(0.5f, 0.5f);
                bgRt.sizeDelta = bgRect.size;
                bgRt.anchoredPosition = bgRect.center;
                bgRt.localScale = Vector3.one;
                backdrop = bgGo.GetComponent<KBatchedAnimController>();
                PlayBackdrop(stats, bionic);
            }
            GameObject preview = Util.KInstantiateUI(Assets.GetPrefab(GameTags.MinionSelectPreview), frame.gameObject);
            anim = preview.GetComponent<KBatchedAnimController>();
            preview.SetActive(true);
            anim.animScale = card.baseCharacterScale;
            BaseMinionConfig.ConfigureSymbols(preview);
            stats.ApplyTraits(preview);
            stats.ApplyRace(preview);
            // MinionStartingStats.ApplyAccessories with the edited personality.
            Accessorizer accessorizer = preview.GetComponent<Accessorizer>();
            accessorizer.ApplyMinionPersonality(personality);
            accessorizer.UpdateHairBasedOnHat();
            stats.ApplyJoyResponseOutfit(personality, preview);
            stats.ApplyExperience(preview);
            KAnimFile idle = Assets.GetAnim(card.GetIdleAnim(stats));
            if (idle != null)
            {
                anim.AddAnimOverrides(idle);
                anim.randomiseLoopedOffset = true;
            }
            KAnimFile fx = Assets.GetAnim(new HashedString("crewSelect_fx_kanim"));
            if (fx != null)
            {
                anim.AddAnimOverrides(fx);
            }
            anim.Queue("idle_default", KAnim.PlayMode.Loop);
            if (figure)
            {
                // The preview's own rect in the frame (the card's 100 x 120 figure box): head room above for hair, the feet
                // at its bottom; the figure is drawn slightly wider than its rect.
                var c = new Vector3[4];
                anim.rectTransform().GetWorldCorners(c);
                Vector3 a = frame.InverseTransformPoint(c[0]);
                Vector3 b = frame.InverseTransformPoint(c[2]);
                Rect r = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
                if (r.width > 1f && r.height > 1f)
                {
                    backdropRect = Rect.MinMaxRect(r.xMin - r.width * 0.1f, r.yMin - r.height * 0.04f, r.xMax + r.width * 0.1f, r.yMax + r.height * 0.12f);
                }
            }
            Frame();
        }

        private void PlayBackdrop(MinionStartingStats stats, bool bionic)
        {
            string file = bionic ? BionicBackdrop : StandardBackdrop;
            if (!bionic)
            {
                foreach (Klei.AI.Trait t in stats.Traits)
                {
                    if (t != null && (t.Id == "GrantSkill_Swimming" || t.Id == "GrantSkill_Swimming2"))
                    {
                        file = SwimBackdrop;
                    }
                }
            }
            KAnimFile kanim = Assets.GetAnim(file);
            if (kanim == null || backdrop == null)
            {
                return;
            }
            backdrop.SwapAnims(new[] { kanim });
            KAnimFileData data = kanim.GetData();
            bool pre = false;
            for (int i = 0; data != null && i < data.animCount; i++)
            {
                KAnim.Anim a = data.GetAnim(i);
                if (a.name.EndsWith("_pre", StringComparison.Ordinal))
                {
                    backdrop.Play(a.name);
                    pre = true;
                    break;
                }
            }
            if (pre)
            {
                backdrop.Queue(BackdropLoop, KAnim.PlayMode.Loop);
            }
            else
            {
                backdrop.Play(BackdropLoop, KAnim.PlayMode.Loop);
            }
        }

        /// <summary>Scales the card-sized frame so the card's backdrop covers the box, centred.</summary>
        private void Frame()
        {
            if (frame == null || backdropRect.width < 1f || backdropRect.height < 1f)
            {
                return;
            }
            Vector2 size = box.sizeDelta;
            // The card portrait covers its box with the backdrop; a figure fits whole into it.
            float s = figure ? Mathf.Min(size.x / backdropRect.width, size.y / backdropRect.height)
                : Mathf.Max(size.x / backdropRect.width, size.y / backdropRect.height);
            frame.localScale = new Vector3(s, s, 1f);
            frame.anchoredPosition = -backdropRect.center * s;
        }
    }
}
