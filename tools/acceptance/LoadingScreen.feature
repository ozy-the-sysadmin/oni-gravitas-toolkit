# LoadingScreen: while a colony loads, the loading screen shows lines about the colony's Duplicants instead of
# "Loading..." (on Windows in a window of its own, with a progress bar). Without the feature it shows "Loading...".
# For the player: the looks of the window and its progress bar.
@option:LoadingScreen
Feature: Loading screen messages

  Scenario: Loading a colony shows a line about one of its Duplicants
    When the player loads the colony again
    Then the loading screen showed a line about one of the colony's Duplicants
