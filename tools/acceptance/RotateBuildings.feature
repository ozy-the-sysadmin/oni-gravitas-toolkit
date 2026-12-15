# RotateBuildings: buildings the game keeps one way can be mirrored (one-cell ones turned) with the rotate key. Without
# the feature the rotate key does nothing for them. Turned off in game, the build tool places them unturned again;
# built ones keep their side.
# For the player: the looks of mirrored buildings.
@option:RotateBuildings
Feature: Rotate buildings

  Scenario: A Storage Bin can be built mirrored
    Given a lab
    And sandbox mode is on with Instant Build
    When the player places a Storage Bin on the lab floor, rotated 1 time
    Then the Storage Bin stands mirrored
