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
        /// <summary>Stable id, used in log lines.</summary>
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
            App.OnPreLoadScene = (System.Action)Delegate.Combine(App.OnPreLoadScene, new System.Action(() =>
            {
                try
                {
                    forget();
                }
                catch (Exception e)
                {
                    Log.WarnOnce(key, e);
                }
            }));
        }

        protected void Prefix(MethodBase target, string patchMethod, string targetName)
        {
            Apply(target, patchMethod, targetName, PatchKind.Prefix);
        }

        protected void Postfix(MethodBase target, string patchMethod, string targetName)
        {
            Apply(target, patchMethod, targetName, PatchKind.Postfix);
        }

        /// <summary>A finalizer runs after the original even when it throws: use it to undo what a prefix set up.</summary>
        protected void Finalizer(MethodBase target, string patchMethod, string targetName)
        {
            Apply(target, patchMethod, targetName, PatchKind.Finalizer);
        }

        /// <summary>A transpiler that cannot find what it looks for should throw: the feature is then marked broken.</summary>
        protected void Transpiler(MethodBase target, string patchMethod, string targetName)
        {
            Apply(target, patchMethod, targetName, PatchKind.Transpiler);
        }

        private enum PatchKind
        {
            Prefix,
            Postfix,
            Finalizer,
            Transpiler,
        }

        /// <summary>Fail-soft patching: a missing target disables this feature only (PITFALLS.md #12).</summary>
        private void Apply(MethodBase target, string patchMethod, string targetName, PatchKind kind)
        {
            if (Broken)
            {
                return;
            }
            if (target == null)
            {
                MarkBroken("patch target not found: " + targetName);
                return;
            }
            MethodInfo patch = AccessTools.Method(GetType(), patchMethod);
            if (patch == null)
            {
                MarkBroken("patch method not found: " + patchMethod);
                return;
            }
            try
            {
                HarmonyMethod hm = new HarmonyMethod(patch);
                harmony.Patch(target,
                    prefix: kind == PatchKind.Prefix ? hm : null,
                    postfix: kind == PatchKind.Postfix ? hm : null,
                    finalizer: kind == PatchKind.Finalizer ? hm : null,
                    transpiler: kind == PatchKind.Transpiler ? hm : null);
            }
            catch (Exception e)
            {
                MarkBroken("patching " + targetName + " threw: " + e);
            }
        }

        private void MarkBroken(string reason)
        {
            Broken = true;
            Log.Warn("feature '" + Id + "' is off on this game build: " + reason);
        }
    }
}
