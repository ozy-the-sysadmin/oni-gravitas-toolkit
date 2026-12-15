# PerfMonitor: the frame rate as one more entry of the colony meters at the top of the screen; a click on it opens or
# closes the Performance window, whose Colony, Frame and Hitches tabs show what the game measures. Without the feature
# the colony meters have no frame rate and there is no Performance window. That it never changes the colony is checked
# by the runner's before-and-after state check of every scenario.
# For the player: the meter's place at 100 % and 135 % interface scale; the window's looks.
@option:PerfMonitor
Feature: Frame rate meter

  Rule: The colony meters show the frame rate

    Scenario: The frame rate shows in the colony meters
      When 5 seconds of game time pass
      Then the colony meters show the frame rate

  Rule: A click on the meter opens and closes the Performance window

    Scenario: A click on the frame rate meter opens the Performance window
      When the player clicks the frame rate meter
      Then the Performance window is open

    Scenario: A click on the frame rate meter closes the open Performance window
      Given the player has opened the Performance window
      When the player clicks the frame rate meter
      Then the Performance window is closed

  Rule: The window's tabs show readings after a short wait

    Scenario Outline: The <tab> tab shows readings
      When the player opens the <tab> tab of the Performance window from the frame rate meter
      Then the Performance window's <tab> tab shows readings within <seconds> seconds

      Examples:
        | tab     | seconds |
        | Colony  | 30      |
        | Frame   | 60      |
        | Hitches | 120     |
