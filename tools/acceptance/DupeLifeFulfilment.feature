# DupeLife, Fulfilment: each Duplicant follows two of six tracks, fed by the good days of that kind; a track reaching
# 33, 66 or 100 offers a choice of perks, and the player picks one. Without the feature there are no tracks or perks.
@option:DupeLife
Feature: Dupe Life: Fulfilment

  Scenario: A new Duplicant follows two tracks
    Given a lab
    And a new Duplicant is printed in the lab
    Then the new Duplicant follows two different Fulfilment tracks within 10 seconds

  Scenario: A good day that takes a track to 33 offers a perk the player chooses
    Given a lab
    And a Duplicant in the lab
    And the Duplicant's first track is just under 33
    And the Duplicant had a good day for its first track
    And the cycle is about to end
    When 10 seconds of game time pass
    Then a perk choice waits for the Duplicant within 30 seconds
    When the player chooses the first perk in the Duplicant's Life tab
    Then the Duplicant has that perk
