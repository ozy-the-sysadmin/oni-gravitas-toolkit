# PipPlantOverlay: an overlay (made at colony load while the option is on) colours each cell by whether a Pip can plant
# a seed there. Turned off in game, the overlay stays in the menu until the next load but marks nothing; without the
# feature at load, there is no such overlay.
@option:PipPlantOverlay
Feature: Pip planting overlay

  Scenario: The overlay marks the cells where a Pip can plant
    Given a lab
    And a block of Dirt in the lab
    When the player opens the Pip Planting Overlay
    Then the overlay marks the cell above the block as plantable
