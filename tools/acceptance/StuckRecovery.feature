# StuckRecovery: an entombed Duplicant is moved back to a spot it stood on moments ago. Without the feature the game
# tries the cell behind it, then fixed neighbours, so with the cells behind it buried too it lands in the open cell in
# front of it.
@option:StuckRecovery
Feature: Entombed Duplicants step back

  Scenario: An entombed Duplicant steps back to a recent open spot
    Given a lab
    And a Duplicant in the lab
    And the Duplicant has just walked from the right end of the lab to its middle
    When sand buries the Duplicant and the two cells behind it
    Then the Duplicant steps back to where it walked a moment ago within 30 seconds
