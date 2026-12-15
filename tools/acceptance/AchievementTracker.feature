# AchievementTracker: a trophy button under the colony name opens a window with the colony's achievements and how far
# along each one is; an achievement pinned there stays on screen and is saved with the colony. Without the feature
# there is no such button, window or pin.
@option:AchievementTracker
Feature: Achievement tracker

  Scenario: The trophy button opens the colony's achievements with their progress
    When the player clicks the Achievements button under the colony name
    Then the Achievements window lists the colony's achievements with their progress

  Scenario: A pinned achievement is kept through save and load
    When the player pins the first achievement in progress
    And the colony is saved and loaded again
    Then that achievement is still pinned
