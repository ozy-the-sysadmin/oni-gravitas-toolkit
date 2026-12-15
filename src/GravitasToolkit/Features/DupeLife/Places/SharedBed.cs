using System;
using System.Collections.Generic;
using GravitasToolkit.Features.DupeLife.Social;
using HarmonyLib;
using KSerialization;
using UnityEngine;

namespace GravitasToolkit.Features.DupeLife.Places
{
    /// <summary>
    /// A second sleep spot on every Comfy Bed. Side A is the bed itself, untouched; side B is an unsaved entity
    /// (<see cref="SharedBedSideConfig"/>) at the bed's position with its own Ownable, Sleepable and Bed. Side B's
    /// owner is saved here, so a save loads without the mod: the game skips this unknown component and the bed is
    /// vanilla. Rooms only see the building, so a room with one shared Comfy Bed stays a Private Bedroom for both.
    ///
    /// Side B belongs to side A's owner's partner only (<see cref="MaySleepOnSideB"/>). When that stops being true (the
    /// partnership ended, side A changed owner) the sleepers are sorted out once side B's sleeper is up: a side B sleeper
    /// whose side A is now free moves over to it, otherwise side B is freed. No notification: the Life tab shows the bed.
    /// Auto-assignment never puts anyone on side B, and never gives side A to anyone but side B's sleeper's partner.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class SharedBed : KMonoBehaviour, ISim1000ms
    {
        /// <summary>Side B's sleeper lies a little higher, and is drawn behind A, so their legs tuck behind A's.</summary>
        private const float SideBLift = 0.04f;

        /// <summary>
        /// Where the two sleepers' anims are drawn, in cells from the bed's origin cell, chosen so each head rests over
        /// the sleeping surface (legs overlap in the middle where the surface is short). Default: the Comfy Bed and the
        /// skins with the same mattress.
        /// </summary>
        private static readonly Spots DefaultSpots = new Spots(0.6f, 0.45f);

        /// <summary>Skins whose sleeping surface is shorter than the Comfy Bed's or off its centre, by facade id.</summary>
        private static readonly Dictionary<string, Spots> SkinSpots = new Dictionary<string, Spots>
        {
            { "LuxuryBed_boat", new Spots(0.34f, 0.52f) },
            { "LuxuryBed_bouncy", new Spots(0.67f, 0.44f) },
            { "LuxuryBed_grandprix", new Spots(0.34f, 0.77f) },
            { "LuxuryBed_rocket", new Spots(0.5f, 0.95f) },
            { "LuxuryBed_puft", new Spots(0.62f, 0.61f) },
            { "permit_elegantbed_puft", new Spots(0.62f, 0.61f) },
            { "LuxuryBed_hand", new Spots(0.8f, 1.25f) },
            { "LuxuryBed_rubiks", new Spots(0.7f, 0.65f) },
            { "permit_elegantbed_hatch", new Spots(0.7f, 0.7f) },
            { "permit_elegantbed_hatch_c2", new Spots(0.7f, 0.7f) },
            { "permit_elegantbed_submarine", new Spots(0.6f, 0.8f) },
            { "permit_elegantbed_pip_c2", new Spots(0.55f, 0.5f) },
        };

        private static readonly Action<object, object> OnRefreshUserMenuDelegate = (bed, _) => ((SharedBed)bed).OnRefreshUserMenu();

        [Serialize] private Ref<MinionAssignablesProxy> sideBOwner = new Ref<MinionAssignablesProxy>();

        private Ownable sideA;
        private Ownable sideB;
        private Sleepable sideBSleepable;
        private DefragmentationZone sideBZone;

        /// <summary>The <see cref="PairData.TieVersion"/> the two sleepers were last checked against (-1: check again).</summary>
        private int checkedVersion = -1;

        /// <summary>True while someone owns side B; side A then lies on its own half.</summary>
        public bool IsShared => sideB != null && sideB.IsAssigned();

        public Ownable SideB => sideB;

        /// <summary>
        /// Where each sleeper's anim is drawn, from the bed's origin cell: heads at opposite ends, feet towards the
        /// middle. A faces right (the game's default), B faces left.
        /// </summary>
        public Vector3 SideAOffset => new Vector3(CurrentSpots.A, 0f, 0f);

        public Vector3 SideBOffset => new Vector3(CurrentSpots.B, SideBLift, 0f);

        private Spots CurrentSpots
        {
            get
            {
                string skin = GetComponent<BuildingFacade>()?.CurrentFacade;
                return skin != null && SkinSpots.TryGetValue(skin, out Spots spots) ? spots : DefaultSpots;
            }
        }

        /// <summary>
        /// The Comfy Bed prefab hook, installed whatever the option: on, the bed gets this component; off, it is only kept
        /// where a save holds one. Side B's prefab is registered whatever the option too, and borrows the bed's icon.
        /// </summary>
        public static void InstallPrefab()
        {
            DupeLifeFeature.Patch(AccessTools.Method(typeof(LuxuryBedConfig), nameof(LuxuryBedConfig.DoPostConfigureComplete)),
                "LuxuryBedConfig.DoPostConfigureComplete", typeof(SharedBed), postfix: nameof(LuxuryBed_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(Def), nameof(Def.GetUISprite), new[] { typeof(object), typeof(string), typeof(bool) }),
                "Def.GetUISprite", typeof(SharedBed), prefix: nameof(GetUISprite_Prefix));
        }

        public static void Install()
        {
            DupeLifeFeature.Patch(AccessTools.Method(typeof(Workable), nameof(Workable.GetWorkOffset)), "Workable.GetWorkOffset",
                typeof(SharedBed), postfix: nameof(GetWorkOffset_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(BuildingFacade), nameof(BuildingFacade.ChangeBuilding)), "BuildingFacade.ChangeBuilding",
                typeof(SharedBed), postfix: nameof(ChangeBuilding_Postfix));
        }

        /// <summary>Who may take side B: the partner of side A's owner. Nobody while side A has no owner.</summary>
        public bool MaySleepOnSideB(MinionAssignablesProxy proxy)
        {
            SocialLedger ledger = SocialLedger.Instance;
            int owner = OwnerId(sideA);
            int id = IdOf(proxy);
            return ledger != null && owner != 0 && id != 0 && ledger.PartnerOf(owner) == id;
        }

        /// <summary>Auto-assignment gives side A, while side B is owned, only to side B's sleeper's partner.</summary>
        private bool MayAutoTakeSideA(MinionAssignablesProxy proxy)
        {
            if (!IsShared)
            {
                return true;
            }
            SocialLedger ledger = SocialLedger.Instance;
            int id = IdOf(proxy);
            return ledger != null && id != 0 && ledger.PartnerOf(OwnerId(sideB)) == id;
        }

        /// <summary>Side A's owner has a partner: the "Second sleeper" button is worth showing.</summary>
        public bool FirstSleeperHasPartner
        {
            get
            {
                SocialLedger ledger = SocialLedger.Instance;
                int owner = OwnerId(sideA);
                return ledger != null && owner != 0 && ledger.PartnerOf(owner) != 0;
            }
        }

        /// <summary>Why a Duplicant may or may not take side B, for the assign screen's rows.</summary>
        internal string SideBTooltip(Assignables owner)
        {
            MinionAssignablesProxy proxy = owner != null ? owner.GetComponent<MinionAssignablesProxy>() : null;
            if (proxy == null || sideB == null)
            {
                return "";
            }
            string name = proxy.GetProperName();
            if (sideB.assignee == (IAssignableIdentity)proxy)
            {
                return string.Format(STRINGS.UI.UISIDESCREENS.ASSIGNABLESIDESCREEN.UNASSIGN_TOOLTIP, name);
            }
            if (sideB.CanAssignTo(proxy))
            {
                return string.Format(STRINGS.UI.UISIDESCREENS.ASSIGNABLESIDESCREEN.ASSIGN_TO_TOOLTIP, name);
            }
            if (MaySleepOnSideB(proxy))
            {
                return string.Format(STRINGS.UI.UISIDESCREENS.ASSIGNABLESIDESCREEN.DISABLED_TOOLTIP, name);
            }
            if (!sideA.IsAssigned())
            {
                return LifeText.SharedBedNoFirstSleeper;
            }
            if (sideA.assignee == (IAssignableIdentity)proxy)
            {
                return string.Format(LifeText.SharedBedIsFirstSleeper, name);
            }
            return string.Format(LifeText.SharedBedNotPartner, name, sideA.assignee.GetProperName());
        }

        private static int IdOf(MinionAssignablesProxy proxy)
        {
            GameObject target = proxy != null ? proxy.GetTargetGameObject() : null;
            return target != null && target.TryGetComponent(out KPrefabID id) ? id.InstanceID : 0;
        }

        private static int OwnerId(Ownable side) => side != null ? IdOf(side.assignee as MinionAssignablesProxy) : 0;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            // Kept from a save while the option is off: inert, side B's owner saved again as loaded.
            if (!LifeOptions.SharedBed)
            {
                return;
            }
            Subscribe((int)GameHashes.RefreshUserMenu, OnRefreshUserMenuDelegate, this);
            sideA = GetComponent<Ownable>();
            sideA.AddAutoassignPrecondition(MayAutoTakeSideA);
            sideA.OnAssign += OnSideAAssigned;
            GameObject go = Util.KInstantiate(Assets.GetPrefab(SharedBedSideConfig.Id), transform.GetPosition());
            go.GetComponent<SharedBedSide>().Bed = this;
            sideB = go.GetComponent<Ownable>();
            sideBSleepable = go.GetComponent<Sleepable>();
            sideBZone = go.GetComponent<DefragmentationZone>();
            go.SetActive(true);
        }

