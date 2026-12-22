# BuildingReworks, Steam Engine (Spaced Out): 1 more engine power per 25 °C of the steam aboard above 150 °C, 40 at
# most, fixed at launch for the whole flight and always slower than a Petroleum Engine. Without the rework: always 27.
#
# The rocket is built on the surface with Instant Build, which also skips the launch checklist, and flies to the next
# hex; the launch's save is loaded again after. The comparison gives the Petroleum Engine the fuel tank and the heavier
# oxidizer tank it needs. The @option tags sit on the scenarios: the last one runs with every option off.
Feature: Building reworks, Steam Engine

  @option:BuildingReworksSteamEngine
  Scenario: The hottest steam makes the rocket faster, but not as fast as petroleum
    Given the speed of a rocket with a Petroleum Engine, its two tanks, a Robo-Pilot and a nosecone
    And a landed rocket with a Steam Engine, a Robo-Pilot and a nosecone
    And its Steam Engine holds 150 kg of Steam at 700 °C
    When 3 seconds of game time pass
    Then the rocket's engine power is 40
    And the rocket is slower than the one with the Petroleum Engine

  @option:BuildingReworksSteamEngine
  Scenario: The power is fixed at launch and kept through save and load
    Given a landed rocket with a Steam Engine, a Robo-Pilot and a nosecone
    And its Steam Engine holds 150 kg of Steam at 400 °C
    And the rocket has been launched
    And the Steam left aboard has cooled to 150 °C
    When the colony is saved as "BuildingReworksSteamEngine" and loaded again
    And 3 seconds of game time pass
    Then the rocket's engine power is 37

  @option:BuildingReworksSteamEngine
  Scenario: After landing the power follows the steam aboard again
    Given a landed rocket with a Steam Engine, a Robo-Pilot and a nosecone
    And its Steam Engine holds 150 kg of Steam at 400 °C
    And the rocket has been launched
    And the Steam left aboard has cooled to 200 °C
    When the rocket flies back and lands
    Then the rocket's engine power is 29

  @option:BuildingReworksSteamEngine
  Scenario: The steam heat needed for more power follows its setting
    Given the Steam Engine is set to gain 1 power per 10 °C of steam heat
    And a landed rocket with a Steam Engine, a Robo-Pilot and a nosecone
    And its Steam Engine holds 150 kg of Steam at 200 °C
    When 3 seconds of game time pass
    Then the rocket's engine power is 32

  @every-option-off @save:BuildingReworksSteamEngine.sav
  Scenario: Turned off, a rocket in flight goes on with the base game's power
    When 5 seconds of game time pass
    Then a rocket with a Steam Engine is in flight with an engine power of 27
    And the log has no errors
