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

  Scenario: An achievement that can no longer be earned is announced
    Given the achievement tracker announces EarnedAndLost
    When the game finds that an achievement can no longer be earned
    Then an achievement announcement drops from the top of the screen

  # Without the feature nothing is announced either: no control run.
  @no-control
  Scenario: Announcing earned achievements only leaves out the lost ones
    Given the achievement tracker announces EarnedOnly
    When the game finds that an achievement can no longer be earned
    Then no achievement announcement appears

  # Base game (no Spaced Out, no content pack): the window works on the base game's achievements, and those of the
  # packs installed but not in this colony read as needing their pack.
  @base-game
  Scenario: Base game: the trophy button opens the colony's achievements with their progress
    When the player clicks the Achievements button under the colony name
    Then the Achievements window lists the colony's achievements with their progress

  @base-game
  Scenario: Base game: the achievements of a pack the colony lacks read as needing that pack
    When the player opens the Achievements window's Not available tab
    Then the Achievements window shows the achievements of a content pack this colony lacks as needing that pack
