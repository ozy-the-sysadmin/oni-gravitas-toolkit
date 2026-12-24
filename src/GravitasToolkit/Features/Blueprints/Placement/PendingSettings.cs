using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.Blueprints
{
    /// <summary>
    /// Saved settings of a placed part, carried by its construction site until it is finished.
    ///
    /// The site keeps them in the game's own field <c>Constructable.reconstructableState</c> (a [Serialize]
    /// Dictionary&lt;string,string&gt; the game fills when it rebuilds a broken building), so they survive a save and
    /// reload. Without this mod the game reads that dictionary only in <c>Constructable.FinishConstruction</c>, where
    /// each <c>IReconstructableState</c> of the new building looks up its own keys: vanilla has two, Filterable
    /// ("Filterable.selectedTag", applied as a tag) and Grave ("Grave.dupeName", then "Grave.anim" read without a
    /// check). <see cref="ForSite"/> therefore writes only keys of registered converters (never "Grave."), and a
    /// Filterable tag only when it is one of the building's own filter options, so the vanilla reader can do nothing
    /// a player could not do by hand. Unknown keys are ignored by every vanilla reader.
    ///
    /// When the site finishes, the dictionary is applied through the converters once the new building has spawned
    /// (converters mirror the game's Copy Settings handlers, which run on spawned buildings). Main thread only.
    /// </summary>
    internal static class PendingSettings
    {
        /// <summary>Frames to wait for a new building to spawn before giving up (it normally takes one).</summary>
        private const int MaxWaitFrames = 600;

        private static readonly HashSet<string> converterIds = new HashSet<string>();
        private static int converterCount = -1;

        private static Dictionary<string, string> finishing;
        private static readonly List<Pending> queue = new List<Pending>();
        private static bool ticking;

        private struct Pending
        {
            public GameObject Target;
            public Dictionary<string, string> Settings;
            public int Frames;
        }

        private static HashSet<string> ConverterIds()
        {
            if (converterCount != SettingsConverters.All.Count)
            {
                converterIds.Clear();
                foreach (ISettingsConverter c in SettingsConverters.All)
                {
                    converterIds.Add(c.Id);
                }
                converterCount = SettingsConverters.All.Count;
            }
            return converterIds;
        }

        /// <summary>The part's settings reduced to what may be written into the save (see the class comment); null
        /// when nothing is left.</summary>
        public static Dictionary<string, string> ForSite(Dictionary<string, string> settings, BuildingDef def)
        {
            if (settings == null || settings.Count == 0 || def == null)
            {
                return null;
            }
            HashSet<string> ids = ConverterIds();
            Dictionary<string, string> result = null;
            foreach (KeyValuePair<string, string> pair in settings)
            {
                if (pair.Key == null || pair.Value == null || pair.Key.Length > BlueprintFormat.MaxString
                    || pair.Value.Length > BlueprintFormat.MaxLongString)
                {
                    continue;
                }
                int dot = pair.Key.IndexOf('.');
                if (dot <= 0 || !ids.Contains(pair.Key.Substring(0, dot)))
                {
                    continue;
                }
                if (pair.Key == "Filterable.selectedTag" && !IsFilterOption(def, pair.Value))
                {
                    continue;
                }
                if (result == null)
                {
                    result = new Dictionary<string, string>();
                }
                if (result.Count < BlueprintFormat.MaxSettings)
                {
                    result[pair.Key] = pair.Value;
                }
            }
            return result;
        }

        /// <summary>Filterable.GetTagOptions reads only the prefab's element state and global discovery, so it is safe
        /// on the unspawned BuildingComplete prefab.</summary>
        private static bool IsFilterOption(BuildingDef def, string value)
        {
            try
            {
                Filterable filterable = def.BuildingComplete != null ? def.BuildingComplete.GetComponent<Filterable>() : null;
                if (filterable == null || string.IsNullOrEmpty(value))
                {
                    return false;
                }
                Tag tag = new Tag(value);
                foreach (HashSet<Tag> options in filterable.GetTagOptions().Values)
                {
                    if (options.Contains(tag))
                    {
                        return true;
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.Placement.FilterOption", e);
            }
            return false;
        }

        /// <summary>Puts the settings on a new construction site (merged into an existing dictionary).</summary>
        public static void Store(GameObject site, Dictionary<string, string> settings)
        {
            if (site == null || settings == null || settings.Count == 0)
            {
                return;
            }
            Constructable constructable = site.GetComponent<Constructable>();
            if (constructable == null)
            {
                return;
            }
            if (constructable.reconstructableState == null)
            {
                constructable.reconstructableState = new Dictionary<string, string>(settings);
                return;
            }
            foreach (KeyValuePair<string, string> pair in settings)
            {
                constructable.reconstructableState[pair.Key] = pair.Value;
            }
        }

        /// <summary>True when the dictionary holds settings for a converter other than the ones vanilla applies itself.</summary>
        private static bool HasOurKeys(Dictionary<string, string> state)
        {
            if (state == null || state.Count == 0)
            {
                return false;
            }
            HashSet<string> ids = ConverterIds();
            foreach (string key in state.Keys)
            {
                int dot = key != null ? key.IndexOf('.') : -1;
                if (dot > 0)
                {
                    string id = key.Substring(0, dot);
                    if (id != "Filterable" && ids.Contains(id))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        // ---- Construction finishing (patch bodies call these) --------------------------------------------

        /// <summary>Constructable.FinishConstruction prefix: remember the site's settings for the building it makes.</summary>
        public static void BeginFinish(Constructable site)
        {
            finishing = site != null && HasOurKeys(site.reconstructableState) ? site.reconstructableState : null;
        }

        /// <summary>BuildingDef.Build postfix: the building FinishConstruction just made.</summary>
        public static void Built(GameObject building)
        {
            if (finishing == null)
            {
                return;
            }
            Dictionary<string, string> settings = finishing;
            finishing = null;
            ApplyWhenSpawned(building, settings);
        }

        /// <summary>Constructable.FinishConstruction finalizer.</summary>
        public static void EndFinish()
        {
            finishing = null;
        }

        /// <summary>Some buildings have not been given their settings yet.</summary>
        public static bool Waiting => queue.Count > 0;

        /// <summary>Applies the settings once the building has spawned (next frame normally).</summary>
        public static void ApplyWhenSpawned(GameObject building, Dictionary<string, string> settings)
        {
            if (building == null || settings == null || settings.Count == 0)
            {
                return;
            }
            queue.Add(new Pending { Target = building, Settings = settings, Frames = 0 });
            if (!ticking)
            {
                ticking = true;
                Ticker.Update += Tick;
            }
        }

        private static void Tick()
        {
            for (int i = queue.Count - 1; i >= 0; i--)
            {
                Pending item = queue[i];
                if (item.Target == null)
                {
                    queue.RemoveAt(i);
                    continue;
                }
                BuildingComplete complete = item.Target.GetComponent<BuildingComplete>();
                if (complete != null && complete.isSpawned)
                {
                    queue.RemoveAt(i);
                    if (BlueprintsFeature.IsActive)
                    {
                        try
                        {
                            SettingsConverters.ApplyAll(item.Target, item.Settings);
                        }
                        catch (Exception e)
                        {
                            Log.WarnOnce("Blueprints.Placement.ApplySettings", e);
                        }
                    }
                    continue;
                }
                item.Frames++;
                if (item.Frames > MaxWaitFrames)
                {
                    queue.RemoveAt(i);
                }
                else
                {
                    queue[i] = item;
                }
            }
            if (queue.Count == 0)
            {
                Stop();
            }
        }

        private static void Stop()
        {
            if (ticking)
            {
                Ticker.Update -= Tick;
                ticking = false;
            }
        }

        /// <summary>Scene change or feature off: drop what waits (the sites keep their dictionaries).</summary>
        public static void Clear()
        {
            queue.Clear();
            finishing = null;
            Stop();
        }
    }
}
