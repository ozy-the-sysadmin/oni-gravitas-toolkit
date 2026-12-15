# FallingSand: when a Duplicant digs out a cell and the loose solid resting on it falls, the material is marked for
# digging where it lands. The game itself keeps a dig order whose cell the falling material lands in (Diggable waits
# for unstable cells above it), so the scenario digs a block with an empty cell under it: the Sand falls past the dug
# cell and lands one cell lower, where the game leaves it as a new solid cell without a dig order.
@option:FallingSand
Feature: Dig falling sand again

  Scenario: Sand that falls past a dug cell is marked for digging where it lands
    Given a lab
    And a block of Sandstone one cell above the lab floor
    And a block of Sand on top of the block
    And a Duplicant in the lab
    When the player digs the block
    Then the Sand that falls is marked for digging where it lands within 120 seconds
