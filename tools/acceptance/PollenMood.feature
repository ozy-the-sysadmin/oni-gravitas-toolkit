# PollenMood: the game's "Smelled Flowers" effect, which a Duplicant without Allergies gets from Floral Scent in its
# air, also gives +1 morale while it lasts. Without the feature, the effect gives no morale.
@option:PollenMood
Feature: Floral Scent lifts morale

  Background:
    Given a lab
    And a Duplicant in the lab
    And the Duplicant has no allergies

  Scenario: A Duplicant who smells flowers gets 1 morale
    Given the lab's air is Oxygen with Floral Scent germs
    When 20 seconds of game time pass
    Then the Duplicant gets 1 morale from the effect "Smelled Flowers"

  Scenario: Turned off, the morale goes at once
    Given the Duplicant has the effect "Smelled Flowers"
    And the Duplicant's morale is written down
    When the player turns the option PollenMood off
    Then the Duplicant's morale has dropped by 1

  Scenario: More morale, set in game, reaches a Duplicant who smells flowers
    Given the Duplicant has the effect "Smelled Flowers"
    When the player sets the morale from Floral Scent to 3
    Then the Duplicant gets 3 morale from the effect "Smelled Flowers"
