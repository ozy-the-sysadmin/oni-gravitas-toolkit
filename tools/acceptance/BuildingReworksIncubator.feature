# BuildingReworks, Incubator: with power and no lullaby, an egg inside incubates at twice its normal speed; a lullaby
# replaces that with its own five times, and lasts 3 cycles while the egg stays inside, 1 at most once it is taken out;
# a hatched critter waiting inside costs no power. Without the rework an egg without a lullaby incubates at its normal
# speed and a lullaby lasts 1 cycle. The base game's Incubator stops when the egg hatches but runs again, critter inside,
# once its power comes back or the colony is loaded: hence the load in the last scenario. The save holds nothing of the
# rework's own, so no scenario loads one with every option off. The Incubator runs without wires ("has power").
@option:BuildingReworksIncubator
Feature: Building reworks, Incubator

  Scenario: A powered Incubator keeps an egg warm without a lullaby
    Given a lab
    And a finished Incubator in the lab
    And the Incubator has power
    And the Incubator holds a Hatch Egg
    When 2 seconds of game time pass
    Then the Hatch Egg incubates at 2 times its normal speed

  Scenario: A lullaby lasts three cycles in the Incubator and one outside
    Given a lab
    And a finished Incubator in the lab
    And the Incubator has power
    And the Incubator holds a Hatch Egg
    And a Duplicant in the lab
    And the Duplicant is a Critter Rancher
    When the Duplicant sings to the Hatch Egg
    Then the lullaby lasts 3 more cycles
    And the Hatch Egg incubates at 5 times its normal speed
    When the player removes the egg from the Incubator
    Then the lullaby lasts 1 more cycle

  Scenario: A hatched critter waiting inside costs no power
    Given a lab
    And a finished Incubator in the lab
    And the Incubator has power
    And the Incubator holds a Hatch Egg
    And the Hatch Egg is about to hatch
    When the egg hatches in the Incubator
    And the colony is saved and loaded again
    Given the Incubator has power
    Then the Incubator uses no power for 10 seconds while the critter waits inside

  Scenario: The hatching speed with power alone follows its setting
    Given a lab
    And a powered Incubator is set to hatch eggs 3 times as fast
    And a finished Incubator in the lab
    And the Incubator has power
    And the Incubator holds a Hatch Egg
    When 2 seconds of game time pass
    Then the Hatch Egg incubates at 3 times its normal speed

  Scenario: A lullaby lasts as long as its setting says
    Given a lab
    And a lullaby in an Incubator is set to last 5 cycles
    And a finished Incubator in the lab
    And the Incubator has power
    And the Incubator holds a Hatch Egg
    And a Duplicant in the lab
    And the Duplicant is a Critter Rancher
    When the Duplicant sings to the Hatch Egg
    Then the lullaby lasts 5 more cycles
