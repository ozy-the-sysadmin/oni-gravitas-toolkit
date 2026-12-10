using System.Text;
using T = GravitasToolkit.Core.OptionsText;

namespace GravitasToolkit.Core
{
    /// <summary>The options screen's view of <see cref="FeatureDlc"/>: names, and whether the content can be used now.</summary>
    internal static class OptionsDlc
    {
        private static readonly FeatureDlc[] Flags =
        {
            FeatureDlc.SpacedOut, FeatureDlc.FrostyPlanet, FeatureDlc.BionicBooster, FeatureDlc.PrehistoricPlanet, FeatureDlc.AquaticPlanet,
        };

        private static readonly string[] Ids =
        {
            DlcManager.EXPANSION1_ID, DlcManager.DLC2_ID, DlcManager.DLC3_ID, DlcManager.DLC4_ID, DlcManager.DLC5_ID,
        };

        /// <summary>The DLCs' names joined with " + ".</summary>
        public static string Names(FeatureDlc dlc)
        {
            StringBuilder names = new StringBuilder();
            for (int i = 0; i < Flags.Length; i++)
            {
                if ((dlc & Flags[i]) != 0)
                {
                    if (names.Length > 0)
                    {
                        names.Append(T.DlcJoin);
                    }
                    names.Append(Name(Flags[i]));
                }
            }
            return names.ToString();
        }

        private static string Name(FeatureDlc one)
        {
            switch (one)
            {
                case FeatureDlc.SpacedOut: return T.DlcSpacedOut;
                case FeatureDlc.FrostyPlanet: return T.DlcFrostyPlanet;
                case FeatureDlc.BionicBooster: return T.DlcBionicBooster;
                case FeatureDlc.PrehistoricPlanet: return T.DlcPrehistoricPlanet;
                default: return T.DlcAquaticPlanet;
            }
        }

        /// <summary>True in a loaded colony.</summary>
        public static bool InColony => Game.Instance != null && SaveLoader.Instance != null;

        /// <summary>
        /// Whether every DLC named can be used now. In a colony: the content that colony was generated with
        /// (Game.IsDlcActiveForCurrentSave). Elsewhere: the content the game has loaded, DlcManager.IsContentSubscribed,
        /// which is installed (owned) and not switched off with the main menu's content toggle; a new colony can use
        /// no other.
        /// </summary>
        public static bool Usable(FeatureDlc dlc)
        {
            if (dlc == FeatureDlc.None)
            {
                return true;
            }
            bool inColony = InColony;
            for (int i = 0; i < Flags.Length; i++)
            {
                if ((dlc & Flags[i]) != 0 && !(inColony ? Game.IsDlcActiveForCurrentSave(Ids[i]) : DlcManager.IsContentSubscribed(Ids[i])))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>Why content cannot be used now, for a tooltip or the help pane.</summary>
        public static string Missing() => InColony ? T.DlcNotInColony : T.DlcNotEnabled;
    }
}
