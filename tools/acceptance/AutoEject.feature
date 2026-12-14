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
