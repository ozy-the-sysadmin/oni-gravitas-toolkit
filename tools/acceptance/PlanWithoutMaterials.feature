# PlanWithoutMaterials: the build card lets the player pick a discovered material the colony has too little of, and
# the order is placed; it waits until the material exists. Without the feature the short material's button does
# nothing and the card keeps (or switches to) a material in stock.
@option:PlanWithoutMaterials
Feature: Plan without materials

  Scenario: A build order can be placed in a material the colony has none of, and waits
    Given a lab
    And a material for the Ladder that the colony has discovered and has none of
    When the player orders a Ladder in that material from the build menu
    Then a Ladder order in that material waits in the lab
