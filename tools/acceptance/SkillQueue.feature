# SkillQueue: in the Skills screen, a click on a skill the Duplicant cannot learn yet queues it with its missing
# prerequisites; queued skills are learned as skill points come, and with "wait for morale" only when morale allows.
# Without the feature such a click does nothing and a new skill point stays unspent.
@option:SkillQueue
Feature: Skill queue

  Background:
    Given a lab
    And a Duplicant in the lab
    And no trait keeps the Duplicant from learning "Superhard Digging"

  Scenario: A skill not learnable yet can be queued
    When the player clicks "Superhard Digging" in the Duplicant's Skills screen
    Then the Duplicant's skill queue is "Hard Digging, Superhard Digging"
    And the Duplicant has not learned "Hard Digging"

  Scenario: A queued skill is learned once a skill point allows
    Given the Duplicant's morale is high
    When the player clicks "Hard Digging" in the Duplicant's Skills screen
    And the Duplicant earns a skill point
    Then the Duplicant has learned "Hard Digging"

  Scenario: With "wait for morale", a queued skill waits for enough morale
    Given the Duplicant's morale is low
    And the skill queue waits for morale
    When the player clicks "Hard Digging" in the Duplicant's Skills screen
    And the Duplicant earns a skill point
    Then the Duplicant's skill queue is "Hard Digging"
    And the Duplicant has not learned "Hard Digging"

  Scenario: With spare morale to keep, a queued skill waits until the setting allows it
    Given the Duplicant's morale is 5 above its need
    And the skill queue waits for morale
    And the skill queue keeps 10 spare morale
    When the player clicks "Hard Digging" in the Duplicant's Skills screen
    And the Duplicant earns a skill point
    Then the Duplicant's skill queue is "Hard Digging"
    And the Duplicant has not learned "Hard Digging"
    When the player sets the skill queue to keep 0 spare morale
    Then the Duplicant has learned "Hard Digging"

  Scenario: The queue is kept through save and load
    When the player clicks "Superhard Digging" in the Duplicant's Skills screen
    And the colony is saved and loaded again
    Then the Duplicant's skill queue is "Hard Digging, Superhard Digging"
