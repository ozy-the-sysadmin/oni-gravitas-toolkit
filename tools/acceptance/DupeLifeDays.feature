# DupeLife, a Duplicant's days: every Duplicant keeps a record of its days (what went well or badly, its needs and
# likes), shown in a Life tab of its details, kept through saves and rocket trips. Without the feature nothing is
# recorded and the details have no Life tab.
@option:DupeLife
Feature: Dupe Life: a Duplicant's days

  Scenario: Every Duplicant closes its day when the cycle ends
    Given the cycle is about to end
    When 30 seconds of game time pass
    Then every Duplicant has one more day in its history

  Scenario: The Life tab
    When the player selects a Duplicant
    Then the details have a Life tab
    When the player opens the Life tab
    Then the Life tab shows the sections "MORALE & FULFILMENT, NEEDS, LIKES, RELATIONSHIPS, LATELY"

  Scenario: A Duplicant's days are kept when the colony is saved and loaded
    Given a lab
    And a Duplicant in the lab
    And the Duplicant has closed a day
    When the colony is saved and loaded again
    Then the Duplicant still has its days and its two Fulfilment tracks

  Scenario: A Duplicant's days come back with it from a rocket trip
    Given a lab
    And a Duplicant in the lab
    And the Duplicant has closed a day
    When the Duplicant boards a rocket and comes back
    Then the Duplicant still has its days and its two Fulfilment tracks
