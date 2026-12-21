# InstantDoorControl: a door's Open / Auto / Locked setting takes effect at once, with no Duplicant errand; with the
# "Also the enable/disable button" setting, a building's Disable Building button does too. Without the feature each
# makes a Toggle errand and nothing changes until a Duplicant does it (the lab has no Duplicant, so the control runs
# see the setting unchanged).
@option:InstantDoorControl
Feature: Instant door control

  Scenario: A door set to Locked is locked at once
    Given a lab
    And a finished Pneumatic Door in the lab
    When the player sets the Pneumatic Door to Locked in its settings
    Then the Pneumatic Door is set to Locked at once, with no errand

  Scenario: A door set to Open is open at once
    Given a lab
    And a finished Pneumatic Door in the lab
    When the player sets the Pneumatic Door to Open in its settings
    Then the Pneumatic Door is set to Open at once, with no errand

  Scenario: With the enable/disable setting, a building is disabled at once
    Given a lab
    And the "Also the enable/disable button" setting is on
    And a finished Lamp in the lab
    When the player disables the Lamp with its button
    Then the Lamp is disabled at once
