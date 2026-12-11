using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// UV Lab Light: while lit, germs in the cells under it (a cone of about 26 cells, worked out once at spawn) lose a
    /// tenth of their count each second, at least 100. Germs in pipes and buildings are untouched.
    /// </summary>
    [SkipSaveFileSerialization]
    public sealed class UvGermKiller : KMonoBehaviour, ISim1000ms
    {
        private const int Depth = 6;
        private const float KillShare = 0.1f;
        private const int KillAtLeast = 100;

#pragma warning disable CS0649 // Filled in by the game when the component spawns.
        [MyCmpReq]
        private Operational operational;
#pragma warning restore CS0649

        private int[] cells = Array.Empty<int>();

        protected override void OnSpawn()
        {
            base.OnSpawn();
            int origin = Grid.PosToCell(this);
            List<int> lit = new List<int>();
            for (int dy = 1; dy <= Depth; dy++)
            {
                int half = Math.Min(2, (dy + 1) / 2);
                for (int dx = -half; dx <= half; dx++)
                {
                    int cell = Grid.OffsetCell(origin, dx, -dy);
                    if (Grid.IsValidCell(cell) && Grid.WorldIdx[cell] == Grid.WorldIdx[origin])
                    {
                        lit.Add(cell);
                    }
                }
            }
            cells = lit.ToArray();
        }

        public void Sim1000ms(float dt)
        {
            if (operational == null || !operational.IsActive)
            {
                return;
            }
            foreach (int cell in cells)
            {
                byte disease = Grid.DiseaseIdx[cell];
                int count = Grid.DiseaseCount[cell];
                if (disease == byte.MaxValue || count <= 0)
                {
                    continue;
                }
                int kill = Math.Min(count, Math.Max(KillAtLeast, (int)(count * KillShare)));
                SimMessages.ModifyDiseaseOnCell(cell, disease, -kill);
            }
        }
    }

    /// <summary>
    /// Star Globe: a telescope with a globe within 4 tiles of it, on the same asteroid, looks one hex farther when nothing
    /// is left to reveal in its own reach (SpaceSchematics patches the telescope's search). Not with the Survey data
    /// bonus, which already adds that hex to every telescope.
    /// </summary>
    [SkipSaveFileSerialization]
    public sealed class StarGlobe : KMonoBehaviour
    {
        public const int Reach = 4;

        private static readonly List<StarGlobe> live = new List<StarGlobe>();

        public static void Forget() => live.Clear();

        protected override void OnSpawn()
        {
            base.OnSpawn();
            live.Add(this);
        }

        protected override void OnCleanUp()
        {
            live.Remove(this);
            base.OnCleanUp();
        }

        /// <summary>A globe stands within <see cref="Reach"/> tiles of the building.</summary>
        public static bool Near(GameObject building)
        {
            if (live.Count == 0 || building == null)
            {
                return false;
            }
            Building b = building.GetComponent<Building>();
            if (b == null)
            {
                return false;
            }
            Extents extents = b.GetExtents();
            int world = building.GetMyWorldId();
            foreach (StarGlobe globe in live)
            {
                if (globe == null || globe.GetMyWorldId() != world)
                {
                    continue;
                }
                Grid.CellToXY(Grid.PosToCell(globe), out int x, out int y);
                int dx = x < extents.x ? extents.x - x : x >= extents.x + extents.width ? x - (extents.x + extents.width - 1) : 0;
                int dy = y < extents.y ? extents.y - y : y >= extents.y + extents.height ? y - (extents.y + extents.height - 1) : 0;
                if (Math.Max(dx, dy) <= Reach)
                {
                    return true;
                }
            }
            return false;
        }

        private static readonly AccessTools.FieldRef<ClusterTelescope.Instance, bool> hasTarget =
            AccessTools.FieldRefAccess<ClusterTelescope.Instance, bool>("m_hasAnalyzeTarget");
        private static readonly AccessTools.FieldRef<ClusterTelescope.Instance, AxialI> target =
            AccessTools.FieldRefAccess<ClusterTelescope.Instance, AxialI>("m_analyzeTarget");

        /// <summary>After the telescope found nothing in its reach: one hex more when a globe is near.</summary>
        internal static bool LookFarther(ClusterTelescope.Instance telescope)
        {
            if (telescope == null || SpaceBonuses.Has(SpaceBonuses.SurveyData) || !Near(telescope.gameObject))
            {
                return false;
            }
            ClusterFogOfWarManager.Instance fog = SaveGame.Instance.GetSMI<ClusterFogOfWarManager.Instance>();
            bool found = fog.GetUnrevealedLocationWithinRadius(telescope.GetMyWorldLocation(), telescope.def.analyzeClusterRadius + 1, out AxialI hex);
            hasTarget(telescope) = found;
            target(telescope) = hex;
            return found;
        }
    }

    /// <summary>Deep-Field Telescope: while it works, unknown signals within its reach of its asteroid show their kind.</summary>
    [SkipSaveFileSerialization]
    public sealed class DeepFieldTelescope : KMonoBehaviour, ISim4000ms
    {
#pragma warning disable CS0649
        [MyCmpReq]
        private Operational operational;
#pragma warning restore CS0649

        public void Sim4000ms(float dt)
        {
            if (operational != null && operational.IsOperational && SpaceDiscoveries.InColony)
            {
                SpaceDiscoveries.IdentifyWithin(this.GetMyWorldLocation(), DeepFieldTelescopeSchematicConfig.Radius);
            }
        }
    }

    /// <summary>
    /// Xenology Bench: asks for a space artifact of a kind the colony has not studied yet, only while the current research
    /// needs Orbital research. A researcher who can study artifacts works it for a minute: +100 Orbital research, the
    /// artifact is dropped beside the bench and its kind is never asked for again. Kinds studied are kept with the colony
    /// (<see cref="SpaceSchematicsData"/>).
    /// </summary>
    public sealed class XenologyBench : Workable, ISim4000ms
    {
        public const float Points = 100f;
        private const string Orbital = "orbital";
        private const float StudySeconds = 60f;

#pragma warning disable CS0649
        [MyCmpReq]
        private Storage storage;
        [MyCmpReq]
        private ManualDeliveryKG delivery;
        [MyCmpReq]
        private KSelectable selectable;
#pragma warning restore CS0649

        private Chore chore;
        private Guid idleStatus;
        private int forbiddenCount = -1;
        /// <summary>Dropping an artifact changes the storage, which calls <see cref="Refresh"/> again.</summary>
        private bool refreshing;

        private static StatusItem noOrbitalStatus;

        private static StatusItem NoOrbitalStatus
        {
            get
            {
                if (noOrbitalStatus == null)
                {
                    noOrbitalStatus = new StatusItem("GravitasToolkit_XenologyNoOrbital", SpaceSchematicsText.BenchNoOrbital, SpaceSchematicsText.BenchNoOrbitalTooltip,
                        "", StatusItem.IconType.Info, NotificationType.Neutral, false, OverlayModes.None.ID);
                }
                return noOrbitalStatus;
            }
        }

        public override void OnPrefabInit()
        {
            base.OnPrefabInit();
            workerStatusItem = Db.Get().DuplicantStatusItems.Researching;
            attributeConverter = Db.Get().AttributeConverters.ResearchSpeed;
            attributeExperienceMultiplier = TUNING.DUPLICANTSTATS.ATTRIBUTE_LEVELING.PART_DAY_EXPERIENCE;
            skillExperienceSkillGroup = Db.Get().SkillGroups.Research.Id;
            skillExperienceMultiplier = TUNING.SKILLS.PART_DAY_EXPERIENCE;
            SetWorkTime(StudySeconds);
        }

        public override void OnSpawn()
        {
            base.OnSpawn();
            Subscribe((int)GameHashes.OnStorageChange, OnStorageChange);
            Refresh();
        }

        private void OnStorageChange(object data) => Refresh();

        public void Sim4000ms(float dt) => Refresh();

        private static bool NeedsOrbital()
        {
            TechInstance active = Research.Instance?.GetActiveResearch();
            return active != null && active.tech.RequiresResearchType(Orbital) && active.PercentageCompleteResearchType(Orbital) < 1f;
        }

        private GameObject StoredArtifact()
        {
            foreach (GameObject item in storage.items)
            {
                if (item != null && item.HasTag(GameTags.Artifact))
                {
                    return item;
                }
            }
            return null;
        }

        private static bool Studied(GameObject artifact)
        {
            SpaceSchematicsData data = SpaceSchematicsData.Instance;
            return data == null || data.studied.Contains(artifact.PrefabID().Name);
        }

        private void Refresh()
        {
            if (refreshing)
            {
                return;
            }
            refreshing = true;
            try
            {
                SpaceSchematicsData data = SpaceSchematicsData.Instance;
                if (data != null && data.studied.Count != forbiddenCount)
                {
                    forbiddenCount = data.studied.Count;
                    delivery.ForbiddenTags = data.studied.ConvertAll(id => new Tag(id)).ToArray();
                }
                bool needed = NeedsOrbital() && data != null;
                delivery.Pause(!needed, "No orbital research needed");
                idleStatus = selectable.ToggleStatusItem(NoOrbitalStatus, idleStatus, !needed, this);
                GameObject artifact = StoredArtifact();
                if (artifact != null && Studied(artifact))
                {
                    storage.Drop(artifact);
                    artifact = null;
                }
                bool work = needed && artifact != null;
                if (work && chore == null)
                {
                    chore = new WorkChore<XenologyBench>(Db.Get().ChoreTypes.Research, this, only_when_operational: false);
                }
                else if (!work && chore != null)
                {
                    chore.Cancel("Nothing to study");
                    chore = null;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceSchematics.Bench", e);
            }
            finally
            {
                refreshing = false;
            }
        }

        public override void OnCompleteWork(WorkerBase worker)
        {
            base.OnCompleteWork(worker);
            chore = null;
            try
            {
                GameObject artifact = StoredArtifact();
                SpaceSchematicsData data = SpaceSchematicsData.Instance;
                if (artifact == null || data == null || Studied(artifact))
                {
                    return;
                }
                data.studied.Add(artifact.PrefabID().Name);
                Research.Instance.AddResearchPoints(Orbital, Points);
                PopFXManager.Instance?.SpawnFX(PopFXManager.Instance.sprite_Research, "+" + GameUtil.GetFormattedInt(Points), transform);
                storage.Drop(artifact);
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceSchematics.BenchComplete", e);
            }
            Refresh();
        }
    }
}
