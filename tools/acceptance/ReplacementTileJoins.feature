# ReplacementTileJoins: a tile ordered over another tile (a Tile over a Mesh Tile) is drawn, while it waits to be
# built, joined to the tiles of its own kind beside it, as a tile planned on an empty cell is. Without the feature the
# game joins it only to other replacement orders, so it stands as a lone framed block in the middle of its row.
@option:ReplacementTileJoins
Feature: Tiles built over tiles join their row

  Scenario: A Tile ordered over a Mesh Tile joins the Tiles beside it
    Given a lab
    And a finished Mesh Tile with a finished Tile on each side
    When the player orders a Tile over the Mesh Tile
    Then the Tile under construction joins the Tile on each side
    And the Tile on each side joins the Tile under construction
    When the player cancels the Tile under construction
    Then the Tile on each side is framed again
