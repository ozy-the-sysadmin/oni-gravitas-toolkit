# BatchStyles: two buttons under Copy Blueprint in a building's Blueprint tab: "Apply to All" gives every building of
# the type on the asteroid the selected one's blueprint, "Apply to Room" those in its room. Without the feature the
# tab has only Copy Blueprint, a drag tool.
# The selected Flower Pot keeps the default blueprint, which every account owns.
@option:BatchStyles
Feature: Apply blueprints in bulk

  Scenario: Apply to All gives every Flower Pot the selected one's blueprint
    Given a lab
    And a finished Flower Pot in the lab
    And another Flower Pot in the lab with a different blueprint
    When the player presses Apply to All in the Flower Pot's Blueprint tab
    Then the other Flower Pot has the Flower Pot's blueprint
