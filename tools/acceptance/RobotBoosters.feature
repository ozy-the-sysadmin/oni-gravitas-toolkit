# RobotBoosters: a Rover, Biobot or Flydo takes one Bionic booster, chosen in its Config tab; a Duplicant brings it and
# the robot gets the booster's bonuses (the Digging Booster: +5 Digging, +2 Athletics). Without the feature robots have
# no booster list and boosters fit only Bionic Duplicants.
#
# Needs Spaced Out (the Rover) and the Bionic Booster Pack (boosters): the default test save has every DLC. The Rover
# stands for the three robots. Needs a restart to turn on, so these run in the launch started with every option on;
# turned off in game the list is hidden and the bonuses removed, so the control runs mean something.
@option:RobotBoosters
Feature: Boosters for robots

  Scenario: A Rover takes a Digging Booster and digs better
    Given a lab
    And a working Rover in the lab
    And a loose Digging Booster in the lab
    And a Duplicant in the lab
    When the player chooses the Digging Booster for the Rover
    Then the Rover gains the Digging Booster's bonus within 3 minutes

  Scenario: The booster is kept through save and load
    Given a lab
    And a working Rover in the lab
    And the Rover has a Digging Booster installed
    When the colony is saved and loaded again
    Then the Rover still has its Digging Booster and its bonus
