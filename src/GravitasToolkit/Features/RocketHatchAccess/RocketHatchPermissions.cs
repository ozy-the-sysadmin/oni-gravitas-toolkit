using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using KSerialization;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The player's boarding rules for one rocket, saved with its habitat module, in the door screen's terms:
    /// <see cref="AccessControl.Permission.GoRight"/> (right arrow) = may board only, <see cref="AccessControl.Permission.GoLeft"/>
    /// (left arrow) = may leave only. Per Duplicant (by the KPrefabID instance id of its MinionAssignablesProxy, as the game's doors key
    /// them) and a default per Duplicant model; no entry means Both. Added the first time the player changes a rule.
    /// A save loaded without the mod skips this component.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class RocketHatchPermissions : KMonoBehaviour
    {
        private static readonly Action<object, object> OnDoorsLinkedDelegate =
            (component, data) => ((RocketHatchPermissions)component).Reapply();

        /// <summary>Every spawned instance, for the save bracket and live toggles.</summary>
        internal static readonly List<RocketHatchPermissions> Live = new List<RocketHatchPermissions>();

        [Serialize]
        private List<KeyValuePair<int, AccessControl.Permission>> byDuplicant = new List<KeyValuePair<int, AccessControl.Permission>>();

        [Serialize]
        private List<KeyValuePair<Tag, AccessControl.Permission>> byModel = new List<KeyValuePair<Tag, AccessControl.Permission>>();

        [OnDeserialized]
        private void OnDeserialized()
        {
            if (byDuplicant == null)
            {
                byDuplicant = new List<KeyValuePair<int, AccessControl.Permission>>();
            }
            if (byModel == null)
            {
                byModel = new List<KeyValuePair<Tag, AccessControl.Permission>>();
            }
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            Live.Add(this);
            // Saves hold the game's own door rules (see the save bracket): ours go back on once the doors are linked.
            Subscribe((int)GameHashes.DoorsLinked, OnDoorsLinkedDelegate, this);
            Reapply();
        }

        protected override void OnCleanUp()
        {
            Live.Remove(this);
            base.OnCleanUp();
        }

        /// <summary>Has the game recompute both doors' rules, which runs this feature's postfix.</summary>
        internal void Reapply()
        {
            PassengerRocketModule module = GetComponent<PassengerRocketModule>();
            ClustercraftExteriorDoor door = GetComponent<ClustercraftExteriorDoor>();
            if (module != null && door != null && door.HasTargetWorld())
            {
                module.RefreshOrders();
            }
        }

        public AccessControl.Permission GetDefault(Tag model)
        {
            foreach (KeyValuePair<Tag, AccessControl.Permission> entry in byModel)
            {
                if (entry.Key == model)
                {
                    return entry.Value;
                }
            }
            return AccessControl.Permission.Both;
        }

        public void SetDefault(Tag model, AccessControl.Permission permission)
        {
            byModel.RemoveAll(entry => entry.Key == model);
            byModel.Add(new KeyValuePair<Tag, AccessControl.Permission>(model, permission));
        }

        public bool IsDefault(int id) => IndexOf(id) < 0;

        /// <summary>The Duplicant's own rule, or its model's default.</summary>
        public AccessControl.Permission Get(int id, Tag model)
        {
            int index = IndexOf(id);
            return index >= 0 ? byDuplicant[index].Value : GetDefault(model);
        }

        private int IndexOf(int id)
        {
            for (int i = 0; i < byDuplicant.Count; i++)
            {
                if (byDuplicant[i].Key == id)
                {
                    return i;
                }
            }
            return -1;
        }

        public void Set(int id, AccessControl.Permission permission)
        {
            Clear(id);
            byDuplicant.Add(new KeyValuePair<int, AccessControl.Permission>(id, permission));
        }

        public void Clear(int id)
        {
            int index = IndexOf(id);
            if (index >= 0)
            {
                byDuplicant.RemoveAt(index);
            }
        }

        /// <summary>The other rocket's rules, or none when <paramref name="other"/> is null.</summary>
        public void CopyFrom(RocketHatchPermissions other)
        {
            byDuplicant.Clear();
            byModel.Clear();
            if (other != null)
            {
                byDuplicant.AddRange(other.byDuplicant);
                byModel.AddRange(other.byModel);
            }
        }

        public static bool MayBoard(AccessControl.Permission permission) =>
            permission == AccessControl.Permission.Both || permission == AccessControl.Permission.GoRight;

        public static bool MayLeave(AccessControl.Permission permission) =>
            permission == AccessControl.Permission.Both || permission == AccessControl.Permission.GoLeft;
    }
}
