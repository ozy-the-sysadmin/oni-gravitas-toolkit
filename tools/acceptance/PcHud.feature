# PcHud: a new colony interface for mouse and keyboard (the PC interface): time and alerts top left, screens and the
# asteroid's column top right, the build search with its categories, the overlays and the tools along the bottom, a
# card for the building in hand. The game's own pieces are shrunk while it is up. Without the feature the game's HUD
# stays and there is no build search on screen: a building is picked from the build menu's categories.
# Sandbox's Instant Build makes every building offered and placeable: the colony's research does not decide the result.
# For the player: the panels' looks in every theme, at 100 % and 135 % and 1280x800; the mouse wheel over the panels;
# the hotkey caps; the time panel, alerts, the asteroid's column and the building card.
@option:PcHud
Feature: PC interface

  Scenario: Searching the build bar and pressing Enter puts the building in hand
    Given sandbox mode is on with Instant Build
    When the player searches the PC interface's build bar for "Flower Pot" and presses Enter
    Then the Flower Pot is in hand

  Scenario: The alerts list keeps to the number of rows asked for, and a click lists the rest
    Given the PC interface lists 4 alerts
    And 8 different alerts are raised in the colony
    Then the PC interface's alerts list shows 4 rows
    When the player clicks the number of further alerts under the PC interface's list
    Then the PC interface's alerts list shows more than 7 rows
    When the player clicks the number of further alerts under the PC interface's list
    Then the PC interface's alerts list shows 4 rows

  Scenario: The panels can be solid or see-through
    Given 2 different alerts are raised in the colony
    When the player sets the PC interface's panels to Solid
    Then the PC interface's alerts panel is solid
    When the player sets the PC interface's panels to SeeThrough
    Then the PC interface's alerts panel is see-through
