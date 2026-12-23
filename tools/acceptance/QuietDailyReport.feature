# QuietDailyReport: the game no longer announces every cycle that the daily report is ready. Without the feature, the
# notice comes each night. The report itself is still made.
@option:QuietDailyReport
Feature: Quiet daily report

  Scenario: A night passes without the report announcing itself
    Given the player watches for the daily report's notice
    When 1 cycle passes
    Then a new daily report was made
    And the daily report's notice did not come
