using System;
using System.Collections.Generic;
using HarmonyLib;
using KMod;
using GravitasToolkit.Core;

namespace GravitasToolkit
{
    /// <summary>Mod entry point. The only UserMod2 in the assembly: a second one aborts loading the mod.</summary>
    public sealed class GravitasToolkitMod : UserMod2
    {
        public override void OnLoad(Harmony harmony)
        {
            // No base.OnLoad: nothing is patched by attribute. Each feature applies its own patches
            // and fails on its own if a target is missing.
            Log.Tag = "GravitasToolkit";
            Log.Info("version " + ModVersion.Current);
            try
            {
                PeterHan.PLib.Core.PUtil.InitLibrary(false);
                ConfigMigration.Run();
                new PeterHan.PLib.Options.POptions().RegisterOptions(this, typeof(Options));
                OptionsFileConverter.KeepAtLoad();
                PLibBootstrapFix.Install(harmony);
                // Keys for every text before anything reads one; the language file loads after the game picks its
                // language (Localization.Initialize runs after the mods' DLLs are loaded).
                Translations.Register();
                Translations.Install(harmony);
                OptionsScreenHooks.Install(harmony);
                Ticker.Start();
                PrefabComponents.Install(harmony);
                FeatureRegistry.InstallAll(harmony);
            }
            catch (Exception e)
            {
                Log.Warn("load failed: " + e);
            }
        }

        public override void OnAllModsLoaded(Harmony harmony, IReadOnlyList<Mod> mods)
        {
            try
            {
                // Normally already done by the PostLoadDLLs prefix; does nothing then.
                PLibBootstrapFix.Run();
            }
            catch (Exception e)
            {
                Log.Warn("PLib start-up fix failed: " + e);
            }
            try
            {
                HashSet<string> enabled = new HashSet<string>();
                foreach (Mod other in mods)
                {
                    if (other != null && other != mod && other.IsEnabledForActiveDlc() && other.staticID != null)
                    {
                        enabled.Add(other.staticID);
                    }
                }
                FeatureRegistry.ResolveConflicts(enabled);
            }
            catch (Exception e)
            {
                Log.Warn("mod conflict check failed: " + e);
            }
        }
    }
}
