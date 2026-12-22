# BuildingReworks, Hydrofan: the building the game no longer offers comes back as a piped radiator. Heat moves between
# the liquid flowing through it and the gas around it, until the gas is at the set temperature. Without the feature it
# is not in the build menu and has no pipes.
#
# Needs a restart to turn on, so these run in the launch started with every option on. Turned off in game, a Hydrofan
# passes its liquid through unchanged; the build menu entry stays until a restart, so that scenario has no control run.
Feature: Building reworks: Hydrofan

  @option:BuildingReworksHydrofan
  Scenario: Cold liquid cools the room
    Given a lab
    And the lab is insulated
    And a finished Hydrofan in the lab
    And the Hydrofan has power
    And Water at 5 °C flows through the Hydrofan
    When the player sets the Hydrofan to 10 °C
    Then the air around the Hydrofan cools below 16 °C within 200 seconds

  @option:BuildingReworksHydrofan
  Scenario: Hot liquid heats the room up to the set temperature and no further
    Given a lab
    And the lab is insulated
    And a finished Hydrofan in the lab
    And the Hydrofan has power
    And Water at 70 °C flows through the Hydrofan
    When the player sets the Hydrofan to 30 °C
    Then the air around the Hydrofan warms above 28 °C within 200 seconds
    And the air around the Hydrofan stays below 32 °C for 60 seconds

  @option:BuildingReworksHydrofan @no-control
  Scenario: It is back in the build menu and keeps its temperature and pipes through save and load
    Given a lab
    And a finished Hydrofan in the lab
    And a Liquid Pipe ends at the Hydrofan's input
    When the player sets the Hydrofan to 30 °C
    And the colony is saved as "BuildingReworksHydrofan" and loaded again
    Then the Hydrofan and the Liquid Pipe on it are still there
    And the Hydrofan is set to 30 °C
    And the Utilities build menu offers the Hydrofan

  @option:BuildingReworksHydrofan
  Scenario: The heat exchange follows its setting
    Given a lab
    And the lab is insulated
    And the Hydrofan's heat exchange is set to 200 %
    And a finished Hydrofan in the lab
    And the Hydrofan has power
    And Water at 5 °C flows through the Hydrofan
    When the player sets the Hydrofan to 10 °C
    Then the Hydrofan takes more than 11 kDTU/s from the room within 30 seconds

  @every-option-off @save:BuildingReworksHydrofan.sav
  Scenario: Turned off, existing Hydrofans and their pipes stay
    When 10 seconds of game time pass
    Then the Hydrofan and the Liquid Pipe on it are still there
