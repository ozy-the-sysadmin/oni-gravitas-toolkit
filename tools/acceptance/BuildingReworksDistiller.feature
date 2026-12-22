# BuildingReworks, Algae Distiller: an optional gas input. With Carbon Dioxide it turns 600 g/s of Slime and 100 g/s of
# the gas into 240 g/s of Algae and 460 g/s of Polluted Water. In the base game it has no gas input and makes 200 g/s of
# Algae and 400 g/s of Polluted Water.
#
# The port, recipe or side panel is set at start-up, so the scenarios tagged @no-control hold until a restart; the last
# one checks a start with every option off.
Feature: Building reworks: Algae Distiller

  @option:BuildingReworksDistiller
  Scenario: Piped Carbon Dioxide gives more Algae
    Given a lab
    And a finished Algae Distiller in the lab
    And the Algae Distiller has power
    And the Algae Distiller has been given 150 kg of Slime
    And a Liquid Pipe ends at the Algae Distiller's output
    And the pipe on the Algae Distiller's output is drained
    And a Gas Pipe ends at the Algae Distiller's input
    And Carbon Dioxide flows in the Gas Pipe
    When 10 seconds of game time pass
    Then the Algae Distiller makes and uses, in grams a second:
      | Algae          | 240  |
      | Polluted Water | 460  |
      | Slime          | -600 |

  @option:BuildingReworksDistiller @no-control
  Scenario: Without a gas pipe it works as before
    Given a lab
    And a finished Algae Distiller in the lab
    And the Algae Distiller has power
    And the Algae Distiller has been given 150 kg of Slime
    And a Liquid Pipe ends at the Algae Distiller's output
    And the pipe on the Algae Distiller's output is drained
    When 10 seconds of game time pass
    Then the Algae Distiller makes and uses, in grams a second:
      | Algae          | 200  |
      | Polluted Water | 400  |
      | Slime          | -600 |

  @option:BuildingReworksDistiller @no-control
  Scenario: Another gas waits in the pipe and the distiller works as before
    Given a lab
    And a finished Algae Distiller in the lab
    And the Algae Distiller has power
    And the Algae Distiller has been given 150 kg of Slime
    And a Liquid Pipe ends at the Algae Distiller's output
    And the pipe on the Algae Distiller's output is drained
    And a Gas Pipe ends at the Algae Distiller's input
    And Oxygen flows in the Gas Pipe
    When 10 seconds of game time pass
    Then the Algae Distiller makes and uses, in grams a second:
      | Algae          | 200  |
      | Polluted Water | 400  |
      | Slime          | -600 |
    And the Gas Pipe carries Oxygen within 5 seconds

  @option:BuildingReworksDistiller
  Scenario: The gas it holds is kept through save and load, and used
    Given a lab
    And a finished Algae Distiller in the lab
    And the Algae Distiller has power
    And the Algae Distiller has been given 250 kg of Slime
    And the Algae Distiller has been given 30 kg of Carbon Dioxide
    And a Gas Pipe ends at the Algae Distiller's input
    And a Liquid Pipe ends at the Algae Distiller's output
    And the pipe on the Algae Distiller's output is drained
    When the colony is saved as "BuildingReworksDistiller" and loaded again
    Then the Algae Distiller makes and uses, in grams a second:
      | Algae          | 240  |
      | Polluted Water | 460  |
      | Slime          | -600 |
      | Carbon Dioxide | -100 |

  @every-option-off @save:BuildingReworksDistiller.sav
  Scenario: Turned off, a distiller with a gas pipe and gas in it works as in the base game
    Given the Algae Distiller of the loaded colony, with a Gas Pipe on it
    And the Algae Distiller has power
    And the pipe on the Algae Distiller's output is drained
    When 5 seconds of game time pass
    Then the Algae Distiller and the Gas Pipe on it are still there
    And the Algae Distiller makes and uses, in grams a second:
      | Algae          | 200  |
      | Polluted Water | 400  |
      | Slime          | -600 |
      | Carbon Dioxide | 0    |
