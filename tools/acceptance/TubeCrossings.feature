# TubeCrossings: a Transit Tube and a one-cell ladder can share a cell, built in either order. Without the feature the
# ladder's cell refuses the tube, and a tube dragged across a ladder leaves that cell out.
@option:TubeCrossings
Feature: Transit tubes cross ladders

  Scenario: A Transit Tube can be built across a Ladder
    Given a lab
    And a finished Ladder in the middle of the lab
    When the player drags a Transit Tube across the Ladder
    Then a Transit Tube runs through the Ladder
