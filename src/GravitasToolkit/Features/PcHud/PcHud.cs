using GravitasToolkit.Core;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The PC interface: the colony's HUD redrawn for mouse and keyboard in themed panels (documentation/pc-hud.md).
    /// Time and colony readouts with the alerts top-left, the management screens and the asteroid's column top-right, the
    /// build search with its categories, the overlays and the tools along the bottom, and a card for the building in
    /// hand. Every list comes from the game's live lists (plan categories, overlay toggles, tools, management screens,
    /// meters), so what another mod adds joins in and what is missing leaves no hole. The look is data
    /// (<see cref="PcTheme"/>, Themes/*.json). The game's own pieces are shrunk while it is up and come back intact when it
    /// goes; only the critter and plant kinds the player pins are saved with the colony. Stands down while the Steam Deck's compact interface is up.
    /// </summary>
    [FeatureInfo(FeatureCategory.Interface, "sprite:icon_category_utilities|sprite:icon_action_dig",
        Summary = "A new colony interface for mouse and keyboard: themed panels built from the game's own lists.", Stage = FeatureStage.Alpha)]
    internal sealed class PcHud : Feature
    {
        private static PcHud instance;

        public PcHud()
        {
            instance = this;
        }

        public override string Id => "PcHud";

        public override bool IsWanted(Options options) => options.PcHud;

        /// <summary>The interface should be up: on, and the Steam Deck's compact interface is not.</summary>
        public static bool Serves => instance != null && instance.Active && !DeckHudWanted;

        private static bool DeckHudWanted => SteamDeck.SteamDeck.Serves && Options.Instance.SteamDeckHud;

        protected override void InstallPatches()
        {
            PrefabComponents.KeepOnSaveGame<CritterInventoryPins>();
            PrefabComponents.KeepOnSaveGame<PcPlantPins>();
            Ticker.Start();
            Ticker.Update += PcHudLayer.Tick;
            ForgetOnSceneLoad(PcHudLayer.OnSceneLeft);
        }

        protected override void OnActiveChanged()
        {
            if (!Active)
            {
                PcHudLayer.Forget();
            }
        }
    }
}
