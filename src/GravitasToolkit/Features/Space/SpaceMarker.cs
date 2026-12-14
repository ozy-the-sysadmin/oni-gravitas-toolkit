using System.Collections.Generic;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// A discovery on the starmap: an unknown signal, then its kind once a rocket went there. A point-of-interest-layer
    /// entity that is never saved (no SaveLoadRoot): <see cref="SpaceDiscoveries"/> makes one per revealed record on load
    /// and removes them when the option goes off, so a save without the mod has nothing at that hex (a rocket bound there
    /// arrives at an empty hex). Shown only once its hex is fully revealed. The art is built once by the starmap, so a
    /// change of state replaces the marker.
    /// </summary>
    internal sealed class SpaceMarker : ClusterGridEntity, ISidescreenButtonControl
    {
        public int RecordId;

        /// <summary>Kind and state when it was made: a change makes a new marker.</summary>
        public string Kind;
        public DiscoveryState State;
        public int Look;

        private List<AnimConfig> anims;

        /// <summary>Places the marker before it spawns (spawning registers it at its hex).</summary>
        public void Init(DiscoveryRecord record)
        {
            RecordId = record.Id;
            Kind = record.Kind;
            State = record.State;
            Look = record.Look;
            m_location = record.Hex;
        }

        public override string Name => SpaceDiscoveries.MarkerName(Kind, State, Look);

        public override EntityLayer Layer => EntityLayer.POI;

        public override List<AnimConfig> AnimConfigs => anims ?? (anims = new List<AnimConfig> { Anim() });

        public override bool IsVisible => true;

        /// <summary>Hidden: drawn only where the hex itself is fully revealed.</summary>
        public override ClusterRevealLevel IsVisibleInFOW => ClusterRevealLevel.Hidden;

        public override bool ShowName() => true;

        private AnimConfig Anim()
        {
            if (State == DiscoveryState.Signal)
            {
                return new AnimConfig { animFile = Assets.GetAnim("shower_question_mark_kanim"), initialAnim = "idle", playMode = KAnim.PlayMode.Once };
            }
            if (Kind == DiscoveryKind.Anomaly)
            {
                return new AnimConfig { animFile = Assets.GetAnim("temporal_tear_kanim"), initialAnim = "closed_loop", playMode = KAnim.PlayMode.Loop };
            }
            if (Kind == SpaceArk.Kind)
            {
                return SpaceArk.MarkerAnim();
            }
            return new AnimConfig { animFile = Assets.GetAnim(SpaceDiscoveries.MarkerKanim), initialAnim = SpaceDiscoveries.MarkerPicture(Kind, Look), playMode = KAnim.PlayMode.Once };
        }

        public override Sprite GetUISprite()
        {
            AnimConfig anim = AnimConfigs[0];
            Sprite sprite = Def.GetUISpriteFromMultiObjectAnim(anim.animFile, anim.initialAnim);
            return sprite != null ? sprite : base.GetUISprite();
        }

        // ---- "Open event" on the starmap's details panel while a crewed rocket is parked here ----

        public string SidescreenButtonText => SpaceDiscoveriesText.OpenEvent;

        public string SidescreenButtonTooltip => SpaceDiscoveriesText.OpenEventTooltip;

        public string SidescreenTitle => Name;

        public void SetButtonTextOverride(ButtonMenuTextOverride textOverride)
        {
        }

        public bool SidescreenEnabled() => State != DiscoveryState.Claimed;

        public bool SidescreenButtonInteractable() => SpaceDiscoveries.CanOpen(RecordId);

        public void OnSidescreenButtonPressed() => SpaceDiscoveries.Open(RecordId);

        public int HorizontalGroupID() => -1;

        public int ButtonSideScreenSortOrder() => 20;
    }
}
