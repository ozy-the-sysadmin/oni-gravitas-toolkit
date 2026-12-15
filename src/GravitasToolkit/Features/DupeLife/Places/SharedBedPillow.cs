using UnityEngine;

namespace GravitasToolkit.Features.DupeLife.Places
{
    /// <summary>
    /// While side B is owned, a mirrored copy of the bed's own pillow at the other end of the bed. It is drawn from the
    /// bed's current kanim, so it follows the skin. Found in two layouts: a separate <c>pillow</c> symbol (Pipsqueak), or
    /// the second of the five parts of <c>temp_bed</c> (the Comfy Bed and its recolours). Other skins draw the bed as one
    /// picture or have no pillow: they get none.
    /// </summary>
    public sealed class SharedBedPillow : KMonoBehaviour
    {
        private const int BedParts = 5;
        private const int BedPillowPart = 1;
        private static readonly KAnimHashedString PillowSymbol = new KAnimHashedString("pillow");
        private static readonly KAnimHashedString BedSymbol = new KAnimHashedString("temp_bed");

        private KBatchedAnimController pillow;
        private KAnimLink link;

        /// <summary>Shows the second pillow for the bed's current skin, or removes it.</summary>
        public void Refresh(bool shown)
        {
            Remove();
            if (shown)
            {
                Create();
            }
        }

        protected override void OnCleanUp()
        {
            Remove();
            base.OnCleanUp();
        }

        private void Create()
        {
            KBatchedAnimController bed = GetComponent<KBatchedAnimController>();
            KAnimFile file = bed.AnimFiles[0];
            KAnim.Build build = file.GetData().build;
            if (!TryFindPillow(build, out KAnim.Build.Symbol symbol, out int part))
            {
                return;
            }
            GameObject go = Util.KInstantiate(Assets.GetPrefab(MeterConfig.ID), gameObject, name + ".pillow");
            DestroyImmediate(go.GetComponent<KBatchedAnimTracker>());
            Vector3 position = transform.GetPosition();
            position.z -= 0.1f;
            go.transform.SetPosition(position);
            pillow = go.GetComponent<KBatchedAnimController>();
            pillow.AnimFiles = new[] { file };
            pillow.initialAnim = "off";
            pillow.initialMode = KAnim.PlayMode.Paused;
            pillow.isMovable = true;
            pillow.FlipX = !bed.FlipX;
            pillow.Offset = bed.Offset;
            pillow.TintColour = bed.TintColour;
            // Overrides must be added after the controller wakes: its first init re-reads every override by symbol name.
            SymbolOverrideController overrides = pillow.SetupSymbolOverriding();
            go.SetActive(true);
            foreach (KAnim.Build.Symbol other in build.symbols)
            {
                if (other.hash.HashValue != symbol.hash.HashValue)
                {
                    pillow.SetSymbolVisiblity(other.hash, is_visible: false);
                }
            }
            if (symbol.numFrames > 1)
            {
                // Every part of the symbol drawn as the pillow part: they share one transform, so one pillow shows.
                KAnim.Build.Symbol pillowOnly = new KAnim.Build.Symbol
                {
                    build = symbol.build,
                    hash = symbol.hash,
                    firstFrameIdx = symbol.GetFrameIdx(part),
                    numFrames = 1,
                };
                overrides.AddSymbolOverride(new HashedString(symbol.hash.HashValue), pillowOnly);
            }
            link = new KAnimLink(bed, pillow);
        }

        private void Remove()
        {
            link?.Unregister();
            link = null;
            if (pillow != null)
            {
                Util.KDestroyGameObject(pillow.gameObject);
            }
            pillow = null;
        }

        private static bool TryFindPillow(KAnim.Build build, out KAnim.Build.Symbol symbol, out int part)
        {
            foreach (KAnim.Build.Symbol s in build.symbols)
            {
                if (s.hash.HashValue == PillowSymbol.HashValue)
                {
                    symbol = s;
                    part = 0;
                    return true;
                }
            }
            foreach (KAnim.Build.Symbol s in build.symbols)
            {
                if (s.hash.HashValue == BedSymbol.HashValue && s.numFrames == BedParts && s.frameLookup != null)
                {
                    symbol = s;
                    part = BedPillowPart;
                    return true;
                }
            }
            symbol = null;
            part = 0;
            return false;
        }
    }
}
