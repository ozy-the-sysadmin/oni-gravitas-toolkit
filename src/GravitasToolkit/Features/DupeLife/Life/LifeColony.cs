using KSerialization;

namespace GravitasToolkit.Features.DupeLife.Life
{
    /// <summary>
    /// The colony's standing order for perks: "I choose" (a track level reached waits as a pending choice of three
    /// cards, shown by the Life tab) or "Choose for me" (the first card is taken at once). On the colony's SaveGame
    /// object, added only while Fulfilment is on and kept, inert, where a save holds one; a save loads without the mod.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class LifeColony : KMonoBehaviour
    {
        public static LifeColony Instance { get; private set; }

        [Serialize] private bool chooseForMe;

        /// <summary>True when the game takes the first card of every perk choice; false (the default) when the player chooses.</summary>
        public static bool ChooseForMe => Instance != null && Instance.chooseForMe;

        /// <summary>Sets the standing order; "Choose for me" also settles every choice already waiting.</summary>
        public static void SetChooseForMe(bool on)
        {
            if (Instance == null)
            {
                return;
            }
            Instance.chooseForMe = on;
            if (!on || !LifeOptions.Fulfilment)
            {
                return;
            }
            foreach (LifeRecord r in LifeRecord.Live)
            {
                if (r != null)
                {
                    r.ChooseAllFirst();
                }
            }
        }

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Instance = this;
        }

        protected override void OnCleanUp()
        {
            if (Instance == this)
            {
                Instance = null;
            }
            base.OnCleanUp();
        }
    }
}
