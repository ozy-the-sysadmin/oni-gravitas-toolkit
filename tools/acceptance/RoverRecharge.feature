# RoverRecharge: a Rover whose battery is low (20%) asks for a Power Bank, a Duplicant brings one, and its charge goes
# into the Rover's battery. Without the feature a Rover's battery cannot be recharged outside its rocket module: it
# runs down and the Rover shuts down for good.
#
# Needs Spaced Out (the Rover) and the Bionic Booster Pack (Power Banks): the default test save has every DLC. Needs a
# restart to turn on, so these run in the launch started with every option on; turned off in game the requests stop and
# a waiting Power Bank is dropped, so the control runs mean something.
@option:RoverRecharge
Feature: Rovers take Power Banks

  Scenario: A low Rover asks for a Power Bank
    Given a lab
    And a working Rover in the lab
    When the Rover's battery runs down to 10%
    Then the Rover asks for a Power Bank within 20 seconds

  Scenario: A Rover asks for a Power Bank at the battery level set
    Given a lab
    And a working Rover in the lab
    And Rovers ask for a Power Bank at 50% battery
    When the Rover's battery runs down to 40%
    Then the Rover asks for a Power Bank within 20 seconds

  Scenario: A low Rover recharges from the Power Bank a Duplicant brings
    Given a lab
    And a working Rover in the lab
    And a loose Eco Power Bank in the lab
    And a Duplicant in the lab
    When the Rover's battery runs down to 10%
    Then the Rover's battery is recharged within 3 minutes

  Scenario: A Power Bank delivered to the Rover is kept through save and load
    Given a lab
    And a working Rover in the lab
    And the Rover's battery is at 10%
    And an Eco Power Bank has just been delivered to the Rover
    When the colony is saved and loaded again
    Then the Rover's battery is recharged within 1 minute
