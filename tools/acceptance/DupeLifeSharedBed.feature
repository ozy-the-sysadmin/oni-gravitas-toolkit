# DupeLife, the shared Comfy Bed and the partner bedroom: a Comfy Bed has a second sleeper spot for its owner's partner,
# and a room with two partners' Comfy Beds is a Private Bedroom. Without the feature a Comfy Bed sleeps one, and two
# Comfy Beds make a Luxury Barracks.
@option:DupeLife
Feature: Dupe Life: the shared Comfy Bed

  Scenario: Partners share a Comfy Bed
    Given a lab of 10 by 7 cells
    And a finished Comfy Bed in the lab
    And two Duplicants in the lab
    And the two Duplicants are partners
    When the player gives the Comfy Bed to the first Duplicant
    And the player gives the Comfy Bed's second sleeper spot to the second Duplicant
    And the two Duplicants go to bed
    Then both Duplicants sleep in the Comfy Bed within 4 minutes
    And both Duplicants slept near their partner today

  Scenario: Only the owner's partner may take the second sleeper spot
    Given a lab of 10 by 7 cells
    And a finished Comfy Bed in the lab
    And two Duplicants in the lab
    And the two Duplicants are friends
    When the player gives the Comfy Bed to the first Duplicant
    Then the Comfy Bed has a second sleeper spot
    And the second Duplicant may not take the Comfy Bed's second sleeper spot

  Scenario: Two partners' Comfy Beds make a Private Bedroom
    Given a lab of 12 by 7 cells
    And two finished Comfy Beds in the lab
    And the lab is decorated
    And two Duplicants in the lab
    And the two Duplicants are partners
    When the player gives the first Comfy Bed to the first Duplicant
    And the player gives the second Comfy Bed to the second Duplicant
    Then the lab is a Private Bedroom within 10 seconds
