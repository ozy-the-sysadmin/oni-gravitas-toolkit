# UnifiedRates: every rate the game writes per second also shows per cycle ("1 kg/s (600 kg/cycle)"), and the other way
# round. Without the feature, a rate shows per second only.
@option:UnifiedRates
Feature: Rates per second and per cycle

  Scenario: A rate shows per second and per cycle
    Given a lab
    And a finished Electrolyzer in the lab
    When the player opens the details of the Electrolyzer
    Then the Electrolyzer's details give its rates per second and per cycle
