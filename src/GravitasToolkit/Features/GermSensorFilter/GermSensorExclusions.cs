using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using KSerialization;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The germ types one germ sensor ignores, saved with the building by germ id. An empty list is the base game:
    /// every type counts, including a type registered later by another mod. Ids of types missing from this game stay in
    /// the list, unused, and count again if their germ comes back. A save loaded without the mod skips this component.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class GermSensorExclusions : KMonoBehaviour
    {
        private static readonly Action<object, object> OnCopySettingsDelegate =
            (component, data) => ((GermSensorExclusions)component).OnCopySettings(data);

        [Serialize]
        private List<HashedString> excluded = new List<HashedString>();

        /// <summary>Ignored types by disease index, built on first use; null after a change.</summary>
        private bool[] byIndex;

        public bool IsEmpty => excluded.Count == 0;

        public bool Excludes(HashedString germId) => excluded.Contains(germId);

        /// <summary>True when the germ type at this disease index is ignored; never for "no germ" (255).</summary>
        public bool ExcludesIndex(int diseaseIdx)
        {
            if (excluded.Count == 0 || diseaseIdx < 0 || diseaseIdx == Sim.InvalidDiseaseIdx)
            {
                return false;
            }
            bool[] table = Table();
            return diseaseIdx < table.Length && table[diseaseIdx];
        }

        public void Set(HashedString germId, bool exclude)
        {
            bool changed = exclude ? !excluded.Contains(germId) : excluded.Remove(germId);
            if (exclude && changed)
            {
                excluded.Add(germId);
            }
            if (changed)
            {
                byIndex = null;
            }
        }

        private bool[] Table()
        {
            Database.Diseases diseases = Db.Get().Diseases;
            if (byIndex == null || byIndex.Length != diseases.Count)
            {
                bool[] table = new bool[diseases.Count];
                for (int i = 0; i < table.Length; i++)
                {
                    table[i] = excluded.Contains(diseases[i].IdHash);
                }
                byIndex = table;
            }
            return byIndex;
        }

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Subscribe((int)GameHashes.CopySettings, OnCopySettingsDelegate, this);
        }

        [OnDeserialized]
        private void OnDeserialized()
        {
            if (excluded == null)
            {
                excluded = new List<HashedString>();
            }
            byIndex = null;
        }

        private void OnCopySettings(object data)
        {
            try
            {
                if (!GermSensorFilter.IsActive || !(data is GameObject source))
                {
                    return;
                }
                GermSensorExclusions other = source.GetComponent<GermSensorExclusions>();
                excluded.Clear();
                if (other != null)
                {
                    excluded.AddRange(other.excluded);
                }
                byIndex = null;
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermSensorFilter.CopySettings", e);
            }
        }
    }
}
