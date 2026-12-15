# RealTimeClock: the computer's time at the end of the colony meters at the top of the screen, after the frame rate.
# Without the feature the meters end with the game's own entries (or the frame rate).
# For the player: the looks of the clock and its hands.
@option:RealTimeClock
Feature: Real-time clock

  Scenario: The computer's time shows at the end of the colony meters
    Then the colony meters end with the computer's time
