# ClassicMagma: magma is drawn as it was before U59, a smooth glowing liquid shaded from orange at its surface to red,
# instead of the cracked-crust texture. The game takes the look from the element table it sends to the simulation when a
# colony loads, so the change shows from the next load. Without the feature, the magma is drawn with its crust pattern.
@option:ClassicMagma
Feature: Classic magma

  Scenario: Magma is drawn smooth once the colony is loaded
    Given a lab
    And a pool of magma 4 cells deep in the lab
    When the colony is saved and loaded again
    And the player looks at the lab
    Then the magma is drawn glowing orange or red
    And the magma is drawn smooth: its cells along a row differ in brightness by under 2 on average
