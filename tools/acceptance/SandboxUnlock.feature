# SandboxUnlock: on a colony with sandbox unlocked, the sandbox button in the game options stays usable and locks
# sandbox again. Without the feature, the button is greyed out once sandbox is unlocked: sandbox stays unlocked for good.
@option:SandboxUnlock
Feature: Sandbox can be locked again

  Scenario: The sandbox button turns sandbox off again
    Given sandbox is unlocked for the colony
    When the player presses the sandbox button in the game options
    Then sandbox is locked again for the colony
