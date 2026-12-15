# GermsAbsorbed: each Duplicant absorbs the germs it breathes, shown on its status; past its threshold it wakes up sick;
# absorbed germs clear a little every second; the amounts are saved with the colony. Without the feature, the game's
# hidden contraction roll decides who falls sick, nothing is absorbed, shown, cleared or saved.
@option:GermsAbsorbed
Feature: Germs absorbed

  Background:
    Given a lab
    And a Duplicant in the lab

  Scenario: A Duplicant breathing Slimelung absorbs it, shown on its status
    Given the Duplicant has an ordinary immune system
    And the lab's air is Polluted Oxygen with Slimelung germs
    When 20 seconds of game time pass
    Then the Duplicant's status shows absorbed Slimelung

  Scenario: Past its threshold, a Duplicant wakes up sick
    Given the Duplicant has absorbed Slimelung to 120 % of its threshold
    And the Duplicant is a little tired
    When the Duplicant sleeps and wakes up again
    Then the Duplicant is sick from Slimelung

  Scenario: Absorbed germs clear over time
    Given the Duplicant has absorbed Slimelung to 50 % of its threshold
    When 60 seconds of game time pass
    Then the Duplicant's absorbed Slimelung has gone down

  Scenario: Absorbed germs are kept through save and load
    Given the Duplicant has absorbed Slimelung to 60 % of its threshold
    When the colony is saved and loaded again
    Then the Duplicant still has absorbed Slimelung to 60 % of its threshold

  # Base game: no radiation, so the radiation harm the feature adds in Spaced Out is left out; Slimelung is absorbed,
  # shown and makes a Duplicant sick as in Spaced Out.
  @base-game
  Scenario: Base game: a Duplicant breathing Slimelung absorbs it, shown on its status
    Given the Duplicant has an ordinary immune system
    And the lab's air is Polluted Oxygen with Slimelung germs
    When 20 seconds of game time pass
    Then the Duplicant's status shows absorbed Slimelung

  @base-game
  Scenario: Base game: past its threshold, a Duplicant wakes up sick
    Given the Duplicant has absorbed Slimelung to 120 % of its threshold
    And the Duplicant is a little tired
    When the Duplicant sleeps and wakes up again
    Then the Duplicant is sick from Slimelung
