# RadPills: where the player chooses "when needed", a Duplicant takes a Basic Rad Pill only from 50 absorbed rads (50 % of
# the 100 that make them sick). Without the feature a permitted pill is taken as soon as the last one wears off, and the
# checkbox knows only yes and no.
@option:RadPills
Feature: Rad pills when needed

  Background:
    Given a lab
    And a Duplicant in the lab
    And the Duplicant may take Basic Rad Pills

  Scenario: Chosen in the game's Consumables table, the pill waits for the rads
    When the player clicks the Duplicant's Basic Rad Pill checkbox in the game's Consumables table
    Then the checkbox shows "when needed"
    When a Basic Rad Pill is laid beside the Duplicant
    And 60 seconds of game time pass
    Then the Duplicant has not taken the Basic Rad Pill
    When the Duplicant has absorbed 60 rads
    Then the Duplicant takes the Basic Rad Pill within 120 seconds

  @option:PcHud
  Scenario: Chosen in the PC interface for everyone, the pill waits for the rads
    When the player chooses "When needed" for the Basic Rad Pill in the PC interface
    And a Basic Rad Pill is laid beside the Duplicant
    And 60 seconds of game time pass
    Then the Duplicant has not taken the Basic Rad Pill
    When the Duplicant has absorbed 60 rads
    Then the Duplicant takes the Basic Rad Pill within 120 seconds
