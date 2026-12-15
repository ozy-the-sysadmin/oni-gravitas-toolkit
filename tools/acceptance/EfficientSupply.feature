# EfficientSupply: a Duplicant setting off on a supply errand also picks up more stacks of the same material lying
# near the first one (12 tiles by default). Without the feature the game only gathers stacks a few tiles around the
# first one, so stacks 5 cells apart are carried one per trip.
@option:EfficientSupply
Feature: Fuller supply trips

  Scenario: A supply trip picks up several nearby stacks of the same material
    Given a lab
    And a finished Storage Bin in the lab
    And the Storage Bin is set to store Sandstone
    And 3 stacks of 10 kg of Sandstone lie 5 cells apart across the lab
    And a Duplicant in the lab
    When 1 second of game time passes
    Then the Duplicant carries all the Sandstone to the Storage Bin in one trip within 120 seconds
