# DupeLife, ties: what happens between Duplicants (chats, breaks, meals, games) builds friendships, partnerships and
# rivalries; friends and partners prefer to relax near each other. Without the feature nothing is remembered and a
# Duplicant takes the nearest seat.
@option:DupeLife
Feature: Dupe Life: ties between Duplicants

  Scenario: A break spent together is remembered
    Given a lab
    And two Duplicants in the lab
    And the two Duplicants have never met
    When the two Duplicants have a break
    Then the two Duplicants remember a shared break within 20 seconds

  Scenario: Close friends become best friends
    Given a lab
    And two Duplicants in the lab
    And the two Duplicants are close friends
    When 10 seconds of game time pass
    Then the two Duplicants are best friends

  Scenario: A Duplicant relaxes beside a friend rather than on the nearest chair
    Given a lab of 32 by 6 cells
    And Beach Chairs at 4, 21 and 25 cells along the lab
    And two Duplicants in the lab
    And the two Duplicants are friends
    And the first Duplicant relaxes on the chair at 21
    When the second Duplicant has a break at the start of the lab
    Then the second Duplicant heads for the chair at 25

  Scenario: With ties forming fast, a bond of 43 already makes friends
    Given a lab
    And two Duplicants in the lab
    And ties between Duplicants form at the fast pace
    And the two Duplicants have no tie and a bond of 43
    When 5 seconds of game time pass
    Then the two Duplicants have become friends by their bond

  Scenario: With romantic partners off, a bond strong enough for partners makes best friends
    Given a lab
    And two Duplicants in the lab
    And friends no longer become romantic partners
    And the two Duplicants are friends close enough to become partners
    When 5 seconds of game time pass
    Then the two Duplicants are best friends
