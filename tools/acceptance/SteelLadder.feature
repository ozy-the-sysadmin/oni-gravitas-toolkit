# SteelLadder: adds the Steel Ladder (the Gravitas ruins' ladder) to the Base menu, after the Plastic Ladder. It is
# built from Steel and climbed 1.5 times as fast as a Ladder. Without the feature, the game has no Steel Ladder to
# build: the ruins' ladders cannot be built. Turned off in game, it leaves the build menu; built ones keep working.
@option:SteelLadder
Feature: Steel Ladder

  Scenario: The Steel Ladder is in the Base menu
    When the player opens the Base build menu
    Then the Base build menu offers the Steel Ladder

  Scenario: The Steel Ladder is built from Steel
    Given a lab
    And sandbox mode is on with Instant Build
    When the player builds a Steel Ladder from the Base build menu
    Then the Steel Ladder is made of Steel

  Scenario: Duplicants climb a Steel Ladder faster than a Ladder
    Given a lab
    And sandbox mode is on with Instant Build
    When the player builds a Steel Ladder from the Base build menu
    Then Duplicants climb the Steel Ladder 1.5 times as fast as a Ladder

  Scenario: A built Steel Ladder is kept through save and load
    Given a lab
    And a finished Steel Ladder in the lab
    When the colony is saved and loaded again
    Then the Steel Ladder is still there
    And the Base build menu offers the Steel Ladder

  # A built ladder keeps its speed with the option off, so there is no control run.
  @no-control
  Scenario: The climbing speed set in the options applies to a built Steel Ladder
    Given a lab
    And a finished Steel Ladder in the lab
    When the player sets the Steel Ladder's climbing speed to 2
    Then Duplicants climb the Steel Ladder 2 times as fast as a Ladder
