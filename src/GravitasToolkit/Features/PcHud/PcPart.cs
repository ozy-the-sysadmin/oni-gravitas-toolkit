using System;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// One block of the PC interface (time panel, alerts, screens bar, right column, build block, overlays, tools,
    /// building card). The layer builds the parts in order, ticks them every frame and rebuilds them all when the
    /// screen size, the interface scale or the theme changes. A part that throws is dropped alone and the game's pieces
    /// it hid come back, so the player is never left without the game's own control.
    /// </summary>
    internal abstract class PcPart
    {
        /// <summary>The part has its place on the screen now; while not, it is neither drawn nor ticked.</summary>
        public virtual bool Stands => true;

        /// <summary>Set by the layer: the part's container is off because it does not stand.</summary>
        internal bool Away;

        /// <summary>What the part's colours lie on (<see cref="PcTheme.On"/>); the layer sets it around every step of the part.</summary>
        public virtual PcSurface Surface => PcSurface.Edge;

        /// <summary>For the log.</summary>
        public abstract string Name { get; }

        /// <summary>Set by the layer when the part threw: it is not built again until the next colony.</summary>
        public bool Failed { get; set; }

        /// <summary>
        /// Shrinks the game's pieces this part replaces (never destroyed or deactivated: their logic keeps running and
        /// other mods keep their hooks). Called at build and again twice a second (the game rebuilds some of them).
        /// </summary>
        public virtual void HideGameParts(Action<Component> hide)
        {
        }

        /// <summary>Draws the part under <paramref name="root"/> (design units, top-left placement; <see cref="PcLayout"/>).</summary>
        public abstract void Build(RectTransform root);

        /// <summary>Every frame while shown: keep it cheap (refresh values on a timer, never allocate per frame).</summary>
        public virtual void Tick()
        {
        }

        /// <summary>Drops references to what <see cref="Build"/> made (the layer destroys the objects themselves).</summary>
        public virtual void Forget()
        {
        }
    }
}
