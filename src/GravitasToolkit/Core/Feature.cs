using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace GravitasToolkit.Core
{
    /// <summary>
    /// One independently toggleable behaviour. Its Harmony patches are installed once at load and stay
    /// installed; each patch body checks <see cref="Active"/>, so a toggle takes effect without a restart.
    /// A feature that needs a restart to turn on (<see cref="RestartToEnable"/>) and is off at load installs only
    /// <see cref="KeepWhileOff"/>. Off, a feature offers nothing new and has no effect on a colony that never used it;
    /// what a colony already has from it (saved settings, built objects) stays, inert or working as built, and is
    /// used again when the option is turned back on (see <see cref="PrefabComponents"/>).
    /// </summary>
    internal abstract class Feature
    {
        /// <summary>Stable id: the name of the on/off option's property, part of its translation keys; used in log lines.</summary>
        public abstract string Id { get; }

        /// <summary>Reads this feature's on/off toggle from the options.</summary>
        public abstract bool IsWanted(Options options);

        /// <summary>Called after the options dialog saved, whether or not the toggle changed (for value settings).</summary>
        public virtual void OnOptionsChanged()
        {
        }

        /// <summary>staticIDs of other mods doing the same job; the feature stands down when one is enabled.</summary>
        public virtual string[] ConflictingMods => Array.Empty<string>();

        /// <summary>The user's choice.</summary>
        public bool Wanted { get; private set; }

        /// <summary>A patch target was missing or a patch failed to apply: the feature cannot run on this build.</summary>
        public bool Broken { get; private set; }

        /// <summary>staticID of the enabled mod that replaces this feature, or null.</summary>
        public string ConflictWith { get; private set; }

        /// <summary>True when the feature should change game behaviour right now.</summary>
        public bool Active => Wanted && Installed && !Broken && ConflictWith == null;

        /// <summary>
        /// False when the feature was off at load and turning it on needs a restart: then none of its patches were
        /// applied (all options off must leave the game as it is without the mod) and it stays inactive until then.
        /// </summary>
        public bool Installed { get; private set; }

        /// <summary>
        /// True when turning the feature on takes effect only after a restart: by default, when its on/off option
        /// (the Options property named like <see cref="Id"/>) carries PLib's [RestartRequired].
        /// </summary>
        protected virtual bool RestartToEnable
        {
            get
            {
                PropertyInfo master = typeof(Options).GetProperty(Id, BindingFlags.Public | BindingFlags.Instance);
                return master != null && master.PropertyType == typeof(bool)
                    && master.GetCustomAttribute<PeterHan.PLib.Options.RestartRequiredAttribute>() != null;
            }
        }

        private Harmony harmony;

        /// <summary>Install this feature's patches with <see cref="Prefix"/> / <see cref="Postfix"/>.</summary>
        protected abstract void InstallPatches();

        /// <summary>
        /// Instead of <see cref="InstallPatches"/> when the feature is off at load and needs a restart to turn on: keep
        /// what colonies already have from it (saved data, built objects) without changing anything for one that has none.
        /// </summary>
        protected virtual void KeepWhileOff()
        {
        }

        /// <summary>Called when <see cref="Active"/> flips, to apply or undo the effect on objects that already exist.</summary>
        protected virtual void OnActiveChanged()
        {
        }

        internal void Install(Harmony harmonyInstance, bool wanted)
        {
            harmony = harmonyInstance;
            Wanted = wanted;
            try
            {
                if (!wanted && RestartToEnable)
                {
                    KeepWhileOff();
                    return;
                }
                Installed = true;
                InstallPatches();
            }
            catch (Exception e)
            {
                MarkBroken("install threw: " + e);
            }
        }

        internal void SetWanted(bool wanted)
        {
            Change(() => Wanted = wanted);
        }

        internal void SetConflict(string staticId)
        {
            Change(() => ConflictWith = staticId);
        }

        private void Change(System.Action mutate)
        {
            bool before = Active;
            mutate();
            if (before != Active)
            {
                try
                {
                    OnActiveChanged();
                }
                catch (Exception e)
                {
                    Log.WarnOnce(Id + ".OnActiveChanged", e);
                }
            }
        }

        /// <summary>
        /// Runs <paramref name="forget"/> before every scene load (App.OnPreLoadScene, as the game's Components lists do).
        /// Leaving a colony destroys its objects without OnCleanUp (KMonoBehaviour.OnDestroy calls OnLoadLevel while a
        /// scene loads), so a static list filled in OnSpawn and emptied only in OnCleanUp must be emptied here.
        /// </summary>
        protected void ForgetOnSceneLoad(System.Action forget)
        {
            string key = Id + ".ForgetColony";
            App.OnPreLoadScene += () =>
            {
                try
                {
                    forget();
                }
                catch (Exception e)
                {
                    Log.WarnOnce(key, e);
                }
            };
        }

        protected void Prefix(MethodBase target, string patchMethod, string targetName)
        {
            Apply(target, targetName, prefix: patchMethod);
        }

        protected void Postfix(MethodBase target, string patchMethod, string targetName)
        {
            Apply(target, targetName, postfix: patchMethod);
        }

        /// <summary>A finalizer runs after the original even when it throws: use it to undo what a prefix set up.</summary>
        protected void Finalizer(MethodBase target, string patchMethod, string targetName)
        {
            Apply(target, targetName, finalizer: patchMethod);
        }

        /// <summary>A transpiler that cannot find what it looks for should throw: the feature is then marked broken.</summary>
        protected void Transpiler(MethodBase target, string patchMethod, string targetName)
        {
            Apply(target, targetName, transpiler: patchMethod);
        }

        /// <summary>
        /// Patches for a part of the feature that can fail alone: a missing target or a failed patch sets
        /// <paramref name="partBroken"/>, and that part keeps the game's behaviour, instead of marking the feature broken.
        /// </summary>
        protected void PatchPart(MethodBase target, string prefix, string postfix, string targetName, ref bool partBroken)
        {
            PatchPart(target, prefix, postfix, null, targetName, ref partBroken);
        }

        protected void PatchPart(MethodBase target, string prefix, string postfix, string finalizer, string targetName, ref bool partBroken)
        {
            if (!partBroken && !Patching.TryPatch(harmony, target, targetName, GetType(), Id + ": a part stays off", prefix, postfix, finalizer))
            {
                partBroken = true;
            }
        }

        /// <summary>
        /// A patch whose methods live on <paramref name="owner"/>, one of a big feature's own classes, for a part of the
        /// feature that can fail alone: a missing target or a failed patch leaves that part off (one warning) instead of
        /// marking the feature broken. Returns whether it applied.
        /// </summary>
        internal bool PatchPartOn(Type owner, MethodBase target, string targetName, string prefix = null, string postfix = null, string transpiler = null)
        {
            return !Broken && Patching.TryPatch(harmony, target, targetName, owner, Id + ": a part stays off", prefix, postfix, transpiler: transpiler);
        }

        /// <summary>A transpiler for a part of the feature that can fail alone, as <see cref="PatchPart(MethodBase, string, string, string, ref bool)"/>.</summary>
        protected void TranspilerPart(MethodBase target, string transpiler, string targetName, ref bool partBroken)
        {
            if (!partBroken && !Patching.TryPatch(harmony, target, targetName, GetType(), Id + ": a part stays off", transpiler: transpiler))
            {
                partBroken = true;
            }
        }

        /// <summary>Runs <paramref name="before"/> while the save body is written and <paramref name="after"/> once it is (<see cref="SaveBracket"/>).</summary>
        protected void BracketSave(System.Action before, System.Action after)
        {
            if (!Broken && !SaveBracket.Register(harmony, before, after))
            {
                MarkBroken("the save bracket could not be installed");
            }
        }

        /// <summary>
        /// A patch whose methods live on <paramref name="owner"/>, a helper shared by several features (ModRooms); a
        /// failure marks this feature broken. Returns whether it applied.
        /// </summary>
        internal bool PatchShared(Type owner, MethodBase target, string targetName, string prefix = null, string postfix = null)
        {
            Apply(target, targetName, prefix, postfix, owner: owner);
            return !Broken;
        }

        private void Apply(MethodBase target, string targetName,
            string prefix = null, string postfix = null, string finalizer = null, string transpiler = null, Type owner = null)
        {
            if (!Broken && !Patching.TryPatch(harmony, target, targetName, owner ?? GetType(), OffOnThisBuild, prefix, postfix, finalizer, transpiler))
            {
                Broken = true;
            }
        }

        private string OffOnThisBuild => "feature '" + Id + "' is off on this game build";

        internal void MarkBroken(string reason)
        {
            Broken = true;
            Log.Warn(OffOnThisBuild + ": " + reason);
        }
    }
}
