# DispenserDropGuard: an Automatic Dispenser with Protect Drops on lets only storage of a higher priority than its own
# collect what it drops, so Duplicants stop carrying the items straight back. Without the feature any storage that
# accepts the items has them collected again, and the dispenser has no Protect Drops button.
@option:DispenserDropGuard
Feature: Dispenser drop guard

  Background:
    Given a lab
    And a finished Automatic Dispenser in the lab

  Scenario: With Protect Drops on, storage of the same priority leaves the drops alone
    Given a finished Storage Bin in the lab
    And the Storage Bin is set to store Sandstone
    And 20 kg of Sandstone lie where the Automatic Dispenser drops
    And a Duplicant in the lab
    When the player presses "Protect Drops" on the Automatic Dispenser
    Then nobody stores the Sandstone for 60 seconds

  Scenario: Protect Drops is kept through save and load
    When the player presses "Protect Drops" on the Automatic Dispenser
    And the colony is saved and loaded again
    Then the Automatic Dispenser offers "Unprotect Drops"
