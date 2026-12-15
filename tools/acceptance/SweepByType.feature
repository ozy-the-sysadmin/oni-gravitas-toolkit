# SweepByType: while the Sweep tool is active, a filter panel beside the tool menu lists the discovered kinds of loose
# items; a sweep marks only the kinds left ticked. Without the feature there is no panel and a sweep marks every item.
@option:SweepByType
Feature: Sweep by type

  Scenario: A sweep with a kind unticked marks only the other items
    Given a lab
    And the colony has discovered the elements Sandstone and Copper Ore
    And 10 kg of Sandstone on the lab floor
    And 10 kg of Copper Ore on the lab floor
    When the player sweeps the lab floor with Copper Ore unticked in the Sweep tool's filter
    Then the Sandstone is marked for sweeping
    And the Copper Ore is not marked for sweeping
