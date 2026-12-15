using System;
using UnityEngine;

namespace GravitasToolkit.Features.DupeLife.Places
{
    /// <summary>
    /// Side B of a Comfy Bed: an entity with no world click target, never saved, made and removed by its
    /// <see cref="SharedBed"/>. It carries the bed tags so the room's effects reach its sleeper.
    /// </summary>
    public sealed class SharedBedSideConfig : IEntityConfig
    {
        public const string Id = "DupeLife_SharedBedSide";

        public GameObject CreatePrefab()
        {
            // The standalone Dupe Life mod registers the same id.
            if (DupeLifeFeature.StandaloneEnabled)
            {
                return null;
            }
            GameObject go = EntityTemplates.CreateEntity(Id, Id);
            KPrefabID prefabId = go.GetComponent<KPrefabID>();
            prefabId.AddTag(RoomConstraints.ConstraintTags.BedType);
            prefabId.AddTag(RoomConstraints.ConstraintTags.LuxuryBedType);
            prefabId.AddTag(GameTags.NotConversationTopic);
            SharedBedSleepable sleepable = go.AddOrGet<SharedBedSleepable>();
            // One layer behind side A's sleeper (BuildingFront), still in front of the bed.
            sleepable.workLayer = Grid.SceneLayer.BuildingUse;
            sleepable.faceTargetWhenWorking = true;
            go.AddOrGet<Bed>();
            go.AddOrGet<Operational>();
            if (DlcManager.IsContentSubscribed(DlcManager.DLC3_ID))
            {
                SharedBedDefragmentationZone zone = go.AddOrGet<SharedBedDefragmentationZone>();
                zone.workLayer = Grid.SceneLayer.BuildingUse;
                zone.faceTargetWhenWorking = true;
            }
            go.AddOrGet<Ownable>().slotID = Db.Get().AssignableSlots.Bed.Id;
            go.AddOrGet<SharedBedSide>();
            return go;
        }

        public void OnPrefabInit(GameObject inst)
        {
        }

        public void OnSpawn(GameObject inst)
        {
        }

        /// <summary>No DLC restriction. The interface's default body cannot be used on .NET Framework 4.8.</summary>
        public string[] GetDlcIds() => null;
    }

    /// <summary>
    /// Links side B to its bed: name, bed effects, who may own it, its owner saved on the bed, and the bed's operational
    /// state (a disabled bed stops both sleepers).
    /// </summary>
    public sealed class SharedBedSide : KMonoBehaviour
    {
        private static readonly Operational.Flag BedOperational = new Operational.Flag("DupeLife_BedOperational", Operational.Flag.Type.Requirement);

        private int bedOperationalHandle = -1;

        /// <summary>Set by the bed before this entity spawns.</summary>
        public SharedBed Bed { get; set; }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            try
            {
                Ownable ownable = GetComponent<Ownable>();
                GetComponent<KSelectable>().SetName(string.Format(LifeText.SharedBedSideName, Bed.GetProperName()));
                GetComponent<Bed>().effects = Bed.GetComponent<Bed>().effects;
                SharedBed bed = Bed;
                ownable.AddAssignPrecondition(bed.MaySleepOnSideB);
                ownable.AddAutoassignPrecondition(_ => false);
                ownable.customAssignablesUITooltipFunc = bed.SideBTooltip;
                MinionAssignablesProxy owner = Bed.SavedSideBOwner;
                if (owner != null)
                {
                    ownable.Assign(owner);
                }
                ownable.OnAssign += Bed.OnSideBAssigned;
                Bed.RefreshPillow();
                Operational operational = GetComponent<Operational>();
                Operational bedOperational = Bed.GetComponent<Operational>();
                operational.SetFlag(BedOperational, bedOperational == null || bedOperational.IsOperational);
                if (bedOperational != null)
                {
                    bedOperationalHandle = Bed.Subscribe((int)GameHashes.OperationalChanged,
                        _ => operational.SetFlag(BedOperational, bedOperational.IsOperational));
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SharedBedSide.OnSpawn", e);
            }
        }

        protected override void OnCleanUp()
        {
            if (Bed != null)
            {
                Bed.Unsubscribe(ref bedOperationalHandle);
            }
            base.OnCleanUp();
        }
    }

    /// <summary>Side B's sleep spot: its own half of the bed, facing left, with the bed's own anims (skin included).</summary>
    public sealed class SharedBedSleepable : Sleepable
    {
        public override Vector3 GetWorkOffset() => GetComponent<SharedBedSide>().Bed.SideBOffset;

        public override Vector3 GetFacingTarget() => transform.GetPosition() + Vector3.left;

        public override AnimInfo GetAnim(WorkerBase worker) => BedSleepable.GetAnim(worker);

        public override HashedString[] GetWorkAnims(WorkerBase worker) => BedSleepable.GetWorkAnims(worker);

        public override HashedString[] GetWorkPstAnims(WorkerBase worker, bool successfully_completed) =>
            BedSleepable.GetWorkPstAnims(worker, successfully_completed);

        private Sleepable BedSleepable => GetComponent<SharedBedSide>().Bed.GetComponent<Sleepable>();
    }

    /// <summary>Side B's spot for a Bionic Duplicant's defragmentation, placed like <see cref="SharedBedSleepable"/>.</summary>
    public sealed class SharedBedDefragmentationZone : DefragmentationZone
    {
        public override Vector3 GetWorkOffset() => GetComponent<SharedBedSide>().Bed.SideBOffset;

        public override Vector3 GetFacingTarget() => transform.GetPosition() + Vector3.left;

        public override AnimInfo GetAnim(WorkerBase worker) => GetComponent<SharedBedSide>().Bed.GetComponent<DefragmentationZone>().GetAnim(worker);
    }
}
