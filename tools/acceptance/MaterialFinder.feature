# MaterialFinder: a "Find a material" panel in the Materials overlay. Picking a material lights up everything built
# with it on the asteroid, or, when nothing is, where it lies in the ground and loose, and dims everything else. Without the feature the overlay has no panel and shows every
# building in its material's colour.
# For the player: the look of the highlight, the glow and the panel.
@option:MaterialFinder
Feature: Material finder

  Scenario: Picking a material in the Materials overlay marks what is built with it
    Given a lab
    And a finished Storage Bin of Copper Ore in the lab
    And a finished Ladder of Sandstone in the lab
    When the player picks Copper Ore in the Materials overlay
    Then the Materials overlay marks the Storage Bin
    And the Materials overlay dims the Ladder

  Scenario: Set to steady, the highlight does not pulse
    Given a lab
    And a finished Storage Bin of Copper Ore in the lab
    And the material finder's highlight is set to steady
    When the player picks Copper Ore in the Materials overlay
    Then the Materials overlay's highlight does not pulse

  Scenario: A material nothing is built with is shown where it lies in the ground
    Given a lab
    And a block of Algae in the lab
    When the player picks Algae in the Materials overlay
    Then the Materials overlay lights up the block
