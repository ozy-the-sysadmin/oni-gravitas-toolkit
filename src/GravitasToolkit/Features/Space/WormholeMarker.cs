using System.Collections.Generic;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// A wormhole or a white hole on the starmap: a point-of-interest-layer entity that is never saved (no SaveLoadRoot).
    /// <see cref="Wormholes"/> makes one per mouth on load and removes them when the option goes off, so a save without
    /// the mod has nothing at those hexes. Shown like the game's points of interest: a silhouette when the hex is peeked,
    /// the picture once it is revealed. The details panel gets a button that selects the other mouth once the link is
    /// known. Placeholder art: the Temporal Tear's own picture, tinted (a Gemini edit is listed for the owner).
    /// </summary>
    internal sealed class WormholeMarker : ClusterGridEntity, ISidescreenButtonControl
    {
        private static readonly Color32 WormholeTint = new Color32(150, 210, 255, 255);
        private static readonly Color32 WhiteHoleTint = new Color32(255, 255, 255, 255);
        private static readonly Color32 WhiteHoleGlow = new Color32(120, 120, 120, 0);

        public int Pair;
        public bool IsExit;

        private List<AnimConfig> anims;

        public void Init(int pair, bool isExit, AxialI hex)
        {
            Pair = pair;
            IsExit = isExit;
            m_location = hex;
        }

        public override string Name => IsExit ? (string)WormholeText.WhiteHoleName : WormholeText.WormholeName;

        public override EntityLayer Layer => EntityLayer.POI;

        public override List<AnimConfig> AnimConfigs => anims ?? (anims = new List<AnimConfig>
        {
            new AnimConfig { animFile = Assets.GetAnim("temporal_tear_kanim"), initialAnim = "open_loop", playMode = KAnim.PlayMode.Loop },
        });

        public override bool IsVisible => true;

        public override ClusterRevealLevel IsVisibleInFOW => ClusterRevealLevel.Peeked;

        public override bool ShowName() => true;

        public override void onClustermapVisualizerAnimCreated(KBatchedAnimController controller, AnimConfig config)
        {
            controller.TintColour = IsExit ? WhiteHoleTint : WormholeTint;
            if (IsExit)
            {
                controller.HighlightColour = WhiteHoleGlow;
            }
        }

        public override Sprite GetUISprite()
        {
            Sprite sprite = Def.GetUISpriteFromMultiObjectAnim(Assets.GetAnim("temporal_tear_kanim"), "open_loop");
            return sprite != null ? sprite : base.GetUISprite();
        }

        // ---- "Show white hole" / "Show wormhole" on the starmap's details panel ----

        public string SidescreenButtonText => IsExit ? (string)WormholeText.ShowEntry : WormholeText.ShowExit;

        public string SidescreenButtonTooltip => Wormholes.LinkKnown(Pair) ? (IsExit ? (string)WormholeText.ShowEntryTooltip : WormholeText.ShowExitTooltip) : WormholeText.ExitUnknownTooltip;

        public string SidescreenTitle => Name;

        public void SetButtonTextOverride(ButtonMenuTextOverride textOverride)
        {
        }

        public bool SidescreenEnabled() => Wormholes.LinkKnown(Pair);

        public bool SidescreenButtonInteractable() => Wormholes.LinkKnown(Pair);

        public void OnSidescreenButtonPressed() => Wormholes.ShowMouth(Pair, !IsExit);

        public int HorizontalGroupID() => -1;

        public int ButtonSideScreenSortOrder() => 20;
    }
}
