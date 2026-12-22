# PipPlantNotice: when a Pip plants a seed, a notice appears at the top of the screen naming the new plant. Without the
# feature the game says nothing.
@option:PipPlantNotice
Feature: Pip planting notice

  Scenario: A notice appears when a Pip plants a seed
    Given a lab
    And a wild Pip in the lab
    And a Mealwood Seed lies near the Pip
    When the Pip goes looking for a seed to plant
    Then the player gets a notice that a Pip planted a seed within 5 minutes

  Scenario: A notice stays as long as the player asks
    Given a lab
    And a wild Pip in the lab
    And a Mealwood Seed lies near the Pip
    And Pip planting notices stay for 10 seconds
    When the Pip goes looking for a seed to plant
    Then the player gets a notice that a Pip planted a seed within 5 minutes
    And the Pip planting notice has gone by itself within 20 seconds

  # Base game: one asteroid, so the notice's tooltip names the plant alone (in Spaced Out it adds the asteroid).
  @base-game
  Scenario: Base game: a notice naming the new plant appears when a Pip plants a seed
    Given a lab
    And a wild Pip in the lab
    And a Mealwood Seed lies near the Pip
    When the Pip goes looking for a seed to plant
    Then the player gets a notice that a Pip planted a seed within 5 minutes
    And the Pip planting notice names the new plant with no asteroid
