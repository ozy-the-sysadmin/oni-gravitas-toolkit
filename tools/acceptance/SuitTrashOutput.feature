# SuitTrashOutput: suit docks get a conveyor output (and gas and liquid outputs) for the waste the suit system leaves
# on the floor; a worn-out suit taken off near a dock with a rail on that output leaves on the rail. Without the
# feature the worn suit lies on the floor where it was taken off.
#
# Needs a restart to turn on, so this runs in the launch started with every option on. Turned off in game, the docks
# stop sending waste, so the control run means something.
@option:SuitTrashOutput
Feature: Suit dock waste output

  Scenario: A worn suit leaves the suit dock by its rail output
    Given a lab of 10 by 7 cells
    And a finished Atmo Suit Dock in the lab
    And a Conveyor Rail ends at the Atmo Suit Dock's output
    And a Duplicant in the lab
    And the Duplicant wears a worn-out Atmo Suit
    When the Duplicant gives its Atmo Suit back to the Atmo Suit Dock
    Then a Worn Atmo Suit leaves on the Conveyor Rail within 30 seconds

  Scenario: A dock with a longer reach collects a suit taken off far away
    Given a lab of 22 by 7 cells
    And suit docks are set to collect waste within 25 tiles
    And a finished Atmo Suit Dock in the lab
    And a Conveyor Rail ends at the Atmo Suit Dock's output
    And a Duplicant in the lab
    And the Duplicant wears a worn-out Atmo Suit
    When the Duplicant gives its Atmo Suit back to the Atmo Suit Dock
    Then a Worn Atmo Suit leaves on the Conveyor Rail within 30 seconds
