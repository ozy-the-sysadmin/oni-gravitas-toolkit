# BuildingReworks, Ore Scrubber: a pass ends once everything is clean (2 seconds at least) and also cleans the
# Duplicant, with chlorine in proportion. Without the rework every pass takes 10 seconds and 70 g of Chlorine, and
# leaves the germs on the Duplicant. Getting in and out adds about 3 seconds to either. Who stops is the base game's
# rule: only a Duplicant carrying something germy; that scenario has no control run, as it holds either way.
@option:BuildingReworksOreScrubber
Feature: Building reworks, Ore Scrubber

  Scenario: A Duplicant with lightly germy ore leaves clean within seconds
    Given a lab
    And a finished Storage Bin in the lab
    And the Storage Bin is set to store Iron Ore
    And a finished Ore Scrubber in the middle of the lab
    And the Ore Scrubber holds 1 kg of Chlorine
    And 50 kg of Iron Ore lie at the right end of the lab
    And the Iron Ore carries 40000 Food Poisoning germs
    And a Duplicant in the lab
    And the Duplicant has 40000 Food Poisoning germs on its hands
    When 0.1 seconds of game time pass
    Then the Duplicant scrubs itself and its load clean at the Ore Scrubber in a stay of at most 6 seconds
    And that pass used at most 25 g of Chlorine

  @no-control
  Scenario: A Duplicant with nothing germy in hand walks past
    Given a lab
    And a finished Ore Scrubber in the middle of the lab
    And the Ore Scrubber holds 1 kg of Chlorine
    And a Duplicant in the lab
    And the Duplicant has 40000 Food Poisoning germs on its hands
    When the player sends the Duplicant to the left end of the lab
    Then the Duplicant gets there within 60 seconds without using the Ore Scrubber

  Scenario: With the Duplicant's own cleaning turned off, a pass cleans the load only
    Given a lab
    And the "Ore Scrubber: also cleans the Duplicant" setting is off
    And a finished Storage Bin in the lab
    And the Storage Bin is set to store Iron Ore
    And a finished Ore Scrubber in the middle of the lab
    And the Ore Scrubber holds 1 kg of Chlorine
    And 50 kg of Iron Ore lie at the right end of the lab
    And the Iron Ore carries 40000 Food Poisoning germs
    And a Duplicant in the lab
    And the Duplicant has 40000 Food Poisoning germs on its hands
    When 0.1 seconds of game time pass
    Then the Duplicant scrubs only its load clean at the Ore Scrubber in a stay of at most 6 seconds
