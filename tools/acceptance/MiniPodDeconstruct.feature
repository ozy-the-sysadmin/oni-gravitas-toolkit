# MiniPodDeconstruct: the Mini-Pod (Spaced Out) can be deconstructed, so it can be rebuilt elsewhere. Without the
# feature the game forbids deconstructing any printing pod: the Deconstruct tool does nothing on it.
@option:MiniPodDeconstruct
Feature: Deconstructable Mini-Pod

  Scenario: A Mini-Pod can be deconstructed
    Given a lab
    And a finished Mini-Pod in the lab
    And a Duplicant in the lab
    When the player marks the Mini-Pod for deconstruction
    Then a Duplicant deconstructs the Mini-Pod within 3 minutes
