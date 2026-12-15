# DupeLife, grief and memorials (sub-option DupeLifeColonyLife, memorials with parties on): when a Duplicant dies, its
# friends and partner grieve (a lost friend in their day, a line in the Colony life log), and with the Memorials order
# on a memorial at the grave is planned for them. Without the feature a death leaves no grief and plans nothing.
@option:DupeLife
Feature: Dupe Life: grief and memorials

  Scenario: A Duplicant grieves when a friend dies
    Given a lab
    And two Duplicants in the lab
    And the two Duplicants are friends
    When the first Duplicant dies
    Then the second Duplicant grieves for the first within 60 seconds

  Scenario: A memorial is planned for a Duplicant who dies
    Given a lab
    And two Duplicants in the lab
    And the two Duplicants are friends
    And the colony holds memorials for friends
    When the first Duplicant dies
    Then a memorial for the first Duplicant is planned with the second Duplicant invited within 60 seconds
