# SafeRowDeconstruct: a row of tiles or ladders held at one end only (a ledge out over a drop) is taken apart from its
# far end back towards the held end, so the Duplicant keeps its way back. Without the feature a Duplicant takes the
# nearest piece first: from the ledge it removes the first pieces and cannot reach the rest.
# For the player: two Duplicants working on one row.
@option:SafeRowDeconstruct
Feature: Deconstruct rows from the far end

  Scenario: A row of tiles held at one end is taken down from its far end
    Given a lab of 16 by 9 cells
    And a row of 8 Tiles reaching out from a ledge over a drop
    And a Duplicant standing on the ledge
    When the player marks the row of Tiles for deconstruction
    Then the Tiles are taken down from the far end within 3 minutes
