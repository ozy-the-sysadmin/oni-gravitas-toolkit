# BuildingReworks, Algae Terrarium: it also runs on Polluted Water, from a liquid pipe or from the pool it stands in,
# and then leaves nothing to empty. In the base game it runs on Water only, has no pipe input, and turns the Water into
# Polluted Water a Duplicant must empty.
#
# The port, recipe or side panel is set at start-up, so the scenarios tagged @no-control hold until a restart; the last
# one checks a start with every option off.
Feature: Building reworks: Algae Terrarium

  @option:BuildingReworksTerrarium
  Scenario: Piped Polluted Water keeps it going with nothing to empty
    Given a lab
    And a finished Algae Terrarium in the lab
    And the Algae Terrarium has been given 50 kg of Algae
    And a Liquid Pipe ends at the Algae Terrarium's input
    And Polluted Water flows in the Liquid Pipe
    When 5 seconds of game time pass
    Then the Algae Terrarium makes and uses, in grams a second:
      | Oxygen | 40  |
      | Algae  | -30 |
    And nothing waits to be emptied from the Algae Terrarium
    And Duplicants stop carrying Water to the Algae Terrarium within 5 seconds

  @option:BuildingReworksTerrarium
  Scenario: It makes oxygen wholly under Polluted Water
    Given a lab
    And a finished Algae Terrarium in the lab
    And the Algae Terrarium has been given 50 kg of Algae
    And Polluted Water stands 3 cells deep in the lab
    When 5 seconds of game time pass
    Then the Algae Terrarium makes and uses, in grams a second:
      | Oxygen | 40  |
      | Algae  | -30 |
    And nothing waits to be emptied from the Algae Terrarium

  @option:BuildingReworksTerrarium @no-control
  Scenario: On Water it works as before
    Given a lab
    And a finished Algae Terrarium in the lab
    And the Algae Terrarium has been given 50 kg of Algae
    And the Algae Terrarium has been given 200 kg of Water
    When 5 seconds of game time pass
    Then the Algae Terrarium makes and uses, in grams a second:
      | Oxygen         | 40   |
      | Polluted Water | 290  |
      | Algae          | -30  |
      | Water          | -300 |
    And Duplicants carry Water to the Algae Terrarium by hand again

  @option:BuildingReworksTerrarium
  Scenario: With a pipe it first uses the Polluted Water that waited to be emptied, also after a load
    Given a lab
    And a finished Algae Terrarium in the lab
    And the Algae Terrarium has been given 50 kg of Algae
    And the Algae Terrarium has been given 200 kg of Water
    And 100 kg of Polluted Water wait to be emptied from the Algae Terrarium
    And a Liquid Pipe ends at the Algae Terrarium's input
    And the Algae Terrarium has been given 5 kg of Polluted Water
    When the colony is saved as "BuildingReworksTerrarium" and loaded again
    Then the Algae Terrarium makes and uses, in grams a second:
      | Oxygen         | 40  |
      | Polluted Water | -10 |
      | Algae          | -30 |
      | Water          | 0   |

  # Needs a restart to go away, and the setting still applies until then, so there is no control run.
  @option:BuildingReworksTerrarium @no-control
  Scenario: The Carbon Dioxide absorbed follows its setting
    Given a lab
    And a finished Algae Terrarium in the lab
    And the Algae Terrarium has been given 50 kg of Algae
    And the Algae Terrarium has been given 200 kg of Water
    And Carbon Dioxide stands 3 cells deep in the lab
    When the player sets the Algae Terrarium to absorb 200 % more Carbon Dioxide
    Then the Algae Terrarium absorbs 1 g of Carbon Dioxide a second within 60 seconds

  @every-option-off @save:BuildingReworksTerrarium.sav
  Scenario: Turned off, a piped Algae Terrarium stays and runs on its Water as in the base game
    Given the Algae Terrarium of the loaded colony, with a Liquid Pipe on it
    When 5 seconds of game time pass
    Then the Algae Terrarium and the Liquid Pipe on it are still there
    And the Algae Terrarium makes and uses, in grams a second:
      | Oxygen         | 40   |
      | Polluted Water | 290  |
      | Algae          | -30  |
      | Water          | -300 |
    And Duplicants carry Water to the Algae Terrarium by hand again
