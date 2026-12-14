# The load sweep: every feature loads and the colony plays, saves and loads with all of them on, and a colony saved
# with them loads without the mod.
Feature: Every feature loads and plays

  Scenario: Every option on
    Given every option is on
    When 90 seconds of game time pass
    Then no feature is broken
    And every Duplicant is alive

  Scenario: Saved and loaded with every option on
    Given every option is on
    When the colony is saved and loaded again
    And 30 seconds of game time pass
    Then no feature is broken
    And every Duplicant is alive

  @without-mod @save:Acceptance.sav
  Scenario: The colony saved with every option on loads without the mod
    When 30 seconds of game time pass
    Then every Duplicant is alive
