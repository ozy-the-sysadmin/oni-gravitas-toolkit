# Darkness: the world is drawn darker where little light falls (a black veil over each cell, the less light the darker,
# at the "Darkness strength" setting, 70 % by default), and each Duplicant carries a small light seen only by the player.
# Nothing in the game changes: only the frame. The scenarios read the drawn frame over the lab's cells, using the light
# the game itself gives each cell (the Light overlay's lux). Without the feature, lit and unlit parts of a room are drawn
# alike and a Duplicant brightens nothing around it.
@option:Darkness
Feature: Darkness

  Scenario: The unlit end of a room is drawn darker than the lamp's end
    Given a lab of 20 by 7 cells
    And a finished Lamp in the lab
    And the Lamp has power
    When the player looks at the lab
    Then the lab's unlit cells are drawn at most 60 % as bright as its lit cells

  Scenario: A Duplicant's own light shows the way in the dark
    Given a lab of 20 by 7 cells
    And a Duplicant in the lab
    When the player looks at the lab
    Then the cells near the Duplicant are drawn at least 30 % brighter than the far end of the lab

  Scenario: A lamp clears less of the darkness when full brightness needs more light
    Given a lab of 20 by 7 cells
    And a finished Lamp in the lab
    And the Lamp has power
    When the player looks at the lab
    And the player raises the light for full brightness to 2000 lux and looks again
    Then the lab's lit cells are drawn at least 5 % darker than before
