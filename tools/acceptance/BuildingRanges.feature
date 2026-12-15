# BuildingRanges: selecting a building that draws gas or liquid from around it (a pump), the Liquid Tepidizer or a
# cooling fan shows the cells it acts on. Without the feature, a selected Gas Pump shows no area.
@option:BuildingRanges
Feature: Show building ranges

  Scenario: Selecting a pump shows the area it draws from
    Given a lab
    And a finished Gas Pump in the lab
    When the player opens the details of the Gas Pump
    Then the area the Gas Pump acts on is shown around it
