# BuildableWoodPile (Frosty Planet): adds the game's Wood Pile to the Base menu, after the Storage Bin. It is the
# storage found on the map, unchanged: built from wood (Wood or Gum Wood), it holds 20 t of Wood that Duplicants bring. Without the
# feature, Wood Piles exist only where world generation placed them and are not in the build menu. Turned off in
# game, it leaves the build menu; built piles keep working.
@option:BuildableWoodPile
Feature: Buildable Wood Pile

  Background:
    Given the colony has the Frosty Planet Pack

  Scenario: The Wood Pile is in the Base menu
    When the player opens the Base build menu
    Then the Base build menu offers the Wood Pile

  Scenario: The Wood Pile is built from Wood
    Given a lab
    And sandbox mode is on with Instant Build
    When the player builds a Wood Pile of Wood from the Base build menu
    Then the Wood Pile is made of Wood

  Scenario: Duplicants fill a built Wood Pile with Wood
    Given a lab
    And a Duplicant in the lab
    And 100 kg of Wood on the lab floor
    And sandbox mode is on with Instant Build
    When the player builds a Wood Pile from the Base build menu
    Then the Wood Pile holds Wood within 3 minutes
