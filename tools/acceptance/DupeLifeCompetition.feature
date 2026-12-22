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

  # The roll of 50 is above a rival pair's usual chance (30) and below its chance at Frequent (60).
  Scenario: With frequent arguments, rivals argue on a roll that usually keeps the peace
    Given a lab
    And a finished Water Cooler in the lab
    And the Water Cooler is full
    And two Duplicants in the lab
    And the two Duplicants are rivals
    And arguments and rivals are set to Frequent
    And every argument roll comes up at 50 of 100
    When the two Duplicants have a break
    Then the two Duplicants argue within 3 minutes

  Scenario: No rivals form while arguments and rivals are set to None
    Given a lab
    And two Duplicants in the lab
    And arguments and rivals are set to None
    And the two Duplicants have no tie and a bond of -60
    When 5 seconds of game time pass
    Then the two Duplicants still have no tie
    When the player sets arguments and rivals to Normal
    And 5 seconds of game time pass
    Then the two Duplicants have become rivals by their bond
