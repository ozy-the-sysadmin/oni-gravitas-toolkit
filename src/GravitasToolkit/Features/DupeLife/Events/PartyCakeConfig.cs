using System.Collections.Generic;
using KSerialization;
using TUNING;
using UnityEngine;

namespace GravitasToolkit.Features.DupeLife.Events
{
    /// <summary>
    /// The party cake: Klei's unused <c>PartyCake</c> state machine (three tiers, each fetching its ingredient, 10 Mush
    /// Bars in Klei's version, other foods for the other kinds (<see cref="CakeVariants"/>), and then a Cook work chore in
    /// work time) on Klei's unused <c>cake_kanim</c> (anims <c>base</c>, <c>tier_N_ready</c>,
    /// <c>tier_N_working</c>, <c>unlit</c>, <c>lit</c>, <c>finished</c>). The game never made a prefab for it; this is that
    /// prefab. Placed by the planner in the party's room the cycle before; eaten (its ingredients used up) when the party
    /// ends. The state machine is added only while the Parties option is on: off, a cake in a save sits there inert with
    /// its Mush Bars. Without the mod, or without the Frosty Planet Pack (whose bundle holds the art,
    /// <see cref="LifePlanner.CakeArt"/>), there is no prefab: the game skips a saved cake (a warning) and its ingredients
    /// are lost; its plan stays and a new cake is placed when the art is back.
    /// </summary>
    public sealed class PartyCakeConfig : IEntityConfig
    {
        public const string ID = "DupeLife_PartyCake";
        public const string Anim = "cake_kanim";
        public const int Tiers = 3;
        public const float BakeSecondsPerTier = 20f;

        /// <summary>Every game version (the interface's own default cannot be used on this runtime).</summary>
        public string[] GetDlcIds() => null;

        public GameObject CreatePrefab()
        {
            // The standalone Dupe Life mod registers the same id.
            if (!LifePlanner.CakeArt || DupeLifeFeature.StandaloneEnabled)
            {
                return null;
            }
            GameObject go = EntityTemplates.CreatePlacedEntity(ID, LifeText.CakeName, LifeText.CakeDescription, 1f, Assets.GetAnim(Anim), "base",
                Grid.SceneLayer.Building, 1, 1, DECOR.BONUS.TIER1);
            go.AddOrGet<Prioritizable>();
            Storage storage = go.AddOrGet<Storage>();
            storage.capacityKg = 1000f;
            storage.allowItemRemoval = false;
            storage.showInUI = true;
            storage.SetDefaultStoredItemModifiers(Storage.StandardSealedStorage);
            PartyCakeWorkable workable = go.AddOrGet<PartyCakeWorkable>();
            workable.SetWorkTime(BakeSecondsPerTier);
            go.AddOrGet<DupeLifeCake>();
            if (LifeOptions.Parties)
            {
                go.AddOrGetDef<PartyCake.Def>();
            }
            return go;
        }

        public void OnPrefabInit(GameObject inst)
        {
        }

        public void OnSpawn(GameObject inst)
        {
        }
    }

    /// <summary>Which planned event a cake belongs to. The planner removes a cake whose event is gone.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class DupeLifeCake : KMonoBehaviour
    {
        private static readonly List<DupeLifeCake> live = new List<DupeLifeCake>();

        public static IReadOnlyList<DupeLifeCake> Live => live;

        /// <summary>Called when a colony is left (its objects go without OnCleanUp).</summary>
        internal static void ForgetColony()
        {
            live.Clear();
        }

        [Serialize] public int PlanId;
        /// <summary>The kind of cake (<see cref="CakeVariant.Id"/>), fixed when it is placed.</summary>
        [Serialize] public string Variant = CakeVariants.MushId;

        public CakeVariant Kind => CakeVariants.Find(Variant) ?? CakeVariants.Find(CakeVariants.MushId);

        public PartyCake.StatesInstance Smi => gameObject.GetSMI<PartyCake.StatesInstance>();

        /// <summary>All three tiers are baked.</summary>
        public bool Ready
        {
            get
            {
                PartyCake.StatesInstance smi = Smi;
                return smi != null && (smi.IsInsideState(smi.sm.ready_to_party) || smi.IsInsideState(smi.sm.party));
            }
        }

        /// <summary>Tiers baked so far, 0 to 3.</summary>
        public int TiersDone
        {
            get
            {
                PartyCake.StatesInstance smi = Smi;
                if (smi == null)
                {
                    return 0;
                }
                if (Ready || smi.IsInsideState(smi.sm.complete))
                {
                    return PartyCakeConfig.Tiers;
                }
                if (smi.IsInsideState(smi.sm.creating.tier3))
                {
                    return 2;
                }
                return smi.IsInsideState(smi.sm.creating.tier2) ? 1 : 0;
            }
        }

        public void Light()
        {
            PartyCake.StatesInstance smi = Smi;
            if (smi != null && smi.IsInsideState(smi.sm.ready_to_party))
            {
                smi.GoTo(smi.sm.party);
            }
        }

        /// <summary>The party is over: the ingredients are eaten and the cake goes.</summary>
        public void Eat()
        {
            if (TryGetComponent(out Storage storage))
            {
                storage.ConsumeAllIgnoringDisease();
            }
            Util.KDestroyGameObject(gameObject);
        }

        /// <summary>The event was called off: the ingredients drop where the cake stood and the cake goes.</summary>
        public void Remove()
        {
            if (TryGetComponent(out Storage storage))
            {
                storage.DropAll();
            }
            Util.KDestroyGameObject(gameObject);
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            live.Add(this);
            Dress();
        }

        /// <summary>Its kind's name and art (<see cref="CakeArt"/>).</summary>
        public void Dress()
        {
            CakeVariant kind = Kind;
            if (TryGetComponent(out KSelectable selectable))
            {
                selectable.SetName(kind.Name());
            }
            KAnimFile art = kind.AnimFile;
            if (art != null && TryGetComponent(out KBatchedAnimController anim) && (anim.AnimFiles == null || anim.AnimFiles.Length != 1 || anim.AnimFiles[0] != art))
            {
                anim.SwapAnims(new[] { art });
            }
        }

        protected override void OnCleanUp()
        {
            live.Remove(this);
            base.OnCleanUp();
        }
    }
}
