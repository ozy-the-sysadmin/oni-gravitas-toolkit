# FoodStorageDefaults: a new Ration Box accepts only the discovered foods that never spoil, a new Refrigerator only
# those that do. Without the feature, a new food storage accepts nothing until the player ticks its filter.
@option:FoodStorageDefaults
Feature: Food storage defaults

  Background:
    Given a lab
    And the colony has discovered Nutrient Bar
    And the colony has discovered Meal Lice
    And sandbox mode is on with Instant Build

  Scenario: A new Ration Box takes the food that keeps
    When the player builds a Ration Box in the lab
    Then the Ration Box accepts Nutrient Bar
    And the Ration Box does not accept Meal Lice

  Scenario: A new Refrigerator takes the food that spoils
    When the player builds a Refrigerator in the lab
    Then the Refrigerator accepts Meal Lice
    And the Refrigerator does not accept Nutrient Bar

  Scenario: The default filter is kept through save and load
    Given a finished Refrigerator in the lab
    When the colony is saved and loaded again
    Then the Refrigerator accepts Meal Lice
    And the Refrigerator does not accept Nutrient Bar
