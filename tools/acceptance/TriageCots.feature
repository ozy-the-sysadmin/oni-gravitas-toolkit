# TriageCots: a Triage Cot's Severity Requirement (70 % unless changed) sends hurt Duplicants there by themselves, and
# anyone else who is hurt can be given the cot by hand, until full health. Without the feature nobody goes by themselves
# over 33 % health, and nobody over the requirement can be chosen.
@option:TriageCots
Feature: Triage Cots

  Background:
    Given a lab
    And a Duplicant in the lab
    And a finished Triage Cot in the lab

  Scenario: A Duplicant under the requirement goes to the cot by themselves
    When the Duplicant is down to 50% health
    Then the Duplicant lies in the Triage Cot within 60 seconds

  Scenario: One over it can be chosen in the game's side screen
    When the Duplicant is down to 80% health
    And the player gives the Triage Cot to the Duplicant in the game's side screen
    Then the Duplicant lies in the Triage Cot within 60 seconds

  @option:PcHud
  Scenario: One over it can be chosen on the PC interface's card
    When the Duplicant is down to 80% health
    And the player gives the Triage Cot to the Duplicant on the PC interface's card
    Then the Duplicant lies in the Triage Cot within 60 seconds

  Scenario: The one chosen stays until full health
    When the Duplicant is down to 80% health
    And the player gives the Triage Cot to the Duplicant in the game's side screen
    Then the Duplicant lies in the Triage Cot within 60 seconds
    When the Duplicant is back to full health
    Then the Triage Cot is free within 30 seconds
