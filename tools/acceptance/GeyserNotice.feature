# GeyserNotice: a notice each time a revealed geyser, vent or volcano comes out of dormancy. Without the feature nothing
# tells the player.
@option:GeyserNotice
Feature: Geyser notice

  Scenario: A geyser that wakes up is announced, and a click on the notice goes to it
    Given a lab
    And a steam geyser in the lab
    And the geyser is dormant for 5 more seconds
    When 15 seconds of game time pass
    Then a notice says the geyser is active again
    When the player clicks the notice about the geyser
    Then the camera is on the geyser
