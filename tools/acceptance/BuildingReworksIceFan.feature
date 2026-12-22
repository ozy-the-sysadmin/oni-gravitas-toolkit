# BuildingReworks, Ice-E Fan: works like an ice-cooled Tempshift Plate. Its ice cools its metal body, and the body cools
# the air beside and above it with nobody cranking; it holds 300 kg of ice, and the meltwater leaves by a liquid output
# pipe or falls on the floor. Without the feature it cools only while a Duplicant cranks it, orders 50 kg of ice, and
# keeps its meltwater until a Duplicant's shift ends.
#
# Needs a restart to turn on, so these run in the launch started with every option on. The capacity and the port are
# set on the building at start-up: turned off in game, they stay until a restart, so the scenarios on them have no
# control run; the last one checks the restart with the option off instead.
Feature: Building reworks: Ice-E Fan

  @option:BuildingReworksIceFan
  Scenario: The ice cools the room with nobody at the crank
    Given a lab
    And the lab is insulated
    And a finished Ice-E Fan in the lab
    And the Ice-E Fan holds 300 kg of Ice
    Then the air around the Ice-E Fan cools below 15 °C within 120 seconds
    And Water from the Ice-E Fan lies in the lab within 120 seconds

  @option:BuildingReworksIceFan @no-control
  Scenario: Duplicants fill it with more ice than the base game's 50 kg
    Given a lab
    And a finished Ice-E Fan in the lab
    And 300 kg of Ice at -40 °C on the lab floor
    And a Duplicant in the lab
    Then Duplicants bring the Ice-E Fan more than 150 kg of Ice within 120 seconds

  @option:BuildingReworksIceFan @no-control
  Scenario: Its ice and its meltwater pipe are kept through save and load
    Given a lab
    And a finished Ice-E Fan in the lab
    And the Ice-E Fan holds 300 kg of Ice
    And a Liquid Pipe ends at the Ice-E Fan's output
    When the colony is saved as "BuildingReworksIceFan" and loaded again
    Then the Ice-E Fan and the Liquid Pipe on it are still there
    And the Ice-E Fan still holds more than 250 kg of Ice
    And the Liquid Pipe carries Water within 60 seconds

  @option:BuildingReworksIceFan
  Scenario: The cooling without a Duplicant follows its setting
    Given a lab
    And the lab is insulated
    And the Ice-E Fan's cooling without a Duplicant is set to 150 %
    And a finished Ice-E Fan in the lab
    And the Ice-E Fan holds 300 kg of Ice
    Then the ice cools the Ice-E Fan's body at 150 % of the normal rate within 20 seconds

  @option:BuildingReworksIceFan @no-control
  Scenario: A fan that had enough ice asks for more when it is set to hold more
    Given a lab
    And a finished Ice-E Fan in the lab
    And the Ice-E Fan holds 250 kg of Ice
    And 300 kg of Ice at -40 °C on the lab floor
    And a Duplicant in the lab
    And a Duplicant in the lab
    When the player sets the Ice-E Fan to hold 600 kg of ice
    Then Duplicants bring the Ice-E Fan more than 300 kg of Ice within 240 seconds

  @every-option-off @save:BuildingReworksIceFan.sav
  Scenario: Turned off, existing fans stay, with their ice and their pipe
    When 10 seconds of game time pass
    Then the Ice-E Fan and the Liquid Pipe on it are still there
    And the Ice-E Fan still holds more than 200 kg of Ice
