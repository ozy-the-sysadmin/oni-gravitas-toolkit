# RandomLooks: a Randomise Looks drag tool in the game's tool bar. Every finished building in the dragged area whose
# type has two or more looks the player can use gets a random other one (the default look counts as one); joined
# pieces (drywall, wires) change per group. Without the feature the tool bar has no such button and buildings keep
# their look until the player picks another one in the Blueprint tab, one building at a time.
# The test Steam owns no blueprints, so the scenario uses All skins when the account has only the default look.
# For the player: the tool's icon and place in the tool bar, the hover card's counts, the tint of joined pieces
# outside the box, the Undo button at the foot of the filter list.
@option:RandomLooks
Feature: Randomise Looks tool

  Scenario: A drag of the Randomise Looks tool gives a building another look
    Given a lab
    And a finished Flower Pot in the lab
    And the account can use more than one look for the Flower Pot
    When the player drags the Randomise Looks tool over the lab
    Then the Flower Pot has a look other than the one it had

  Scenario: With the default look left out, the tool never gives it
    Given a lab
    And a finished Flower Pot in the lab
    And the account can use more than one look for the Flower Pot
    And the Randomise Looks tool leaves out the default look
    When the player drags the Randomise Looks tool over the lab
    Then 10 more drags of the Randomise Looks tool never give the Flower Pot the default look

  Scenario: Connected pieces can each get their own look
    Given a lab
    And the account can use more than one look for the Drywall
    And the Randomise Looks tool gives connected pieces their own looks
    When the player drags the Randomise Looks tool over the lab
    Then the lab's connected Drywall shows several looks
