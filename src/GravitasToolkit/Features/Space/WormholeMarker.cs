using System.Collections.Generic;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// A wormhole or a white hole on the starmap: a point-of-interest-layer entity that is never saved (no SaveLoadRoot).
    /// <see cref="Wormholes"/> makes one per mouth on load and removes them when the option goes off, so a save without
    /// the mod has nothing at those hexes. Shown like the game's points of interest: a silhouette when the hex is peeked,
    /// the picture once it is revealed. The details panel gets a button that selects the other mouth once the link is
    /// known. Art: <c>gt_wormholes</c> (tools/SpaceArt/wormholes.py), one still picture per mouth.
    /// </summary>
    internal sealed class WormholeMarker : ClusterGridEntity, ISidescreenButtonControl
    {
        internal const string Art = "gt_wormholes_kanim";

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
            new AnimConfig { animFile = Assets.GetAnim(Art), initialAnim = Picture, playMode = KAnim.PlayMode.Once },
        });

        public override bool IsVisible => true;

        public override ClusterRevealLevel IsVisibleInFOW => ClusterRevealLevel.Peeked;

        public override bool ShowName() => true;

        private string Picture => IsExit ? "white_hole" : "wormhole";

        public override Sprite GetUISprite()
        {
            Sprite sprite = Def.GetUISpriteFromMultiObjectAnim(Assets.GetAnim(Art), Picture);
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
