# InstantDoorControl: a door's Open / Auto / Locked setting, and with "Also the enable/disable button" a building's
# Disable Building button, take effect at once. A door errand already waiting is dropped when the player picks another
# setting. Without the feature each change makes a Toggle errand, and nothing changes until a Duplicant has done it:
# the labs have no Duplicant, so the setting stays as it was.
# Keeps nothing in the save: the door's setting and the building's enabled state are the game's own saved data.
@option:InstantDoorControl
Feature: Instant door control

  Scenario: A door set to Locked locks at once, with no Duplicant
    Given a lab
    And a finished Pneumatic Door in the middle of the lab
    When the player chooses Locked for the Pneumatic Door
    Then the Pneumatic Door is set to Locked within 3 seconds
    And no errand waits at the Pneumatic Door

  Scenario: A door's waiting errand gives way to the new setting at once
    Given a lab
    And a finished Pneumatic Door in the middle of the lab
    And the Pneumatic Door is waiting for a Duplicant to lock it
    When the player chooses Open for the Pneumatic Door
    Then the Pneumatic Door is set to Open within 3 seconds
    And no errand waits at the Pneumatic Door

  Scenario: Disable Building takes effect at once, with no Duplicant
    Given a lab
    And a finished Manual Generator in the lab
    And enabling and disabling buildings also applies at once
    When the player presses "Disable Building" on the Manual Generator
    Then the Manual Generator is disabled within 3 seconds
