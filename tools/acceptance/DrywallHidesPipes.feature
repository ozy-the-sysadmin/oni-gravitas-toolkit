# DrywallHidesPipes: Drywall is drawn in front of the pipes, rails and wires in its cell. Without the feature, Drywall
# is drawn on the back wall layer, behind every pipe and wire. A lab has Drywall behind every inside cell.
@option:DrywallHidesPipes
Feature: Drywall hides pipes

  Scenario: Drywall is drawn in front of the pipe built on it
    Given a lab
    And sandbox mode is on with Instant Build
    When the player builds a Gas Pipe on the lab's Drywall
    Then the lab's Drywall is drawn in front of the Gas Pipe

  Scenario: Set to hide only pipes and rails, Drywall leaves wires visible
    Given a lab
    And sandbox mode is on with Instant Build
    When the player builds a Gas Pipe on the lab's Drywall
    And the player builds a Wire on the lab's Drywall
    And the player has Drywall hide only pipes and rails
    Then the lab's Drywall is drawn in front of the Gas Pipe
    And the Wire is drawn in front of the lab's Drywall
