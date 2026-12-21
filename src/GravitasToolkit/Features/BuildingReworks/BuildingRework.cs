using System;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features.BuildingReworks
{
    /// <summary>One building's part of <see cref="BuildingReworks"/>. It can be off, or fail, without the others.</summary>
    internal abstract class BuildingRework
    {
        private BuildingReworks feature;
        private bool installed;
        private bool broken;

        /// <summary>The building it changes.</summary>
        public abstract string PrefabId { get; }

        /// <summary>Reads this building's switch.</summary>
        public abstract bool IsWanted(Options options);

        /// <summary>True when this building should differ from the base game; every patch body returns early otherwise.</summary>
        public bool Active => installed && !broken && BuildingReworks.IsOn;

        /// <summary>Patches, through <see cref="Patch"/>.</summary>
        protected virtual void InstallPatches()
        {
        }

        /// <summary>Changes the def and its prefabs, once at start-up.</summary>
        public virtual void Configure(BuildingDef def)
        {
        }

        /// <summary>While off: declares the saved components a colony may already have (<see cref="PrefabComponents.KeepIfSaved{T}"/>).</summary>
        public virtual void KeepSavedData(BuildingDef def)
        {
        }

        internal void Install(BuildingReworks owner, bool wanted)
        {
            feature = owner;
            if (!wanted)
            {
                return;
            }
            installed = true;
            try
            {
                InstallPatches();
            }
            catch (Exception e)
            {
                MarkBroken("install threw: " + e);
            }
        }

        /// <summary>A patch with methods of this class; when it cannot be applied, this building stays as in the base game.</summary>
        protected void Patch(System.Reflection.MethodBase target, string targetName, string prefix = null, string postfix = null, string transpiler = null)
        {
            if (!broken && !feature.PatchPartOn(GetType(), target, targetName, prefix, postfix, transpiler))
            {
                broken = true;
            }
        }

        internal void MarkBroken(string reason)
        {
            broken = true;
            Log.Warn("BuildingReworks: " + PrefabId + " stays as in the base game: " + reason);
        }
    }
}
