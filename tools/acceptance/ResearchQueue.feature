# ResearchQueue: in the Research screen, a click on a technology while another is being researched queues it after
# everything queued; research moves on to the next queued target by itself; "Cancel all" in the Queue box empties
# the whole queue. Without the feature the click replaces the current research, and there is no Queue box.
# Every scenario puts research back as it found it (no target, nothing researched by the scenario).
@option:ResearchQueue
Feature: Research queue

  Background:
    Given a lab
    And a finished Research Station in the lab
    And the colony is researching "Basic Farming"

  Scenario: A click on research while another runs queues it
    When the player clicks "Power Regulation" in the Research screen
    Then the current research target is "Basic Farming"
    And "Power Regulation" is queued after "Basic Farming"

  Scenario: Queued research starts in order
    When the player clicks "Power Regulation" in the Research screen
    And the colony finishes researching "Basic Farming"
    Then the current research target is "Power Regulation"

  Scenario: Cancel all empties the whole queue
    When the player clicks "Power Regulation" in the Research screen
    And the player presses Cancel all in the Research screen's queue
    Then nothing is being researched or queued

  Scenario: The queue is kept through save and load
    When the player clicks "Power Regulation" in the Research screen
    And the colony is saved and loaded again
    Then the current research target is "Basic Farming"
    And "Power Regulation" is queued after "Basic Farming"
