# BuildingReworks, Radiation Lamp (Spaced Out): 320 rads with Uranium Ore, 800 with Enriched Uranium, chosen in the lamp's
# side screen, and 1,000 lux along the beam. Without the rework: 240 rads, Uranium Ore only, no light.
#
# The lamp runs without wires ("has power"). The @option tags sit on the scenarios: the last one runs with every option off.
Feature: Building reworks, Radiation Lamp

  @option:BuildingReworksRadiationLamp
  Scenario: The lamp gives more radiation and light along its beam
    Given a lab
    And a finished Radiation Lamp on the lab's left wall
    And the Radiation Lamp has power
    And the Radiation Lamp holds 20 kg of Uranium Ore
    When 5 seconds of game time pass
    Then the Radiation Lamp emits 320 rads
    And the 10 tiles in front of the Radiation Lamp get at least 1000 lux
    And the Radiation Lamp turns 10 kg of Uranium Ore into 5 kg of Depleted Uranium per cycle

  @option:BuildingReworksRadiationLamp
  Scenario: A Duplicant supplies the fuel the player picks
    Given a lab
    And a finished Radiation Lamp on the lab's left wall
    And the Radiation Lamp has power
    And the Radiation Lamp holds 20 kg of Uranium Ore
    And 20 kg of loose Enriched Uranium in the lab
    And a Duplicant in the lab
    When the player picks Enriched Uranium in the Radiation Lamp's side screen
    Then 20 kg of Uranium Ore lie by the Radiation Lamp
    And the Radiation Lamp emits 800 rads
    And the Radiation Lamp turns 5 kg of Enriched Uranium into 4 kg of Depleted Uranium per cycle

  @option:BuildingReworksRadiationLamp
  Scenario: The fuel chosen is kept through save and load
    Given a lab
    And a finished Radiation Lamp on the lab's left wall
    And the Radiation Lamp is set to burn Enriched Uranium
    And the Radiation Lamp holds 20 kg of Enriched Uranium
    When the colony is saved as "BuildingReworksRadiationLamp" and loaded again
    Given the Radiation Lamp has power
    When 2 seconds of game time pass
    Then the Radiation Lamp emits 800 rads

  @option:BuildingReworksRadiationLamp
  Scenario: A lit lamp follows the setting for Uranium Ore
    Given a lab
    And a finished Radiation Lamp on the lab's left wall
    And the Radiation Lamp has power
    And the Radiation Lamp holds 20 kg of Uranium Ore
    When the player sets the Radiation Lamp to 400 rads with Uranium Ore
    Then the Radiation Lamp emits 400 rads

  @option:BuildingReworksRadiationLamp
  Scenario: A lit lamp follows the setting for Enriched Uranium
    Given a lab
    And a finished Radiation Lamp on the lab's left wall
    And the Radiation Lamp has power
    And the Radiation Lamp is set to burn Enriched Uranium
    And the Radiation Lamp holds 20 kg of Enriched Uranium
    When the player sets the Radiation Lamp to 1000 rads with Enriched Uranium
    Then the Radiation Lamp emits 1000 rads

  @option:BuildingReworksRadiationLamp
  Scenario: With its light turned off, the lamp still gives its stronger radiation
    Given a lab
    And a finished Radiation Lamp on the lab's left wall
    And the Radiation Lamp has power
    And the "Radiation Lamp: gives light" setting is off
    And the Radiation Lamp holds 20 kg of Uranium Ore
    When 5 seconds of game time pass
    Then the Radiation Lamp emits 320 rads
    And the Radiation Lamp shines no light

  @every-option-off @save:BuildingReworksRadiationLamp.sav
  Scenario: Turned off, the lamp hands back its Enriched Uranium and burns Uranium Ore again
    Given the colony's Radiation Lamp
    And the Radiation Lamp has power
    And the Radiation Lamp holds 20 kg of Uranium Ore
    When 5 seconds of game time pass
    Then 20 kg of Enriched Uranium lie by the Radiation Lamp
    And the Radiation Lamp emits 240 rads
    And the Radiation Lamp shines no light
    And the log has no errors
