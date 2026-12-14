# UnburyItems: an item that ends up inside Neutronium moves to the nearest cell that is not Neutronium. Without the
# feature, it stays buried for good (no Duplicant can dig Neutronium).
@option:UnburyItems
Feature: Unbury items

  Scenario: Ore buried in Neutronium comes out
    Given a lab
    And a block of Neutronium in the lab
    And 20 kg of Sandstone inside the block
    When 2 seconds of game time pass
    Then the Sandstone lies in an open cell
