# RenameAsteroids (Spaced Out): an asteroid selected on the starmap gets a pencil beside its name, as a rocket has; the
# typed name is shown everywhere the asteroid is named and is saved with the colony. Without the feature an asteroid's
# name cannot be changed. The name is put back after each scenario.
@option:RenameAsteroids
Feature: Rename asteroids

  Scenario: An asteroid renamed on the starmap shows the new name
    When the player renames the colony's asteroid "Acceptance Rock" on the starmap
    Then the colony's asteroid is called "Acceptance Rock"

  Scenario: The new name is kept through save and load
    When the player renames the colony's asteroid "Acceptance Rock" on the starmap
    And the colony is saved and loaded again
    Then the colony's asteroid is called "Acceptance Rock"
