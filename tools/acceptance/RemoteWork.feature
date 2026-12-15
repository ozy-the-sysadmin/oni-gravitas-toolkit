# RemoteWork (Bionic Booster Pack): the Remote Worker Dock reaches 20 tiles left and right (the game: 12, on its floor
# only), and a Remote Controller can drive a dock on another asteroid, a link kept through save and load. Without the
# feature a dock's jobs end 12 tiles away and a controller lists only the docks of its own asteroid.
#
# Needs a restart to turn on, so these run in the launch started with every option on. Turned off in game, docks see
# the game's reach again and off-world docks leave the controller's list at once, so each scenario has its control run.
# The last two put a dock on another asteroid: one the colony has discovered, or else the nearest, discovered for the
# scenario as a landing would and undiscovered again after.
@option:RemoteWork
Feature: Remote work rework

  Scenario: A Remote Worker Dock reaches a job 16 tiles away
    Given a lab of 24 by 7 cells
    And a finished Remote Worker Dock in the lab
    And a Manual Generator 16 tiles right of the Remote Worker Dock
    When 5 seconds of game time pass
    Then the Remote Worker Dock has the Manual Generator in reach

  Scenario: A Remote Controller offers a dock on another asteroid
    Given a lab
    And a finished Remote Controller in the lab
    And a finished Remote Worker Dock on another asteroid
    When the player opens the details of the Remote Controller
    Then the Remote Controller offers the dock on the other asteroid

  Scenario: A link to a dock on another asteroid is kept through save and load
    Given a lab
    And a finished Remote Controller in the lab
    And a finished Remote Worker Dock on another asteroid
    When the player links the Remote Controller to the dock on the other asteroid
    And the colony is saved and loaded again
    Then the Remote Controller is still linked to the dock on the other asteroid
