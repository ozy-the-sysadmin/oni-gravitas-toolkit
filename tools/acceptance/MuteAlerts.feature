# MuteAlerts: a building that shows an alert has a "Mute Alerts" button; it mutes the alerts (notifications, which
# carry the alert sound, status icons and damage bar) of every building of that type. Without the feature there is no
# such button and the broken building's alert stays on screen.
@option:MuteAlerts
Feature: Mute alerts by building type

  Scenario: An alert of a muted building type is taken off the screen
    Given a lab
    And a finished Manual Generator in the lab
    And the Manual Generator is broken and raises its alert
    When the player mutes the alerts of the Manual Generator
    Then the alert of the Manual Generator is no longer shown
