# QuietSkillPoints: once the player has opened a Duplicant's skill tree, the notices about that Duplicant's free skill
# points stop (the Printing Pod's status, the alert on the Skills button, the PC interface's badge on Skills) until the
# Duplicant has more of them. Without the feature they stay until every point is spent.
@option:QuietSkillPoints
Feature: Quiet skill points

  Background:
    Given a lab
    And a Duplicant in the lab
    And no Duplicant has a free skill point

  Scenario: Opening the skill tree silences the notices until another point is earned
    When the Duplicant earns a skill point
    Then the Duplicant's free skill points are announced
    When the player looks at the Duplicant's skill tree and closes it
    Then the Duplicant's free skill points are not announced
    When the Duplicant earns a skill point
    Then the Duplicant's free skill points are announced

  Scenario: A point earned after spending one of the points seen is announced
    Given no trait keeps the Duplicant from learning "Hard Digging"
    When the Duplicant earns a skill point
    And the Duplicant earns a skill point
    And the player clicks "Hard Digging" in the Duplicant's Skills screen
    And the player looks at the Duplicant's skill tree and closes it
    Then the Duplicant's free skill points are not announced
    When the Duplicant earns a skill point
    Then the Duplicant's free skill points are announced

  Scenario: The notices stay silent through save and load
    When the Duplicant earns a skill point
    And the player looks at the Duplicant's skill tree and closes it
    And the colony is saved and loaded again
    Then the Duplicant's free skill points are not announced

  Scenario: The PC interface's badge on Skills follows
    Given the PC interface is up
    When the Duplicant earns a skill point
    Then the PC interface's Skills badge is shown
    When the player looks at the Duplicant's skill tree and closes it
    Then the PC interface's Skills badge is not shown
    When the Duplicant earns a skill point
    Then the PC interface's Skills badge is shown
