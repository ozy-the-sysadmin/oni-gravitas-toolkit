# FilterableCompost: the Compost building has an Auto-Compost list; a stack of a ticked kind is marked for compost as
# soon as it lies loose on the floor, including the stacks lying there when the kind is ticked. What every Compost takes
# by itself (Polluted Dirt, Rot Piles) is in the list too, ticked, and can be unticked. Without the feature
# nothing is marked until the player presses Compost on each stack, and the Compost has no list.
# Thimble Reed Seed and Pincha Pepper Seed: kinds a colony rarely has lying around, since ticking a kind marks the loose
# stacks of the whole colony.
@option:FilterableCompost
Feature: Filterable compost

  Background:
    Given a lab
    And a finished Compost in the lab

  Scenario: An Auto-Compost composts only the kinds ticked
    Given a Thimble Reed Seed lies on the lab floor
    And a Pincha Pepper Seed lies on the lab floor
    When the player ticks "Thimble Reed Seed" in the Compost's Auto-Compost list
    Then the Thimble Reed Seed on the lab floor is marked for compost within 5 seconds
    And the Pincha Pepper Seed on the lab floor is not marked for compost

  Scenario: The choice is kept through save and load
    When the player ticks "Thimble Reed Seed" in the Compost's Auto-Compost list
    And the colony is saved and loaded again
    Then the Compost's Auto-Compost list has "Thimble Reed Seed" ticked

  Scenario: Polluted Dirt, which every Compost takes by itself, can be refused
    Given 50 kg of Polluted Dirt on the lab floor
    And a Duplicant in the lab
    When the player unticks "Polluted Dirt" in the Compost's Auto-Compost list
    Then no Duplicant brings Polluted Dirt to the Compost within 60 seconds
    When the player ticks "Polluted Dirt" in the Compost's Auto-Compost list
    Then the Compost holds Polluted Dirt within 2 minutes
