# RoomSeriesColours: in the room overlay, a room and its upgrades (Mess Hall, Great Hall, Banquet Hall) keep the game's
# colour, and every other room type gets its own shade of its category's colour, on the cells and in the legend.
# Without the feature the overlay colours rooms by category only: a Stable looks like a Greenhouse.
@option:RoomSeriesColours
Feature: Room colours by series

  Scenario: A Stable has its own colour in the room overlay, apart from a Greenhouse
    Given a lab
    And a finished Grooming Station in the lab
    And the lab has become a "Stable"
    When the player opens the room overlay
    Then the room overlay colours the lab as its legend's "Stable", unlike a "Greenhouse"
