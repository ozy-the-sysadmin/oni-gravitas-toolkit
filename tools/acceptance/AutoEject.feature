# AutoEject: the Neural Vacillator finishes without the button press. Without the feature, the vacillator waits in
# its "complete" state until the player presses the button in its side screen.
@option:AutoEject
Feature: Auto eject

  Background:
    Given a lab
    And a finished Neural Vacillator in the lab
    And the Neural Vacillator is charged
    And a Duplicant in the lab

  Scenario: The Neural Vacillator finishes on its own
    When the Duplicant is assigned to the Neural Vacillator
    Then the Neural Vacillator is used up within 3 minutes

  # Waiting for the button is also what the game does without the feature.
  @no-control
  Scenario: Set not to finish by itself, the Neural Vacillator waits for its button
    Given the Duplicant has none of the Neural Vacillator's traits
    And the Neural Vacillator is set not to finish by itself
    When the Duplicant is assigned to the Neural Vacillator
    Then the Neural Vacillator ends the treatment within 3 minutes and waits for its button
    When the Duplicant uses the Neural Vacillator within 1 minute
    Then the Duplicant has one of the Neural Vacillator's traits

  # Waiting for the button is also what the game does without the feature.
  @no-control
  Scenario: Set not to send by itself, the Teleporter waits for its button
    Given a Teleporter in the lab
    And the Teleporter is set not to send by itself
    When the Duplicant is assigned to the Teleporter
    Then the Duplicant stands on the Teleporter within 2 minutes and waits for its button
