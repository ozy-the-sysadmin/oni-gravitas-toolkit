# DrywallHidesPipes: Drywall is drawn in front of the pipes, rails and wires in its cell. Without the feature, Drywall
# is drawn on the back wall layer, behind every pipe and wire. A lab has Drywall behind every inside cell.
@option:DrywallHidesPipes
Feature: Drywall hides pipes

  Scenario: Drywall is drawn in front of the pipe built on it
    Given a lab
    And sandbox mode is on with Instant Build
    When the player builds a Gas Pipe on the lab's Drywall
    Then the lab's Drywall is drawn in front of the Gas Pipe
