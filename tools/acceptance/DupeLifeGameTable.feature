# DupeLife, the Game Table: two Duplicants on their break play a board game at it, which shows in their day and in what
# they remember of each other. Without the feature a built table stands unused.
@option:DupeLife
Feature: Dupe Life: the Game Table

  Scenario: Two friends play a board game on their break
    Given a lab
    And a finished Game Table in the lab
    And two Duplicants in the lab
    And the two Duplicants are friends
    When the two Duplicants have a break
    Then the two Duplicants finish a game at the Game Table within 4 minutes
    And both Duplicants played a board game today
    And the two Duplicants remember the board game
