using System.Collections.Generic;
using UnityEngine;

namespace GravitasToolkit.Features.Blueprints
{
    /// <summary>Makes parts of the game's interface invisible and untouchable, and puts them back as they were. They stay
    /// active: the game keeps updating them and never notices.</summary>
    internal sealed class BpHudCover
    {
        private struct Hidden
        {
            public CanvasGroup Group;
            public float Alpha;
            public bool Raycasts;
            public bool Interactable;
        }

        private readonly List<Hidden> hidden = new List<Hidden>();

        public bool Any => hidden.Count > 0;

        public void Hide(Component part)
        {
            if (part == null)
            {
                return;
            }
            CanvasGroup group = part.gameObject.AddOrGet<CanvasGroup>();
            hidden.Add(new Hidden { Group = group, Alpha = group.alpha, Raycasts = group.blocksRaycasts, Interactable = group.interactable });
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
        }

        public void Restore()
        {
            foreach (Hidden part in hidden)
            {
                if (part.Group != null)
                {
                    part.Group.alpha = part.Alpha;
                    part.Group.blocksRaycasts = part.Raycasts;
                    part.Group.interactable = part.Interactable;
                }
            }
            hidden.Clear();
        }

        /// <summary>The scene took the interface with it.</summary>
        public void Forget() => hidden.Clear();
    }
}
