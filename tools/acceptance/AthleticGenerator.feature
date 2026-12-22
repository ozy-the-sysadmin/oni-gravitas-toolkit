# AthleticGenerator: a Duplicant running a Manual Generator raises its output by 1.25 % per point of Athletics, up to
# the cap (25 % by default). Without the feature, the generator makes 400 W whoever runs it.
@option:AthleticGenerator
Feature: Athletic Manual Generator

  Background:
    Given a lab
    And a finished Manual Generator in the lab
    And a finished Battery in the lab
    And the Manual Generator is wired to the Battery
    And the Athletics bonus of a Manual Generator is capped at 25 %
    And a Duplicant in the lab

  Scenario: A more athletic runner makes more power
    Given the Duplicant has 8 Athletics
    When the Duplicant starts running the Manual Generator
    Then the Manual Generator makes 440 W

  Scenario: The gain stops at the cap
    Given the Duplicant has 30 Athletics
    When the Duplicant starts running the Manual Generator
    Then the Manual Generator makes 500 W

  Scenario: The gain per point follows its setting
    Given each point of Athletics is set to add 2.5 % to a Manual Generator
    And the Duplicant has 8 Athletics
    When the Duplicant starts running the Manual Generator
    Then the Manual Generator makes 480 W
