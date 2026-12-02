using System;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Draws magma as it looked up to U58: a smooth glowing liquid shaded from orange at the surface to red, without
    /// the cracked-crust texture U59 gave it. The liquid shader picks the texture from the substance's texture index,
    /// which the sim receives in the element table (Sim.Element.materialProperties, top byte); the feature sets
    /// magma's index to None before that table is sent and re-sends the table when toggled in a colony. Molten metals
    /// keep their own texture. Nothing is saved.
    /// </summary>
    [FeatureInfo(FeatureCategory.Interface, "building:GeyserGeneric_big_volcano|sprite:icon_category_misc",
        Summary = "Draws magma as a smooth glowing liquid, as before U59, instead of the cracked-crust texture.")]
    internal sealed class ClassicMagma : Feature
    {
        private static ClassicMagma instance;

        /// <summary>Magma's own texture, read the first time it is changed.</summary>
        private static Substance.SubstanceTexture? gameTexture;

        public ClassicMagma()
        {
            instance = this;
        }

        public override string Id => "ClassicMagma";

        public override bool IsWanted(Options options) => options.ClassicMagma;

        protected override void InstallPatches()
        {
            Prefix(typeof(SimMessages).GetMethod(nameof(SimMessages.CreateSimElementsTable)),
                nameof(CreateSimElementsTable_Prefix), "SimMessages.CreateSimElementsTable");
        }

        protected override void OnActiveChanged()
        {
            if (Game.Instance != null && ApplyTexture())
            {
                SimMessages.CreateSimElementsTable(ElementLoader.elements);
            }
        }

        private static void CreateSimElementsTable_Prefix()
        {
            try
            {
                ApplyTexture();
            }
            catch (Exception e)
            {
                Log.WarnOnce("ClassicMagma.CreateSimElementsTable", e);
            }
        }

        /// <summary>Sets magma's texture for the current state; true when it changed.</summary>
        private static bool ApplyTexture()
        {
            Substance magma = ElementLoader.FindElementByHash(SimHashes.Magma)?.substance;
            if (magma == null || (gameTexture == null && !instance.Active))
            {
                return false;
            }
            gameTexture ??= magma.texture;
            Substance.SubstanceTexture wanted = instance.Active ? Substance.SubstanceTexture.None : gameTexture.Value;
            if (magma.texture == wanted)
            {
                return false;
            }
            magma.texture = wanted;
            return true;
        }
    }
}
