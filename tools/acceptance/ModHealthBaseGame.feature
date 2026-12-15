# The toolbox's generic Mod health checks again, in the base game (no Spaced Out; AcceptanceBaseGame.sav, which has no
# content pack either): every option on at load, each turned off and on again, a colony saved with every option on
# loaded with every option off and without the mod. The toolbox's own copy runs only on the Spaced Out save; options
# made for Spaced Out or a pack the colony lacks must load and stand by here without errors.
Feature: Mod health in the base game

  @base-game @every-option-on
  Scenario: Base game: every option on at load
    When 90 seconds of game time pass
    Then no feature is broken
    And every Duplicant is alive

  @base-game @every-option-on
  Scenario: Base game: every option turns off and on again in game
    When every option is turned off and on again
    Then no option logged an error doing so
    And no feature is broken

  @base-game @every-option-on
  Scenario: Base game: a colony played with every option on is saved and loaded
    When 60 seconds of game time pass
    And the colony is saved as "AcceptanceHealthBaseGame" and loaded again
    And 30 seconds of game time pass
    Then no feature is broken
    And every Duplicant is alive

  @base-game @every-option-off @save:AcceptanceHealthBaseGame.sav
  Scenario: Base game: the colony saved with every option on loads with every option off
    When 30 seconds of game time pass
    Then no feature is broken
    And every Duplicant is alive

  @base-game @without-mod @save:AcceptanceHealthBaseGame.sav
  Scenario: Base game: the colony saved with every option on loads without the mod
    When 30 seconds of game time pass
    Then every Duplicant is alive
