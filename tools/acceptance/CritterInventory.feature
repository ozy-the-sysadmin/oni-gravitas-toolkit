# CritterInventory: the All Resources window lists the asteroid's critters by kind under "Critters (Tame)" and
# "Critters (Wild)"; a kind can be pinned to the resources panel, and pins are saved with the colony. Without the
# feature critters appear nowhere in the resources.
@option:CritterInventory
Feature: Critter inventory

  Scenario: Critters are listed in the All Resources window
    Given a lab
    And a wild Hatch in the lab
    When the player opens the All Resources window
    Then the All Resources window lists the Hatch among the wild critters

  Scenario: A pinned critter is kept through save and load
    Given a lab
    And a wild Hatch in the lab
    When the player pins the wild Hatch in the All Resources window
    And the colony is saved and loaded again
    Then the resources panel shows the pinned wild Hatch
