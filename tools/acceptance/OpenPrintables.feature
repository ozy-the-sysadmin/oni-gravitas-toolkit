# OpenPrintables: a click on the "New Printables are available" alert opens the Printables window. Without the feature
# the click only moves the camera to the Printing Pod.
@option:OpenPrintables
Feature: Open the Printables from their alert

  Scenario: A click on the alert opens the Printables window
    Given the Printing Pod has Printables waiting
    When the player clicks the alert about new Printables
    Then the Printables window is open
