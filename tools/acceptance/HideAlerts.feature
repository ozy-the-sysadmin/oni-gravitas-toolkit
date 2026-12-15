# HideAlerts: pointing at an alert in the alert list shows a crossed eye that hides that kind of alert for good (until
# shown again from the "hidden" line). Without the feature, the list has no such button and the alert stays.
@option:HideAlerts
Feature: Hide alerts

  Scenario: A hidden kind of alert no longer shows
    Given a lab
    And a finished Manual Generator in the lab
    And the Manual Generator is broken and raises its alert
    When the player hides that kind of alert for good
    Then that kind of alert is no longer in the alert list
