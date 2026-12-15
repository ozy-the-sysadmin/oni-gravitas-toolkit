# WrangleAndCarry: the Duplicant who wrangles a critter carries it to a Critter Drop-Off that wants it as its very next
# errand. Without the feature the bagged critter is not deliverable yet when the wrangler looks for work, so the
# wrangler starts another errand (here: storing Granite in a Storage Bin) and the critter waits on the floor.
@option:WrangleAndCarry
Feature: Wrangle and carry

  Scenario: The wrangler carries the critter straight to the Critter Drop-Off
    Given a lab
    And a finished Critter Drop-Off in the lab
    And the Critter Drop-Off takes Hatch
    And a finished Storage Bin in the lab
    And the Storage Bin is set to store Granite
    And 400 kg of loose Granite in the lab
    And a wild Hatch in the lab
    And a Duplicant in the lab
    And the Duplicant is a Critter Rancher
    When the player marks the Hatch for wrangling
    Then the Duplicant carries the Hatch to the Critter Drop-Off right after wrangling it, within 180 seconds
