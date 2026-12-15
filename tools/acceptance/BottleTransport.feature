# BottleTransport: Auto-Sweepers pick up loose bottles of liquid and canisters of gas and deliver them like any material,
# Conveyor Loaders accept them and the rail carries them. Without the feature an Auto-Sweeper leaves a bottle where it
# lies, and a Conveyor Loader offers no liquid or gas to take.
#
# Needs a restart to turn on, so these run in the launch started with every option on. Turned off in game,
# Auto-Sweepers stop picking up bottles at once, so the first two scenarios have their control run; the loader's liquid
# and gas filters are added at start-up and stay until a restart, so the bottle kept in a loader holds with the option
# turned off in game by design (no control run). The loader and the Auto-Sweeper run without wires ("has power").
# A Conveyor Loader with nothing on its output is not functional and asks for nothing (the game's
# SolidConduitDispenser output flag), so the first scenario puts one dead-end rail segment there: the loader sends
# the first 20 kg onto it and keeps the rest of the 40 kg bottle.
@option:BottleTransport
Feature: Bottle transport

  Scenario: An Auto-Sweeper picks up a loose bottle
    Given a lab
    And a finished Conveyor Loader in the lab
    And a finished Auto-Sweeper in the lab
    And 40 kg of loose Water in the lab
    And a single Conveyor Rail on the Conveyor Loader's output
    And the Conveyor Loader has power
    And the Auto-Sweeper has power
    And the Conveyor Loader is set to take Water
    When 10 seconds of game time pass
    Then the Conveyor Loader holds Water within 2 minutes

  Scenario: A Conveyor Loader sends a bottle along the rail
    Given a lab
    And a finished Conveyor Loader in the lab
    And a finished Auto-Sweeper in the lab
    And 20 kg of loose Water in the lab
    And a finished Conveyor Receptacle in the lab
    And a Conveyor Rail runs from the Conveyor Loader's output to the Conveyor Receptacle's input
    And the Conveyor Loader has power
    And the Auto-Sweeper has power
    And the Conveyor Loader is set to take Water
    When 10 seconds of game time pass
    Then the Conveyor Receptacle holds Water within 3 minutes

  @no-control
  Scenario: A bottle held in a Conveyor Loader is kept through save and load
    Given a lab
    And a finished Conveyor Loader in the lab
    And the Conveyor Loader holds a 20 kg bottle of Water
    When the colony is saved and loaded again
    Then the Conveyor Loader holds Water within 1 minute
