# DupeLife, competition on the game's own buildings: two Duplicants at the Arcade Cabinet play a match that one wins,
# and rivals at the Water Cooler may argue. Without the feature the arcade gives its usual fun and no one argues.
@option:DupeLife
Feature: Dupe Life: matches and arguments

  Scenario: Two friends play a match at the arcade
    Given a lab
    And a finished Arcade Cabinet in the lab
    And the Arcade Cabinet is powered
    And two Duplicants in the lab
    And the two Duplicants are friends
    When the two Duplicants have a break
    Then the two Duplicants finish a match at the Arcade Cabinet within 3 minutes
    And one Duplicant won the match today and the other lost it

  Scenario: Rivals at the water cooler argue
    Given a lab
    And a finished Water Cooler in the lab
    And the Water Cooler is full
    And two Duplicants in the lab
    And the two Duplicants are rivals
    And every argument roll goes against them
    When the two Duplicants have a break
    Then the two Duplicants argue within 3 minutes
    And both Duplicants argued today
