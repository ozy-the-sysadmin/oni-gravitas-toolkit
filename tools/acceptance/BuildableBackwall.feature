# BuildableBackwall: adds Natural Backwall to the Base menu, next to Drywall. Built from any solid material, it turns
# into the game's own natural backwall of that material (the rock behind a cell). Without the feature, natural
# backwall comes only from world generation and cannot be built. Turned off in game, it leaves the build menu; built
# backwall is the game's own data and stays.
@option:BuildableBackwall
Feature: Buildable natural backwall

  Scenario: Natural Backwall is in the Base menu
    When the player opens the Base build menu
    Then the Base build menu offers the Natural Backwall

  Scenario: Built Natural Backwall becomes natural backwall of its material
    Given a lab
    And a spot in the lab without backwall
    And sandbox mode is on with Instant Build
    When the player builds Natural Backwall of Sandstone on the bare spot from the Base build menu
    Then the bare spot has a natural backwall of Sandstone

  Scenario: A built backwall is kept through save and load
    Given a lab
    And a spot in the lab without backwall
    And a natural backwall of Sandstone built on the bare spot
    When the colony is saved and loaded again
    Then the bare spot has a natural backwall of Sandstone
    And the Base build menu offers the Natural Backwall

  # Nothing to undo is the rule: it holds with the option off.
  @no-control
  Scenario: Turned off, built backwalls stay
    Given a lab
    And a spot in the lab without backwall
    And a natural backwall of Sandstone built on the bare spot
    When the player turns off "Buildable natural backwall"
    Then the bare spot has a natural backwall of Sandstone
