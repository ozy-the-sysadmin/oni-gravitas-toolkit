# DebrisCard: pointing at a tile with several loose items shows one "DEBRIS" card listing them by kind. Without the
# feature, the hover card stacks one card per item.
@option:DebrisCard
Feature: Grouped debris card

  Scenario: Loose items on a tile are listed in one card
    Given a lab
    And loose Sandstone, Dirt and Copper Ore on one cell of the lab
    When the player points at the loose items
    Then the hover card lists the loose items in one Debris card

  Scenario: The most rows setting cuts a long hover card
    Given a lab
    And 8 kinds of loose items piled on one cell of the lab
    And the compact hover card is set to at most 6 rows
    When the player points at the loose items
    Then the compact hover card lists 6 rows and counts the rest

  Scenario: Clicking again and again goes down the rows of the hover window
    Given a lab
    And loose Sandstone, Dirt and Copper Ore on one cell of the lab
    And a wire, a liquid pipe and a gas pipe run behind the loose items
    When the player clicks the loose items' cell again and again
    Then each click selects the next row down the hover window, then the top one
