# AutoSuitDelivery: a suit dock that stays empty for the set wait asks for a suit by itself ("Awaiting Delivery"),
# unless the player set it to Leave Empty. Without the feature a dock asks only while the player's Deliver Suit
# request is open, so a dock whose suit was taken stays empty.
@option:AutoSuitDelivery
Feature: Auto suit delivery

  Scenario: An empty suit dock asks for a suit after the wait
    Given a lab
    And empty suit docks wait 0.1 cycles before asking for a suit
    And a finished Atmo Suit Dock in the lab
    And the Atmo Suit Dock's suit has been taken
    When the Atmo Suit Dock stays empty for 100 seconds
    Then the Atmo Suit Dock asked for a suit after 55 to 75 seconds

  Scenario: A dock set to Leave Empty never asks for a suit
    Given a lab
    And two finished Atmo Suit Docks in the lab
    When the player sets the first Atmo Suit Dock to Leave Empty
    And 20 seconds of game time pass
    Then the second Atmo Suit Dock awaits a suit delivery
    And the first Atmo Suit Dock does not await a suit delivery

  Scenario: A dock's request is kept through save and load
    Given a lab
    And empty suit docks wait 1 cycle before asking for a suit
    And a finished Atmo Suit Dock in the lab
    When 10 seconds of game time pass
    And the colony is saved and loaded again
    Then the Atmo Suit Dock awaits a suit delivery within 10 seconds
