# BottlerAutoDrop: a Canister Filler or Bottle Filler with Auto-Drop on drops each full canister or bottle on the floor
# and starts the next one. Without the feature a full container stays in the filler until a Duplicant collects it, and
# the filler has no Auto-Drop button.
@option:BottlerAutoDrop
Feature: Bottler auto-drop

  Background:
    Given a lab
    And a finished Canister Filler in the lab

  Scenario: With Auto-Drop on, a filler drops its full canister
    When the player presses "Enable Auto-Drop" on the Canister Filler
    And the Canister Filler is filled with Oxygen
    Then the Canister Filler drops its full canister within 30 seconds

  Scenario: Auto-Drop is kept through save and load
    When the player presses "Enable Auto-Drop" on the Canister Filler
    And the colony is saved and loaded again
    Then the Canister Filler offers "Disable Auto-Drop"
