# DupeLife, the Social need (sub-option DupeLifeSocialNeed): time spent with others (breaks, meals, chats) fills it,
# each cycle's end drains it, and a Duplicant whose need ends three cycles in a row low is lonely (a bad day in its
# record, a "Lonely" count in the Colony life screen). It never touches morale. Without the feature there is no Social
# need: nothing fills, drains or makes a Duplicant lonely.
@option:DupeLife
Feature: Dupe Life: the Social need

  Scenario: A break spent together fills the Social need
    Given a lab
    And two Duplicants in the lab
    And the two Duplicants' Social need is at 20
    When the two Duplicants have a break
    Then the two Duplicants' Social need rises within 60 seconds

  Scenario: The Social need drains when the cycle ends
    Given a lab
    And a Duplicant in the lab
    And the Duplicant's Social need is at 80
    And the cycle is about to end
    When 30 seconds of game time pass
    Then the Duplicant's Social need has drained by a cycle's worth

  Scenario: A third cycle ending with the Social need low makes a Duplicant lonely
    Given a lab
    And a Duplicant in the lab
    And the Duplicant's Social need has been low for two cycles
    And the cycle is about to end
    When 30 seconds of game time pass
    Then the Duplicant is lonely

  Scenario: The Social need drains by the amount set
    Given a lab
    And a Duplicant in the lab
    And the Social need loses 70 points per cycle
    And the Duplicant's Social need is at 80
    And the cycle is about to end
    When 30 seconds of game time pass
    Then the Duplicant's Social need has drained by a cycle's worth
