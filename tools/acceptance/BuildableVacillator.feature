# BuildableVacillator: adds the Neural Vacillator to the Operations menu (the build menu's "Stations" group, next to
# the Skill Scrubber). It is built empty; a delivered Vacillator Recharge charges it, and a use gives the Duplicant one
# of four traits. Without the feature, Neural Vacillators exist only as ruins found on the map, never in the build
# menu. Turned off in game, it leaves the build menu; built ones keep working.
@option:BuildableVacillator
Feature: Buildable Neural Vacillator

  Scenario: The Neural Vacillator is in the Operations menu
    When the player opens the Operations build menu
    Then the Operations build menu offers the Neural Vacillator

  Scenario: A Neural Vacillator gets built, empty
    Given a lab
    And sandbox mode is on with Instant Build
    When the player builds a Neural Vacillator from the Operations build menu
    Then the Neural Vacillator waits for a Vacillator Recharge

  # Built ones keep working with the option off, as the option promises.
  @no-control
  Scenario: A charged Neural Vacillator gives a Duplicant a trait
    Given a lab
    And a finished Neural Vacillator in the lab
    And the Neural Vacillator is charged
    And a Duplicant in the lab
    And the Duplicant has none of the Neural Vacillator's traits
    When the Duplicant uses the Neural Vacillator within 3 minutes
    Then the Duplicant has one of the Neural Vacillator's traits

  Scenario: A built Neural Vacillator is kept through save and load
    Given a lab
    And a finished Neural Vacillator in the lab
    When the colony is saved and loaded again
    Then the Neural Vacillator is still there
    And the Operations build menu offers the Neural Vacillator
