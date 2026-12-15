# MaterialProperties: where a building's material is chosen, each material's tooltip adds its thermal conductivity,
# specific heat capacity and melting point. Without the feature, the tooltip has the name and the game's modifiers only.
@option:MaterialProperties
Feature: Material properties when choosing a material

  Scenario: A material's tooltip in the build menu shows its properties
    When the player picks the Tile in the Base build menu
    Then each material offered shows its thermal conductivity, heat capacity and melting point in its tooltip
