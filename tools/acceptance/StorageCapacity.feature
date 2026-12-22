# StorageCapacity: storage buildings hold their capacity times the multiplier of their group, new and existing ones,
# and the game's capacity again when the multiplier is back at 1. Without the feature, a Storage Bin holds 20,000 kg
# whatever the multiplier.
@option:StorageCapacity
Feature: Storage capacity

  Background:
    Given a lab
    And the solid storage multiplier is 2

  Scenario: A Storage Bin holds its capacity times the multiplier
    Given sandbox mode is on with Instant Build
    When the player builds a Storage Bin in the lab
    Then the Storage Bin can hold 40000 kg

  Scenario: Back at 1, a Storage Bin holds the game's capacity
    Given a finished Storage Bin in the lab
    When the player sets the solid storage multiplier to 1
    Then the Storage Bin can hold 20000 kg again

  Scenario: The Conveyor Loader has its own multiplier
    Given a finished Conveyor Loader in the lab
    When the player sets the Conveyor Loader multiplier to 3
    Then the Conveyor Loader can hold 3000 kg
