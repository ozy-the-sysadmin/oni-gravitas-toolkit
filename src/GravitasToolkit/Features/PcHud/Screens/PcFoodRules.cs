using System.Collections.Generic;
using KSerialization;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// What an asteroid (or rocket) and a single Duplicant may eat or take otherwise than everyone, set in the PC
    /// interface's Consumables window and saved with the colony on the SaveGame object. Added at the first change. What
    /// everyone may eat is the game's own list for new Duplicants, and each Duplicant's permissions are the game's:
    /// without the mod they stay as they are.
    /// Do not rename or move this class: saved data is matched by its full type name.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    internal sealed class PcFoodRules : KMonoBehaviour
    {
        public static PcFoodRules Instance { get; private set; }

        /// <summary>World id, then consumable id: allowed or not.</summary>
        [Serialize]
        public Dictionary<int, Dictionary<string, bool>> Places = new Dictionary<int, Dictionary<string, bool>>();

        /// <summary>The same per Duplicant, by the number of their assignables proxy: it stays theirs in a rocket or a cryo pod.</summary>
        [Serialize]
        public Dictionary<int, Dictionary<string, bool>> Duplicants = new Dictionary<int, Dictionary<string, bool>>();

        /// <summary>Foods are allowed for everyone as they are discovered.</summary>
        [Serialize]
        public bool NewFoods = true;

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
