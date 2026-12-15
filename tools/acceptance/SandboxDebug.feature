# SandboxDebug: a DEBUG button beside the game's SANDBOX button, shown while the colony has sandbox unlocked, turns the
# game's debug mode (the developer keys) on and off. Without the feature there is no such button; debug mode needs a
# file in the game's folder.
@option:SandboxDebug
Feature: Debug button in sandbox

  Scenario: The DEBUG button turns debug mode on
    Given the colony has sandbox unlocked
    And debug mode is off
    When the player clicks the DEBUG button beside SANDBOX
    Then debug mode is on
