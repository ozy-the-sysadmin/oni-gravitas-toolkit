# BuildingReworks, Sublimation Station: the player can choose Polluted Mud in its side panel. 1 kg/s of it gives 264 g/s
# of Polluted Oxygen and spills 600 g/s of Polluted Water on the floor. In the base game it takes only Polluted Dirt and
# has no side panel choice.
#
# The port, recipe or side panel is set at start-up, so the scenarios tagged @no-control hold until a restart; the last
# one checks a start with every option off.
Feature: Building reworks: Sublimation Station

  @option:BuildingReworksSublimation @no-control
  Scenario: Choosing Polluted Mud drops the Polluted Dirt it holds and asks for mud
    Given a lab
    And a finished Sublimation Station in the lab
    And the Sublimation Station has been given 40 kg of Polluted Dirt
    When the player chooses Polluted Mud in the Sublimation Station's side panel
    Then 40 kg of Polluted Dirt lie beside the Sublimation Station
    And the Sublimation Station asks for Polluted Mud and not for Polluted Dirt

  @option:BuildingReworksSublimation @no-control
  Scenario: An Auto-Sweeper feeds it Polluted Mud, which gives gas and spills water
    Given a lab
    And a finished Sublimation Station in the lab
    And the Sublimation Station has power
    And a finished Auto-Sweeper in the lab
    And the Auto-Sweeper has power
    And 400 kg of loose Polluted Mud in the lab
    When the player chooses Polluted Mud in the Sublimation Station's side panel
    Then the Sublimation Station makes and uses, in grams a second:
      | Polluted Oxygen | 264   |
      | Polluted Water  | 600   |
      | Polluted Mud    | -1000 |

  @option:BuildingReworksSublimation @no-control
  Scenario: Left alone it takes Polluted Dirt as before
    # Room for its gas: in a lab with air the base game's pressure limit soon stops it.
    Given a lab of 32 by 12 cells
    And the lab holds no air
    And a finished Sublimation Station in the lab
    And the Sublimation Station has power
    And the Sublimation Station has been given 200 kg of Polluted Dirt
    When 5 seconds of game time pass
    Then the Sublimation Station makes and uses, in grams a second:
      | Polluted Oxygen | 660   |
      | Polluted Dirt   | -1000 |
    And the Sublimation Station asks for Polluted Dirt and not for Polluted Mud

  @option:BuildingReworksSublimation @no-control
  Scenario: The choice is kept through save and load
    Given a lab
    And a finished Sublimation Station in the lab
    And the player chooses Polluted Mud in the Sublimation Station's side panel
    And the Sublimation Station has been given 80 kg of Polluted Mud
    When the colony is saved as "BuildingReworksSublimation" and loaded again
    Then the Sublimation Station asks for Polluted Mud and not for Polluted Dirt

  @every-option-off @save:BuildingReworksSublimation.sav
  Scenario: Turned off, a station set to Polluted Mud takes Polluted Dirt again and gives the mud back
    Given the Sublimation Station of the loaded colony
    And the Sublimation Station has power
    When 2 seconds of game time pass
    Then 80 kg of Polluted Mud lie beside the Sublimation Station
    And the Sublimation Station asks for Polluted Dirt and not for Polluted Mud