        /// <summary>
        /// Once a second, and only when a tie or an owner changed since the last check: a side B sleeper who may no longer
        /// share is moved to a free side A or loses side B, never while lying on side B. Ties are frozen while the Social
        /// option is off, so nothing is checked then.
        /// </summary>
        public void Sim1000ms(float dt)
        {
            if (sideB == null || checkedVersion == PairData.TieVersion || !SocialLedger.Running || SocialLedger.Instance == null)
            {
                return;
            }
            try
            {
                if (sideBSleepable.worker != null || (sideBZone != null && sideBZone.worker != null))
                {
                    return;
                }
                checkedVersion = PairData.TieVersion;
                MinionAssignablesProxy sleeper = sideB.assignee as MinionAssignablesProxy;
                if (sleeper == null || MaySleepOnSideB(sleeper))
                {
                    return;
                }
                if (!sideA.IsAssigned())
                {
                    // Assigning side A takes side B from the sleeper first (one bed each).
                    sideA.Assign(sleeper);
                }
                if (sideB.IsAssigned())
                {
                    sideB.Unassign();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SharedBed.Check", e);
            }
        }

        private void OnSideAAssigned(IAssignableIdentity owner)
        {
            checkedVersion = -1;
            Game.Instance.userMenu.Refresh(gameObject);
        }

        protected override void OnCleanUp()
        {
            if (sideA != null)
            {
                sideA.OnAssign -= OnSideAAssigned;
            }
            if (sideB != null)
            {
                sideB.OnAssign -= OnSideBAssigned;
                Util.KDestroyGameObject(sideB.gameObject);
                sideB = null;
            }
            base.OnCleanUp();
        }

        /// <summary>Side B's saved owner, or null.</summary>
        internal MinionAssignablesProxy SavedSideBOwner => sideBOwner.Get();

        internal void OnSideBAssigned(IAssignableIdentity owner)
        {
            sideBOwner.Set(owner as MinionAssignablesProxy);
            checkedVersion = -1;
            RefreshPillow();
        }

        /// <summary>Shows the second pillow while side B is owned, for the bed's current skin.</summary>
        internal void RefreshPillow() => GetComponent<SharedBedPillow>().Refresh(IsShared);

        private void OnRefreshUserMenu()
        {
            if (sideB == null || (!IsShared && !FirstSleeperHasPartner))
            {
                return;
            }
            Game.Instance.userMenu.AddButton(gameObject, new KIconButtonMenu.ButtonInfo("action_control", LifeText.SharedBedSecondSleeper,
                () => SelectTool.Instance.Select(sideB.GetComponent<KSelectable>()), tooltipText: LifeText.SharedBedSecondSleeperTooltip));
        }

        private static void LuxuryBed_Postfix(GameObject go)
        {
            try
            {
                if (LifeOptions.SharedBed)
                {
                    go.AddOrGet<SharedBed>();
                    go.AddOrGet<SharedBedPillow>();
                }
                else
                {
                    PrefabComponents.KeepIfSaved<SharedBed>(go);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SharedBed.Prefab", e);
            }
        }

        /// <summary>A new skin: its pillow, and sleepers already lying down moved to its spacing.</summary>
        private void OnSkinChanged()
        {
            RefreshPillow();
            MoveSleeper(GetComponent<Sleepable>().worker, SideAOffset);
            MoveSleeper(GetComponent<DefragmentationZone>()?.worker, SideAOffset);
            if (sideB != null)
            {
                MoveSleeper(sideB.GetComponent<Sleepable>().worker, SideBOffset);
                MoveSleeper(sideB.GetComponent<DefragmentationZone>()?.worker, SideBOffset);
            }
        }

        /// <summary>Redraws a sleeper at a new offset; one lying at the vanilla spot (bed not shared then) stays there.</summary>
        private static void MoveSleeper(WorkerBase worker, Vector3 offset)
        {
            if (!(worker is StandardWorker sleeper) || sleeper.workAnimOffset == Vector3.zero)
            {
                return;
            }
            sleeper.GetComponent<KAnimControllerBase>().Offset += offset - sleeper.workAnimOffset;
            sleeper.workAnimOffset = offset;
        }

        private static void ChangeBuilding_Postfix(BuildingFacade __instance)
        {
            try
            {
                if (__instance.TryGetComponent(out SharedBed bed))
                {
                    bed.OnSkinChanged();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SharedBed.ChangeBuilding", e);
            }
        }

        /// <summary>Side B shows its bed's icon (the prefab's, for side B's own prefab), as the game does for table seats.</summary>
        private static void GetUISprite_Prefix(ref object item)
        {
            try
            {
                if (item is GameObject go && go.TryGetComponent(out SharedBedSide side))
                {
                    item = side.Bed != null ? side.Bed.gameObject : Assets.GetPrefab(LuxuryBedConfig.ID);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SharedBed.GetUISprite", e);
            }
        }

        /// <summary>Moves side A's sleeper to its own half while side B is owned. Side B's workables override the offset.</summary>
        private static void GetWorkOffset_Postfix(Workable __instance, ref Vector3 __result)
        {
            if (!LifeOptions.SharedBed || (!(__instance is Sleepable) && !(__instance is DefragmentationZone)))
            {
                return;
            }
            try
            {
                if (__instance.TryGetComponent(out SharedBed bed) && bed.IsShared)
                {
                    __result = bed.SideAOffset;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SharedBed.GetWorkOffset", e);
            }
        }

        /// <summary>The x of side A's and side B's sleeper anims, in cells from the bed's origin cell.</summary>
        private readonly struct Spots
        {
            public readonly float A;
            public readonly float B;

            public Spots(float a, float b)
            {
                A = a;
                B = b;
            }
        }
    }
}
