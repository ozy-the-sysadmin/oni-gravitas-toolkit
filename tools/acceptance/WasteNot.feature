# WasteNot (two options): with "Eat older food first", a Duplicant taking food from a storage takes the item closest
# to rotting among foods of the same quality there; the game takes the freshest. With "Minimum freshness for food
# storage", Refrigerators, Ration Boxes and Mini Fridges get a Minimum Freshness slider and Duplicants do not bring
# them staler food; the game has no such slider. The slider's value is saved with the building.
Feature: Food freshness

  @option:WasteNotEatOldest
  Scenario: Duplicants eat the oldest food first
    Given a lab
    And a finished Ration Box in the lab
    And the Ration Box holds a fresh and an older Meal Lice
    And a Duplicant in the lab
    When the Duplicant gets very hungry
    Then the Duplicant eats the older Meal Lice first within 120 seconds

  @option:WasteNotFreshness
  Scenario: A food storage with a minimum freshness takes no staler food
    Given a lab
    And a finished Ration Box in the lab
    And the Ration Box stores only Meal Lice
    And a fresh and a stale Meal Lice lie on the lab floor
    And a Duplicant in the lab
    When the player sets the Ration Box's minimum freshness to 80 %
    Then the Ration Box takes the fresh Meal Lice but not the stale one within 150 seconds

  @option:WasteNotFreshness
  Scenario: The minimum freshness is kept through save and load
    Given a lab
    And a finished Ration Box in the lab
    When the player sets the Ration Box's minimum freshness to 80 %
    And the colony is saved and loaded again
    Then the Ration Box's minimum freshness is 80 %

  @option:WasteNotFreshness
  Scenario: A new food storage starts at the minimum freshness set in the options
    Given a lab
    And sandbox mode is on with Instant Build
    And new food storages start at 80 % minimum freshness
    When the player builds a Ration Box in the lab
    Then the Ration Box's minimum freshness is 80 %
