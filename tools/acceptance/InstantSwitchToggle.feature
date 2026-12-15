# InstantSwitchToggle: Shift + left click on a Switch, Signal Switch or Power Shutoff flips it without selecting it (at
# once while the game runs, when it runs on while paused). Without the feature the click selects the switch and opens
# its side screen; the switch stays as it was.
# For the player: the real mouse, and the Steam Deck's long press.
@option:InstantSwitchToggle
Feature: Instant switch toggle

  Scenario: Shift+click flips a Signal Switch without selecting it
    Given a lab
    And a finished Signal Switch in the lab
    When the player Shift-clicks the Signal Switch
    Then the Signal Switch has flipped within 5 seconds
    And the Signal Switch is not selected
