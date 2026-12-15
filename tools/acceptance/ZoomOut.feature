# ZoomOut: the camera zooms out past the game's own limit (20), up to the "Zoom out limit" setting (100 by default).
# Without the feature, zooming out stops at 20.
@option:ZoomOut
Feature: Zoom out further

  Scenario: The camera zooms out past the game's limit
    When the player zooms the camera all the way out
    Then the camera is zoomed out past the game's limit of 20
