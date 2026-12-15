# HolidayDecorations: adds Christmas decorations, offered from 1 December to 6 January on the player's clock, or all
# year with the "Christmas all year" setting. The Holiday Tree (Furniture menu, after the Floor Lamp) lights like a
# Lamp (FloorLamp) when powered. Without the feature, the game has no Holiday Tree. Turned off in game, nothing new is
# offered; built trees stay.
@option:HolidayDecorations
Feature: Holiday decorations

  Scenario: With Christmas all year, the Holiday Tree is offered any day
    Given the "Christmas all year" setting is on
    When the player opens the Furniture build menu
    Then the Furniture build menu offers the Holiday Tree

  Scenario: The Holiday Tree lights like a Lamp
    Given the "Christmas all year" setting is on
    And a lab
    And sandbox mode is on with Instant Build
    When the player builds a Holiday Tree from the Furniture build menu
    Then the Holiday Tree lights like a Lamp

  Scenario: A built Holiday Tree is kept through save and load
    Given the "Christmas all year" setting is on
    And a lab
    And a finished Holiday Tree in the lab
    When the colony is saved and loaded again
    Then the Holiday Tree is still there
    And the Furniture build menu offers the Holiday Tree
