# RocketHatchAccess (Spaced Out): the door permissions screen ("Boarding Permissions") on a rocket's crew module and on
# its interior hatch. Right arrow: may board; left arrow: may leave; one rule set, kept on the module, drives both
# hatches. During a crew call or a pending launch the crew's orders come first. Without the feature neither hatch shows
# the screen, and any Duplicant may board or leave a landed rocket.
#
# Each scenario builds a landed rocket on the surface with Instant Build (Launch Pad, CO2 engine, Solo Spacefarer
# Nosecone, a ladder to its hatch), removed after. "Can get in/out" is the game's own path search, made fresh.
@option:RocketHatchAccess
Feature: Rocket hatch access

  Background:
    Given a lab
    And a landed rocket with a crew module

  @fresh
  Scenario: A Duplicant forbidden to board cannot get into the rocket
    Given a Duplicant beside the rocket
    When the player forbids the Duplicant to board the rocket
    Then the Duplicant cannot get into the rocket

  @fresh
  Scenario: A Duplicant forbidden to leave cannot get out of the rocket
    Given a Duplicant inside the rocket
    When the player forbids the Duplicant to leave the rocket
    Then the Duplicant cannot get out of the rocket

  @fresh
  Scenario: The interior hatch edits the same rules as the crew module
    Given a Duplicant beside the rocket
    When the player forbids the Duplicant to board the rocket from its interior hatch
    Then the Duplicant cannot get into the rocket
    And the crew module's screen shows the Duplicant may not board

  # The crew boards on a crew call whatever the rules say, so a launch never waits on a forbidden crew member; true
  # with the option off too.
  @fresh @no-control
  Scenario: A crew call lets a forbidden crew member board
    Given a Duplicant beside the rocket
    And the Duplicant is the rocket's crew
    And the Duplicant may not board the rocket
    When the player summons the rocket's crew
    Then the Duplicant boards the rocket within 120 seconds

  # Turning the option off gives the base game's hatches back at once.
  @fresh @no-control
  Scenario: With the option turned off, a forbidden Duplicant may board again
    Given a Duplicant beside the rocket
    And the Duplicant may not board the rocket
    When the player turns off "Rocket hatch access"
    Then the Duplicant can get into the rocket

  @fresh
  Scenario: The rules are kept through a save and load
    Given a Duplicant beside the rocket
    When the player forbids the Duplicant to board the rocket
    And the colony is saved and loaded again
    Then the Duplicant cannot get into the rocket
