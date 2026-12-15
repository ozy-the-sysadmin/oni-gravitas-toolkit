# GeyserCalculator: a geyser's information adds the mass of one eruption, the average output while active and, once
# analysed, the output per active period and the stock for a dormancy. Without the feature, the panel has only the
# game's eruption rate and timings.
@option:GeyserCalculator
Feature: Geyser figures

  Scenario: A geyser's panel shows the extra figures
    Given a lab
    And a steam geyser in the lab
    When the player opens the geyser's details
    Then the geyser's details show the mass of one eruption
