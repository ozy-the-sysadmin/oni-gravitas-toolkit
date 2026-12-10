using System.Collections.Generic;
using System.Runtime.Serialization;
using Klei.AI;
using KSerialization;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// One Duplicant's skill queue: skill ids in the order they are to be learned. Lives on every
    /// Duplicant prefab and on the StoredMinion prefab (a Duplicant kept in a vanilla rocket or other
    /// minion storage is a different object; <see cref="StoredMinionIdentity.IStoredMinionExtension"/>
    /// carries the queue across). It is on the prefabs only while the option is on (see SkillQueue); off, a
    /// Duplicant loaded with a saved queue still gets it back, unused, so the queue survives. Without the mod
    /// the game skips data for a component the object does not have.
    ///
    /// The type name (namespace + class) is the key of the saved data; do not rename or move it.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class SkillQueueList : KMonoBehaviour, StoredMinionIdentity.IStoredMinionExtension
    {
        [Serialize]
        private List<string> skillIds = new List<string>();

        private const int CurrentDataVersion = 1;

        /// <summary>Format of the saved data, for a future migration.</summary>
        [Serialize]
        private int dataVersion = CurrentDataVersion;

        /// <summary>Queued skill ids, first to learn first. May hold ids already learned; callers prune.</summary>
        public List<string> SkillIds => skillIds;

        /// <summary>A deferred spend is scheduled for this Duplicant (see SkillQueue.OnMoraleChanged).</summary>
        internal bool spendPending;

        private AttributeInstance morale;
        private AttributeInstance expectation;
        private System.Action moraleChanged;

        [OnDeserialized]
        private void OnDeserialized()
        {
            if (skillIds == null)
            {
                skillIds = new List<string>();
            }
            // Version 1 is the first format: nothing to migrate yet.
            if (dataVersion < CurrentDataVersion)
            {
                dataVersion = CurrentDataVersion;
            }
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            // A Duplicant can spawn with points to spend: loaded while the option was off, or restored
            // from storage. Wait for the first game tick so the load or restore has finished.
            if (skillIds.Count > 0 && GameScheduler.Instance != null && GetComponent<MinionResume>() != null)
            {
                GameScheduler.Instance.ScheduleNextGameTick("GravitasToolkit.SkillQueue", OnFirstTick, this);
            }
            // A skill waiting for morale becomes learnable when morale rises or its expectation falls.
            if (GetComponent<MinionResume>() != null)
            {
                moraleChanged = OnMoraleChanged;
                morale = Db.Get().Attributes.QualityOfLife.Lookup(gameObject);
                expectation = Db.Get().Attributes.QualityOfLifeExpectation.Lookup(gameObject);
                if (morale != null)
                {
                    morale.OnDirty += moraleChanged;
                }
                if (expectation != null)
                {
                    expectation.OnDirty += moraleChanged;
                }
            }
        }

        protected override void OnCleanUp()
        {
            if (morale != null)
            {
                morale.OnDirty -= moraleChanged;
            }
            if (expectation != null)
            {
                expectation.OnDirty -= moraleChanged;
            }
            base.OnCleanUp();
        }

        private void OnMoraleChanged()
        {
            if (skillIds.Count > 0 && !spendPending)
            {
                SkillQueue.OnMoraleChanged(this);
            }
        }

        private static void OnFirstTick(object data)
        {
            SkillQueueList self = data as SkillQueueList;
            if (self != null)
            {
                SkillQueue.SpendDeferred(self);
            }
        }

        // ---- Minion storage: the stored copy is another object --------------------------------

        public void PushTo(StoredMinionIdentity destination)
        {
            if (destination != null)
            {
                destination.gameObject.AddOrGet<SkillQueueList>().skillIds = new List<string>(skillIds);
            }
        }

        public void PullFrom(StoredMinionIdentity source)
        {
            SkillQueueList stored = source != null ? source.GetComponent<SkillQueueList>() : null;
            if (stored != null && stored.skillIds != null)
            {
                skillIds = new List<string>(stored.skillIds);
            }
        }

        public void AddStoredMinionGameObjectRequirements(GameObject storedMinionGameObject)
        {
            storedMinionGameObject.AddOrGet<SkillQueueList>();
        }
    }
}
