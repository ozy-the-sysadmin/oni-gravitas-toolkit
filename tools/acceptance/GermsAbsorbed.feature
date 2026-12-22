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

  Scenario: With half the germs needed, a Duplicant below its usual threshold wakes up sick
    Given the Duplicant has absorbed Slimelung to 70 % of its threshold
    And the Duplicant is a little tired
    When the player sets the germs needed to fall sick to 50 %
    And the Duplicant sleeps and wakes up again
    Then the Duplicant is sick from Slimelung

  Scenario: Where untreated illness cannot kill, a Duplicant lives on at the last stage
    Given illnesses run as at the Virulent Germs level
    And untreated illness cannot kill
    And the Duplicant is ill from Slimelung it has absorbed to 250 % of its threshold
    And the Slimelung illness has gone 2.99 cycles untreated
    When 20 seconds of game time pass
    Then the Duplicant lives on with the illness stage "Choking"

  Scenario: With 5 cycles before death, an illness untreated for 3 leaves 2
    Given illnesses run as at the Virulent Germs level
    And an untreated illness kills after 5 cycles
    And the Duplicant is ill from Slimelung it has absorbed to 250 % of its threshold
    And the Slimelung illness has gone 2.99 cycles untreated
    When 20 seconds of game time pass
    Then the Duplicant has about 2 cycles left before Slimelung kills it

  Scenario: Fewer cycles before death leave a dying Duplicant one cycle
    Given illnesses run as at the Virulent Germs level
    And an untreated illness kills after 10 cycles
    And the Duplicant is ill from Slimelung it has absorbed to 250 % of its threshold
    And the Slimelung illness has gone 5 cycles untreated
    When 3 seconds of game time pass
    And the player lowers the cycles untreated before death to 3
    And 20 seconds of game time pass
    Then the Duplicant has about 1 cycle left before Slimelung kills it

  Scenario: An illness that got worse leaves an after-effect once cured
    Given illnesses run as at the Virulent Germs level
    And the Duplicant is ill from Slimelung it has absorbed to 160 % of its threshold
    When 3 seconds of game time pass
    And the Duplicant recovers from Slimelung
    Then the recovered Duplicant has the after-effect "Scarred Lungs"

  # The control run has no after-effects either.
  @no-control
  Scenario: With after-effects off, the same illness leaves none
    Given illnesses run as at the Virulent Germs level
    And illnesses leave no after-effects
    And the Duplicant is ill from Slimelung it has absorbed to 160 % of its threshold
    When 3 seconds of game time pass
    And the Duplicant recovers from Slimelung
    Then the recovered Duplicant has no after-effect "Scarred Lungs"

  Scenario: Turned off, Internal Contamination leaves the Duplicant
    Given illnesses run as at the Virulent Germs level
    And the Duplicant has absorbed RadiationSickness to 150 % of its threshold
    When 3 seconds of game time pass
    Then the Duplicant's status shows Internal Contamination
    When the player turns Internal Contamination off
    Then the Duplicant's status no longer shows Internal Contamination within 5 seconds

  Scenario: With serious alerts only, the alert of a second stage goes
    Given illnesses run as at the Virulent Germs level
    And the Duplicant is ill from Slimelung it has absorbed to 160 % of its threshold
    When 3 seconds of game time pass
    Then an alert names the illness stage "Clogged Lungs"
    When the player asks for the alerts of serious illnesses only
    Then no alert names the illness stage "Clogged Lungs" within 5 seconds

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
