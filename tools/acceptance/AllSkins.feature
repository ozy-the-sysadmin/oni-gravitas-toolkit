# AllSkins: every base-game blueprint (skin) can be chosen as if the account owned it; DLC and cosmetic pack ones keep
# the game's answer. Without the feature the build card and the Blueprint tab offer only the blueprints the account owns.
@option:AllSkins
Feature: All skins

  Scenario: A base-game blueprint the account does not own can be chosen
    Given a base-game blueprint of the Flower Pot that the account does not own
    When the player picks the Flower Pot in its build menu
    Then the Flower Pot's blueprint choices include that blueprint
