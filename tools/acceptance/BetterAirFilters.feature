# BetterAirFilters: the Deodorizer can be rotated and built against a wall or a ceiling as well as on a floor. Without
# the feature it cannot be rotated and needs a floor. Turned off in game, the build tool places it upright only again.
@option:BetterAirFilters
Feature: Deodorizers on walls and ceilings

  Scenario: A Deodorizer can be built on a ceiling
    Given a lab
    And sandbox mode is on with Instant Build
    When the player places a Deodorizer against the lab ceiling, rotated 2 times
    Then the Deodorizer hangs from the lab ceiling
